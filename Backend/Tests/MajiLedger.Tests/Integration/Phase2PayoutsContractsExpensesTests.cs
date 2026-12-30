using FluentAssertions;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.Finance;
using MajiLedger.Application.Features.Payments;
using MajiLedger.Application.Services;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class Phase2PayoutsContractsExpensesTests
{
    private sealed class CapturingSms : ISmsGatewayService
    {
        public List<(string Phone, string Message, string? SenderId)> Sent { get; } = [];
        public Task<string> SendSmsAsync(string recipientPhone, string message, CancellationToken cancellationToken = default)
        {
            Sent.Add((recipientPhone, message, null));
            return Task.FromResult($"SMS-{Sent.Count}");
        }
        public Task<string> SendSmsWithSenderAsync(string recipientPhone, string message, string? senderIdOverride, CancellationToken cancellationToken = default)
        {
            Sent.Add((recipientPhone, message, senderIdOverride));
            return Task.FromResult($"SMS-{Sent.Count}");
        }
    }

    private sealed class StubSts : IStsTokenService
    {
        public Task<string> GenerateTokenAsync(string meterNumber, decimal units, CancellationToken cancellationToken = default)
            => Task.FromResult("9999-8888-7777-6666-5555");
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
    public async Task ManagementContract_ExpensesApproval_RemittanceStatement_ScheduledPayouts_AndCaretakerRewardSettlement()
    {
        await using var db = CreateDb();
        var sms = new CapturingSms();
        var sts = new StubSts();
        var fulfillment = new PaymentFulfillmentService(db, new TariffCalculatorService(), sts, sms);

        var ownerPerson = Person.Create("+254710444111", "Owner", "own@test.com", phoneConfirmed: true);
        var caretakerPerson = Person.Create("+254722444222", "Kamau Caretaker", "kamau@test.com", phoneConfirmed: true);
        var accountantPerson = Person.Create("+254733444333", "Wambui CPA", "cpa@test.com", phoneConfirmed: true);
        db.Persons.AddRange(ownerPerson, caretakerPerson, accountantPerson);

        var account = Account.Create("Peak Properties", ownerPerson.Id);
        db.Accounts.Add(account);

        var ownerUser = ApplicationUser.Create("own@test.com", "+254710444111", "Owner", "h", UserRole.Owner, personId: ownerPerson.Id);
        var caretakerUser = ApplicationUser.Create("kamau@test.com", "+254722444222", "Kamau Caretaker", "h", UserRole.Staff, personId: caretakerPerson.Id);
        var accountantUser = ApplicationUser.Create("cpa@test.com", "+254733444333", "Wambui CPA", "h", UserRole.Staff, personId: accountantPerson.Id);
        db.ApplicationUsers.AddRange(ownerUser, caretakerUser, accountantUser);

        var prop = Property.Create("Kilimani Heights", PropertyType.Residential, propertyCode: "KIL", accountId: account.Id);
        db.Properties.Add(prop);
        var bld = Building.Create(prop.Id, "Main");
        db.Buildings.Add(bld);
        var unit = Apartment.Create(bld.Id, "D1", propertyId: prop.Id, monthlyRent: 50000m);
        db.Apartments.Add(unit);
        var tariff = WaterTariff.CreateFlat("Kilimani Water", 100m, 0m, BillingCycle.PerUnit, prop.Id, createdBy: "sys");
        db.WaterTariffs.Add(tariff);
        var meter = Meter.Create("0152110999888");
        meter.SetTariff(tariff.Id);
        meter.AssignToApartment(unit.Id);
        db.Meters.Add(meter);
        var tenant = Tenant.Create("Brian", "Njoroge", "+254711222333");
        db.Tenants.Add(tenant);
        var tenancy = Tenancy.Create(unit.Id, tenant.Id, 50000m, 50000m, new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        db.Tenancies.Add(tenancy);

        var ctkTemplate = PermissionEngine.GetTemplate("Caretaker")!;
        var accTemplate = PermissionEngine.GetTemplate("Accountant")!;
        var ctkJson = PermissionEngine.SerializeMatrix(ctkTemplate.DefaultLevels);
        var accJson = PermissionEngine.SerializeMatrix(accTemplate.DefaultLevels);
        db.PropertyRoles.AddRange(
            PropertyRole.CreateActive(account.Id, prop.Id, caretakerPerson.Id, caretakerUser.Id, PropertyRoleType.Caretaker, "Caretaker", "Caretaker", ctkJson, "sys"),
            PropertyRole.CreateActive(account.Id, prop.Id, accountantPerson.Id, accountantUser.Id, PropertyRoleType.Accountant, "Accountant", "Accountant", accJson, "sys"));

        // Caretaker referral marked RewardDue (owner accepted!)
        var referral = CaretakerReferral.Create(Guid.NewGuid(), prop.Id, account.Id, caretakerPerson.Id, caretakerUser.Id, "Owner", "+254710444111", "TOK1", true, 2500m, "sys");
        referral.MarkOwnerAccepted(Guid.NewGuid(), ownerPerson.Id, "owner");
        db.CaretakerReferrals.Add(referral);
        await db.SaveChangesAsync();

        var ownerCtx = new StubCurrentUser(ownerUser.Id, "Owner", [prop.Id]);
        var adminCtx = new StubCurrentUser(Guid.NewGuid(), "Admin", [prop.Id]);
        var caretakerCtx = new StubCurrentUser(caretakerUser.Id, "Staff", [prop.Id]);
        var accountantCtx = new StubCurrentUser(accountantUser.Id, "Staff", [prop.Id]);

        // 1. Setup Option 2 PayBill & Water Commission 10% + FullControl Management Contract (10% fee, remittance day 5, limit 5000)
        await new SavePropertyPaymentSetupHandler(db, ownerCtx).Handle(new SavePropertyPaymentSetupCommand(
            prop.Id, PaymentCollectionOption.Option2SpaceKcPaybill, null, false, null, true,
            PayoutFrequency.Monthly, 5, "MpesaPhone", "+254710444111", "Owner"), CancellationToken.None);

        await new UpdateWaterCommissionAgreementHandler(db, adminCtx).Handle(
            new UpdateWaterCommissionAgreementCommand(prop.Id, WaterCommissionModel.Percentage, 10m, "AGR-KIL"), CancellationToken.None);

        var contract = await new SaveManagementContractHandler(db, ownerCtx).Handle(
            new SaveManagementContractCommand(prop.Id, ManagementContractType.FullControl, 10m, 5, 5000m, Notes: "Full service contract"), CancellationToken.None);
        contract.CommissionPercent.Should().Be(10m);

        // 2. Collect KES 50,000 Rent + KES 2,000 Water (KES 200 SpaceKC cut, KES 1,800 landlord net) in March 2027
        var payDate = new DateTime(2027, 3, 15, 10, 0, 0, DateTimeKind.Utc);
        var c2b = new ProcessC2BPaybillPaymentHandler(db, fulfillment, sms);
        await c2b.Handle(new ProcessC2BPaybillPaymentCommand("522533", "D1", "KIL_RENT_01", 50000m, "254711222333", payDate), CancellationToken.None);
        await c2b.Handle(new ProcessC2BPaybillPaymentCommand("522533", "H2O-D1", "KIL_H2O_01", 2000m, "254711222333", payDate), CancellationToken.None);

        // 3. Caretaker submits repair expense KES 3,000 -> MUST stay PendingApproval!
        var caretakerExp = await new SubmitPropertyExpenseHandler(db, caretakerCtx).Handle(
            new SubmitPropertyExpenseCommand(prop.Id, unit.Id, null, "Plumbing", "Replaced kitchen mixer", 3000m, payDate), CancellationToken.None);
        caretakerExp.Status.Should().Be(PropertyExpenseStatus.PendingApproval);

        // Caretaker cannot self-approve
        var selfApprove = () => new ReviewPropertyExpenseHandler(db, caretakerCtx)
            .Handle(new ReviewPropertyExpenseCommand(caretakerExp.Id, true), CancellationToken.None);
        await selfApprove.Should().ThrowAsync<ForbiddenException>();

        // Owner approves expense
        var approvedExp = await new ReviewPropertyExpenseHandler(db, ownerCtx)
            .Handle(new ReviewPropertyExpenseCommand(caretakerExp.Id, true), CancellationToken.None);
        approvedExp.Status.Should().Be(PropertyExpenseStatus.Approved);

        // 4. Generate Monthly Owner Remittance Statement (2027-03):
        // Net = 50,000 Rent + 1,800 Water Net - 5,000 (10% mgmt commission) - 3,000 Approved Expense = 43,800 KES!
        var stmt = await new GenerateOwnerRemittanceStatementHandler(db, adminCtx)
            .Handle(new GenerateOwnerRemittanceStatementCommand(prop.Id, "2027-03"), CancellationToken.None);
        stmt.GrossRentCollectedKes.Should().Be(50000m);
        stmt.GrossWaterCollectedKes.Should().Be(2000m);
        stmt.SpaceKcWaterCommissionKes.Should().Be(200m);
        stmt.LandlordWaterNetShareKes.Should().Be(1800m);
        stmt.ManagementCommissionKes.Should().Be(5000m);
        stmt.ApprovedExpensesKes.Should().Be(3000m);
        stmt.NetRemittanceDueKes.Should().Be(43800m);

        // 5. Accountant read-only: can query export dataset, blocked from modifying/paying
        var dataset = await new GetAccountantExportDatasetHandler(db, accountantCtx)
            .Handle(new GetAccountantExportDatasetQuery(prop.Id, "2027-03"), CancellationToken.None);
        dataset.Remittances.Should().ContainSingle(r => r.NetRemittanceDueKes == 43800m);

        var acctMutate = () => new MarkRemittanceStatementPaidHandler(db, accountantCtx, sms)
            .Handle(new MarkRemittanceStatementPaidCommand(stmt.Id, "TRX-123"), CancellationToken.None);
        await acctMutate.Should().ThrowAsync<ForbiddenException>();

        // 6. Run Scheduled Payouts -> settles Option 2 net (43,800) + Caretaker Reward (2,500)!
        var payoutBatch = await new RunScheduledPayoutsHandler(db, adminCtx, sms)
            .Handle(new RunScheduledPayoutsCommand(prop.Id, true, true), CancellationToken.None);

        payoutBatch.Items.Should().HaveCount(2);
        payoutBatch.Items.Should().Contain(i => i.ItemType == "Option2RentAndWater" && i.NetPayoutKes == 43800m && i.Status == PayoutStatus.Paid);
        payoutBatch.Items.Should().Contain(i => i.ItemType == "CaretakerReward" && i.NetPayoutKes == 2500m && i.Status == PayoutStatus.Paid);

        var updatedRef = await db.CaretakerReferrals.FirstAsync(r => r.Id == referral.Id);
        updatedRef.Status.Should().Be(CaretakerReferralStatus.RewardPaid);

        // 7. Upload & download lease PDF on Tenancy
        var leaseDoc = await new TenancyLeaseDocumentHandlers(db, ownerCtx).Handle(
            new UploadTenancyLeaseCommand(tenancy.Id, "Signed 12-Month Lease", "SignedLease", "lease-d1.pdf", "application/pdf", 128, "data:application/pdf;base64,JVBERi0xLjQ="),
            CancellationToken.None);
        leaseDoc.Title.Should().Be("Signed 12-Month Lease");
        var downloaded = await new TenancyLeaseDocumentHandlers(db, accountantCtx).Handle(
            new GetTenancyLeaseFileQuery(leaseDoc.Id), CancellationToken.None);
        downloaded.FileName.Should().Be("lease-d1.pdf");
        downloaded.Bytes.Should().NotBeEmpty();
    }
}
