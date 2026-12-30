using FluentAssertions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.FieldOps;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class Phase3FieldInstallAndStockTests
{
    private sealed class StubCurrentUser(Guid userId, string role, List<Guid> propIds) : ICurrentUserService
    {
        public string? UserId => userId.ToString();
        public string? Email => $"{role.ToLowerInvariant()}@spacekc.com";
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
    public async Task FieldInstallFlow_InstallsStockSerials_UpgradesToLevel2AndLifts100UnitLimit_AndSupportsFaultReplacement()
    {
        await using var db = CreateDb();
        var ownerPerson = Person.Create("+254710100200", "Landlord Sam", "sam@test.com", phoneConfirmed: true);
        db.Persons.Add(ownerPerson);
        var account = Account.Create("Sam Holdings", ownerPerson.Id);
        db.Accounts.Add(account);
        account.UnitLimit.Should().Be(Account.DefaultFreeUnitLimit);

        var agentUser = ApplicationUser.Create("installer@spacekc.com", "+254722100200", "Brian Installer", "h", UserRole.FieldAgent);
        db.ApplicationUsers.Add(agentUser);

        var prop = Property.Create("Ruiru Palms", PropertyType.Residential, propertyCode: "RUI", accountId: account.Id);
        db.Properties.Add(prop);
        var bld = Building.Create(prop.Id, "Main");
        db.Buildings.Add(bld);
        var unit1 = Apartment.Create(bld.Id, "R1", propertyId: prop.Id, monthlyRent: 14000m);
        db.Apartments.Add(unit1);

        var lead = SalesLead.Create("Ruiru Palms", "Sam", "+254710100200", 20, SalesLeadSource.Website, DateTime.UtcNow.AddHours(24), propertyId: prop.Id, accountId: account.Id);
        db.SalesLeads.Add(lead);
        await db.SaveChangesAsync();

        var agentCtx = new StubCurrentUser(agentUser.Id, "FieldAgent", [prop.Id]);

        // 1. Receive 3 serials into store & assign 2 to field installer
        var stock = await new ReceiveMeterStockBatchHandler(db, agentCtx).Handle(
            new ReceiveMeterStockBatchCommand([
                new MeterStockBatchRowInput("SN-1001"),
                new MeterStockBatchRowInput("SN-1002"),
                new MeterStockBatchRowInput("SN-1003")
            ], WarrantyMonths: 24, Manufacturer: "SpaceKC", SupplierBatch: "B1"), CancellationToken.None);
        stock.Should().HaveCount(3);
        stock.All(s => s.Status == MeterStockStatus.InStore).Should().BeTrue();

        var job = await new ScheduleFieldInstallJobHandler(db, agentCtx).Handle(
            new ScheduleFieldInstallJobCommand(prop.Id, agentUser.Id, DateTime.UtcNow, lead.Id), CancellationToken.None);

        var assignedCount = await new AssignMeterStockToInstallerHandler(db, agentCtx).Handle(
            new AssignMeterStockToInstallerCommand([stock[0].Id, stock[1].Id], agentUser.Id, job.Id), CancellationToken.None);
        assignedCount.Should().Be(2);

        // 2. Execute full mobile field install checklist
        var stepHandlers = new FieldInstallStepHandlers(db, agentCtx);
        await stepHandlers.Handle(new ConfirmInstallPinCommand(job.Id, -1.1489, 36.9612), CancellationToken.None);
        await stepHandlers.Handle(new AddInstallGeotaggedPhotosCommand(job.Id, [
            new GeotaggedSitePhotoInput("Manifold", "data:image/jpeg;base64,/9j/", -1.1489, 36.9612)
        ]), CancellationToken.None);
        var afterUnitCheck = await stepHandlers.Handle(
            new ConfirmInstallUnitCheckCommand(job.Id, 2, ["R2"]), CancellationToken.None);
        afterUnitCheck.Units.Should().HaveCount(2);

        await stepHandlers.Handle(
            new SignInstallDigitalAgreementCommand(job.Id, WaterCommissionModel.Percentage, 12.5m, "Landlord Sam", "AGR-RUI-1"), CancellationToken.None);
        await stepHandlers.Handle(
            new UploadInstallProofOfRightCommand(job.Id, "Title Deed Copy", "deed.pdf", "data:application/pdf;base64,JVBERi0="), CancellationToken.None);

        var r2 = afterUnitCheck.Units.First(u => u.UnitNumber == "R2");
        await stepHandlers.Handle(new ScanAndInstallMetersCommand(job.Id, [
            new UnitMeterScanInput(unit1.Id, "SN-1001"),
            new UnitMeterScanInput(r2.ApartmentId, "SN-1002")
        ]), CancellationToken.None);

        var completed = await stepHandlers.Handle(new CompleteFieldInstallJobCommand(job.Id, "Live verified"), CancellationToken.None);
        completed.Status.Should().Be(InstallJobStatus.CompletedLive);
        completed.PropertyVerificationLevel.Should().Be(2);

        // Property upgraded to Level 2 Active, 100-unit limit lifted, Lead Live, Water Commission 12.5%
        var reloadedProp = await db.Properties.FirstAsync(p => p.Id == prop.Id);
        reloadedProp.VerificationLevel.Should().Be(2);
        reloadedProp.SetupStatus.Should().Be(PropertySetupStatus.Active);

        var reloadedAcct = await db.Accounts.FirstAsync(a => a.Id == account.Id);
        reloadedAcct.PlanType.Should().Be(AccountPlanType.MajiLedgerMeters);
        reloadedAcct.UnitLimit.Should().Be(int.MaxValue);

        var reloadedLead = await db.SalesLeads.FirstAsync(l => l.Id == lead.Id);
        reloadedLead.Stage.Should().Be(SalesLeadStage.Live);

        var paySetting = await db.PropertyPaymentSettings.FirstAsync(s => s.PropertyId == prop.Id);
        paySetting.WaterCommissionRateValue.Should().Be(12.5m);

        // 3. Report SN-1001 faulty and swap SN-1003 replacement against Unit R1
        var replaced = await new ReportFaultAndReplaceMeterHandler(db, agentCtx).Handle(
            new ReportFaultAndReplaceMeterCommand(stock[0].Id, "Screen damaged on test", stock[2].Id), CancellationToken.None);
        replaced.Status.Should().Be(MeterStockStatus.Replaced);
        replaced.ReplacedBySerialNumber.Should().Be("SN-1003");

        var newStock3 = await db.MeterStockItems.FirstAsync(s => s.Id == stock[2].Id);
        newStock3.Status.Should().Be(MeterStockStatus.Installed);
        newStock3.InstalledApartmentId.Should().Be(unit1.Id);
        newStock3.WarrantyExpiresAtUtc.Should().NotBeNull();
    }
}
