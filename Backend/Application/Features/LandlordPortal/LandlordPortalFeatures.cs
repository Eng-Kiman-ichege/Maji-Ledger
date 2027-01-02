using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.LandlordPortal;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record LandlordPortalPropertyKpi(
    int TotalProperties,
    int ActiveProperties,
    int TotalBuildings,
    int TotalApartments,
    int OccupiedApartments,
    int VacantApartments,
    decimal OccupancyRate);

public record LandlordPortalRentKpi(
    decimal MonthlyExpectedRent,
    decimal MonthlyCollected,
    decimal MonthlyOutstanding,
    int ActiveTenancies,
    int TenantsWithArrears,
    decimal TotalArrears);

public record LandlordPortalWaterKpi(
    decimal WaterRevenue,
    decimal UnitsPurchased,
    int ActiveMeters,
    int PendingTokens);

public record LandlordPortalMaintenanceKpi(
    int OpenRequests,
    int InProgressRequests,
    int CompletedThisPeriod,
    int CriticalRequests);

public record LandlordPortalDashboardDto(
    string OwnerName,
    LandlordPortalPropertyKpi PropertyStats,
    LandlordPortalRentKpi RentStats,
    LandlordPortalWaterKpi WaterStats,
    LandlordPortalMaintenanceKpi MaintenanceStats,
    int UnreadNotifications);

public record LandlordPortalPropertyDto(
    Guid Id,
    string Name,
    string? Address,
    string? Town,
    string? County,
    PropertyType Type,
    bool IsActive,
    int BuildingCount,
    int ApartmentCount,
    int OccupiedUnits,
    int VacantUnits,
    int ActiveTenancies,
    decimal MonthlyExpectedRent,
    decimal WaterRevenue,
    int ActiveMeters);

public record LandlordPortalPropertyDetailDto(
    Guid Id,
    string Name,
    string? Description,
    string? Address,
    string? Town,
    string? County,
    PropertyType Type,
    bool IsActive,
    int BuildingCount,
    int ApartmentCount,
    int OccupiedUnits,
    int VacantUnits,
    int ActiveTenancies,
    decimal MonthlyExpectedRent,
    decimal MonthlyRentCollected,
    decimal MonthlyRentOutstanding,
    decimal WaterRevenue,
    int OpenMaintenanceRequests);

public record LandlordStatementLineDto(
    string Period,
    decimal ExpectedRent,
    decimal CollectedRent,
    decimal OutstandingRent,
    decimal WaterRevenue,
    decimal MaintenanceCost,
    decimal NetIncome);

public record LandlordStatementDto(
    Guid? PropertyId,
    string? PropertyName,
    DateTime From,
    DateTime To,
    decimal TotalExpectedRent,
    decimal TotalCollectedRent,
    decimal TotalOutstandingRent,
    decimal TotalWaterRevenue,
    decimal TotalMaintenanceCost,
    decimal NetIncome,
    List<LandlordStatementLineDto> MonthlyBreakdown);

// ── Queries ───────────────────────────────────────────────────────────────────

public record GetLandlordPortalDashboardQuery(
    Guid? PropertyId = null,
    DateTime? From = null,
    DateTime? To = null) : IRequest<LandlordPortalDashboardDto>;

internal static class LandlordScopeHelper
{
    public static async Task<HashSet<Guid>?> GetAllowedPropertyIdsAsync(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        CancellationToken ct)
    {
        if (currentUser.IsInRole("Admin") || currentUser.IsInRole("PlatformAdmin"))
            return null;

        var allowed = new HashSet<Guid>(currentUser.AuthorizedPropertyIds);

        if (currentUser.OwnerId.HasValue)
        {
            var owned = await db.PropertyOwnerships
                .AsNoTracking()
                .Where(po => po.OwnerId == currentUser.OwnerId.Value && po.EffectiveTo == null)
                .Select(po => po.PropertyId)
                .ToListAsync(ct);

            foreach (var id in owned)
                allowed.Add(id);
        }

        if (Guid.TryParse(currentUser.UserId, out var userGuid))
        {
            var accesses = await db.PropertyAccesses
                .AsNoTracking()
                .Where(pa => pa.ApplicationUserId == userGuid && pa.RevokedAt == null)
                .Select(pa => pa.PropertyId)
                .ToListAsync(ct);

            foreach (var id in accesses)
                allowed.Add(id);

            var roleProps = await db.PropertyRoles
                .AsNoTracking()
                .Where(pr => pr.ApplicationUserId == userGuid && pr.Status == PropertyRoleStatus.Active)
                .Select(pr => pr.PropertyId)
                .ToListAsync(ct);

            foreach (var id in roleProps)
                allowed.Add(id);
        }

        return allowed;
    }
}

public class GetLandlordPortalDashboardHandler : IRequestHandler<GetLandlordPortalDashboardQuery, LandlordPortalDashboardDto>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public GetLandlordPortalDashboardHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<LandlordPortalDashboardDto> Handle(GetLandlordPortalDashboardQuery req, CancellationToken ct)
    {
        var from = req.From ?? new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
        var to = req.To ?? DateTime.UtcNow;

        var ownerName = "Landlord";
        if (_currentUser.OwnerId.HasValue)
        {
            var ownerNameVal = await _db.Owners
                .AsNoTracking()
                .Where(o => o.Id == _currentUser.OwnerId.Value)
                .Select(o => o.FullName)
                .FirstOrDefaultAsync(ct);
            if (!string.IsNullOrWhiteSpace(ownerNameVal)) ownerName = ownerNameVal;
        }

        var allowedIds = await LandlordScopeHelper.GetAllowedPropertyIdsAsync(_db, _currentUser, ct);
        if (req.PropertyId.HasValue && allowedIds != null && !allowedIds.Contains(req.PropertyId.Value))
            throw new ForbiddenException();

        var propertiesQuery = _db.Properties.AsNoTracking().AsQueryable();
        if (allowedIds != null)
            propertiesQuery = propertiesQuery.Where(p => allowedIds.Contains(p.Id));
        if (req.PropertyId.HasValue)
            propertiesQuery = propertiesQuery.Where(p => p.Id == req.PropertyId.Value);

        var properties = await propertiesQuery
            .Select(p => new
            {
                p.Id,
                p.IsActive,
                BuildingCount = p.Buildings.Count(b => !b.IsDeleted),
                ApartmentIds = p.Buildings
                    .Where(b => !b.IsDeleted)
                    .SelectMany(b => b.Apartments.Where(a => !a.IsDeleted).Select(a => a.Id))
                    .ToList()
            })
            .ToListAsync(ct);

        var propertyIds = properties.Select(p => p.Id).ToList();
        var apartmentIds = properties.SelectMany(p => p.ApartmentIds).Distinct().ToList();

        // ── Property & Rent KPIs ──
        var activeTenancies = await _db.Tenancies
            .AsNoTracking()
            .Where(t => apartmentIds.Contains(t.ApartmentId) && t.Status == TenancyStatus.Active)
            .Select(t => new { t.Id, t.ApartmentId, t.MonthlyRent })
            .ToListAsync(ct);

        var activeTenancyIds = activeTenancies.Select(t => t.Id).ToList();
        var occupiedApartmentCount = activeTenancies.Select(t => t.ApartmentId).Distinct().Count();

        var propertyKpi = new LandlordPortalPropertyKpi(
            properties.Count,
            properties.Count(p => p.IsActive),
            properties.Sum(p => p.BuildingCount),
            apartmentIds.Count,
            occupiedApartmentCount,
            Math.Max(0, apartmentIds.Count - occupiedApartmentCount),
            apartmentIds.Count > 0 ? Math.Round((decimal)occupiedApartmentCount / apartmentIds.Count * 100, 1) : 0);

        var monthlyExpected = activeTenancies.Sum(t => t.MonthlyRent);

        var periodCharges = await _db.RentCharges
            .AsNoTracking()
            .Where(rc => activeTenancyIds.Contains(rc.TenancyId)
                && rc.BillingDate >= from && rc.BillingDate <= to)
            .Select(rc => new { rc.Amount, rc.AmountPaid })
            .ToListAsync(ct);

        var monthlyCollected = periodCharges.Sum(rc => rc.AmountPaid);
        var monthlyOutstanding = periodCharges.Sum(rc => Math.Max(0m, rc.Amount - rc.AmountPaid));

        var arrearsCharges = await _db.RentCharges
            .AsNoTracking()
            .Where(rc => activeTenancyIds.Contains(rc.TenancyId)
                && (rc.Status == RentChargeStatus.Overdue || rc.Status == RentChargeStatus.PartiallyPaid))
            .Select(rc => new { rc.TenantId, rc.Amount, rc.AmountPaid })
            .ToListAsync(ct);

        var tenantsWithArrears = arrearsCharges.Select(rc => rc.TenantId).Distinct().Count();
        var totalArrears = arrearsCharges.Sum(rc => Math.Max(0m, rc.Amount - rc.AmountPaid));

        var rentKpi = new LandlordPortalRentKpi(
            monthlyExpected, monthlyCollected, monthlyOutstanding,
            activeTenancies.Count, tenantsWithArrears, totalArrears);

        // ── Water KPIs (Transactions + direct STS Token Logs) ──
        var meterIds = await _db.MeterAssignments
            .AsNoTracking()
            .Where(ma => apartmentIds.Contains(ma.ApartmentId) && ma.UnassignedAt == null)
            .Select(ma => ma.MeterId)
            .Distinct()
            .ToListAsync(ct);

        var waterTxs = await _db.WaterTransactions
            .AsNoTracking()
            .Where(wt => ((wt.PropertyId.HasValue && propertyIds.Contains(wt.PropertyId.Value)) || (wt.UnitId.HasValue && apartmentIds.Contains(wt.UnitId.Value)))
                && wt.PaymentStatus != WaterTransactionPaymentStatus.Failed
                && wt.PaymentStatus != WaterTransactionPaymentStatus.Reversed
                && wt.TransactionDate >= from && wt.TransactionDate <= to)
            .Select(wt => new { wt.Amount, wt.UnitsPurchased })
            .ToListAsync(ct);

        var directStsLogs = await _db.StsTokenLogs
            .AsNoTracking()
            .Where(l => l.WaterTransactionId == null
                && l.Status != "Failed"
                && l.PropertyId != null && propertyIds.Contains(l.PropertyId.Value)
                && l.IssuedAt >= from && l.IssuedAt <= to)
            .Select(l => new { l.Amount, l.UnitsCalculated })
            .ToListAsync(ct);

        var waterRevenue = waterTxs.Sum(wt => wt.Amount) + directStsLogs.Sum(l => l.Amount);
        var unitsPurchased = waterTxs.Sum(wt => wt.UnitsPurchased) + directStsLogs.Sum(l => l.UnitsCalculated);

        var pendingTokens = await _db.WaterPurchases
            .AsNoTracking()
            .Where(wp => meterIds.Contains(wp.MeterId) && wp.Status == WaterPurchaseStatus.Pending)
            .CountAsync(ct);

        var waterKpi = new LandlordPortalWaterKpi(waterRevenue, unitsPurchased, meterIds.Count, pendingTokens);

        // ── Maintenance KPIs (single grouped aggregation) ──
        var maintenanceItems = await _db.MaintenanceRequests
            .AsNoTracking()
            .Where(m => propertyIds.Contains(m.PropertyId))
            .Select(m => new { m.Status, m.Priority, m.CompletedAt })
            .ToListAsync(ct);

        var openRequests = maintenanceItems.Count(m =>
            m.Status == MaintenanceStatus.Submitted || m.Status == MaintenanceStatus.Acknowledged);
        var inProgress = maintenanceItems.Count(m => m.Status == MaintenanceStatus.InProgress);
        var completedThisPeriod = maintenanceItems.Count(m =>
            m.Status == MaintenanceStatus.Completed && m.CompletedAt >= from && m.CompletedAt <= to);
        var critical = maintenanceItems.Count(m =>
            m.Priority == MaintenancePriority.Critical
            && m.Status != MaintenanceStatus.Completed
            && m.Status != MaintenanceStatus.Cancelled);

        var maintenanceKpi = new LandlordPortalMaintenanceKpi(openRequests, inProgress, completedThisPeriod, critical);

        // ── Notifications ──
        var unreadCount = 0;
        if (Guid.TryParse(_currentUser.UserId, out var userGuid))
        {
            unreadCount = await _db.AppNotifications
                .AsNoTracking()
                .CountAsync(n => n.UserId == userGuid && !n.IsRead, ct);
        }

        return new LandlordPortalDashboardDto(
            ownerName, propertyKpi, rentKpi, waterKpi, maintenanceKpi, unreadCount);
    }
}

public record GetLandlordPortalPropertyListQuery : IRequest<List<LandlordPortalPropertyDto>>;

public class GetLandlordPortalPropertyListHandler : IRequestHandler<GetLandlordPortalPropertyListQuery, List<LandlordPortalPropertyDto>>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public GetLandlordPortalPropertyListHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<List<LandlordPortalPropertyDto>> Handle(GetLandlordPortalPropertyListQuery _, CancellationToken ct)
    {
        var from = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
        var to = DateTime.UtcNow;

        var allowedIds = await LandlordScopeHelper.GetAllowedPropertyIdsAsync(_db, _currentUser, ct);
        var propertiesQuery = _db.Properties.AsNoTracking().AsQueryable();
        if (allowedIds != null)
            propertiesQuery = propertiesQuery.Where(p => allowedIds.Contains(p.Id));

        var properties = await propertiesQuery
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.PhysicalAddress,
                p.Town,
                p.County,
                p.Type,
                p.IsActive,
                BuildingCount = p.Buildings.Count(b => !b.IsDeleted),
                ApartmentIds = p.Buildings
                    .Where(b => !b.IsDeleted)
                    .SelectMany(b => b.Apartments.Where(a => !a.IsDeleted).Select(a => a.Id))
                    .ToList()
            })
            .ToListAsync(ct);

        if (properties.Count == 0)
            return [];

        var propertyIds = properties.Select(p => p.Id).ToList();
        var allApartmentIds = properties.SelectMany(p => p.ApartmentIds).Distinct().ToList();

        // Map each apartmentId -> propertyId once for O(1) lookup
        var aptToProperty = new Dictionary<Guid, Guid>(allApartmentIds.Count);
        foreach (var prop in properties)
        {
            foreach (var aptId in prop.ApartmentIds)
                aptToProperty[aptId] = prop.Id;
        }

        var activeTenancies = await _db.Tenancies
            .AsNoTracking()
            .Where(t => allApartmentIds.Contains(t.ApartmentId) && t.Status == TenancyStatus.Active)
            .Select(t => new { t.ApartmentId, t.MonthlyRent })
            .ToListAsync(ct);

        var activeMeterAssignments = await _db.MeterAssignments
            .AsNoTracking()
            .Where(ma => allApartmentIds.Contains(ma.ApartmentId) && ma.UnassignedAt == null)
            .Select(ma => new { ma.ApartmentId, ma.MeterId })
            .ToListAsync(ct);

        var waterTransactions = await _db.WaterTransactions
            .AsNoTracking()
            .Where(wt => ((wt.PropertyId.HasValue && propertyIds.Contains(wt.PropertyId.Value)) || (wt.UnitId.HasValue && allApartmentIds.Contains(wt.UnitId.Value)))
                && wt.PaymentStatus != WaterTransactionPaymentStatus.Failed
                && wt.PaymentStatus != WaterTransactionPaymentStatus.Reversed
                && wt.TransactionDate >= from && wt.TransactionDate <= to)
            .Select(wt => new { wt.PropertyId, wt.UnitId, wt.Amount })
            .ToListAsync(ct);

        var directStsLogs = await _db.StsTokenLogs
            .AsNoTracking()
            .Where(l => l.WaterTransactionId == null
                && l.Status != "Failed"
                && l.PropertyId != null && propertyIds.Contains(l.PropertyId.Value)
                && l.IssuedAt >= from && l.IssuedAt <= to)
            .Select(l => new { l.PropertyId, l.Amount })
            .ToListAsync(ct);

        var tenanciesByProp = activeTenancies
            .Where(t => aptToProperty.ContainsKey(t.ApartmentId))
            .GroupBy(t => aptToProperty[t.ApartmentId])
            .ToDictionary(g => g.Key, g => g.ToList());

        var metersByProp = activeMeterAssignments
            .Where(ma => aptToProperty.ContainsKey(ma.ApartmentId))
            .GroupBy(ma => aptToProperty[ma.ApartmentId])
            .ToDictionary(g => g.Key, g => g.Select(x => x.MeterId).Distinct().Count());

        var waterRevByProp = waterTransactions
            .Select(wt => new
            {
                PropId = wt.PropertyId ?? (wt.UnitId.HasValue && aptToProperty.TryGetValue(wt.UnitId.Value, out var pid) ? pid : (Guid?)null),
                wt.Amount
            })
            .Where(x => x.PropId.HasValue)
            .GroupBy(x => x.PropId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));

        foreach (var logGroup in directStsLogs.Where(l => l.PropertyId.HasValue).GroupBy(l => l.PropertyId!.Value))
        {
            waterRevByProp[logGroup.Key] = waterRevByProp.GetValueOrDefault(logGroup.Key) + logGroup.Sum(x => x.Amount);
        }

        return properties.Select(prop =>
        {
            var propTenancies = tenanciesByProp.GetValueOrDefault(prop.Id) ?? [];
            var occupiedUnits = propTenancies.Select(t => t.ApartmentId).Distinct().Count();
            var monthlyExpected = propTenancies.Sum(t => t.MonthlyRent);
            var activeMeters = metersByProp.GetValueOrDefault(prop.Id);
            var waterRevenue = waterRevByProp.GetValueOrDefault(prop.Id);

            return new LandlordPortalPropertyDto(
                prop.Id, prop.Name, prop.PhysicalAddress, prop.Town, prop.County,
                prop.Type, prop.IsActive,
                prop.BuildingCount, prop.ApartmentIds.Count,
                occupiedUnits, Math.Max(0, prop.ApartmentIds.Count - occupiedUnits),
                propTenancies.Count, monthlyExpected,
                waterRevenue, activeMeters);
        }).ToList();
    }
}

public record GetLandlordPortalPropertyDetailQuery(Guid PropertyId) : IRequest<LandlordPortalPropertyDetailDto>;

public class GetLandlordPortalPropertyDetailHandler : IRequestHandler<GetLandlordPortalPropertyDetailQuery, LandlordPortalPropertyDetailDto>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public GetLandlordPortalPropertyDetailHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<LandlordPortalPropertyDetailDto> Handle(GetLandlordPortalPropertyDetailQuery req, CancellationToken ct)
    {
        var allowedIds = await LandlordScopeHelper.GetAllowedPropertyIdsAsync(_db, _currentUser, ct);
        if (allowedIds != null && !allowedIds.Contains(req.PropertyId))
            throw new ForbiddenException();

        var prop = await _db.Properties
            .AsNoTracking()
            .Where(p => p.Id == req.PropertyId)
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.Description,
                p.PhysicalAddress,
                p.Town,
                p.County,
                p.Type,
                p.IsActive,
                BuildingCount = p.Buildings.Count(b => !b.IsDeleted),
                ApartmentIds = p.Buildings
                    .Where(b => !b.IsDeleted)
                    .SelectMany(b => b.Apartments.Where(a => !a.IsDeleted).Select(a => a.Id))
                    .ToList()
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException(nameof(Domain.Entities.Property), req.PropertyId);

        var apartmentIds = prop.ApartmentIds;
        var from = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);

        var activeTenancies = await _db.Tenancies
            .AsNoTracking()
            .Where(t => apartmentIds.Contains(t.ApartmentId) && t.Status == TenancyStatus.Active)
            .Select(t => new { t.Id, t.ApartmentId, t.MonthlyRent })
            .ToListAsync(ct);

        var activeTenancyIds = activeTenancies.Select(t => t.Id).ToList();
        var occupiedUnits = activeTenancies.Select(t => t.ApartmentId).Distinct().Count();
        var monthlyExpected = activeTenancies.Sum(t => t.MonthlyRent);

        var rentCharges = await _db.RentCharges
            .AsNoTracking()
            .Where(rc => activeTenancyIds.Contains(rc.TenancyId) && rc.BillingDate >= from)
            .Select(rc => new { rc.Amount, rc.AmountPaid })
            .ToListAsync(ct);
        var monthlyCollected = rentCharges.Sum(rc => rc.AmountPaid);
        var monthlyOutstanding = rentCharges.Sum(rc => Math.Max(0m, rc.Amount - rc.AmountPaid));

        var txWaterRev = await _db.WaterTransactions
            .AsNoTracking()
            .Where(wt => ((wt.PropertyId == req.PropertyId) || (wt.UnitId.HasValue && apartmentIds.Contains(wt.UnitId.Value)))
                && wt.PaymentStatus != WaterTransactionPaymentStatus.Failed
                && wt.PaymentStatus != WaterTransactionPaymentStatus.Reversed
                && wt.TransactionDate >= from)
            .SumAsync(wt => wt.Amount, ct);

        var stsWaterRev = await _db.StsTokenLogs
            .AsNoTracking()
            .Where(l => l.WaterTransactionId == null
                && l.Status != "Failed"
                && l.PropertyId == req.PropertyId
                && l.IssuedAt >= from)
            .SumAsync(l => l.Amount, ct);

        var openMaintenance = await _db.MaintenanceRequests
            .AsNoTracking()
            .CountAsync(m => m.PropertyId == req.PropertyId
                && m.Status != MaintenanceStatus.Completed
                && m.Status != MaintenanceStatus.Cancelled, ct);

        return new LandlordPortalPropertyDetailDto(
            prop.Id, prop.Name, prop.Description, prop.PhysicalAddress, prop.Town, prop.County,
            prop.Type, prop.IsActive,
            prop.BuildingCount, apartmentIds.Count,
            occupiedUnits, Math.Max(0, apartmentIds.Count - occupiedUnits),
            activeTenancies.Count, monthlyExpected,
            monthlyCollected, monthlyOutstanding,
            txWaterRev + stsWaterRev, openMaintenance);
    }
}

public record GetLandlordStatementQuery(
    Guid? PropertyId,
    DateTime From,
    DateTime To) : IRequest<LandlordStatementDto>;

public class GetLandlordStatementHandler : IRequestHandler<GetLandlordStatementQuery, LandlordStatementDto>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public GetLandlordStatementHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<LandlordStatementDto> Handle(GetLandlordStatementQuery req, CancellationToken ct)
    {
        var allowedIds = await LandlordScopeHelper.GetAllowedPropertyIdsAsync(_db, _currentUser, ct);
        if (req.PropertyId.HasValue && allowedIds != null && !allowedIds.Contains(req.PropertyId.Value))
            throw new ForbiddenException();

        var propertiesQuery = _db.Properties.AsNoTracking().AsQueryable();
        if (allowedIds != null)
            propertiesQuery = propertiesQuery.Where(p => allowedIds.Contains(p.Id));
        if (req.PropertyId.HasValue)
            propertiesQuery = propertiesQuery.Where(p => p.Id == req.PropertyId.Value);

        var properties = await propertiesQuery
            .Select(p => new
            {
                p.Id,
                p.Name,
                ApartmentIds = p.Buildings
                    .Where(b => !b.IsDeleted)
                    .SelectMany(b => b.Apartments.Where(a => !a.IsDeleted).Select(a => a.Id))
                    .ToList()
            })
            .ToListAsync(ct);

        var propertyIds = properties.Select(p => p.Id).ToList();
        var apartmentIds = properties.SelectMany(p => p.ApartmentIds).Distinct().ToList();
        string? propertyName = properties.Count == 1 ? properties[0].Name : null;

        var tenancyIds = await _db.Tenancies
            .AsNoTracking()
            .Where(t => apartmentIds.Contains(t.ApartmentId))
            .Select(t => t.Id)
            .ToListAsync(ct);

        var rangeStart = new DateTime(req.From.Year, req.From.Month, 1);
        var lastMonthStart = new DateTime(req.To.Year, req.To.Month, 1);
        var rangeEnd = lastMonthStart.AddMonths(1).AddSeconds(-1);

        var rentCharges = await _db.RentCharges
            .AsNoTracking()
            .Where(rc => tenancyIds.Contains(rc.TenancyId)
                && rc.BillingDate >= rangeStart && rc.BillingDate <= rangeEnd)
            .Select(rc => new { rc.BillingDate, rc.Amount, rc.AmountPaid })
            .ToListAsync(ct);

        var waterTxs = await _db.WaterTransactions
            .AsNoTracking()
            .Where(wt => ((wt.PropertyId.HasValue && propertyIds.Contains(wt.PropertyId.Value)) || (wt.UnitId.HasValue && apartmentIds.Contains(wt.UnitId.Value)))
                && wt.PaymentStatus != WaterTransactionPaymentStatus.Failed
                && wt.PaymentStatus != WaterTransactionPaymentStatus.Reversed
                && wt.TransactionDate >= rangeStart && wt.TransactionDate <= rangeEnd)
            .Select(wt => new { wt.TransactionDate, wt.Amount })
            .ToListAsync(ct);

        var stsLogs = await _db.StsTokenLogs
            .AsNoTracking()
            .Where(l => l.WaterTransactionId == null
                && l.Status != "Failed"
                && l.PropertyId != null && propertyIds.Contains(l.PropertyId.Value)
                && l.IssuedAt >= rangeStart && l.IssuedAt <= rangeEnd)
            .Select(l => new { l.IssuedAt, l.Amount })
            .ToListAsync(ct);

        var maintenanceItems = await _db.MaintenanceRequests
            .AsNoTracking()
            .Where(m => propertyIds.Contains(m.PropertyId)
                && m.CompletedAt != null
                && m.CompletedAt >= rangeStart && m.CompletedAt <= rangeEnd)
            .Select(m => new { m.CompletedAt, ActualCost = m.ActualCost ?? 0m })
            .ToListAsync(ct);

        var rentByMonth = rentCharges
            .GroupBy(rc => (rc.BillingDate.Year, rc.BillingDate.Month))
            .ToDictionary(g => g.Key, g => g.ToList());

        var waterByMonth = new Dictionary<(int Year, int Month), decimal>();
        foreach (var wt in waterTxs)
        {
            var key = (wt.TransactionDate.Year, wt.TransactionDate.Month);
            waterByMonth[key] = waterByMonth.GetValueOrDefault(key) + wt.Amount;
        }
        foreach (var l in stsLogs)
        {
            var key = (l.IssuedAt.Year, l.IssuedAt.Month);
            waterByMonth[key] = waterByMonth.GetValueOrDefault(key) + l.Amount;
        }

        var maintByMonth = maintenanceItems
            .GroupBy(m => (m.CompletedAt!.Value.Year, m.CompletedAt.Value.Month))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.ActualCost));

        var lines = new List<LandlordStatementLineDto>();
        var cursor = rangeStart;
        while (cursor <= req.To)
        {
            var key = (cursor.Year, cursor.Month);
            var monthCharges = rentByMonth.GetValueOrDefault(key) ?? [];
            var expected = monthCharges.Sum(rc => rc.Amount);
            var collected = monthCharges.Sum(rc => rc.AmountPaid);
            var outstanding = monthCharges.Sum(rc => Math.Max(0m, rc.Amount - rc.AmountPaid));
            var waterRev = waterByMonth.GetValueOrDefault(key);
            var maintenanceCost = maintByMonth.GetValueOrDefault(key);

            lines.Add(new LandlordStatementLineDto(
                cursor.ToString("yyyy-MM"),
                expected, collected, outstanding,
                waterRev, maintenanceCost,
                collected + waterRev - maintenanceCost));

            cursor = cursor.AddMonths(1);
        }

        return new LandlordStatementDto(
            req.PropertyId, propertyName,
            req.From, req.To,
            lines.Sum(l => l.ExpectedRent),
            lines.Sum(l => l.CollectedRent),
            lines.Sum(l => l.OutstandingRent),
            lines.Sum(l => l.WaterRevenue),
            lines.Sum(l => l.MaintenanceCost),
            lines.Sum(l => l.NetIncome),
            lines);
    }
}
