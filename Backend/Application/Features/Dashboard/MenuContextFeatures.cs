using System.Globalization;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Application.Features.SmsWallet;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.Dashboard;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record PropertyContractSummaryDto(
    Guid PropertyId,
    string PropertyName,
    string? OwnerName,
    ManagementContractType ContractType,
    ManagementCommissionType CommissionModel,
    decimal CommissionPercent,
    decimal FixedCommissionAmountKes,
    int RemittanceDayOfMonth,
    decimal ExpenseApprovalLimitKes,
    PaymentCollectionOption RentCollectionOption,
    int TotalUnits,
    int OccupiedUnits,
    int VacantUnits,
    bool SetupCompleted);

public record HomeActionItemDto(
    string Kind,
    string Title,
    string Detail,
    string Href,
    int Count);

public record MenuContractContextDto(
    int TotalProperties,
    int FullControlCount,
    int CollectionOnlyCount,
    bool HasFullControl,
    bool IsCollectionOnlyPortfolio,
    string MoneyMode, // "Full" | "ViewOnlyPaidStraightToOwner"
    bool ShowHowYouGetPaid,
    decimal MonthlyExpectedRentKes,
    decimal MonthlyCollectedRentKes,
    decimal TotalArrearsKes,
    int TotalUnits,
    int OccupiedUnits,
    int VacantUnits,
    int SmsMessagesRemaining,
    bool LowSmsAlert,
    int PendingApprovalsCount,
    int PendingExpensesCount,
    int ActiveNoticesCount,
    int PendingTenantRegistrationsCount,
    int SetupIncompleteCount,
    int TotalActionItems,
    List<HomeActionItemDto> ActionItems,
    List<PropertyContractSummaryDto> PropertyContracts);

public record GetMenuContractContextQuery : IRequest<MenuContractContextDto>;

// ── Handler ───────────────────────────────────────────────────────────────────

public class GetMenuContractContextHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetMenuContractContextQuery, MenuContractContextDto>
{
    public async Task<MenuContractContextDto> Handle(GetMenuContractContextQuery request, CancellationToken ct)
    {
        var accessibleIds = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
        if (accessibleIds.Count == 0)
        {
            return new MenuContractContextDto(
                TotalProperties: 0,
                FullControlCount: 0,
                CollectionOnlyCount: 0,
                HasFullControl: false,
                IsCollectionOnlyPortfolio: false,
                MoneyMode: "ViewOnlyPaidStraightToOwner",
                ShowHowYouGetPaid: false,
                MonthlyExpectedRentKes: 0m,
                MonthlyCollectedRentKes: 0m,
                TotalArrearsKes: 0m,
                TotalUnits: 0,
                OccupiedUnits: 0,
                VacantUnits: 0,
                SmsMessagesRemaining: 0,
                LowSmsAlert: false,
                PendingApprovalsCount: 0,
                PendingExpensesCount: 0,
                ActiveNoticesCount: 0,
                PendingTenantRegistrationsCount: 0,
                SetupIncompleteCount: 0,
                TotalActionItems: 0,
                ActionItems: [],
                PropertyContracts: []);
        }

        var properties = await db.Properties.AsNoTracking()
            .Where(p => accessibleIds.Contains(p.Id) && p.IsActive)
            .OrderBy(p => p.Name)
            .ToListAsync(ct);

        var contracts = await db.ManagementContracts.AsNoTracking()
            .Where(c => accessibleIds.Contains(c.PropertyId) && c.IsActive)
            .ToDictionaryAsync(c => c.PropertyId, ct);

        var paySettings = await db.PropertyPaymentSettings.AsNoTracking()
            .Where(s => accessibleIds.Contains(s.PropertyId))
            .ToDictionaryAsync(s => s.PropertyId, ct);

        var ownerships = await db.PropertyOwnerships.AsNoTracking()
            .Include(po => po.Owner)
            .Where(po => accessibleIds.Contains(po.PropertyId) && po.EffectiveTo == null)
            .ToListAsync(ct);
        var ownerByProp = ownerships
            .GroupBy(po => po.PropertyId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(x => x.Role).First().Owner?.FullName);

        var apartments = await db.Apartments.AsNoTracking()
            .Where(a => a.PropertyId.HasValue && accessibleIds.Contains(a.PropertyId.Value) && !a.IsArchived && !a.IsDeleted)
            .Select(a => new { PropertyId = a.PropertyId!.Value, a.IsOccupied })
            .ToListAsync(ct);

        var unitsByProp = apartments
            .GroupBy(a => a.PropertyId)
            .ToDictionary(g => g.Key, g => (Total: g.Count(), Occupied: g.Count(x => x.IsOccupied)));

        // Financials (rent expected vs collected this month + open arrears)
        var now = DateTime.UtcNow;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var activeTenancies = await db.Tenancies.AsNoTracking()
            .Where(t => (t.Status == TenancyStatus.Active || t.Status == TenancyStatus.NoticeGiven) &&
                        accessibleIds.Contains(t.Apartment.Building.PropertyId))
            .Select(t => new { t.Id, t.MonthlyRent })
            .ToListAsync(ct);

        var monthlyExpected = activeTenancies.Sum(t => t.MonthlyRent);

        var monthlyCollected = await db.RentPayments.AsNoTracking()
            .Where(p => accessibleIds.Contains(p.PropertyId) &&
                        p.PaymentStatus == RentPaymentStatus.Confirmed &&
                        p.PaymentDate >= monthStart)
            .SumAsync(p => p.Amount, ct);

        var totalArrears = await db.RentCharges.AsNoTracking()
            .Where(c => accessibleIds.Contains(c.PropertyId) &&
                        c.Status != RentChargeStatus.Paid &&
                        c.Status != RentChargeStatus.Cancelled)
            .SumAsync(c => c.Amount - c.AmountPaid, ct);

        // SMS wallet summary (first accessible account)
        var smsRemaining = 0;
        var lowSmsAlert = false;
        var accountId = properties.FirstOrDefault(p => p.AccountId.HasValue)?.AccountId;
        if (accountId.HasValue)
        {
            var wallet = await SmsWalletHelper.EnsureWalletAsync(db, accountId.Value, ct);
            smsRemaining = wallet.MessagesRemaining;
            lowSmsAlert = wallet.BalanceKes <= wallet.LowBalanceThresholdKes;
        }

        // Action counts
        var pendingApprovals = await db.ApprovalRequests.AsNoTracking()
            .CountAsync(a => accessibleIds.Contains(a.PropertyId) && a.Status == ApprovalRequestStatus.Pending, ct);

        var pendingExpenses = await db.PropertyExpenses.AsNoTracking()
            .CountAsync(e => accessibleIds.Contains(e.PropertyId) && e.Status == PropertyExpenseStatus.PendingApproval, ct);

        var activeNotices = await db.MoveOutNotices.AsNoTracking()
            .CountAsync(n => accessibleIds.Contains(n.PropertyId) &&
                             n.Status != MoveOutNoticeStatus.Settled &&
                             n.Status != MoveOutNoticeStatus.Cancelled, ct);

        var pendingTenantRegs = await db.TenantSelfRegistrationRequests.AsNoTracking()
            .CountAsync(r => accessibleIds.Contains(r.PropertyId) &&
                             r.Status == TenantSelfRegistrationStatus.PendingApproval, ct);

        var propertyContracts = new List<PropertyContractSummaryDto>(properties.Count);
        var fullControlCount = 0;
        var collectionOnlyCount = 0;
        var setupIncompleteCount = 0;

        foreach (var prop in properties)
        {
            contracts.TryGetValue(prop.Id, out var contract);
            paySettings.TryGetValue(prop.Id, out var ps);
            unitsByProp.TryGetValue(prop.Id, out var uStats);

            var cType = contract?.ContractType ?? ManagementContractType.CollectionOnly;
            if (cType == ManagementContractType.FullControl) fullControlCount++;
            else collectionOnlyCount++;

            var setupDone = prop.ChecklistPropertyConfirmed &&
                            prop.ChecklistUnitsAdded &&
                            prop.ChecklistTenantsAdded &&
                            prop.ChecklistFirstInvoicesSent;
            if (!setupDone) setupIncompleteCount++;

            propertyContracts.Add(new PropertyContractSummaryDto(
                prop.Id,
                prop.Name,
                ownerByProp.GetValueOrDefault(prop.Id),
                cType,
                contract?.CommissionModel ?? ManagementCommissionType.Percentage,
                contract?.CommissionPercent ?? 10m,
                contract?.FixedCommissionAmountKes ?? 0m,
                contract?.RemittanceDayOfMonth ?? 5,
                contract?.ExpenseApprovalLimitKes ?? 5000m,
                ps?.RentCollectionOption ?? PaymentCollectionOption.Option2SpaceKcPaybill,
                uStats.Total,
                uStats.Occupied,
                Math.Max(0, uStats.Total - uStats.Occupied),
                setupDone));
        }

        var hasFullControl = fullControlCount > 0;
        var isCollectionOnlyPortfolio = properties.Count > 0 && fullControlCount == 0;

        var actionItems = new List<HomeActionItemDto>();
        if (pendingApprovals > 0)
        {
            actionItems.Add(new HomeActionItemDto(
                "CaretakerRequest",
                $"{pendingApprovals} pending team / caretaker request{(pendingApprovals == 1 ? "" : "s")}",
                "Review caretaker expense or action approvals waiting for sign-off.",
                "/dashboard/permissions#approvals",
                pendingApprovals));
        }
        if (pendingExpenses > 0 && hasFullControl)
        {
            actionItems.Add(new HomeActionItemDto(
                "PendingExpense",
                $"{pendingExpenses} expense{(pendingExpenses == 1 ? "" : "s")} awaiting approval",
                "Expenses above contract limit or from caretakers need owner/manager review.",
                "/dashboard/money?tab=expenses",
                pendingExpenses));
        }
        if (activeNotices > 0)
        {
            actionItems.Add(new HomeActionItemDto(
                "MoveOutNotice",
                $"{activeNotices} active move-out notice{(activeNotices == 1 ? "" : "s")}",
                "Track inspections, deposit deductions, and M-Pesa refunds.",
                "/dashboard/tenancies/move-out",
                activeNotices));
        }
        if (pendingTenantRegs > 0)
        {
            actionItems.Add(new HomeActionItemDto(
                "TenantApproval",
                $"{pendingTenantRegs} tenant self-registration{(pendingTenantRegs == 1 ? "" : "s")} pending",
                "Approve self-registered tenants into their units.",
                "/dashboard/tenants",
                pendingTenantRegs));
        }
        if (lowSmsAlert)
        {
            actionItems.Add(new HomeActionItemDto(
                "LowSms",
                $"Low SMS credit ({smsRemaining} messages left)",
                "Top up SMS wallet via M-Pesa so bills and reminders keep sending.",
                "/dashboard/sms-wallet",
                1));
        }
        if (setupIncompleteCount > 0)
        {
            actionItems.Add(new HomeActionItemDto(
                "SetupChecklist",
                $"{setupIncompleteCount} building{(setupIncompleteCount == 1 ? "" : "s")} with unfinished setup checklist",
                "Confirm units, team invites, tenants, or first invoices.",
                "/dashboard/setup",
                setupIncompleteCount));
        }

        var totalUnits = propertyContracts.Sum(p => p.TotalUnits);
        var occupiedUnits = propertyContracts.Sum(p => p.OccupiedUnits);
        var vacantUnits = Math.Max(0, totalUnits - occupiedUnits);

        return new MenuContractContextDto(
            TotalProperties: properties.Count,
            FullControlCount: fullControlCount,
            CollectionOnlyCount: collectionOnlyCount,
            HasFullControl: hasFullControl,
            IsCollectionOnlyPortfolio: isCollectionOnlyPortfolio,
            MoneyMode: hasFullControl ? "Full" : "ViewOnlyPaidStraightToOwner",
            ShowHowYouGetPaid: hasFullControl,
            MonthlyExpectedRentKes: monthlyExpected,
            MonthlyCollectedRentKes: monthlyCollected,
            TotalArrearsKes: totalArrears,
            TotalUnits: totalUnits,
            OccupiedUnits: occupiedUnits,
            VacantUnits: vacantUnits,
            SmsMessagesRemaining: smsRemaining,
            LowSmsAlert: lowSmsAlert,
            PendingApprovalsCount: pendingApprovals,
            PendingExpensesCount: pendingExpenses,
            ActiveNoticesCount: activeNotices,
            PendingTenantRegistrationsCount: pendingTenantRegs,
            SetupIncompleteCount: setupIncompleteCount,
            TotalActionItems: pendingApprovals + pendingExpenses + activeNotices + pendingTenantRegs + (lowSmsAlert ? 1 : 0),
            ActionItems: actionItems,
            PropertyContracts: propertyContracts);
    }
}
