using FluentAssertions;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.Permissions;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class Phase1PermissionWorkflowTests
{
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
    public async Task SevenAreasFourLevels_CustomRolesAndNeedsApprovalQueue_EnforceApproverRights()
    {
        await using var db = CreateDb();
        var ownerPerson = Person.Create("+254710000101", "Alice Owner", "alice@test.com", phoneConfirmed: true);
        var managerPerson = Person.Create("+254710000102", "Bob Manager", "bob@test.com", phoneConfirmed: true);
        db.Persons.AddRange(ownerPerson, managerPerson);
        await db.SaveChangesAsync();

        var account = Account.Create("Alice Account", ownerPerson.Id);
        db.Accounts.Add(account);
        await db.SaveChangesAsync();

        var ownerUser = ApplicationUser.Create("alice@test.com", "+254710000101", "Alice Owner", "hash", UserRole.Owner, personId: ownerPerson.Id);
        var managerUser = ApplicationUser.Create("bob@test.com", "+254710000102", "Bob Manager", "hash", UserRole.Manager, personId: managerPerson.Id);
        db.ApplicationUsers.AddRange(ownerUser, managerUser);
        await db.SaveChangesAsync();

        var prop = Property.Create("Savannah Heights", PropertyType.Residential, accountId: account.Id);
        db.Properties.Add(prop);
        await db.SaveChangesAsync();

        var ownerTpl = PermissionEngine.GetTemplate("Landlord");
        var mgrTpl = PermissionEngine.GetTemplate("PropertyManager");
        db.PropertyRoles.AddRange(
            PropertyRole.CreateActive(account.Id, prop.Id, ownerPerson.Id, ownerUser.Id, PropertyRoleType.Landlord, "Landlord", "Landlord", PermissionEngine.SerializeMatrix(ownerTpl.DefaultLevels)),
            PropertyRole.CreateActive(account.Id, prop.Id, managerPerson.Id, managerUser.Id, PropertyRoleType.PropertyManager, "Property Manager", "PropertyManager", PermissionEngine.SerializeMatrix(mgrTpl.DefaultLevels))
        );
        await db.SaveChangesAsync();

        var ownerCu = new StubCurrentUser(ownerUser.Id, "Owner", [prop.Id]);
        var managerCu = new StubCurrentUser(managerUser.Id, "Manager", [prop.Id]);

        // 1. Custom Role Creation covering all 7 areas
        PermissionEngine.Areas.Should().HaveCount(7);
        var customMatrix = new Dictionary<string, PermissionAccessLevel>
        {
            ["PropertiesUnits"] = PermissionAccessLevel.View,
            ["TenantsLeases"] = PermissionAccessLevel.Manage,
            ["RentInvoices"] = PermissionAccessLevel.None,
            ["WaterMetersReadings"] = PermissionAccessLevel.Approve,
            ["PaymentsStatements"] = PermissionAccessLevel.None,
            ["TeamPermissions"] = PermissionAccessLevel.None,
            ["MessagingSmsWallet"] = PermissionAccessLevel.View
        };

        var customDef = await new CreateCustomRoleDefinitionHandler(db, ownerCu).Handle(
            new CreateCustomRoleDefinitionCommand(account.Id, "Water Supervisor", "Handles water readings & approvals only", customMatrix), CancellationToken.None);
        customDef.Matrix["WaterMetersReadings"].Should().Be(PermissionAccessLevel.Approve);

        // 2. Manager (who has Manage on RentInvoices, not Approve) submits an approval request
        var req = await new SubmitApprovalRequestHandler(db, managerCu).Handle(
            new SubmitApprovalRequestCommand(prop.Id, "RentInvoices", "LateFeeWaiver", "Waive KES 1,500 late fee for Unit B4"), CancellationToken.None);
        req.Status.Should().Be(ApprovalRequestStatus.Pending);

        // 3. Manager tries to approve own RentInvoices request -> blocked (needs Approve level)
        var selfApproveAct = () => new ProcessApprovalRequestHandler(db, managerCu).Handle(
            new ProcessApprovalRequestCommand(req.Id, true, "Self approve attempt"), CancellationToken.None);
        await selfApproveAct.Should().ThrowAsync<ForbiddenException>();

        // 4. Owner (who has Approve level) approves it -> Approved + PropertyActivity recorded
        var processed = await new ProcessApprovalRequestHandler(db, ownerCu).Handle(
            new ProcessApprovalRequestCommand(req.Id, true, "Approved due to verified outage"), CancellationToken.None);
        processed.Status.Should().Be(ApprovalRequestStatus.Approved);
        (await db.PropertyActivities.CountAsync(a => a.PropertyId == prop.Id && a.EventType == "ApprovalGranted")).Should().Be(1);
    }
}
