using System.Globalization;
using System.Text.RegularExpressions;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MajiLedger.Application.Features.SetupChecklist;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record SetupChecklistStepDto(
    string Key,
    string Title,
    string Description,
    bool Completed,
    string StatusLabel);

public record AccountUnitUsageDto(
    Guid? AccountId,
    string? AccountCode,
    AccountPlanType PlanType,
    int ActiveUnitsCount,
    int ArchivedUnitsCount,
    int UnitLimit,
    int RemainingFreeUnits);

public record SetupUnitItemDto(
    Guid Id,
    Guid BuildingId,
    string BuildingName,
    string UnitNumber,
    string? Floor,
    string? UnitCategory,
    decimal MonthlyRent,
    decimal DepositAmount,
    decimal OpeningArrears,
    bool IsOccupied,
    bool IsArchived,
    bool HasActiveTenancy,
    string? TenantName,
    string? AssignedMeterNumberPreview);

public record TeamRoleSummaryDto(
    Guid Id,
    string PersonName,
    string PhoneNumberE164,
    string RoleName,
    PropertyRoleType RoleType,
    PropertyRoleStatus Status,
    DateTime CreatedAtUtc);

public record PendingTenantInviteSummaryDto(
    Guid Id,
    string InviteToken,
    string TargetPhoneE164,
    string? SubmittedFullName,
    string? SubmittedEmail,
    string? SubmittedNationalId,
    Guid? SuggestedApartmentId,
    string? SuggestedUnitNumber,
    TenantSelfRegistrationStatus Status,
    DateTime CreatedAtUtc);

public record PropertyActivityItemDto(
    Guid Id,
    string EventType,
    string Title,
    string? Details,
    string PerformedBy,
    DateTime OccurredAtUtc);

public record PropertyBriefOptionDto(
    Guid Id,
    string Name,
    PropertySetupStatus SetupStatus,
    int VerificationLevel);

public record PropertySetupChecklistDto(
    Guid PropertyId,
    string PropertyName,
    PropertyType Type,
    string? County,
    string? Town,
    string? PhysicalAddress,
    double? Latitude,
    double? Longitude,
    int VerificationLevel,
    PropertySetupStatus SetupStatus,
    bool IsDuplicateFlagged,
    string? DuplicateFlagReason,
    int CompletionPercent,
    int CompletedStepsCount,
    int TotalSteps,
    AccountUnitUsageDto AccountUsage,
    List<PropertyBriefOptionDto> PortfolioProperties,
    List<SetupChecklistStepDto> Steps,
    List<SetupUnitItemDto> Units,
    List<TeamRoleSummaryDto> TeamRoles,
    List<PendingTenantInviteSummaryDto> TenantSelfRegistrations,
    List<PropertyActivityItemDto> RecentActivities,
    Guid DefaultBuildingId);

// ── Queries & Commands ────────────────────────────────────────────────────────

public record GetSetupChecklistQuery(Guid? PropertyId = null) : IRequest<PropertySetupChecklistDto?>;

public record ConfirmPropertySetupCommand(
    Guid PropertyId,
    string Name,
    PropertyType Type,
    string? County,
    string? Town,
    string? PhysicalAddress,
    double? Latitude,
    double? Longitude) : IRequest<Unit>;

public record GenerateUnitRangeCommand(
    Guid PropertyId,
    Guid? BuildingId,
    string Prefix,
    int StartNumber,
    int Count,
    string? Floor,
    string? UnitCategory,
    decimal MonthlyRent,
    decimal DepositAmount,
    bool ReplaceBlankPlaceholders = true) : IRequest<int>;

public record UpdateUnitDetailsCommand(
    Guid UnitId,
    string UnitNumber,
    string? UnitCategory,
    decimal MonthlyRent,
    decimal DepositAmount,
    string? Floor) : IRequest<Unit>;

public record ArchiveUnitCommand(Guid UnitId) : IRequest<Unit>;

public record UnarchiveUnitCommand(Guid UnitId) : IRequest<Unit>;

public record MarkFirstInvoicesCompleteCommand(Guid PropertyId) : IRequest<Unit>;

public record InviteTeamMemberBySmsCommand(
    Guid PropertyId,
    string FullName,
    string PhoneNumber,
    string? Email,
    string TemplateKey,
    string? CustomRoleName,
    Dictionary<string, PermissionAccessLevel>? CustomLevels,
    string? SiteOriginUrl = null) : IRequest<TeamRoleSummaryDto>;

// ── Helper ────────────────────────────────────────────────────────────────────

internal static class SetupAccessHelper
{
    public static async Task<List<Guid>> GetAccessiblePropertyIdsAsync(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        CancellationToken ct)
    {
        if (currentUser.IsInRole("Admin") || currentUser.IsInRole("PlatformAdmin"))
        {
            return await db.Properties.AsNoTracking().Where(p => p.IsActive).Select(p => p.Id).ToListAsync(ct);
        }

        var set = new HashSet<Guid>(currentUser.AuthorizedPropertyIds);
        if (currentUser.OwnerId.HasValue)
        {
            var owned = await db.PropertyOwnerships.AsNoTracking()
                .Where(po => po.OwnerId == currentUser.OwnerId.Value && po.EffectiveTo == null)
                .Select(po => po.PropertyId).ToListAsync(ct);
            foreach (var id in owned) set.Add(id);
        }

        if (Guid.TryParse(currentUser.UserId, out var userId))
        {
            var accesses = await db.PropertyAccesses.AsNoTracking()
                .Where(pa => pa.ApplicationUserId == userId && pa.RevokedAt == null)
                .Select(pa => pa.PropertyId).ToListAsync(ct);
            foreach (var id in accesses) set.Add(id);

            var rolePropIds = await db.PropertyRoles.AsNoTracking()
                .Where(r => r.Status == PropertyRoleStatus.Active && r.ApplicationUserId == userId)
                .Select(r => r.PropertyId).ToListAsync(ct);
            foreach (var id in rolePropIds) set.Add(id);
        }

        return set.ToList();
    }

    public static async Task<Property> LoadAuthorizedPropertyAsync(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        Guid propertyId,
        CancellationToken ct)
    {
        var property = await db.Properties
            .Include(p => p.Buildings.Where(b => !b.IsDeleted))
            .FirstOrDefaultAsync(p => p.Id == propertyId && p.IsActive, ct)
            ?? throw new NotFoundException(nameof(Property), propertyId);

        if (currentUser.IsInRole("Admin") || currentUser.IsInRole("PlatformAdmin"))
            return property;

        var accessible = await GetAccessiblePropertyIdsAsync(db, currentUser, ct);
        if (!accessible.Contains(propertyId))
            throw new ForbiddenException("You do not have access to this property.");

        return property;
    }

    public static async Task<Account?> EnsureAccountForPropertyAsync(
        IApplicationDbContext db,
        Property property,
        ICurrentUserService currentUser,
        CancellationToken ct)
    {
        if (property.AccountId.HasValue)
        {
            var acc = await db.Accounts.FirstOrDefaultAsync(a => a.Id == property.AccountId.Value && a.IsActive, ct);
            if (acc != null) return acc;
        }

        // Resolve or create a Person + Account seamlessly for legacy properties
        Person? person = null;
        if (Guid.TryParse(currentUser.UserId, out var userId))
        {
            var user = await db.ApplicationUsers.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (user != null)
            {
                if (user.PersonId.HasValue)
                    person = await db.Persons.FirstOrDefaultAsync(p => p.Id == user.PersonId.Value, ct);
                if (person == null && !string.IsNullOrWhiteSpace(user.PhoneNumber))
                {
                    var e164 = PhoneNormalizer.ToE164(user.PhoneNumber);
                    person = await db.Persons.FirstOrDefaultAsync(p => p.PhoneNumber == e164, ct);
                    if (person == null)
                    {
                        person = Person.Create(e164, user.FullName, user.Email, phoneConfirmed: true, createdBy: user.Email);
                        db.Persons.Add(person);
                        await db.SaveChangesAsync(ct);
                    }
                    user.LinkPerson(person.Id);
                }
            }
        }

        if (person == null) return null;

        var existingAcc = await db.Accounts.FirstOrDefaultAsync(a => a.PrimaryPersonId == person.Id && a.IsActive, ct);
        if (existingAcc == null)
        {
            existingAcc = Account.Create($"{person.FullName} Account", person.Id, currentUser.OwnerId, AccountPlanType.Free, Account.DefaultFreeUnitLimit, currentUser.UserId);
            db.Accounts.Add(existingAcc);
            await db.SaveChangesAsync(ct);
        }

        property.AttachAccount(existingAcc.Id, currentUser.UserId ?? "System");
        await db.SaveChangesAsync(ct);
        return existingAcc;
    }
}

// ── Handlers ──────────────────────────────────────────────────────────────────

public class GetSetupChecklistHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetSetupChecklistQuery, PropertySetupChecklistDto?>
{
    public async Task<PropertySetupChecklistDto?> Handle(GetSetupChecklistQuery request, CancellationToken ct)
    {
        var accessibleIds = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
        if (accessibleIds.Count == 0)
            return null;

        var portfolioProperties = await db.Properties
            .AsNoTracking()
            .Where(p => accessibleIds.Contains(p.Id) && p.IsActive)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new PropertyBriefOptionDto(p.Id, p.Name, p.SetupStatus, p.VerificationLevel))
            .ToListAsync(ct);

        if (portfolioProperties.Count == 0)
            return null;

        var selectedId = request.PropertyId.HasValue && accessibleIds.Contains(request.PropertyId.Value)
            ? request.PropertyId.Value
            : portfolioProperties[0].Id;

        var property = await db.Properties
            .AsNoTracking()
            .Include(p => p.Buildings.Where(b => !b.IsDeleted))
            .FirstOrDefaultAsync(p => p.Id == selectedId, ct)
            ?? throw new NotFoundException(nameof(Property), selectedId);

        var defaultBuilding = property.Buildings.OrderBy(b => b.CreatedAt).FirstOrDefault();

        Account? account = property.AccountId.HasValue
            ? await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == property.AccountId.Value, ct)
            : null;

        var units = await db.Apartments
            .AsNoTracking()
            .Include(a => a.Building)
            .Include(a => a.Tenancies.Where(t => t.Status == TenancyStatus.Active)).ThenInclude(t => t.Tenant)
            .Where(a => a.PropertyId == property.Id && !a.IsDeleted)
            .OrderBy(a => a.IsArchived)
            .ThenBy(a => a.UnitNumber)
            .ToListAsync(ct);

        // Fetch any assigned active meters on these units for greyed-out/assigned meter indicator
        var unitIds = units.Select(u => u.Id).ToList();
        var meterLookup = await db.Meters
            .AsNoTracking()
            .Where(m => m.CurrentApartmentId != null && unitIds.Contains(m.CurrentApartmentId.Value) && m.Status != MeterStatus.Decommissioned)
            .Select(m => new { ApartmentId = m.CurrentApartmentId!.Value, m.MeterNumber })
            .ToListAsync(ct);
        var meterByUnit = meterLookup
            .GroupBy(x => x.ApartmentId)
            .ToDictionary(g => g.Key, g => g.First().MeterNumber);

        var unitDtos = units.Select(a =>
        {
            var activeTenancy = a.Tenancies.FirstOrDefault(t => t.Status == TenancyStatus.Active);
            var preview = meterByUnit.TryGetValue(a.Id, out var mNum) ? mNum : a.AssignedMeterNumberPreview;
            return new SetupUnitItemDto(
                a.Id,
                a.BuildingId,
                a.Building.Name,
                a.UnitNumber,
                a.Floor,
                a.UnitCategory,
                a.MonthlyRent,
                a.DepositAmount,
                a.OpeningArrears,
                a.IsOccupied || activeTenancy != null,
                a.IsArchived,
                activeTenancy != null,
                activeTenancy?.Tenant?.FullName,
                preview);
        }).ToList();

        // Account unit usage across ALL properties in this Account
        var accountActiveUnits = account != null
            ? await db.Apartments.AsNoTracking().CountAsync(a => !a.IsArchived && a.Property != null && a.Property.AccountId == account.Id, ct)
            : unitDtos.Count(u => !u.IsArchived);
        var accountArchivedUnits = account != null
            ? await db.Apartments.AsNoTracking().CountAsync(a => a.IsArchived && a.Property != null && a.Property.AccountId == account.Id, ct)
            : unitDtos.Count(u => u.IsArchived);
        var planType = account?.PlanType ?? AccountPlanType.Free;
        var unitLimit = account?.UnitLimit ?? Account.DefaultFreeUnitLimit;
        var remainingFree = planType == AccountPlanType.MajiLedgerMeters
            ? int.MaxValue
            : Math.Max(0, unitLimit - accountActiveUnits);

        var teamRoles = await db.PropertyRoles
            .AsNoTracking()
            .Include(r => r.Person)
            .Where(r => r.PropertyId == property.Id && r.Status != PropertyRoleStatus.Revoked)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new TeamRoleSummaryDto(
                r.Id,
                r.Person.FullName,
                r.Person.PhoneNumber,
                r.RoleName,
                r.RoleType,
                r.Status,
                r.CreatedAt))
            .ToListAsync(ct);

        var invites = await db.TenantSelfRegistrationRequests
            .AsNoTracking()
            .Include(r => r.SuggestedApartment)
            .Where(r => r.PropertyId == property.Id)
            .OrderByDescending(r => r.CreatedAt)
            .Take(25)
            .Select(r => new PendingTenantInviteSummaryDto(
                r.Id,
                r.InviteToken,
                r.TargetPhoneE164,
                r.SubmittedFullName,
                r.SubmittedEmail,
                r.SubmittedNationalId,
                r.SuggestedApartmentId,
                r.SuggestedApartment != null ? r.SuggestedApartment.UnitNumber : null,
                r.Status,
                r.CreatedAt))
            .ToListAsync(ct);

        var activities = await db.PropertyActivities
            .AsNoTracking()
            .Where(a => a.PropertyId == property.Id)
            .OrderByDescending(a => a.OccurredAtUtc)
            .Take(25)
            .Select(a => new PropertyActivityItemDto(a.Id, a.EventType, a.Title, a.Details, a.PerformedBy, a.OccurredAtUtc))
            .ToListAsync(ct);

        var nonPlaceholderUnits = unitDtos.Where(u => !u.IsArchived && !Regex.IsMatch(u.UnitNumber, @"^Unit \d+$")).ToList();
        var hasTenants = await db.Tenancies.AsNoTracking().AnyAsync(t => t.Apartment.PropertyId == property.Id && t.Status == TenancyStatus.Active, ct);
        var hasInvoices = await db.RentCharges.AsNoTracking().AnyAsync(rc => rc.PropertyId == property.Id, ct);

        var step1Done = property.ChecklistPropertyConfirmed || !string.IsNullOrWhiteSpace(property.Town);
        var step2Done = property.ChecklistUnitsAdded || nonPlaceholderUnits.Count > 0 || unitDtos.Any(u => u.MonthlyRent > 0m);
        var step3Done = property.ChecklistTeamInvited || teamRoles.Count > 1;
        var step4Done = property.ChecklistTenantsAdded || hasTenants;
        var step5Done = property.ChecklistFirstInvoicesSent || hasInvoices;

        var steps = new List<SetupChecklistStepDto>
        {
            new("confirm_property", "Confirm property details", "Verify name, county, sub-county & map pin.", step1Done, step1Done ? "Confirmed" : "Needs review"),
            new("units", "Configure units & rent", "Use prefix + range tool or import .xlsx/.csv up to 100 free units.", step2Done, step2Done ? $"{unitDtos.Count(u => !u.IsArchived)} active units" : "Add units & rent"),
            new("team", "Invite team by SMS", "Add caretaker, manager, or accountant with role permissions.", step3Done, step3Done ? $"{teamRoles.Count} team members" : "Optional"),
            new("tenants", "Add tenants", "One at a time, spreadsheet import, or SMS self-registration link.", step4Done, step4Done ? $"{unitDtos.Count(u => u.HasActiveTenancy)} occupied" : "Pending"),
            new("invoices", "Generate first invoices", "Issue initial monthly rent invoices or confirm ready to bill.", step5Done, step5Done ? "Ready" : "Pending")
        };

        var completedCount = steps.Count(s => s.Completed);
        var pct = (int)Math.Round(completedCount * 100.0 / steps.Count);

        return new PropertySetupChecklistDto(
            property.Id,
            property.Name,
            property.Type,
            property.County,
            property.Town,
            property.PhysicalAddress,
            property.Latitude,
            property.Longitude,
            property.VerificationLevel,
            property.SetupStatus,
            property.IsDuplicateFlagged,
            property.DuplicateFlagReason,
            pct,
            completedCount,
            steps.Count,
            new AccountUnitUsageDto(account?.Id, account?.AccountCode, planType, accountActiveUnits, accountArchivedUnits, unitLimit, remainingFree),
            portfolioProperties,
            steps,
            unitDtos,
            teamRoles,
            invites,
            activities,
            defaultBuilding?.Id ?? Guid.Empty);
    }
}

public class ConfirmPropertySetupHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<ConfirmPropertySetupCommand, Unit>
{
    public async Task<Unit> Handle(ConfirmPropertySetupCommand request, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ValidationException("Property name is required.");

        var actor = currentUser.UserId ?? "User";
        prop.Update(
            request.Name.Trim(),
            request.Type,
            request.PhysicalAddress?.Trim(),
            request.County?.Trim(),
            request.Town?.Trim(),
            prop.PostalCode,
            prop.Description,
            actor);
        prop.MarkChecklistProgress(propertyConfirmed: true, updatedBy: actor);

        if (prop.SetupStatus == PropertySetupStatus.SettingUp &&
            prop.ChecklistUnitsAdded &&
            prop.ChecklistTenantsAdded)
        {
            prop.SetSetupStatus(PropertySetupStatus.Active, actor);
        }

        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id,
            prop.AccountId,
            "PropertyConfirmed",
            $"Property details confirmed ({prop.Name})",
            actor));

        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class GenerateUnitRangeHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GenerateUnitRangeCommand, int>
{
    public async Task<int> Handle(GenerateUnitRangeCommand request, CancellationToken ct)
    {
        if (request.Count < 1 || request.Count > 500)
            throw new ValidationException("Unit count in a single range must be between 1 and 500.");
        if (request.StartNumber < 0)
            throw new ValidationException("Start number cannot be negative.");

        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var account = await SetupAccessHelper.EnsureAccountForPropertyAsync(db, prop, currentUser, ct);
        var actor = currentUser.UserId ?? "User";

        var building = request.BuildingId.HasValue
            ? prop.Buildings.FirstOrDefault(b => b.Id == request.BuildingId.Value)
            : prop.Buildings.OrderBy(b => b.CreatedAt).FirstOrDefault();

        if (building == null)
        {
            building = Building.Create(prop.Id, "Main Block", createdBy: actor);
            db.Buildings.Add(building);
            await db.SaveChangesAsync(ct);
        }

        if (request.ReplaceBlankPlaceholders)
        {
            var blankCandidates = await db.Apartments
                .Where(a => a.PropertyId == prop.Id &&
                            !a.IsArchived &&
                            !a.IsOccupied &&
                            a.MonthlyRent == 0m &&
                            !a.Tenancies.Any() &&
                            !a.MeterAssignments.Any())
                .ToListAsync(ct);

            foreach (var bUnit in blankCandidates)
            {
                if (Regex.IsMatch(bUnit.UnitNumber, @"^Unit \d+$"))
                    bUnit.SoftDelete(actor);
            }
            await db.SaveChangesAsync(ct);
        }

        // Check existing units count & enforce 100-unit Free Limit across Account
        if (account != null && account.PlanType == AccountPlanType.Free)
        {
            var activeAcrossAccount = await db.Apartments
                .CountAsync(a => !a.IsArchived && a.Property != null && a.Property.AccountId == account.Id, ct);
            if (activeAcrossAccount + request.Count > account.UnitLimit)
            {
                throw new ValidationException(
                    $"Free accounts allow up to {account.UnitLimit} active units (currently {activeAcrossAccount}). " +
                    $"Archive unused units or request prepaid meters to remove the limit.");
            }
        }

        var existingNumbers = await db.Apartments
            .Where(a => a.BuildingId == building.Id)
            .Select(a => a.UnitNumber.ToLower())
            .ToListAsync(ct);
        var existingSet = new HashSet<string>(existingNumbers);

        var prefix = (request.Prefix ?? string.Empty).Trim();
        var created = 0;

        for (var i = 0; i < request.Count; i++)
        {
            var label = $"{prefix}{request.StartNumber + i}";
            if (existingSet.Contains(label.ToLowerInvariant()))
                continue;

            db.Apartments.Add(Apartment.Create(
                buildingId: building.Id,
                unitNumber: label,
                floor: request.Floor,
                createdBy: actor,
                propertyId: prop.Id,
                monthlyRent: Math.Max(0m, request.MonthlyRent),
                depositAmount: Math.Max(0m, request.DepositAmount),
                unitCategory: request.UnitCategory));
            existingSet.Add(label.ToLowerInvariant());
            created++;
        }

        prop.MarkChecklistProgress(unitsAdded: true, updatedBy: actor);
        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id,
            prop.AccountId,
            "UnitRangeGenerated",
            $"Generated {created} units ({prefix}{request.StartNumber}–{prefix}{request.StartNumber + request.Count - 1})",
            actor,
            $"Default rent: KES {request.MonthlyRent:N0}, Deposit: KES {request.DepositAmount:N0}"));

        await db.SaveChangesAsync(ct);
        return created;
    }
}

public class UpdateUnitDetailsHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<UpdateUnitDetailsCommand, Unit>
{
    public async Task<Unit> Handle(UpdateUnitDetailsCommand request, CancellationToken ct)
    {
        var apt = await db.Apartments
            .Include(a => a.Building)
            .FirstOrDefaultAsync(a => a.Id == request.UnitId && !a.IsDeleted, ct)
            ?? throw new NotFoundException(nameof(Apartment), request.UnitId);

        var propId = apt.PropertyId ?? apt.Building.PropertyId;
        await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, propId, ct);

        if (string.IsNullOrWhiteSpace(request.UnitNumber))
            throw new ValidationException("Unit label is required.");

        var actor = currentUser.UserId ?? "User";
        apt.Update(request.UnitNumber.Trim(), request.Floor?.Trim(), apt.Description, apt.UnitTypeId, Math.Max(0m, request.MonthlyRent), actor);
        apt.SetDepositAndArrears(Math.Max(0m, request.DepositAmount), apt.OpeningArrears, request.UnitCategory, actor);

        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class ArchiveUnitHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<ArchiveUnitCommand, Unit>
{
    public async Task<Unit> Handle(ArchiveUnitCommand request, CancellationToken ct)
    {
        var apt = await db.Apartments
            .Include(a => a.Building)
            .FirstOrDefaultAsync(a => a.Id == request.UnitId && !a.IsDeleted, ct)
            ?? throw new NotFoundException(nameof(Apartment), request.UnitId);

        var propId = apt.PropertyId ?? apt.Building.PropertyId;
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, propId, ct);

        var hasActiveTenancy = await db.Tenancies
            .AnyAsync(t => t.ApartmentId == apt.Id && t.Status == TenancyStatus.Active, ct);
        if (hasActiveTenancy)
            throw new ConflictException($"Unit '{apt.UnitNumber}' has an active tenancy and cannot be archived. End or vacate the tenancy first.");

        var actor = currentUser.UserId ?? "User";
        apt.Archive(actor);
        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id,
            prop.AccountId,
            "UnitArchived",
            $"Archived unit {apt.UnitNumber} (history preserved)",
            actor));

        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class UnarchiveUnitHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<UnarchiveUnitCommand, Unit>
{
    public async Task<Unit> Handle(UnarchiveUnitCommand request, CancellationToken ct)
    {
        var apt = await db.Apartments
            .Include(a => a.Building)
            .FirstOrDefaultAsync(a => a.Id == request.UnitId && !a.IsDeleted, ct)
            ?? throw new NotFoundException(nameof(Apartment), request.UnitId);

        var propId = apt.PropertyId ?? apt.Building.PropertyId;
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, propId, ct);
        var account = await SetupAccessHelper.EnsureAccountForPropertyAsync(db, prop, currentUser, ct);

        if (account != null && account.PlanType == AccountPlanType.Free && apt.IsArchived)
        {
            var activeCount = await db.Apartments
                .CountAsync(a => !a.IsArchived && a.Property != null && a.Property.AccountId == account.Id, ct);
            if (activeCount >= account.UnitLimit)
            {
                throw new ValidationException(
                    $"Cannot restore unit '{apt.UnitNumber}': account has reached the {account.UnitLimit}-unit free limit.");
            }
        }

        var actor = currentUser.UserId ?? "User";
        apt.Unarchive(actor);
        db.PropertyActivities.Add(PropertyActivity.Log(prop.Id, prop.AccountId, "UnitUnarchived", $"Restored archived unit {apt.UnitNumber}", actor));
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class MarkFirstInvoicesCompleteHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<MarkFirstInvoicesCompleteCommand, Unit>
{
    public async Task<Unit> Handle(MarkFirstInvoicesCompleteCommand request, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var actor = currentUser.UserId ?? "User";
        prop.MarkChecklistProgress(firstInvoicesSent: true, updatedBy: actor);
        if (prop.SetupStatus == PropertySetupStatus.SettingUp)
            prop.SetSetupStatus(PropertySetupStatus.Active, actor);

        db.PropertyActivities.Add(PropertyActivity.Log(prop.Id, prop.AccountId, "SetupCompleted", $"Setup checklist completed for {prop.Name}", actor));
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class InviteTeamMemberBySmsHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null,
    ILogger<InviteTeamMemberBySmsHandler>? logger = null)
    : IRequestHandler<InviteTeamMemberBySmsCommand, TeamRoleSummaryDto>
{
    public async Task<TeamRoleSummaryDto> Handle(InviteTeamMemberBySmsCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.FullName))
            throw new ValidationException("Team member name is required.");

        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var account = await SetupAccessHelper.EnsureAccountForPropertyAsync(db, prop, currentUser, ct)
            ?? throw new ValidationException("Could not resolve workspace Account for this property.");

        var e164 = PhoneNormalizer.ToE164(request.PhoneNumber);
        var digits = PhoneNormalizer.NormalizeDigits(request.PhoneNumber);
        var actor = currentUser.UserId ?? "Manager";

        var person = await db.Persons.FirstOrDefaultAsync(p => p.PhoneNumber == e164 || p.PhoneNumber == digits, ct);
        if (person == null)
        {
            person = Person.Create(e164, request.FullName.Trim(), request.Email, phoneConfirmed: false, createdBy: actor);
            db.Persons.Add(person);
            await db.SaveChangesAsync(ct);
        }

        var template = PermissionEngine.GetTemplate(request.TemplateKey);
        var roleType = request.CustomLevels != null && !string.IsNullOrWhiteSpace(request.CustomRoleName)
            ? PropertyRoleType.Custom
            : template.RoleType;
        var roleName = string.IsNullOrWhiteSpace(request.CustomRoleName) ? template.DisplayName : request.CustomRoleName.Trim();
        var matrixJson = request.CustomLevels != null
            ? PermissionEngine.SerializeMatrix(request.CustomLevels)
            : PermissionEngine.SerializeMatrix(template.DefaultLevels);

        var existingUser = await db.ApplicationUsers
            .FirstOrDefaultAsync(u => u.PersonId == person.Id || u.PhoneNumber == e164 || u.PhoneNumber == digits, ct);

        var inviteToken = Guid.NewGuid().ToString("N")[..14].ToUpperInvariant();
        PropertyRole propRole;
        if (existingUser != null)
        {
            propRole = PropertyRole.CreateActive(account.Id, prop.Id, person.Id, existingUser.Id, roleType, roleName, template.Key, matrixJson, actor);
            if (!await db.PropertyAccesses.AnyAsync(pa => pa.ApplicationUserId == existingUser.Id && pa.PropertyId == prop.Id && pa.RevokedAt == null, ct))
            {
                db.PropertyAccesses.Add(PropertyAccess.Grant(existingUser.Id, prop.Id, PropertyAccessRole.FullAccess, actor));
            }
        }
        else
        {
            propRole = PropertyRole.CreateInvite(account.Id, prop.Id, person.Id, null, roleType, roleName, template.Key, matrixJson, inviteToken, actor);
        }

        db.PropertyRoles.Add(propRole);
        prop.MarkChecklistProgress(teamInvited: true, updatedBy: actor);
        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id,
            account.Id,
            "TeamMemberInvited",
            $"Invited {person.FullName} ({e164}) as {roleName}",
            actor));

        await db.SaveChangesAsync(ct);

        if (smsGateway != null)
        {
            try
            {
                var loginUrl = $"{(request.SiteOriginUrl ?? "https://majiledger.spacekc.com").TrimEnd('/')}/login";
                var sms = $"MajiLedger: You have been added as {roleName} on {prop.Name}. Sign in with your phone ({e164}) via SMS code at {loginUrl}.";
                await smsGateway.SendSmsAsync(digits, sms, ct);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Could not send team invite SMS to {Phone}.", digits);
            }
        }

        return new TeamRoleSummaryDto(
            propRole.Id,
            person.FullName,
            person.PhoneNumber,
            propRole.RoleName,
            propRole.RoleType,
            propRole.Status,
            propRole.CreatedAt);
    }
}
