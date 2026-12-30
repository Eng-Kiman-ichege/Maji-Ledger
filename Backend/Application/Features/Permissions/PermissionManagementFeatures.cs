using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.Permissions;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record CustomRoleDefinitionDto(
    Guid Id,
    Guid AccountId,
    string Name,
    string? Description,
    Dictionary<string, PermissionAccessLevel> Matrix);

public record AssignedRoleMatrixDto(
    Guid RoleId,
    Guid PropertyId,
    string PropertyName,
    Guid PersonId,
    string PersonName,
    string PhoneNumberE164,
    string RoleName,
    PropertyRoleType RoleType,
    string? TemplateKey,
    PropertyRoleStatus Status,
    Dictionary<string, PermissionAccessLevel> Matrix,
    DateTime CreatedAtUtc);

public record ApprovalRequestItemDto(
    Guid Id,
    Guid PropertyId,
    string RightsArea,
    string ActionType,
    string Title,
    string? SummaryText,
    string RequestedByName,
    ApprovalRequestStatus Status,
    string? ReviewedByName,
    DateTime? ReviewedAtUtc,
    string? ReviewNotes,
    DateTime CreatedAtUtc);

public record PermissionOverviewDto(
    Guid PropertyId,
    string PropertyName,
    Guid AccountId,
    List<PropertyBriefOptionDto> PortfolioProperties,
    IReadOnlyList<RightsAreaDefinition> RightsAreas,
    IReadOnlyList<RoleTemplateDefinition> BuiltInTemplates,
    List<CustomRoleDefinitionDto> CustomRoles,
    List<AssignedRoleMatrixDto> AssignedRoles,
    List<ApprovalRequestItemDto> PendingApprovals,
    List<ApprovalRequestItemDto> RecentApprovals,
    List<PropertyActivityItemDto> ActivityTimeline);

// ── Queries & Commands ────────────────────────────────────────────────────────

public record GetPermissionOverviewQuery(Guid? PropertyId = null) : IRequest<PermissionOverviewDto?>;

public record CreateCustomRoleDefinitionCommand(
    Guid AccountId,
    string Name,
    string? Description,
    Dictionary<string, PermissionAccessLevel> Matrix) : IRequest<CustomRoleDefinitionDto>;

public record AssignOrUpdatePropertyRoleCommand(
    Guid PropertyId,
    Guid? ExistingRoleId,
    string FullName,
    string PhoneNumber,
    string? Email,
    string RoleName,
    string? TemplateKey,
    PropertyRoleType RoleType,
    Dictionary<string, PermissionAccessLevel> Matrix,
    bool SendSmsNotification = true,
    string? SiteOriginUrl = null) : IRequest<AssignedRoleMatrixDto>;

public record RevokePropertyRoleCommand(Guid RoleId) : IRequest<Unit>;

public record SubmitApprovalRequestCommand(
    Guid PropertyId,
    string RightsArea,
    string ActionType,
    string Title,
    string? SummaryText = null,
    string? PayloadJson = null) : IRequest<ApprovalRequestItemDto>;

public record ProcessApprovalRequestCommand(
    Guid RequestId,
    bool Approve,
    string? Notes = null) : IRequest<ApprovalRequestItemDto>;

// ── Permission Evaluator Helper ───────────────────────────────────────────────

public static class PermissionMatrixEvaluator
{
    public static async Task<PermissionAccessLevel> GetUserAreaLevelAsync(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        Guid propertyId,
        string areaKey,
        CancellationToken ct)
    {
        if (currentUser.IsInRole("Admin") || currentUser.IsInRole("PlatformAdmin"))
            return PermissionAccessLevel.Approve;

        if (!Guid.TryParse(currentUser.UserId, out var userId))
            return PermissionAccessLevel.None;

        var user = await db.ApplicationUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct);
        if (user == null) return PermissionAccessLevel.None;

        var roles = await db.PropertyRoles
            .AsNoTracking()
            .Where(r => r.PropertyId == propertyId && r.Status == PropertyRoleStatus.Active &&
                        (r.ApplicationUserId == userId || (user.PersonId.HasValue && r.PersonId == user.PersonId.Value)))
            .ToListAsync(ct);

        if (roles.Count > 0)
        {
            var maxLevel = PermissionAccessLevel.None;
            foreach (var r in roles)
            {
                var matrix = PermissionEngine.DeserializeMatrix(r.PermissionMatrixJson);
                if (matrix.TryGetValue(areaKey, out var lvl) && lvl > maxLevel)
                    maxLevel = lvl;
            }
            return maxLevel;
        }

        // Fallback for legacy Owners or PropertyAccess records without PropertyRole yet
        if (user.OwnerId.HasValue &&
            await db.PropertyOwnerships.AsNoTracking().AnyAsync(po => po.OwnerId == user.OwnerId.Value && po.PropertyId == propertyId && po.EffectiveTo == null, ct))
        {
            return PermissionAccessLevel.Approve;
        }

        var access = await db.PropertyAccesses.AsNoTracking()
            .FirstOrDefaultAsync(pa => pa.ApplicationUserId == userId && pa.PropertyId == propertyId && pa.RevokedAt == null, ct);

        return access?.AccessRole switch
        {
            PropertyAccessRole.FullAccess => PermissionAccessLevel.Approve,
            PropertyAccessRole.Billing => PermissionAccessLevel.Manage,
            PropertyAccessRole.ReadOnly => PermissionAccessLevel.View,
            _ => PermissionAccessLevel.None
        };
    }

    public static async Task EnsureAreaLevelAsync(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        Guid propertyId,
        string areaKey,
        PermissionAccessLevel minimumRequired,
        CancellationToken ct)
    {
        var level = await GetUserAreaLevelAsync(db, currentUser, propertyId, areaKey, ct);
        if (level < minimumRequired)
            throw new ForbiddenException($"Requires '{minimumRequired}' access in {areaKey} (current level: {level}).");
    }
}

// ── Handlers ──────────────────────────────────────────────────────────────────

public class GetPermissionOverviewHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetPermissionOverviewQuery, PermissionOverviewDto?>
{
    public async Task<PermissionOverviewDto?> Handle(GetPermissionOverviewQuery request, CancellationToken ct)
    {
        var accessibleIds = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
        if (accessibleIds.Count == 0)
            return null;

        var portfolio = await db.Properties.AsNoTracking()
            .Where(p => accessibleIds.Contains(p.Id) && p.IsActive)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new PropertyBriefOptionDto(p.Id, p.Name, p.SetupStatus, p.VerificationLevel))
            .ToListAsync(ct);

        if (portfolio.Count == 0)
            return null;

        var selectedPropId = request.PropertyId.HasValue && accessibleIds.Contains(request.PropertyId.Value)
            ? request.PropertyId.Value
            : portfolio[0].Id;

        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, selectedPropId, ct);
        var account = await SetupAccessHelper.EnsureAccountForPropertyAsync(db, prop, currentUser, ct);
        var accountId = account?.Id ?? Guid.Empty;

        var customRoles = accountId != Guid.Empty
            ? (await db.CustomRoleDefinitions.AsNoTracking()
                .Where(c => c.AccountId == accountId && c.IsActive)
                .OrderBy(c => c.Name)
                .ToListAsync(ct))
                .Select(c => new CustomRoleDefinitionDto(c.Id, c.AccountId, c.Name, c.Description, PermissionEngine.DeserializeMatrix(c.PermissionMatrixJson)))
                .ToList()
            : [];

        var assignedRoles = (await db.PropertyRoles.AsNoTracking()
                .Include(r => r.Person)
                .Where(r => r.PropertyId == prop.Id && r.Status != PropertyRoleStatus.Revoked)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync(ct))
            .Select(r => new AssignedRoleMatrixDto(
                r.Id,
                r.PropertyId,
                prop.Name,
                r.PersonId,
                r.Person.FullName,
                r.Person.PhoneNumber,
                r.RoleName,
                r.RoleType,
                r.TemplateKey,
                r.Status,
                PermissionEngine.DeserializeMatrix(r.PermissionMatrixJson),
                r.CreatedAt))
            .ToList();

        var approvals = await db.ApprovalRequests.AsNoTracking()
            .Where(a => a.PropertyId == prop.Id)
            .OrderByDescending(a => a.CreatedAt)
            .Take(50)
            .Select(a => new ApprovalRequestItemDto(
                a.Id, a.PropertyId, a.RightsArea, a.ActionType, a.Title, a.SummaryText,
                a.RequestedByName, a.Status, a.ReviewedByName, a.ReviewedAtUtc, a.ReviewNotes, a.CreatedAt))
            .ToListAsync(ct);

        var timeline = await db.PropertyActivities.AsNoTracking()
            .Where(a => a.PropertyId == prop.Id)
            .OrderByDescending(a => a.OccurredAtUtc)
            .Take(40)
            .Select(a => new PropertyActivityItemDto(a.Id, a.EventType, a.Title, a.Details, a.PerformedBy, a.OccurredAtUtc))
            .ToListAsync(ct);

        return new PermissionOverviewDto(
            prop.Id,
            prop.Name,
            accountId,
            portfolio,
            PermissionEngine.Areas,
            PermissionEngine.Templates,
            customRoles,
            assignedRoles,
            approvals.Where(a => a.Status == ApprovalRequestStatus.Pending).ToList(),
            approvals.Where(a => a.Status != ApprovalRequestStatus.Pending).ToList(),
            timeline);
    }
}

public class CreateCustomRoleDefinitionHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<CreateCustomRoleDefinitionCommand, CustomRoleDefinitionDto>
{
    public async Task<CustomRoleDefinitionDto> Handle(CreateCustomRoleDefinitionCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ValidationException("Custom role name is required.");

        var exists = await db.CustomRoleDefinitions
            .AnyAsync(c => c.AccountId == request.AccountId && c.Name.ToLower() == request.Name.Trim().ToLower(), ct);
        if (exists)
            throw new ConflictException($"Custom role '{request.Name}' already exists on this account.");

        var def = CustomRoleDefinition.Create(
            request.AccountId,
            request.Name,
            request.Description,
            PermissionEngine.SerializeMatrix(request.Matrix),
            currentUser.UserId);
        db.CustomRoleDefinitions.Add(def);
        await db.SaveChangesAsync(ct);

        return new CustomRoleDefinitionDto(
            def.Id,
            def.AccountId,
            def.Name,
            def.Description,
            PermissionEngine.DeserializeMatrix(def.PermissionMatrixJson));
    }
}

public class AssignOrUpdatePropertyRoleHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<AssignOrUpdatePropertyRoleCommand, AssignedRoleMatrixDto>
{
    public async Task<AssignedRoleMatrixDto> Handle(AssignOrUpdatePropertyRoleCommand request, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        await PermissionMatrixEvaluator.EnsureAreaLevelAsync(db, currentUser, prop.Id, "TeamPermissions", PermissionAccessLevel.Manage, ct);

        var account = await SetupAccessHelper.EnsureAccountForPropertyAsync(db, prop, currentUser, ct)
            ?? throw new ValidationException("Property Account not found.");

        var matrixJson = PermissionEngine.SerializeMatrix(request.Matrix);
        var actor = currentUser.UserId ?? "Manager";

        if (request.ExistingRoleId.HasValue)
        {
            var existingRole = await db.PropertyRoles
                .Include(r => r.Person)
                .FirstOrDefaultAsync(r => r.Id == request.ExistingRoleId.Value && r.PropertyId == prop.Id, ct)
                ?? throw new NotFoundException(nameof(PropertyRole), request.ExistingRoleId.Value);

            existingRole.UpdatePermissions(request.RoleName, request.TemplateKey, matrixJson, actor);
            db.PropertyActivities.Add(PropertyActivity.Log(
                prop.Id,
                account.Id,
                "RoleUpdated",
                $"Updated permissions for {existingRole.Person.FullName} ({request.RoleName})",
                actor));
            await db.SaveChangesAsync(ct);

            return new AssignedRoleMatrixDto(
                existingRole.Id, prop.Id, prop.Name, existingRole.PersonId, existingRole.Person.FullName,
                existingRole.Person.PhoneNumber, existingRole.RoleName, existingRole.RoleType, existingRole.TemplateKey,
                existingRole.Status, PermissionEngine.DeserializeMatrix(existingRole.PermissionMatrixJson), existingRole.CreatedAt);
        }

        var e164 = PhoneNormalizer.ToE164(request.PhoneNumber);
        var digits = PhoneNormalizer.NormalizeDigits(request.PhoneNumber);
        var person = await db.Persons.FirstOrDefaultAsync(p => p.PhoneNumber == e164 || p.PhoneNumber == digits, ct);
        if (person == null)
        {
            person = Person.Create(e164, request.FullName.Trim(), request.Email, phoneConfirmed: false, createdBy: actor);
            db.Persons.Add(person);
            await db.SaveChangesAsync(ct);
        }

        var user = await db.ApplicationUsers
            .FirstOrDefaultAsync(u => u.PersonId == person.Id || u.PhoneNumber == e164 || u.PhoneNumber == digits, ct);

        PropertyRole role;
        if (user != null)
        {
            role = PropertyRole.CreateActive(account.Id, prop.Id, person.Id, user.Id, request.RoleType, request.RoleName, request.TemplateKey, matrixJson, actor);
            if (!await db.PropertyAccesses.AnyAsync(pa => pa.ApplicationUserId == user.Id && pa.PropertyId == prop.Id && pa.RevokedAt == null, ct))
            {
                db.PropertyAccesses.Add(PropertyAccess.Grant(user.Id, prop.Id, PropertyAccessRole.FullAccess, actor));
            }
        }
        else
        {
            role = PropertyRole.CreateInvite(account.Id, prop.Id, person.Id, null, request.RoleType, request.RoleName, request.TemplateKey, matrixJson, Guid.NewGuid().ToString("N")[..14].ToUpperInvariant(), actor);
        }

        db.PropertyRoles.Add(role);
        prop.MarkChecklistProgress(teamInvited: true, updatedBy: actor);
        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id,
            account.Id,
            "RoleAssigned",
            $"Assigned {request.RoleName} rights to {person.FullName} ({e164})",
            actor));
        await db.SaveChangesAsync(ct);

        if (request.SendSmsNotification && smsGateway != null)
        {
            var loginUrl = $"{(request.SiteOriginUrl ?? "https://majiledger.spacekc.com").TrimEnd('/')}/login";
            await smsGateway.SendSmsAsync(digits, $"MajiLedger: You were granted '{request.RoleName}' access to {prop.Name}. Sign in via SMS at {loginUrl}.", ct);
        }

        return new AssignedRoleMatrixDto(
            role.Id, prop.Id, prop.Name, person.Id, person.FullName, person.PhoneNumber,
            role.RoleName, role.RoleType, role.TemplateKey, role.Status,
            PermissionEngine.DeserializeMatrix(role.PermissionMatrixJson), role.CreatedAt);
    }
}

public class RevokePropertyRoleHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<RevokePropertyRoleCommand, Unit>
{
    public async Task<Unit> Handle(RevokePropertyRoleCommand request, CancellationToken ct)
    {
        var role = await db.PropertyRoles
            .Include(r => r.Person)
            .FirstOrDefaultAsync(r => r.Id == request.RoleId, ct)
            ?? throw new NotFoundException(nameof(PropertyRole), request.RoleId);

        await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, role.PropertyId, ct);
        await PermissionMatrixEvaluator.EnsureAreaLevelAsync(db, currentUser, role.PropertyId, "TeamPermissions", PermissionAccessLevel.Approve, ct);

        var actor = currentUser.UserId ?? "Manager";
        role.Revoke(actor);

        if (role.ApplicationUserId.HasValue)
        {
            var grants = await db.PropertyAccesses
                .Where(pa => pa.ApplicationUserId == role.ApplicationUserId.Value && pa.PropertyId == role.PropertyId && pa.RevokedAt == null)
                .ToListAsync(ct);
            foreach (var g in grants) g.Revoke();
        }

        db.PropertyActivities.Add(PropertyActivity.Log(
            role.PropertyId,
            role.AccountId,
            "RoleRevoked",
            $"Revoked '{role.RoleName}' access from {role.Person.FullName}",
            actor));

        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class SubmitApprovalRequestHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<SubmitApprovalRequestCommand, ApprovalRequestItemDto>
{
    public async Task<ApprovalRequestItemDto> Handle(SubmitApprovalRequestCommand request, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var account = await SetupAccessHelper.EnsureAccountForPropertyAsync(db, prop, currentUser, ct)
            ?? throw new ValidationException("Property Account not found.");

        Guid.TryParse(currentUser.UserId, out var userGuid);
        var user = userGuid != Guid.Empty ? await db.ApplicationUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userGuid, ct) : null;
        var requesterName = user?.FullName ?? currentUser.Email ?? "Team member";

        var item = ApprovalRequest.Create(
            account.Id,
            prop.Id,
            request.RightsArea,
            request.ActionType,
            request.Title,
            requesterName,
            userGuid == Guid.Empty ? null : userGuid,
            user?.PersonId,
            request.SummaryText,
            request.PayloadJson,
            requesterName);

        db.ApprovalRequests.Add(item);
        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id,
            account.Id,
            "ApprovalRequested",
            $"Approval requested: {item.Title} ({item.RightsArea})",
            requesterName));

        await db.SaveChangesAsync(ct);

        return new ApprovalRequestItemDto(
            item.Id, item.PropertyId, item.RightsArea, item.ActionType, item.Title, item.SummaryText,
            item.RequestedByName, item.Status, item.ReviewedByName, item.ReviewedAtUtc, item.ReviewNotes, item.CreatedAt);
    }
}

public class ProcessApprovalRequestHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<ProcessApprovalRequestCommand, ApprovalRequestItemDto>
{
    public async Task<ApprovalRequestItemDto> Handle(ProcessApprovalRequestCommand request, CancellationToken ct)
    {
        var item = await db.ApprovalRequests
            .FirstOrDefaultAsync(a => a.Id == request.RequestId, ct)
            ?? throw new NotFoundException(nameof(ApprovalRequest), request.RequestId);

        if (item.Status != ApprovalRequestStatus.Pending)
            throw new ValidationException("Approval request has already been processed.");

        await PermissionMatrixEvaluator.EnsureAreaLevelAsync(
            db, currentUser, item.PropertyId, item.RightsArea, PermissionAccessLevel.Approve, ct);

        Guid.TryParse(currentUser.UserId, out var reviewerId);
        var reviewer = reviewerId != Guid.Empty
            ? await db.ApplicationUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == reviewerId, ct)
            : null;
        var reviewerName = reviewer?.FullName ?? currentUser.Email ?? "Approver";

        if (request.Approve)
            item.Approve(reviewerId == Guid.Empty ? null : reviewerId, reviewerName, request.Notes);
        else
            item.Reject(reviewerId == Guid.Empty ? null : reviewerId, reviewerName, request.Notes);

        db.PropertyActivities.Add(PropertyActivity.Log(
            item.PropertyId,
            item.AccountId,
            request.Approve ? "ApprovalGranted" : "ApprovalRejected",
            $"{(request.Approve ? "Approved" : "Rejected")}: {item.Title}",
            reviewerName,
            request.Notes));

        await db.SaveChangesAsync(ct);

        return new ApprovalRequestItemDto(
            item.Id, item.PropertyId, item.RightsArea, item.ActionType, item.Title, item.SummaryText,
            item.RequestedByName, item.Status, item.ReviewedByName, item.ReviewedAtUtc, item.ReviewNotes, item.CreatedAt);
    }
}
