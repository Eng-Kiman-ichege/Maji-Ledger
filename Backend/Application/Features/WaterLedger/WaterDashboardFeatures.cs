using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.WaterLedger;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record WaterDashboardDto(
    decimal TotalRevenue,
    decimal TotalUnitsSold,
    decimal TotalConsumption,
    int TotalMeters,
    int ActiveMeters,
    int FailedPayments,
    int PendingTokens,
    List<WaterTransactionDto> RecentPurchases,
    List<PropertyWaterSummaryDto> PropertyBreakdowns);

public record PropertyWaterSummaryDto(
    Guid PropertyId,
    string PropertyName,
    int MeterCount,
    decimal Revenue,
    decimal UnitsSold,
    decimal Consumption);

// ── Queries ───────────────────────────────────────────────────────────────────

public record GetWaterDashboardQuery(Guid? PropertyId = null) : IRequest<WaterDashboardDto>;

// ── Handlers ──────────────────────────────────────────────────────────────────

public class GetWaterDashboardQueryHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetWaterDashboardQuery, WaterDashboardDto>
{
    public async Task<WaterDashboardDto> Handle(GetWaterDashboardQuery request, CancellationToken ct)
    {
        var metersQuery = db.Meters
            .Include(m => m.CurrentApartment).ThenInclude(a => a != null ? a.Building : null).ThenInclude(b => b != null ? b.Property : null)
            .AsNoTracking();

        var transactionsQuery = db.WaterTransactions
            .Include(t => t.Property)
            .Include(t => t.Unit)
            .Include(t => t.WaterMeter)
            .Include(t => t.Tenant)
            .AsNoTracking();

        var readingsQuery = db.WaterReadings
            .Include(r => r.WaterMeter).ThenInclude(m => m.CurrentApartment).ThenInclude(a => a != null ? a.Building : null)
            .AsNoTracking();

        var stsLogsQuery = db.StsTokenLogs
            .AsNoTracking()
            .Where(l => l.WaterTransactionId == null && l.Status != "Failed" && l.Amount > 0);

        if (request.PropertyId.HasValue)
        {
            if (!currentUser.HasPropertyAccess(request.PropertyId.Value))
                throw new ForbiddenException("You do not have access to this property's water dashboard.");

            metersQuery = metersQuery.Where(m => m.CurrentApartment != null && m.CurrentApartment.Building.PropertyId == request.PropertyId.Value);
            transactionsQuery = transactionsQuery.Where(t => t.PropertyId == request.PropertyId.Value);
            readingsQuery = readingsQuery.Where(r => r.WaterMeter.CurrentApartment != null && r.WaterMeter.CurrentApartment.Building.PropertyId == request.PropertyId.Value);
            stsLogsQuery = stsLogsQuery.Where(l => l.PropertyId == request.PropertyId.Value);
        }
        else if (currentUser.Role == "Owner")
        {
            var allowed = currentUser.AuthorizedPropertyIds;
            metersQuery = metersQuery.Where(m => m.CurrentApartment != null && allowed.Contains(m.CurrentApartment.Building.PropertyId));
            transactionsQuery = transactionsQuery.Where(t => t.PropertyId.HasValue && allowed.Contains(t.PropertyId.Value));
            readingsQuery = readingsQuery.Where(r => r.WaterMeter.CurrentApartment != null && allowed.Contains(r.WaterMeter.CurrentApartment.Building.PropertyId));
            stsLogsQuery = stsLogsQuery.Where(l => l.PropertyId.HasValue && allowed.Contains(l.PropertyId.Value));
        }

        var meters = await metersQuery.ToListAsync(ct);
        var totalMeters = meters.Count;
        var activeMeters = meters.Count(m => m.Status == MeterStatus.Active);

        var confirmedTransactions = await transactionsQuery
            .Where(t => t.PaymentStatus == WaterTransactionPaymentStatus.Confirmed)
            .ToListAsync(ct);

        var unlinkedStsLogs = await stsLogsQuery.ToListAsync(ct);

        var totalRevenue = confirmedTransactions.Sum(t => t.Amount) + unlinkedStsLogs.Sum(l => l.Amount);
        var totalUnitsSold = confirmedTransactions.Sum(t => t.UnitsPurchased) + unlinkedStsLogs.Sum(l => l.UnitsCalculated);

        var failedPayments = await transactionsQuery
            .CountAsync(t => t.PaymentStatus == WaterTransactionPaymentStatus.Failed, ct);

        var pendingTokens = await transactionsQuery
            .CountAsync(t => t.PaymentStatus == WaterTransactionPaymentStatus.Confirmed &&
                             (t.TokenStatus == WaterTransactionTokenStatus.Pending || t.TokenStatus == WaterTransactionTokenStatus.Failed), ct);

        var readings = await readingsQuery.ToListAsync(ct);
        var totalConsumption = readings.Sum(r => r.Consumption);

        var recentTxEntities = await transactionsQuery
            .OrderByDescending(t => t.TransactionDate)
            .Take(10)
            .ToListAsync(ct);

        var recentPurchases = recentTxEntities
            .Select(WaterTransactionMapper.ToDto)
            .ToList();

        // Group by property (including direct/unassigned meters under Guid.Empty)
        var propertyGroups = confirmedTransactions
            .GroupBy(t => t.PropertyId ?? Guid.Empty)
            .Select(g =>
            {
                var first = g.First();
                var propName = g.Key == Guid.Empty
                    ? "Direct / Unassigned Meters"
                    : (first.Property?.Name ?? "Assigned Property");
                var pMeters = g.Key == Guid.Empty
                    ? meters.Count(m => m.CurrentApartmentId == null)
                    : meters.Count(m => m.CurrentApartment?.Building?.PropertyId == g.Key);
                var pConsumption = g.Key == Guid.Empty
                    ? 0m
                    : readings.Where(r => r.WaterMeter.CurrentApartment?.Building?.PropertyId == g.Key).Sum(r => r.Consumption);
                var extraSts = unlinkedStsLogs.Where(l => (l.PropertyId ?? Guid.Empty) == g.Key).ToList();
                return new PropertyWaterSummaryDto(
                    g.Key,
                    propName,
                    pMeters,
                    g.Sum(x => x.Amount) + extraSts.Sum(l => l.Amount),
                    g.Sum(x => x.UnitsPurchased) + extraSts.Sum(l => l.UnitsCalculated),
                    pConsumption);
            })
            .ToDictionary(x => x.PropertyId);

        foreach (var stsGroup in unlinkedStsLogs.GroupBy(l => l.PropertyId ?? Guid.Empty))
        {
            if (propertyGroups.ContainsKey(stsGroup.Key))
                continue;

            var firstLog = stsGroup.First();
            var propName = stsGroup.Key == Guid.Empty
                ? "Direct / Unassigned Meters"
                : (firstLog.PropertyName ?? "Assigned Property");
            var pMeters = stsGroup.Key == Guid.Empty
                ? meters.Count(m => m.CurrentApartmentId == null)
                : meters.Count(m => m.CurrentApartment?.Building?.PropertyId == stsGroup.Key);
            var pConsumption = stsGroup.Key == Guid.Empty
                ? 0m
                : readings.Where(r => r.WaterMeter.CurrentApartment?.Building?.PropertyId == stsGroup.Key).Sum(r => r.Consumption);

            propertyGroups[stsGroup.Key] = new PropertyWaterSummaryDto(
                stsGroup.Key,
                propName,
                pMeters,
                stsGroup.Sum(l => l.Amount),
                stsGroup.Sum(l => l.UnitsCalculated),
                pConsumption);
        }

        var propertyBreakdowns = propertyGroups.Values
            .OrderByDescending(p => p.Revenue)
            .ToList();

        return new WaterDashboardDto(
            totalRevenue,
            totalUnitsSold,
            totalConsumption,
            totalMeters,
            activeMeters,
            failedPayments,
            pendingTokens,
            recentPurchases,
            propertyBreakdowns);
    }
}
