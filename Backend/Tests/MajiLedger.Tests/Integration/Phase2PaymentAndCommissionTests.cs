using FluentAssertions;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.Payments;
using MajiLedger.Application.Services;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class Phase2PaymentAndCommissionTests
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

    private sealed class StubSts : IStsTokenService
    {
        public Task<string> GenerateTokenAsync(string meterNumber, decimal units, CancellationToken cancellationToken = default)
            => Task.FromResult("1111-2222-3333-4444-5555");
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
    public async Task Option2SpaceKcPaybill_MatchesRentByUnit_SendsReceiptWithExitHint_AndEnforces48hHoldOnPayoutChange()
    {
        await using var db = CreateDb();
        var sms = new CapturingSms();
        var sts = new StubSts();
        var fulfillment = new PaymentFulfillmentService(db, new TariffCalculatorService(), sts, sms);

        var ownerPerson = Person.Create("+254710222111", "Owner", "o@test.com", phoneConfirmed: true);
        db.Persons.Add(ownerPerson);
        var account = Account.Create("Owner Acct", ownerPerson.Id);
        db.Accounts.Add(account);
        var prop = Property.Create("Sunrise B", PropertyType.Residential, propertyCode: "SUNB", accountId: account.Id);
        db.Properties.Add(prop);
        var bld = Building.Create(prop.Id, "Main");
        db.Buildings.Add(bld);
        var unit = Apartment.Create(bld.Id, "B4", propertyId: prop.Id, monthlyRent: 15000m);
        db.Apartments.Add(unit);
        var tenant = Tenant.Create("Jane", "Wanjiku", "+254722333444");
        db.Tenants.Add(tenant);
        var tenancy = Tenancy.Create(unit.Id, tenant.Id, 15000m, 15000m, DateTime.UtcNow.AddMonths(-2));
        db.Tenancies.Add(tenancy);
        var charge = RentCharge.Create("CHG-202701-01", tenancy.Id, tenant.Id, prop.Id, unit.Id, "2027-01", DateTime.UtcNow.AddDays(-5), DateTime.UtcNow, 15000m, "Jan Rent", "sys");
        db.RentCharges.Add(charge);
        await db.SaveChangesAsync();

        var ownerUser = new StubCurrentUser(Guid.NewGuid(), "Owner", [prop.Id]);
        var setupHandler = new SavePropertyPaymentSetupHandler(db, ownerUser);

        var firstSave = await setupHandler.Handle(new SavePropertyPaymentSetupCommand(
            prop.Id,
            PaymentCollectionOption.Option2SpaceKcPaybill,
            null, false, null, true,
            PayoutFrequency.Weekly, 5,
            "MpesaPhone", "+254710222111", "Owner"), CancellationToken.None);

        firstSave.IsConfigured.Should().BeTrue();
        firstSave.SpaceKcPaybillNumber.Should().Be("522533");
        firstSave.SampleUnitPaymentInstruction.Should().Contain("Pay via SpaceKC PayBill 522533, Account A101");

        // Changing payout destination triggers 48h hold
        var secondSave = await setupHandler.Handle(new SavePropertyPaymentSetupCommand(
            prop.Id,
            PaymentCollectionOption.Option2SpaceKcPaybill,
            null, false, null, true,
            PayoutFrequency.Weekly, 5,
            "BankAccount", "1234567890", "Owner New Bank"), CancellationToken.None);

        secondSave.IsPayoutHeld.Should().BeTrue();
        secondSave.PayoutHoldUntilUtc.Should().NotBeNull();

        // Simulate incoming C2B rent on SpaceKC PayBill with unit label "B4"
        var c2bHandler = new ProcessC2BPaybillPaymentHandler(db, fulfillment, sms);
        var routeRes = await c2bHandler.Handle(new ProcessC2BPaybillPaymentCommand(
            "522533", "B4", "MPESA_RENT_001", 15000m, "254722333444", DateTime.UtcNow, "Jane W"), CancellationToken.None);

        routeRes.MatchedKind.Should().Be("Rent");
        routeRes.RentPaymentId.Should().NotBeNull();

        var reloadedCharge = await db.RentCharges.FirstAsync(c => c.Id == charge.Id);
        reloadedCharge.Status.Should().Be(RentChargeStatus.Paid);
        sms.Sent.Should().ContainSingle(s => s.Message.Contains("Moving out? Reply EXIT"));
    }

    [Fact]
    public async Task WaterTopupViaSpaceKcPaybill_GeneratesToken_AndSplitsCommissionByMeterAgreement()
    {
        await using var db = CreateDb();
        var sms = new CapturingSms();
        var sts = new StubSts();
        var fulfillment = new PaymentFulfillmentService(db, new TariffCalculatorService(), sts, sms);

        var prop = Property.Create("Tumaini Court", PropertyType.Residential, propertyCode: "TUM");
        db.Properties.Add(prop);
        var tariff = WaterTariff.CreateFlat("Standard", 150m, 0m, BillingCycle.PerUnit, prop.Id, createdBy: "sys");
        db.WaterTariffs.Add(tariff);
        var bld = Building.Create(prop.Id, "Block A");
        db.Buildings.Add(bld);
        var unit = Apartment.Create(bld.Id, "A2", propertyId: prop.Id, monthlyRent: 12000m);
        db.Apartments.Add(unit);
        var tenant = Tenant.Create("Paul", "Karanja", "+254711999888");
        db.Tenants.Add(tenant);
        db.Tenancies.Add(Tenancy.Create(unit.Id, tenant.Id, 12000m, 12000m, DateTime.UtcNow));
        var meter = Meter.Create("0152110203170");
        meter.SetTariff(tariff.Id);
        meter.AssignToApartment(unit.Id);
        db.Meters.Add(meter);
        await db.SaveChangesAsync();

        var financeUser = new StubCurrentUser(Guid.NewGuid(), "FinanceOfficer", [prop.Id]);
        var commHandler = new UpdateWaterCommissionAgreementHandler(db, financeUser);
        await commHandler.Handle(new UpdateWaterCommissionAgreementCommand(
            prop.Id, WaterCommissionModel.Percentage, 10m, "AGR-TUM-2027"), CancellationToken.None);

        // Route water top-up by unit reference H2O-A2 on SpaceKC PayBill (even under Option 1!)
        var ownerSetup = new SavePropertyPaymentSetupHandler(db, new StubCurrentUser(Guid.NewGuid(), "Admin", [prop.Id]));
        await ownerSetup.Handle(new SavePropertyPaymentSetupCommand(
            prop.Id, PaymentCollectionOption.Option1OwnPaybillOrTill, "888999", false, "TUM", true,
            PayoutFrequency.Monthly, 5, "MpesaPhone", "+254700000001", "Tumaini Owner"), CancellationToken.None);

        var c2bHandler = new ProcessC2BPaybillPaymentHandler(db, fulfillment, sms);
        var waterRes = await c2bHandler.Handle(new ProcessC2BPaybillPaymentCommand(
            "522533", "H2O-A2", "MPESA_H2O_001", 1500m, "254711999888", DateTime.UtcNow), CancellationToken.None);

        waterRes.MatchedKind.Should().Be("Water");
        waterRes.WaterToken.Should().Be("1111-2222-3333-4444-5555");
        waterRes.UnitsIssued.Should().Be(10m);

        var report = await new GetFinanceWaterCommissionReportHandler(db, financeUser)
            .Handle(new GetFinanceWaterCommissionReportQuery(prop.Id), CancellationToken.None);

        report.TotalGrossWaterKes.Should().Be(1500m);
        report.TotalSpaceKcCommissionKes.Should().Be(150m);
        report.TotalLandlordNetShareKes.Should().Be(1350m);
        report.Entries.Should().ContainSingle(e => e.MeterAgreementReference == "AGR-TUM-2027" && e.UnitNumber == "A2");
    }

    [Fact]
    public async Task Option1StatementUpload_AutoMatchesByReferenceAndPhone_SupportsManualMatch_AndSkipsDuplicates()
    {
        await using var db = CreateDb();
        var sms = new CapturingSms();

        var prop = Property.Create("Option One Estates", PropertyType.Residential, propertyCode: "OPT1");
        db.Properties.Add(prop);
        var bld = Building.Create(prop.Id, "Wing A");
        db.Buildings.Add(bld);
        var u1 = Apartment.Create(bld.Id, "A1", propertyId: prop.Id, monthlyRent: 10000m);
        var u2 = Apartment.Create(bld.Id, "A2", propertyId: prop.Id, monthlyRent: 10000m);
        db.Apartments.AddRange(u1, u2);
        var t1 = Tenant.Create("Alice", "One", "+254733000111");
        var t2 = Tenant.Create("Bob", "Two", "+254733000222");
        db.Tenants.AddRange(t1, t2);
        db.Tenancies.AddRange(
            Tenancy.Create(u1.Id, t1.Id, 10000m, 10000m, DateTime.UtcNow),
            Tenancy.Create(u2.Id, t2.Id, 10000m, 10000m, DateTime.UtcNow));
        await db.SaveChangesAsync();

        var admin = new StubCurrentUser(Guid.NewGuid(), "Admin", [prop.Id]);
        var uploadHandler = new UploadOption1MpesaStatementHandler(db, admin, sms);

        var items = await uploadHandler.Handle(new UploadOption1MpesaStatementCommand(prop.Id, [
            new MpesaStatementRowInput("OPT_R1", DateTime.UtcNow, 10000m, "A1", "254733000111", "Alice"),
            new MpesaStatementRowInput("OPT_R2", DateTime.UtcNow, 10000m, "UNKNOWN_REF", "254799999999", "Unknown Payer"),
            new MpesaStatementRowInput("OPT_R1", DateTime.UtcNow, 10000m, "A1", "254733000111", "Alice")
        ]), CancellationToken.None);

        items.Should().HaveCount(3);
        items[0].MatchStatus.Should().Be("Matched");
        items[0].MatchedUnitLabel.Should().Be("A1");
        items[1].MatchStatus.Should().Be("Unmatched");
        items[2].MatchStatus.Should().Be("Duplicate");

        var manualHandler = new ManuallyMatchStatementItemHandler(db, admin, sms);
        var matchedManual = await manualHandler.Handle(new ManuallyMatchStatementItemCommand(items[1].Id, u2.Id), CancellationToken.None);
        matchedManual.MatchStatus.Should().Be("Matched");
        matchedManual.MatchedUnitLabel.Should().Be("A2");
        db.RentPayments.Count().Should().Be(2);
    }
}
