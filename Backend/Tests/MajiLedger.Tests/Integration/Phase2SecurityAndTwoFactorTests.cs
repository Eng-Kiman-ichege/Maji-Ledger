using FluentAssertions;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.Auth;
using MajiLedger.Application.Features.Finance;
using MajiLedger.Application.Features.Payments;
using MajiLedger.Application.Features.Security;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class Phase2SecurityAndTwoFactorTests
{
    private sealed class CapturingSms : ISmsGatewayService
    {
        public List<(string Phone, string Message)> Sent { get; } = [];
        public Task<string> SendSmsAsync(string recipientPhone, string message, CancellationToken cancellationToken = default)
        {
            Sent.Add((recipientPhone, message));
            return Task.FromResult($"SMS-{Sent.Count}");
        }
    }

    private sealed class FakeJwt : IJwtTokenService
    {
        public string GenerateToken(ApplicationUser user, IEnumerable<Guid> authorizedPropertyIds)
        {
            var jti = Guid.NewGuid().ToString();
            var header = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("{\"alg\":\"HS256\"}")).TrimEnd('=');
            var payload = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"{{\"sub\":\"{user.Id}\",\"jti\":\"{jti}\"}}")).TrimEnd('=');
            return $"{header}.{payload}.sig";
        }
    }

    private sealed class FakePwd : IPasswordHasher
    {
        public string HashPassword(string password) => $"H:{password}";
        public bool VerifyPassword(string password, string passwordHash) => passwordHash == $"H:{password}";
    }

    private sealed class StubCurrentUser(Guid userId, string role, List<Guid> propIds, string? stepUpToken = null, string? jti = null) : ICurrentUserService
    {
        public string? UserId => userId.ToString();
        public string? Email => $"{role.ToLowerInvariant()}@test.com";
        public string? Role => role;
        public bool IsAuthenticated => true;
        public Guid? OwnerId => null;
        public Guid? TenantId => null;
        public IReadOnlyList<Guid> AuthorizedPropertyIds => propIds;
        public IReadOnlyList<string> Permissions => [];
        public IReadOnlyList<string> Modules => [];
        public bool IsInRole(string r) => string.Equals(r, role, StringComparison.OrdinalIgnoreCase);
        public bool HasPropertyAccess(Guid propertyId) => propIds.Contains(propertyId);
        public bool HasPermission(string permission) => true;
        public bool HasModuleAccess(string module) => true;
        public string? StepUpToken => stepUpToken;
        public string? SessionJti => jti;
    }

    private static MajiLedgerDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<MajiLedgerDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task TwoFactorPin_AndAuthenticatorTotp_EnforceStepUpChecksOnMoneyActions()
    {
        await using var db = CreateDb();
        var ownerPerson = Person.Create("+254710777888", "Sec Owner", "sec@test.com", phoneConfirmed: true);
        db.Persons.Add(ownerPerson);
        var acct = Account.Create("Sec Account", ownerPerson.Id);
        db.Accounts.Add(acct);
        var ownerUser = ApplicationUser.Create("sec@test.com", "+254710777888", "Sec Owner", "H:pw", UserRole.Owner, personId: ownerPerson.Id);
        db.ApplicationUsers.Add(ownerUser);
        var prop = Property.Create("Vault Tower", PropertyType.Residential, propertyCode: "VLT", accountId: acct.Id);
        db.Properties.Add(prop);
        await db.SaveChangesAsync();

        var ownerCtx = new StubCurrentUser(ownerUser.Id, "Owner", [prop.Id]);
        var handlers = new SecurityConfigurationHandlers(db, ownerCtx);

        // 1. Configure PIN 2FA (consumes fresh step-up window, so test expired LastStepUp + StepUpToken check!)
        await handlers.Handle(new ConfigurePinTwoFactorCommand("482910"), CancellationToken.None);

        // Simulate expired step-up window by turning LastStepUp back 20 mins or directly testing VerifyStepUp + new token
        var secSetting = await db.UserSecuritySettings.FirstAsync(s => s.UserId == ownerUser.Id);
        secSetting.GetType().GetProperty("LastStepUpVerifiedAtUtc")!.SetValue(secSetting, DateTime.UtcNow.AddMinutes(-20));
        await db.SaveChangesAsync();

        // Without recent step-up or X-StepUp-Token, payout action is blocked!
        var blockedPayout = () => new RunScheduledPayoutsHandler(db, ownerCtx, null)
            .Handle(new RunScheduledPayoutsCommand(prop.Id, true, false), CancellationToken.None);
        await blockedPayout.Should().ThrowAsync<ForbiddenException>().WithMessage("*Step-up 2FA*");

        // Verify PIN via Step-Up and use returned X-StepUp-Token
        var stepUp = await handlers.Handle(new VerifyStepUpCommand("482910"), CancellationToken.None);
        stepUp.Verified.Should().BeTrue();
        stepUp.StepUpToken.Should().NotBeNullOrWhiteSpace();

        var steppedCtx = new StubCurrentUser(ownerUser.Id, "Owner", [prop.Id], stepUpToken: stepUp.StepUpToken);
        var allowedBatch = await new RunScheduledPayoutsHandler(db, steppedCtx, null)
            .Handle(new RunScheduledPayoutsCommand(prop.Id, true, false), CancellationToken.None);
        allowedBatch.BatchReference.Should().StartWith("PYB-");

        // 2. Switch to Authenticator TOTP
        var initTotp = await handlers.Handle(new BeginAuthenticatorSetupCommand(), CancellationToken.None);
        initTotp.OtpAuthUri.Should().StartWith("otpauth://totp/");
        var liveCode = SecurityCryptoHelper.ComputeTotpCode(initTotp.Base32Secret, DateTime.UtcNow);
        var confirmed = await handlers.Handle(new ConfirmAuthenticatorSetupCommand(liveCode), CancellationToken.None);
        confirmed.IsEnabled.Should().BeTrue();
        confirmed.Method.Should().Be(SecondFactorMethod.AuthenticatorTotp);
    }

    [Fact]
    public async Task NewDeviceLogin_DeviceSignOut_AndLargeRefundAlerts_TriggerAndTrackCorrectly()
    {
        await using var db = CreateDb();
        var sms = new CapturingSms();
        var jwt = new FakeJwt();

        var person = Person.Create("+254710999111", "Grace Sec", "grace@sec.com", phoneConfirmed: true);
        db.Persons.Add(person);
        var acct = Account.Create("Grace Vault", person.Id);
        db.Accounts.Add(acct);
        var user = ApplicationUser.Create("grace@sec.com", "+254710999111", "Grace Sec", "H:pw", UserRole.Owner, personId: person.Id);
        db.ApplicationUsers.Add(user);
        var prop = Property.Create("Beacon Plaza", PropertyType.Residential, propertyCode: "BCN", accountId: acct.Id);
        db.Properties.Add(prop);
        await db.SaveChangesAsync();

        // First login from Safari Mac -> no alert yet
        var login1 = await AuthSessionBuilder.BuildLoginResultAsync(db, jwt, user, CancellationToken.None, "Safari/18 Mac", "41.89.1.10", sms);
        var jti1 = SecurityCryptoHelper.ExtractJtiFromJwt(login1.Token);

        // Second login from Chrome Android -> triggers NewDeviceLogin SMS + Alert!
        var login2 = await AuthSessionBuilder.BuildLoginResultAsync(db, jwt, user, CancellationToken.None, "Chrome/130 Android", "102.5.4.22", sms);
        var jti2 = SecurityCryptoHelper.ExtractJtiFromJwt(login2.Token);

        db.SecurityAlertEvents.Count(a => a.AlertType == "NewDeviceLogin" && a.UserId == user.Id).Should().Be(1);
        sms.Sent.Should().ContainSingle(s => s.Message.Contains("New device signed in"));

        // Sign out all other devices from Chrome session -> revokes Safari JTI, keeps Chrome JTI
        var ctxChrome = new StubCurrentUser(user.Id, "Owner", [prop.Id], jti: jti2);
        var revoked = await new SecurityConfigurationHandlers(db, ctxChrome)
            .Handle(new RevokeDeviceSessionCommand(null, SignOutAllOtherDevices: true), CancellationToken.None);
        revoked.Should().Be(1);

        var safariSess = await db.UserSessionRecords.FirstAsync(s => s.TokenJti == jti1);
        var chromeSess = await db.UserSessionRecords.FirstAsync(s => s.TokenJti == jti2);
        safariSess.IsRevoked.Should().BeTrue();
        chromeSess.IsRevoked.Should().BeFalse();

        // Large refund alert (>= default KES 50,000) sends High severity alert SMS
        await StepUpSecurityHelper.CheckAndTriggerLargeRefundAlertAsync(
            db, sms, prop.Id, user.Id, 65000m, "B2", "MPESA_REFUND_88", CancellationToken.None);

        db.SecurityAlertEvents.Count(a => a.AlertType == "LargeRefund" && a.Severity == "High").Should().Be(1);
        sms.Sent.Should().Contain(s => s.Message.Contains("Large deposit refund of KES 65,000"));
    }
}
