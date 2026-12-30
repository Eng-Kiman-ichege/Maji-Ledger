using FluentAssertions;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.Imports;
using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class Phase1SetupAndImportWorkflowTests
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

    private sealed class StubCurrentUser(Guid userId, Guid? ownerId, List<Guid> propIds) : ICurrentUserService
    {
        public string? UserId => userId.ToString();
        public string? Email => "owner@test.com";
        public string? Role => "Owner";
        public bool IsAuthenticated => true;
        public Guid? OwnerId => ownerId;
        public Guid? TenantId => null;
        public IReadOnlyList<Guid> AuthorizedPropertyIds => propIds;
        public IReadOnlyList<string> Permissions => [];
        public IReadOnlyList<string> Modules => [];
        public bool IsInRole(string role) => role == "Owner";
        public bool HasPropertyAccess(Guid propertyId) => propIds.Contains(propertyId);
        public bool HasPermission(string permission) => true;
        public bool HasModuleAccess(string module) => true;
    }

    private static MajiLedgerDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<MajiLedgerDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task UnitRangeGenerator_Enforces100UnitFreeCap_AndArchivingBlocksActiveTenancies()
    {
        await using var db = CreateDb();
        var person = Person.Create("+254711000111", "Owner Test", "o@test.com", phoneConfirmed: true);
        db.Persons.Add(person);
        await db.SaveChangesAsync();

        var account = Account.Create("Owner Test Account", person.Id, planType: AccountPlanType.Free, unitLimit: 100);
        db.Accounts.Add(account);
        await db.SaveChangesAsync();

        var user = ApplicationUser.Create("o@test.com", "+254711000111", "Owner Test", "hash", UserRole.Owner, personId: person.Id);
        db.ApplicationUsers.Add(user);
        await db.SaveChangesAsync();

        var prop = Property.Create("Sunrise Court", PropertyType.Residential, accountId: account.Id);
        db.Properties.Add(prop);
        await db.SaveChangesAsync();

        var building = Building.Create(prop.Id, "Main Block");
        db.Buildings.Add(building);
        await db.SaveChangesAsync();

        var currentUser = new StubCurrentUser(user.Id, null, [prop.Id]);
        var genHandler = new GenerateUnitRangeHandler(db, currentUser);

        // Generating 105 units exceeds 100 Free cap
        var overCapAct = () => genHandler.Handle(new GenerateUnitRangeCommand(prop.Id, building.Id, "A", 1, 105, null, "Bedsitter", 8000m, 8000m), CancellationToken.None);
        await overCapAct.Should().ThrowAsync<ValidationException>().WithMessage("*100*");

        // Generating 100 succeeds
        var created = await genHandler.Handle(new GenerateUnitRangeCommand(prop.Id, building.Id, "A", 1, 100, null, "Bedsitter", 8000m, 8000m), CancellationToken.None);
        created.Should().Be(100);

        var firstUnit = await db.Apartments.FirstAsync(a => a.PropertyId == prop.Id && a.UnitNumber == "A1");
        var secondUnit = await db.Apartments.FirstAsync(a => a.PropertyId == prop.Id && a.UnitNumber == "A2");

        // Occupy A1 -> archive must be blocked
        var tenant = Tenant.Create("Jane", "Doe", "+254722000111");
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        db.Tenancies.Add(Tenancy.Create(firstUnit.Id, tenant.Id, 8000m, 8000m, DateTime.UtcNow));
        firstUnit.MarkOccupied("test");
        await db.SaveChangesAsync();

        var archiveOccupiedAct = () => new ArchiveUnitHandler(db, currentUser).Handle(new ArchiveUnitCommand(firstUnit.Id), CancellationToken.None);
        await archiveOccupiedAct.Should().ThrowAsync<ConflictException>();

        // Archive vacant A2 -> succeeds & frees 1 unit toward 100 cap
        await new ArchiveUnitHandler(db, currentUser).Handle(new ArchiveUnitCommand(secondUnit.Id), CancellationToken.None);
        (await db.Apartments.FirstAsync(a => a.Id == secondUnit.Id)).IsArchived.Should().BeTrue();

        var createdExtra = await genHandler.Handle(new GenerateUnitRangeCommand(prop.Id, building.Id, "B", 1, 1, null, "1BR", 12000m, 12000m, false), CancellationToken.None);
        createdExtra.Should().Be(1);
    }

    [Fact]
    public async Task BulkImporter_ValidatesAndCommitsUnitsTenantsAndOpeningArrears_PlusSelfRegApproval()
    {
        await using var db = CreateDb();
        var sms = new CapturingSms();
        var person = Person.Create("+254711000222", "Landlord Two", "l2@test.com", phoneConfirmed: true);
        db.Persons.Add(person);
        await db.SaveChangesAsync();

        var account = Account.Create("Landlord Two Account", person.Id);
        db.Accounts.Add(account);
        await db.SaveChangesAsync();

        var user = ApplicationUser.Create("l2@test.com", "+254711000222", "Landlord Two", "hash", UserRole.Owner, personId: person.Id);
        db.ApplicationUsers.Add(user);
        await db.SaveChangesAsync();

        var prop = Property.Create("Bahati Villas", PropertyType.Residential, accountId: account.Id);
        db.Properties.Add(prop);
        await db.SaveChangesAsync();
        var cu = new StubCurrentUser(user.Id, null, [prop.Id]);

        // 1. Import Units (1 valid, 1 error negative rent)
        var unitRows = new List<Dictionary<string, string?>>
        {
            new() { ["Unit"] = "V1", ["Type"] = "1 Bedroom", ["Rent"] = "15000", ["Deposit"] = "15000" },
            new() { ["Unit"] = "V2", ["Type"] = "2 Bedroom", ["Rent"] = "22000", ["Deposit"] = "22000" },
            new() { ["Unit"] = "V3", ["Type"] = "Studio", ["Rent"] = "-50", ["Deposit"] = "0" }
        };

        var commitUnits = await new CommitBulkImportHandler(db, cu, sms).Handle(
            new CommitBulkImportCommand(prop.Id, "Units", unitRows), CancellationToken.None);
        commitUnits.ImportedCount.Should().Be(2);
        commitUnits.SkippedErrorCount.Should().Be(1);

        // 2. Import Tenants linked to V1 + Welcome SMS
        var tenantRows = new List<Dictionary<string, string?>>
        {
            new() { ["FullName"] = "Paul Njoroge", ["Phone"] = "0733111222", ["Unit"] = "V1", ["Email"] = "paul@test.com" }
        };
        var commitTenants = await new CommitBulkImportHandler(db, cu, sms).Handle(
            new CommitBulkImportCommand(prop.Id, "Tenants", tenantRows, SendWelcomeSms: true, SiteOriginUrl: "https://maji-ledger.vercel.app"), CancellationToken.None);
        commitTenants.ImportedCount.Should().Be(1);
        commitTenants.WelcomeSmsSentCount.Should().Be(1);

        // 3. Import Opening Arrears on V1 -> creates RentCharge & sets Apartment.OpeningArrears
        var arrRows = new List<Dictionary<string, string?>>
        {
            new() { ["Unit"] = "V1", ["Arrears"] = "4500", ["Notes"] = "Dec arrears" }
        };
        var commitArrears = await new CommitBulkImportHandler(db, cu, sms).Handle(
            new CommitBulkImportCommand(prop.Id, "OpeningArrears", arrRows), CancellationToken.None);
        commitArrears.ImportedCount.Should().Be(1);
        (await db.RentCharges.SumAsync(r => r.Amount)).Should().Be(4500m);

        // 4. SMS Self-Registration Link -> Tenant Submits -> Manager Approves onto V2
        var v2 = await db.Apartments.FirstAsync(a => a.PropertyId == prop.Id && a.UnitNumber == "V2");
        var invite = await new SendTenantSelfRegInviteHandler(db, cu, sms).Handle(
            new SendTenantSelfRegInviteCommand(prop.Id, "0744555666", v2.Id, "https://maji-ledger.vercel.app"), CancellationToken.None);
        invite.SmsSent.Should().BeTrue();

        await new SubmitTenantSelfRegHandler(db).Handle(
            new SubmitTenantSelfRegCommand(invite.InviteToken, "Miriam Atieno", "0744555666", v2.Id, "miriam@test.com", "29881122", DateTime.UtcNow, "Moving in Friday"), CancellationToken.None);

        var tenantId = await new ApproveTenantSelfRegHandler(db, cu, sms).Handle(
            new ApproveTenantSelfRegCommand(invite.RequestId, SendWelcomeSms: true), CancellationToken.None);

        tenantId.Should().NotBeEmpty();
        (await db.Apartments.FirstAsync(a => a.Id == v2.Id)).IsOccupied.Should().BeTrue();
    }
}
