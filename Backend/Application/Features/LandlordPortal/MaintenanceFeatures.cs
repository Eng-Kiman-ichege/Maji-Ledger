using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.LandlordPortal;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record MaintenanceRequestDto(
    Guid Id,
    Guid PropertyId,
    string PropertyName,
    Guid? BuildingId,
    string? BuildingName,
    Guid? ApartmentId,
    string? UnitNumber,
    Guid? TenancyId,
    Guid? TenantId,
    string? TenantName,
    MaintenanceCategory Category,
    MaintenancePriority Priority,
    MaintenanceStatus Status,
    string Title,
    string Description,
    string? AssignedTo,
    decimal? EstimatedCost,
    decimal? ActualCost,
    DateTime SubmittedAt,
    DateTime? AcknowledgedAt,
    DateTime? CompletedAt,
    string? CompletionNotes,
    string? CancelledReason,
    string CreatedBy,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string? CostTreatment = null,
    Guid? LinkedExpenseId = null,
    ManagementContractType ContractType = ManagementContractType.CollectionOnly);

public record CaretakerOptionDto(
    Guid RoleId,
    Guid PropertyId,
    string FullName,
    string PhoneNumberE164,
    string RoleName,
    PropertyRoleType RoleType);

public record GetPropertyCaretakersQuery(Guid? PropertyId = null) : IRequest<List<CaretakerOptionDto>>;

// ── Queries ───────────────────────────────────────────────────────────────────

public record GetMaintenanceRequestsQuery(
    Guid? PropertyId,
    Guid? ApartmentId,
    MaintenanceStatus? Status,
    MaintenancePriority? Priority,
    MaintenanceCategory? Category,
    int Page = 1,
    int PageSize = 20) : IRequest<List<MaintenanceRequestDto>>;

public class GetMaintenanceRequestsHandler : IRequestHandler<GetMaintenanceRequestsQuery, List<MaintenanceRequestDto>>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public GetMaintenanceRequestsHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<List<MaintenanceRequestDto>> Handle(GetMaintenanceRequestsQuery req, CancellationToken ct)
    {
        var query = _db.MaintenanceRequests
            .Include(m => m.Property)
            .Include(m => m.Building)
            .Include(m => m.Apartment)
            .Include(m => m.Tenant)
            .AsQueryable();

        // Scope to authorized properties (Admin sees all; Owners/Managers/Staff use live PropertyRole/Access/Ownership graph)
        if (!_currentUser.IsInRole("Admin") && !_currentUser.IsInRole("PlatformAdmin"))
        {
            var authorizedIds = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(_db, _currentUser, ct);
            query = query.Where(m => authorizedIds.Contains(m.PropertyId));
        }

        if (req.PropertyId.HasValue)
            query = query.Where(m => m.PropertyId == req.PropertyId.Value);

        if (req.ApartmentId.HasValue)
            query = query.Where(m => m.ApartmentId == req.ApartmentId.Value);

        if (req.Status.HasValue)
            query = query.Where(m => m.Status == req.Status.Value);

        if (req.Priority.HasValue)
            query = query.Where(m => m.Priority == req.Priority.Value);

        if (req.Category.HasValue)
            query = query.Where(m => m.Category == req.Category.Value);

        var items = await query
            .OrderByDescending(m => m.CreatedAt)
            .Skip((req.Page - 1) * req.PageSize)
            .Take(req.PageSize)
            .ToListAsync(ct);

        var propIds = items.Select(m => m.PropertyId).Distinct().ToList();
        var contracts = await _db.ManagementContracts.AsNoTracking()
            .Where(c => propIds.Contains(c.PropertyId) && c.IsActive)
            .ToDictionaryAsync(c => c.PropertyId, c => c.ContractType, ct);

        return items.Select(m =>
        {
            var contractType = contracts.GetValueOrDefault(m.PropertyId, ManagementContractType.CollectionOnly);
            var treatment = m.CostTreatment ?? (contractType == ManagementContractType.FullControl ? "Expense" : "PassedToOwner");
            return new MaintenanceRequestDto(
                m.Id,
                m.PropertyId,
                m.Property.Name,
                m.BuildingId,
                m.Building != null ? m.Building.Name : null,
                m.ApartmentId,
                m.Apartment != null ? m.Apartment.UnitNumber : null,
                m.TenancyId,
                m.TenantId,
                m.Tenant != null ? m.Tenant.FirstName + " " + m.Tenant.LastName : null,
                m.Category,
                m.Priority,
                m.Status,
                m.Title,
                m.Description,
                m.AssignedTo,
                m.EstimatedCost,
                m.ActualCost,
                m.SubmittedAt,
                m.AcknowledgedAt,
                m.CompletedAt,
                m.CompletionNotes,
                m.CancelledReason,
                m.CreatedBy,
                m.CreatedAt,
                m.UpdatedAt,
                treatment,
                m.LinkedExpenseId,
                contractType);
        }).ToList();
    }
}

public record GetMaintenanceRequestByIdQuery(Guid Id) : IRequest<MaintenanceRequestDto>;

public class GetMaintenanceRequestByIdHandler : IRequestHandler<GetMaintenanceRequestByIdQuery, MaintenanceRequestDto>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public GetMaintenanceRequestByIdHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<MaintenanceRequestDto> Handle(GetMaintenanceRequestByIdQuery req, CancellationToken ct)
    {
        var m = await _db.MaintenanceRequests
            .Include(x => x.Property)
            .Include(x => x.Building)
            .Include(x => x.Apartment)
            .Include(x => x.Tenant)
            .FirstOrDefaultAsync(x => x.Id == req.Id, ct)
            ?? throw new NotFoundException(nameof(MaintenanceRequest), req.Id);

        if (!_currentUser.IsInRole("Admin") && !_currentUser.HasPropertyAccess(m.PropertyId))
        {
            var accessible = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(_db, _currentUser, ct);
            if (!accessible.Contains(m.PropertyId))
                throw new ForbiddenException();
        }

        var contract = await _db.ManagementContracts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.PropertyId == m.PropertyId && c.IsActive, ct);
        var contractType = contract?.ContractType ?? ManagementContractType.CollectionOnly;
        var treatment = m.CostTreatment ?? (contractType == ManagementContractType.FullControl ? "Expense" : "PassedToOwner");

        return new MaintenanceRequestDto(
            m.Id, m.PropertyId, m.Property.Name,
            m.BuildingId, m.Building?.Name,
            m.ApartmentId, m.Apartment?.UnitNumber,
            m.TenancyId, m.TenantId,
            m.Tenant != null ? m.Tenant.FirstName + " " + m.Tenant.LastName : null,
            m.Category, m.Priority, m.Status,
            m.Title, m.Description, m.AssignedTo,
            m.EstimatedCost, m.ActualCost,
            m.SubmittedAt, m.AcknowledgedAt, m.CompletedAt,
            m.CompletionNotes, m.CancelledReason,
            m.CreatedBy, m.CreatedAt, m.UpdatedAt,
            treatment, m.LinkedExpenseId, contractType);
    }
}

// ── Commands ──────────────────────────────────────────────────────────────────

public record CreateMaintenanceRequestCommand(
    Guid PropertyId,
    Guid? BuildingId,
    Guid? ApartmentId,
    Guid? TenancyId,
    Guid? TenantId,
    MaintenanceCategory Category,
    MaintenancePriority Priority,
    string Title,
    string Description,
    decimal? EstimatedCost) : IRequest<Guid>;

public class CreateMaintenanceRequestHandler : IRequestHandler<CreateMaintenanceRequestCommand, Guid>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public CreateMaintenanceRequestHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<Guid> Handle(CreateMaintenanceRequestCommand cmd, CancellationToken ct)
    {
        if (!_currentUser.IsInRole("Admin") && !_currentUser.HasPropertyAccess(cmd.PropertyId))
        {
            var accessible = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(_db, _currentUser, ct);
            if (!accessible.Contains(cmd.PropertyId))
                throw new ForbiddenException();
        }

        var propertyExists = await _db.Properties.AnyAsync(p => p.Id == cmd.PropertyId, ct);
        if (!propertyExists) throw new NotFoundException(nameof(Property), cmd.PropertyId);

        var request = MaintenanceRequest.Create(
            cmd.PropertyId,
            cmd.Category,
            cmd.Priority,
            cmd.Title,
            cmd.Description,
            _currentUser.UserId ?? "system",
            cmd.BuildingId,
            cmd.ApartmentId,
            cmd.TenancyId,
            cmd.TenantId,
            cmd.EstimatedCost);

        _db.MaintenanceRequests.Add(request);
        await _db.SaveChangesAsync(ct);
        return request.Id;
    }
}

public record AcknowledgeMaintenanceCommand(Guid Id, string? AssignedTo) : IRequest;

public class AcknowledgeMaintenanceHandler : IRequestHandler<AcknowledgeMaintenanceCommand>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public AcknowledgeMaintenanceHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task Handle(AcknowledgeMaintenanceCommand cmd, CancellationToken ct)
    {
        var req = await _db.MaintenanceRequests.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct)
            ?? throw new NotFoundException(nameof(MaintenanceRequest), cmd.Id);

        if (!_currentUser.IsInRole("Admin") && !_currentUser.HasPropertyAccess(req.PropertyId))
        {
            var accessible = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(_db, _currentUser, ct);
            if (!accessible.Contains(req.PropertyId))
                throw new ForbiddenException();
        }

        req.Acknowledge(cmd.AssignedTo);
        await _db.SaveChangesAsync(ct);
    }
}

public record UpdateMaintenanceStatusCommand(
    Guid Id,
    MaintenanceStatus Status,
    string? Notes,
    decimal? ActualCost,
    string? AssignedTo) : IRequest;

public class UpdateMaintenanceStatusHandler : IRequestHandler<UpdateMaintenanceStatusCommand>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public UpdateMaintenanceStatusHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task Handle(UpdateMaintenanceStatusCommand cmd, CancellationToken ct)
    {
        var req = await _db.MaintenanceRequests
            .Include(x => x.Property)
            .FirstOrDefaultAsync(x => x.Id == cmd.Id, ct)
            ?? throw new NotFoundException(nameof(MaintenanceRequest), cmd.Id);

        if (!_currentUser.IsInRole("Admin") && !_currentUser.HasPropertyAccess(req.PropertyId))
        {
            var accessible = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(_db, _currentUser, ct);
            if (!accessible.Contains(req.PropertyId))
                throw new ForbiddenException();
        }

        req.UpdateStatus(cmd.Status, cmd.Notes, cmd.ActualCost, cmd.AssignedTo);

        // Route repair costs according to management contract:
        // - FullControl: costs automatically become a PropertyExpense (above contract limit waits for owner approval)
        // - CollectionOnly: costs are marked PassedToOwner and never held/deducted by manager
        if (cmd.ActualCost.HasValue && cmd.ActualCost.Value > 0m)
        {
            var contract = await _db.ManagementContracts.AsNoTracking()
                .FirstOrDefaultAsync(c => c.PropertyId == req.PropertyId && c.IsActive, ct);
            var contractType = contract?.ContractType ?? ManagementContractType.CollectionOnly;
            var actorId = _currentUser.UserId ?? "system";
            var actorName = _currentUser.Email ?? actorId;

            if (contractType == ManagementContractType.FullControl && contract != null)
            {
                if (!req.LinkedExpenseId.HasValue)
                {
                    var isCaretaker = _currentUser.IsInRole("Staff");
                    var isOwnerOrAdmin = _currentUser.IsInRole("Admin") || _currentUser.IsInRole("Owner");
                    var requiresApproval = isCaretaker || (!isOwnerOrAdmin && cmd.ActualCost.Value > contract.ExpenseApprovalLimitKes);
                    var roleLabel = _currentUser.Role ?? "Manager";

                    var expense = PropertyExpense.Create(
                        req.PropertyId,
                        req.ApartmentId,
                        req.Id,
                        req.Category.ToString(),
                        $"Repair: {req.Title}",
                        cmd.ActualCost.Value,
                        DateTime.UtcNow,
                        null,
                        null,
                        actorId,
                        actorName,
                        roleLabel,
                        requiresApproval);

                    _db.PropertyExpenses.Add(expense);

                    if (requiresApproval)
                    {
                        var uid = Guid.TryParse(_currentUser.UserId, out var g) ? g : Guid.Empty;
                        _db.ApprovalRequests.Add(ApprovalRequest.Create(
                            req.Property.AccountId ?? Guid.Empty,
                            req.PropertyId,
                            rightsArea: "Expenses",
                            actionType: "ApprovePropertyExpense",
                            title: $"Approve repair expense KES {cmd.ActualCost.Value:N0}: {req.Title}",
                            requestedByName: actorName,
                            requestedByUserId: uid,
                            summaryText: $"Repair in {req.Property.Name} ({req.Category}) exceeded contract cap or submitted by caretaker.",
                            payloadJson: $"{{\"expenseId\":\"{expense.Id}\",\"maintenanceRequestId\":\"{req.Id}\"}}",
                            createdBy: actorName));
                    }

                    req.LinkExpense(expense.Id);
                    _db.PropertyActivities.Add(PropertyActivity.Log(
                        req.PropertyId, req.Property.AccountId, "RepairCostToExpense",
                        $"Repair '{req.Title}' cost KES {cmd.ActualCost.Value:N0} converted to Property Expense ({expense.Status})",
                        actorName));
                }
            }
            else
            {
                req.MarkCostPassedToOwner();
                _db.PropertyActivities.Add(PropertyActivity.Log(
                    req.PropertyId, req.Property.AccountId, "RepairCostPassedToOwner",
                    $"Repair '{req.Title}' cost KES {cmd.ActualCost.Value:N0} passed directly to owner (Collection Only contract)",
                    actorName));
            }
        }

        await _db.SaveChangesAsync(ct);
    }
}

public record CancelMaintenanceRequestCommand(Guid Id, string Reason) : IRequest;

public class CancelMaintenanceRequestHandler : IRequestHandler<CancelMaintenanceRequestCommand>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public CancelMaintenanceRequestHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task Handle(CancelMaintenanceRequestCommand cmd, CancellationToken ct)
    {
        var req = await _db.MaintenanceRequests.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct)
            ?? throw new NotFoundException(nameof(MaintenanceRequest), cmd.Id);

        if (!_currentUser.IsInRole("Admin") && !_currentUser.HasPropertyAccess(req.PropertyId))
        {
            var accessible = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(_db, _currentUser, ct);
            if (!accessible.Contains(req.PropertyId))
                throw new ForbiddenException();
        }

        req.Cancel(cmd.Reason);
        await _db.SaveChangesAsync(ct);
    }
}

public class GetPropertyCaretakersHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetPropertyCaretakersQuery, List<CaretakerOptionDto>>
{
    public async Task<List<CaretakerOptionDto>> Handle(GetPropertyCaretakersQuery request, CancellationToken ct)
    {
        var accessible = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
        if (request.PropertyId.HasValue)
        {
            if (!currentUser.IsInRole("Admin") && !currentUser.IsInRole("PlatformAdmin") && !accessible.Contains(request.PropertyId.Value))
                throw new ForbiddenException("You do not have access to this property.");
            accessible = [request.PropertyId.Value];
        }

        return await db.PropertyRoles.AsNoTracking()
            .Include(r => r.Person)
            .Where(r => accessible.Contains(r.PropertyId) &&
                        r.Status != PropertyRoleStatus.Revoked &&
                        (r.RoleType == PropertyRoleType.Caretaker ||
                         r.RoleType == PropertyRoleType.PropertyManager ||
                         r.RoleType == PropertyRoleType.Agency))
            .OrderBy(r => r.RoleType)
            .ThenBy(r => r.Person.FullName)
            .Select(r => new CaretakerOptionDto(
                r.Id, r.PropertyId, r.Person.FullName, r.Person.PhoneNumber, r.RoleName, r.RoleType))
            .ToListAsync(ct);
    }
}
