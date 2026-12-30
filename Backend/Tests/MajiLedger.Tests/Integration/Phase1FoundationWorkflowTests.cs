using System.Text.RegularExpressions;
using FluentAssertions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.Auth;
using MajiLedger.Application.Features.Onboarding;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using MajiLedger.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class Phase1FoundationWorkflowTests
{
    private sealed class CapturingSmsGateway : ISmsGatewayService
    {
        public List<(string Phone, string Message)> Sent { get; } = [];

        public Task<string> SendSmsAsync(string recipientPhone, string message, CancellationToken cancellationToken = default)
        {
            Sent.Add((recipientPhone, message));
            return Task.FromResult($"SMS-{Sent.Count}");
        }
    }

    private sealed class StubExternalAuthVerifier(ExternalUserIdentity identity) : IExternalAuthVerifier
    {
        public bool IsGoogleConfigured => true;
        public string? GoogleClientId => "test-google-client-id";
        public bool IsAppleConfigured => true;
        public string? AppleClientId => "test-apple-client-id";

        public Task<ExternalAuthVerificationResult> VerifyIdTokenAsync(string provider, string idToken, CancellationToken ct = default)
            => Task.FromResult(new ExternalAuthVerificationResult(true, true, null, identity with { Provider = provider }));
    }

    private static MajiLedgerDbContext CreateDb()
    {
        var opts = new DbContextOptionsBuilder<MajiLedgerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new MajiLedgerDbContext(opts);
    }

    private static IJwtTokenService CreateJwt() =>
        new JwtTokenService(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Secret"] = "MajiLedger_Phase1_SuperSecureTestSecretKey_AtLeast32Chars!"
        }).Build());

    [Fact]
    public async Task DuplicatePhone_GetStartedAddsSecondPropertyToExistingAccount_AndFlagsCrossAccountPinDuplicate()
    {
        await using var db = CreateDb();
        var sms = new CapturingSmsGateway();
        var hasher = new PasswordHasher();
        var jwt = CreateJwt();

        // First onboarding signup by +254712340001
        await new SendOnboardingOtpHandler(db, sms).Handle(new SendOnboardingOtpCommand("0712340001"), CancellationToken.None);
        var code1 = Regex.Match(sms.Sent.Last().Message, @"\b(\d{6})\b").Groups[1].Value;
        var v1 = await new VerifyOnboardingOtpHandler(db).Handle(new VerifyOnboardingOtpCommand("0712340001", code1), CancellationToken.None);

        var submitHandler = new SubmitOnboardingHandler(db, hasher, sms, null, jwt);
        var res1 = await submitHandler.Handle(new SubmitOnboardingCommand(
            Role: "Landlord",
            FullName: "Grace Wambui",
            PhoneNumber: "0712340001",
            Email: "grace@example.com",
            LandlordName: null,
            LandlordPhone: null,
            VerificationToken: v1.VerificationToken,
            PropertyName: "Acacia Palms",
            Location: "Ruaka, Kiambu",
            Latitude: -1.2010,
            Longitude: 36.7710,
            GoogleMapsUrl: null,
            UnitCount: 6,
            BuildingType: "Apartments",
            CurrentWaterBilling: "Manual meter readings",
            WaterSource: "Borehole",
            Needs: ["Prepaid water meters"],
            BestTimeToReach: "Morning",
            ConsentAccepted: true), CancellationToken.None);

        res1.ExistingAccountLoggedIn.Should().BeFalse();
        res1.BlankUnitsCreated.Should().Be(6);
        res1.SalesLeadId.Should().NotBeNull();
        res1.Session.Should().NotBeNull();
        res1.Session!.User.PersonId.Should().Be(res1.PersonId);

        var person = await db.Persons.FirstAsync(p => p.Id == res1.PersonId);
        person.PhoneNumber.Should().Be("+254712340001");
        person.ConsentAccepted.Should().BeTrue();
        person.ConsentWording.Should().Contain("Space KC Privacy Policy");

        var lead = await db.SalesLeads.FirstAsync(l => l.Id == res1.SalesLeadId);
        lead.Stage.Should().Be(SalesLeadStage.New);

        // Same phone adds a second building -> reuses same Account & logs them in
        await new SendOnboardingOtpHandler(db, sms).Handle(new SendOnboardingOtpCommand("+254712340001"), CancellationToken.None);
        var code2 = Regex.Match(sms.Sent.Last().Message, @"\b(\d{6})\b").Groups[1].Value;
        var v2 = await new VerifyOnboardingOtpHandler(db).Handle(new VerifyOnboardingOtpCommand("+254712340001", code2), CancellationToken.None);

        var res2 = await submitHandler.Handle(new SubmitOnboardingCommand(
            Role: "Landlord",
            FullName: "Grace Wambui",
            PhoneNumber: "+254712340001",
            Email: "grace@example.com",
            LandlordName: null,
            LandlordPhone: null,
            VerificationToken: v2.VerificationToken,
            PropertyName: "Acacia Annex",
            Location: "Ruaka, Kiambu",
            Latitude: -1.2020,
            Longitude: 36.7720,
            GoogleMapsUrl: null,
            UnitCount: 4,
            BuildingType: "Apartments",
            CurrentWaterBilling: "Manual meter readings",
            WaterSource: "County supply",
            Needs: ["Rent collection"],
            BestTimeToReach: "Afternoon",
            ConsentAccepted: true), CancellationToken.None);

        res2.ExistingAccountLoggedIn.Should().BeTrue();
        res2.AccountId.Should().Be(res1.AccountId);
        res2.UserId.Should().Be(res1.UserId);
        res2.Session!.User.AuthorizedPropertyIds.Should().HaveCount(2);

        // Different account registering same property name + close GPS pin -> flagged duplicate
        await new SendOnboardingOtpHandler(db, sms).Handle(new SendOnboardingOtpCommand("0712340099"), CancellationToken.None);
        var code3 = Regex.Match(sms.Sent.Last().Message, @"\b(\d{6})\b").Groups[1].Value;
        var v3 = await new VerifyOnboardingOtpHandler(db).Handle(new VerifyOnboardingOtpCommand("0712340099", code3), CancellationToken.None);

        var res3 = await submitHandler.Handle(new SubmitOnboardingCommand(
            Role: "Property manager",
            FullName: "David Mutua",
            PhoneNumber: "0712340099",
            Email: "david@example.com",
            LandlordName: null,
            LandlordPhone: null,
            VerificationToken: v3.VerificationToken,
            PropertyName: "Acacia Palms",
            Location: "Ruaka, Kiambu",
            Latitude: -1.2012,
            Longitude: 36.7712,
            GoogleMapsUrl: null,
            UnitCount: 6,
            BuildingType: "Apartments",
            CurrentWaterBilling: "Manual meter readings",
            WaterSource: "Borehole",
            Needs: ["Both"],
            BestTimeToReach: "Morning",
            ConsentAccepted: true), CancellationToken.None);

        res3.IsDuplicatePropertyFlagged.Should().BeTrue();
        res3.DuplicateWarning.Should().Contain("Acacia Palms");
    }

    [Fact]
    public async Task CaretakerSignup_CreatesPendingPropertyAndReferral_OwnerAcceptCompletesHandover()
    {
        await using var db = CreateDb();
        var sms = new CapturingSmsGateway();
        var hasher = new PasswordHasher();
        var jwt = CreateJwt();

        await new SendOnboardingOtpHandler(db, sms).Handle(new SendOnboardingOtpCommand("0722111222"), CancellationToken.None);
        var otp = Regex.Match(sms.Sent.Last().Message, @"\b(\d{6})\b").Groups[1].Value;
        var v = await new VerifyOnboardingOtpHandler(db).Handle(new VerifyOnboardingOtpCommand("0722111222", otp), CancellationToken.None);

        var submitRes = await new SubmitOnboardingHandler(db, hasher, sms, null, jwt).Handle(new SubmitOnboardingCommand(
            Role: "Caretaker",
            FullName: "John Caretaker",
            PhoneNumber: "0722111222",
            Email: "caretaker@example.com",
            LandlordName: "Mary Landlord",
            LandlordPhone: "0733444555",
            VerificationToken: v.VerificationToken,
            PropertyName: "Tumaini Court",
            Location: "Kahawa Sukari, Kiambu",
            Latitude: null,
            Longitude: null,
            GoogleMapsUrl: null,
            UnitCount: 10,
            BuildingType: "Apartments",
            CurrentWaterBilling: "Manual meter readings",
            WaterSource: "Borehole",
            Needs: ["Prepaid water meters"],
            BestTimeToReach: "Morning",
            ConsentAccepted: true,
            SiteOriginUrl: "https://maji-ledger.vercel.app"), CancellationToken.None);

        submitRes.PendingOwnerApproval.Should().BeTrue();
        var prop = await db.Properties.FirstAsync(p => p.Id == submitRes.PropertyId);
        prop.SetupStatus.Should().Be(PropertySetupStatus.PendingOwnerApproval);

        var referral = await db.CaretakerReferrals.FirstAsync(r => r.PropertyId == prop.Id);
        referral.Status.Should().Be(CaretakerReferralStatus.PendingOwnerAcceptance);
        sms.Sent.Should().Contain(s => s.Message.Contains(referral.InviteToken));

        // Owner clicks SMS link & verifies OTP
        await new SendOwnerInviteOtpHandler(db, sms).Handle(new SendOwnerInviteOtpCommand(referral.InviteToken), CancellationToken.None);
        var ownerOtp = Regex.Match(sms.Sent.Last().Message, @"\b(\d{6})\b").Groups[1].Value;

        var acceptRes = await new AcceptOwnerInviteHandler(db, hasher, jwt).Handle(
            new AcceptOwnerInviteCommand(referral.InviteToken, ownerOtp, "Mary Landlord", "mary@example.com"), CancellationToken.None);

        acceptRes.Accepted.Should().BeTrue();
        acceptRes.ReferralStatus.Should().Be(CaretakerReferralStatus.RewardDue);
        acceptRes.Session.Should().NotBeNull();
        acceptRes.Session!.User.AuthorizedPropertyIds.Should().Contain(prop.Id);

        var updatedProp = await db.Properties.FirstAsync(p => p.Id == prop.Id);
        updatedProp.SetupStatus.Should().Be(PropertySetupStatus.SettingUp);
    }

    [Fact]
    public async Task PhoneOtpLoginAndExternalOAuth_AuthenticateCanonicalPersonAcrossRoles()
    {
        await using var db = CreateDb();
        var sms = new CapturingSmsGateway();
        var hasher = new PasswordHasher();
        var jwt = CreateJwt();

        var person = Person.Create("+254799887766", "Peter Otieno", "peter.o@example.com", phoneConfirmed: true);
        db.Persons.Add(person);
        await db.SaveChangesAsync();

        var user = ApplicationUser.Create(
            "peter.o@example.com",
            "+254799887766",
            "Peter Otieno",
            hasher.HashPassword("Unused123!"),
            UserRole.Manager,
            personId: person.Id,
            phoneConfirmed: true);
        db.ApplicationUsers.Add(user);
        await db.SaveChangesAsync();

        var sendLogin = await new SendLoginOtpHandler(db, sms).Handle(new SendLoginOtpCommand("0799887766"), CancellationToken.None);
        sendLogin.PhoneE164.Should().Be("+254799887766");
        var code = Regex.Match(sms.Sent.Last().Message, @"\b(\d{6})\b").Groups[1].Value;

        var loginSession = await new VerifyLoginOtpHandler(db, jwt, hasher).Handle(new VerifyLoginOtpCommand("0799887766", code), CancellationToken.None);
        loginSession.User.PersonId.Should().Be(person.Id);

        var oauthRes = await new ExternalLoginHandler(
            db,
            jwt,
            new StubExternalAuthVerifier(new ExternalUserIdentity("Google", "google-sub-123", "peter.o@example.com", "Peter Otieno", true)))
            .Handle(new ExternalLoginCommand("Google", "valid-id-token"), CancellationToken.None);

        oauthRes.Authenticated.Should().BeTrue();
        oauthRes.Session!.User.Id.Should().Be(user.Id);
    }
}
