using FluentAssertions;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.SmsWallet;
using MajiLedger.Application.Features.WaterLedger;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class Phase1WalletAndMeterRegisterTests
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

    private sealed class StubPaymentGateway : IPaymentGatewayService
    {
        public Task<string> InitiatePushAsync(PaymentChannel channel, string customerPhone, decimal amount, string accountReference, CancellationToken cancellationToken = default)
            => Task.FromResult("ws_CO_TEST_SMSW_12345");
    }

    private sealed class StubCurrentUser(Guid userId, string role, List<Guid> propIds) : ICurrentUserService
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
    }

    private static MajiLedgerDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<MajiLedgerDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task ManualMeterRegister_PendingCaretakerWorks_BlocksLowerReading_CarriesToRentCharge_AndBlocksPartialSmsSend()
    {
        await using var db = CreateDb();
        var sms = new CapturingSms();
        var pay = new StubPaymentGateway();

        var ownerPerson = Person.Create("+254710000301", "Grace Owner", "g@test.com", phoneConfirmed: true);
        var caretakerPerson = Person.Create("+254710000302", "Peter Caretaker", "p@test.com", phoneConfirmed: true);
        db.Persons.AddRange(ownerPerson, caretakerPerson);
        await db.SaveChangesAsync();

        var account = Account.Create("Grace Account", ownerPerson.Id);
        db.Accounts.Add(account);
        await db.SaveChangesAsync();

        var ownerUser = ApplicationUser.Create("g@test.com", "+254710000301", "Grace Owner", "h", UserRole.Owner, personId: ownerPerson.Id);
        var caretakerUser = ApplicationUser.Create("p@test.com", "+254710000302", "Peter Caretaker", "h", UserRole.Staff, personId: caretakerPerson.Id);
        db.ApplicationUsers.AddRange(ownerUser, caretakerUser);
        await db.SaveChangesAsync();

        var prop = Property.Create("Neema Court", PropertyType.Residential, accountId: account.Id, setupStatus: PropertySetupStatus.PendingOwnerApproval);
        db.Properties.Add(prop);
        await db.SaveChangesAsync();

        var building = Building.Create(prop.Id, "Main");
        db.Buildings.Add(building);
        await db.SaveChangesAsync();

        var unit1 = Apartment.Create(building.Id, "N1", propertyId: prop.Id, monthlyRent: 10000m);
        var unit2 = Apartment.Create(building.Id, "N2", propertyId: prop.Id, monthlyRent: 10000m);
        db.Apartments.AddRange(unit1, unit2);

        var t1 = Tenant.Create("Mary", "K", "+254722111001");
        var t2 = Tenant.Create("John", "M", "+254722111002");
        db.Tenants.AddRange(t1, t2);
        await db.SaveChangesAsync();

        db.Tenancies.AddRange(
            Tenancy.Create(unit1.Id, t1.Id, 10000m, 10000m, DateTime.UtcNow),
            Tenancy.Create(unit2.Id, t2.Id, 10000m, 10000m, DateTime.UtcNow));

        var ownerTpl = PermissionEngine.GetTemplate("Landlord");
        var ctTpl = PermissionEngine.GetTemplate("Caretaker");
        db.PropertyRoles.AddRange(
            PropertyRole.CreateActive(account.Id, prop.Id, ownerPerson.Id, ownerUser.Id, PropertyRoleType.Landlord, "Landlord", "Landlord", PermissionEngine.SerializeMatrix(ownerTpl.DefaultLevels)),
            PropertyRole.CreateActive(account.Id, prop.Id, caretakerPerson.Id, caretakerUser.Id, PropertyRoleType.Caretaker, "Caretaker", "Caretaker", PermissionEngine.SerializeMatrix(ctTpl.DefaultLevels)));
        await db.SaveChangesAsync();

        var ownerCu = new StubCurrentUser(ownerUser.Id, "Owner", [prop.Id]);
        var caretakerCu = new StubCurrentUser(caretakerUser.Id, "Staff", [prop.Id]);

        // Owner sets water rate to KES 180 / m3; Caretaker sees 0 costs in SMS wallet
        await new SetManualWaterRateHandler(db, ownerCu).Handle(new SetManualWaterRateCommand(prop.Id, 180m), CancellationToken.None);

        var ctWalletView = await new GetSmsWalletOverviewHandler(db, caretakerCu).Handle(new GetSmsWalletOverviewQuery(account.Id), CancellationToken.None);
        ctWalletView!.CanSeeCosts.Should().BeFalse();
        ctWalletView.BalanceKes.Should().BeNull();
        ctWalletView.UnitCostKes.Should().BeNull();

        // Caretaker records reading on PendingOwnerApproval property
        var r1 = await new RecordManualMeterReadingHandler(db, caretakerCu).Handle(
            new RecordManualMeterReadingCommand(prop.Id, unit1.Id, 12m, "CameraScan", "data:image/jpeg;base64,/9j/", DateTime.UtcNow), CancellationToken.None);
        r1.ConsumptionCubicMeters.Should().Be(12m);
        r1.CalculatedCostKes.Should().Be(12m * 180m);
        r1.LinkedRentChargeId.Should().NotBeNull();

        // Block reading lower than 12
        var lowerAct = () => new RecordManualMeterReadingHandler(db, caretakerCu).Handle(
            new RecordManualMeterReadingCommand(prop.Id, unit1.Id, 10m, "ManualTyped"), CancellationToken.None);
        await lowerAct.Should().ThrowAsync<ValidationException>().WithMessage("*cannot be lower*");

        // Record N2 reading too
        await new RecordManualMeterReadingHandler(db, caretakerCu).Handle(
            new RecordManualMeterReadingCommand(prop.Id, unit2.Id, 5m, "ManualTyped"), CancellationToken.None);

        // Give wallet only KES 2.00 (= 1 SMS @ 1.50/SMS) while 2 bills need sending -> must block all 2 sends!
        var wallet = await SmsWalletHelper.EnsureWalletAsync(db, account.Id, CancellationToken.None);
        wallet.CreditTopUp(2.00m, "SEED-1", "test");
        await db.SaveChangesAsync();

        var partialSendAct = () => new SendManualWaterBillsSmsHandler(db, caretakerCu, sms).Handle(
            new SendManualWaterBillsSmsCommand(prop.Id), CancellationToken.None);
        await partialSendAct.Should().ThrowAsync<ValidationException>().WithMessage("*Insufficient SMS credits*");
        sms.Sent.Should().BeEmpty();

        // Owner tops up KES 50 via STK Push + Callback confirmation -> both SMS bills now dispatch!
        var stkRes = await new InitiateSmsWalletTopUpHandler(db, ownerCu, pay).Handle(
            new InitiateSmsWalletTopUpCommand(50m, "0710000301", account.Id), CancellationToken.None);
        await new ConfirmSmsWalletTopUpCallbackHandler(db).Handle(
            new ConfirmSmsWalletTopUpCallbackCommand(stkRes.CheckoutRequestId, "MPE123XYZ", 50m, true), CancellationToken.None);

        var sendRes = await new SendManualWaterBillsSmsHandler(db, caretakerCu, sms).Handle(
            new SendManualWaterBillsSmsCommand(prop.Id), CancellationToken.None);
        sendRes.SentCount.Should().Be(2);
        sms.Sent.Should().HaveCount(2);
    }
}
