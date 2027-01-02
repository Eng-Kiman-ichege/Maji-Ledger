using FluentAssertions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.Dashboard;
using MajiLedger.Application.Features.Finance;
using MajiLedger.Application.Features.LandlordPortal;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class PropertyManagerMenuStructureTests
{
    private sealed class ManagerCurrentUser(Guid userId, Guid? ownerId, List<Guid> propIds, string role = "Manager") : ICurrentUserService
    {
        public string? UserId => userId.ToString();
        public string? Email => "manager@spacekc.com";
        public string? Role => role;
        public bool IsAuthenticated => true;
        public Guid? OwnerId => ownerId;
        public Guid? TenantId => null;
        public IReadOnlyList<Guid> AuthorizedPropertyIds => propIds;
        public IReadOnlyList<string> Permissions => [];
        public IReadOnlyList<string> Modules => ["PropertyManagement", "WaterLedger"];
        public bool IsInRole(string r) => string.Equals(r, role, StringComparison.OrdinalIgnoreCase);
        public bool HasPropertyAccess(Guid propertyId) => propIds.Contains(propertyId);
        public bool HasPermission(string permission) => true;
        public bool HasModuleAccess(string module) => true;
    }

    private static MajiLedgerDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<MajiLedgerDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task MenuContext_AdaptsFromCollectionOnly_ToFullControl_WhenMixedContractsHeld()
    {
        await using var db = CreateDb();
        var mgrPerson = Person.Create("+254710111222", "Grace Agency", "grace@agency.co.ke", phoneConfirmed: true);
        db.Persons.Add(mgrPerson);
        var account = Account.Create("Grace Agency Account", mgrPerson.Id);
        db.Accounts.Add(account);

        var mgrUser = ApplicationUser.Create("grace@agency.co.ke", "+254710111222", "Grace Agency", "h", UserRole.Manager, personId: mgrPerson.Id);
        db.ApplicationUsers.Add(mgrUser);

        var propA = Property.Create("Owner A Building", PropertyType.Residential, accountId: account.Id);
        var propB = Property.Create("Owner B Building", PropertyType.Residential, accountId: account.Id);
        db.Properties.AddRange(propA, propB);
        db.PropertyAccesses.AddRange(
            PropertyAccess.Grant(mgrUser.Id, propA.Id, PropertyAccessRole.FullAccess, "sys"),
            PropertyAccess.Grant(mgrUser.Id, propB.Id, PropertyAccessRole.FullAccess, "sys"));

        await db.SaveChangesAsync();

        var ctxUser = new ManagerCurrentUser(mgrUser.Id, null, [propA.Id, propB.Id]);

        // Initially both properties default to Collection Only
        var ctx1 = await new GetMenuContractContextHandler(db, ctxUser).Handle(new GetMenuContractContextQuery(), CancellationToken.None);
        ctx1.HasFullControl.Should().BeFalse();
        ctx1.IsCollectionOnlyPortfolio.Should().BeTrue();
        ctx1.MoneyMode.Should().Be("ViewOnlyPaidStraightToOwner");
        ctx1.ShowHowYouGetPaid.Should().BeFalse();

        // Set Owner B property to Full Control (Fixed fee KES 25,000) while Owner A stays Collection Only
        await new SaveManagementContractHandler(db, ctxUser).Handle(new SaveManagementContractCommand(
            propB.Id, ManagementContractType.FullControl, 0m, 5, 10000m, null, null, "Mixed contract test",
            ManagementCommissionType.FixedFee, 25000m), CancellationToken.None);

        var ctx2 = await new GetMenuContractContextHandler(db, ctxUser).Handle(new GetMenuContractContextQuery(), CancellationToken.None);
        ctx2.HasFullControl.Should().BeTrue();
        ctx2.FullControlCount.Should().Be(1);
        ctx2.CollectionOnlyCount.Should().Be(1);
        ctx2.MoneyMode.Should().Be("Full");
        ctx2.ShowHowYouGetPaid.Should().BeTrue();
    }

    [Fact]
    public async Task WorkedExample_PercentageCommission_Expenses_AndRemittance_Matches300kExample()
    {
        await using var db = CreateDb();
        var mgrPerson = Person.Create("+254711999111", "Agency Manager", "agency@test.com", phoneConfirmed: true);
        db.Persons.Add(mgrPerson);
        var account = Account.Create("Agency Account", mgrPerson.Id);
        db.Accounts.Add(account);
        var mgrUser = ApplicationUser.Create("agency@test.com", "+254711999111", "Agency Manager", "h", UserRole.Manager, personId: mgrPerson.Id);
        db.ApplicationUsers.Add(mgrUser);

        var prop = Property.Create("Savannah Court", PropertyType.Residential, accountId: account.Id);
        db.Properties.Add(prop);
        var bld = Building.Create(prop.Id, "Main");
        db.Buildings.Add(bld);
        var unit = Apartment.Create(bld.Id, "A1", propertyId: prop.Id, monthlyRent: 300000m);
        db.Apartments.Add(unit);
        var tenant = Tenant.Create("Peter", "Mwangi", "+254722123456");
        db.Tenants.Add(tenant);
        var tenancy = Tenancy.Create(unit.Id, tenant.Id, 300000m, 300000m, new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        db.Tenancies.Add(tenancy);

        db.PropertyAccesses.Add(PropertyAccess.Grant(mgrUser.Id, prop.Id, PropertyAccessRole.FullAccess, "sys"));
        await db.SaveChangesAsync();

        var ctxUser = new ManagerCurrentUser(mgrUser.Id, null, [prop.Id]);

        // FullControl, 10% commission, KES 50,000 limit
        await new SaveManagementContractHandler(db, ctxUser).Handle(new SaveManagementContractCommand(
            prop.Id, ManagementContractType.FullControl, 10m, 5, 50000m), CancellationToken.None);

        var payDate = new DateTime(2027, 4, 10, 10, 0, 0, DateTimeKind.Utc);
        db.RentPayments.Add(RentPayment.Create(
            "PAY-202704-10001", tenancy.Id, tenant.Id, prop.Id, unit.Id,
            300000m, RentPaymentMethod.Mpesa, payDate, "RCP-10001", "MPESA001", "Peter", "+254722123456", null, "sys", RentPaymentStatus.Confirmed));

        db.PropertyExpenses.Add(PropertyExpense.Create(
            prop.Id, unit.Id, null, "Security", "Guard & water pump service", 45000m, payDate, null, null,
            mgrUser.Id.ToString(), "Agency Manager", "Manager", requiresApproval: false));
        await db.SaveChangesAsync();

        // Verify live commission ledger
        var comm = await new GetCommissionLedgerHandler(db, ctxUser).Handle(new GetCommissionLedgerQuery("2027-04", prop.Id), CancellationToken.None);
        comm.TotalRentCollectedKes.Should().Be(300000m);
        comm.TotalCommissionEarnedKes.Should().Be(30000m);

        // Verify remittance statement matches worked example: 300,000 - 30,000 - 45,000 = 225,000
        var stmt = await new GenerateOwnerRemittanceStatementHandler(db, ctxUser)
            .Handle(new GenerateOwnerRemittanceStatementCommand(prop.Id, "2027-04"), CancellationToken.None);
        stmt.GrossRentCollectedKes.Should().Be(300000m);
        stmt.ManagementCommissionKes.Should().Be(30000m);
        stmt.ApprovedExpensesKes.Should().Be(45000m);
        stmt.NetRemittanceDueKes.Should().Be(225000m);
    }

    [Fact]
    public async Task RepairsCostRouting_FullControlCreatesExpense_CollectionOnlyPassesToOwner()
    {
        await using var db = CreateDb();
        var mgrPerson = Person.Create("+254711888111", "Ops Manager", "ops@test.com", phoneConfirmed: true);
        db.Persons.Add(mgrPerson);
        var account = Account.Create("Ops Account", mgrPerson.Id);
        db.Accounts.Add(account);
        var mgrUser = ApplicationUser.Create("ops@test.com", "+254711888111", "Ops Manager", "h", UserRole.Manager, personId: mgrPerson.Id);
        db.ApplicationUsers.Add(mgrUser);

        var colProp = Property.Create("Collection Building", PropertyType.Residential, accountId: account.Id);
        var fullProp = Property.Create("Full Control Building", PropertyType.Residential, accountId: account.Id);
        db.Properties.AddRange(colProp, fullProp);
        db.PropertyAccesses.AddRange(
            PropertyAccess.Grant(mgrUser.Id, colProp.Id, PropertyAccessRole.FullAccess, "sys"),
            PropertyAccess.Grant(mgrUser.Id, fullProp.Id, PropertyAccessRole.FullAccess, "sys"));
        await db.SaveChangesAsync();

        var ctxUser = new ManagerCurrentUser(mgrUser.Id, null, [colProp.Id, fullProp.Id]);

        await new SaveManagementContractHandler(db, ctxUser).Handle(
            new SaveManagementContractCommand(fullProp.Id, ManagementContractType.FullControl, 10m, 5, 5000m), CancellationToken.None);

        var createMaint = new CreateMaintenanceRequestHandler(db, ctxUser);
        var reqColId = await createMaint.Handle(new CreateMaintenanceRequestCommand(
            colProp.Id, null, null, null, null, MaintenanceCategory.Plumbing, MaintenancePriority.Medium,
            "Fix tap", "Dripping tap", 2000m), CancellationToken.None);
        var reqFullId = await createMaint.Handle(new CreateMaintenanceRequestCommand(
            fullProp.Id, null, null, null, null, MaintenanceCategory.Electrical, MaintenancePriority.High,
            "Replace main breaker", "Breaker tripped", 8500m), CancellationToken.None);

        var upd = new UpdateMaintenanceStatusHandler(db, ctxUser);
        await upd.Handle(new UpdateMaintenanceStatusCommand(reqColId, MaintenanceStatus.Completed, "Fixed", 2000m, "Caretaker"), CancellationToken.None);
        await upd.Handle(new UpdateMaintenanceStatusCommand(reqFullId, MaintenanceStatus.Completed, "Replaced", 8500m, "Electrician"), CancellationToken.None);

        var colReq = await db.MaintenanceRequests.FirstAsync(x => x.Id == reqColId);
        var fullReq = await db.MaintenanceRequests.FirstAsync(x => x.Id == reqFullId);

        colReq.CostTreatment.Should().Be("PassedToOwner");
        colReq.LinkedExpenseId.Should().BeNull();

        fullReq.CostTreatment.Should().Be("Expense");
        fullReq.LinkedExpenseId.Should().NotBeNull();

        var expense = await db.PropertyExpenses.FirstAsync(e => e.Id == fullReq.LinkedExpenseId!.Value);
        expense.AmountKes.Should().Be(8500m);
        // 8,500 > 5,000 contract limit -> waits for owner approval
        expense.Status.Should().Be(PropertyExpenseStatus.PendingApproval);
    }

    [Fact]
    public async Task ManagerPayoutProfile_SaveAnd48HourSecurityHold_WorksCleanly()
    {
        await using var db = CreateDb();
        var mgrPerson = Person.Create("+254710555666", "Payout Manager", "payout@test.com", phoneConfirmed: true);
        db.Persons.Add(mgrPerson);
        var account = Account.Create("Payout Agency", mgrPerson.Id);
        db.Accounts.Add(account);
        var mgrUser = ApplicationUser.Create("payout@test.com", "+254710555666", "Payout Manager", "h", UserRole.Manager, personId: mgrPerson.Id);
        db.ApplicationUsers.Add(mgrUser);
        var prop = Property.Create("Full Prop", PropertyType.Residential, accountId: account.Id);
        db.Properties.Add(prop);
        db.PropertyAccesses.Add(PropertyAccess.Grant(mgrUser.Id, prop.Id, PropertyAccessRole.FullAccess, "sys"));
        await db.SaveChangesAsync();

        var ctxUser = new ManagerCurrentUser(mgrUser.Id, null, [prop.Id]);
        await new SaveManagementContractHandler(db, ctxUser).Handle(
            new SaveManagementContractCommand(prop.Id, ManagementContractType.FullControl, 10m, 5, 5000m), CancellationToken.None);

        var saved1 = await new SaveManagerPayoutProfileHandler(db, ctxUser).Handle(
            new SaveManagerPayoutProfileCommand("Bank", "KCB Bank", "1100223344", "Kilimani", "Payout Agency Ltd", PayoutFrequency.Monthly, 5),
            CancellationToken.None);

        saved1.HasFullControlContract.Should().BeTrue();
        saved1.BankName.Should().Be("KCB Bank");
        saved1.AccountNumber.Should().Be("1100223344");
        saved1.IsPayoutHeld.Should().BeFalse();

        // Changing account triggers 48h hold
        var saved2 = await new SaveManagerPayoutProfileHandler(db, ctxUser).Handle(
            new SaveManagerPayoutProfileCommand("PayBill", null, "7104785", "AGENCY", "Payout Agency Ltd", PayoutFrequency.Weekly, 1),
            CancellationToken.None);

        saved2.PayoutMethod.Should().Be("PayBill");
        saved2.AccountNumber.Should().Be("7104785");
        saved2.IsPayoutHeld.Should().BeTrue();
        saved2.PayoutHoldUntilUtc.Should().NotBeNull();
    }
}
