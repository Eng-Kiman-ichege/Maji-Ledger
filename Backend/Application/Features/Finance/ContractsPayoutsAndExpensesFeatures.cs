using System.Globalization;
using System.Text;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.LandlordPortal;
using MajiLedger.Application.Features.Payments;
using MajiLedger.Application.Features.Security;
using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.Finance;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record ManagementContractDto(
    Guid Id,
    Guid PropertyId,
    string PropertyName,
    ManagementContractType ContractType,
    decimal CommissionPercent,
    int RemittanceDayOfMonth,
    decimal ExpenseApprovalLimitKes,
    string? ContractFileName,
    string? Notes,
    DateTime UpdatedAt,
    ManagementCommissionType CommissionModel = ManagementCommissionType.Percentage,
    decimal FixedCommissionAmountKes = 0m);

public record PropertyExpenseDto(
    Guid Id,
    Guid PropertyId,
    string PropertyName,
    Guid? ApartmentId,
    string? UnitNumber,
    Guid? MaintenanceRequestId,
    string Category,
    string Description,
    decimal AmountKes,
    DateTime ExpenseDateUtc,
    string? ReceiptFileName,
    string SubmittedByName,
    string SubmittedByRole,
    PropertyExpenseStatus Status,
    string? ApprovedBy,
    DateTime? ApprovedAtUtc,
    string? RejectionReason);

public record OwnerRemittanceStatementDto(
    Guid Id,
    Guid PropertyId,
    string PropertyName,
    string StatementReference,
    string BillingPeriod,
    decimal GrossRentCollectedKes,
    decimal GrossWaterCollectedKes,
    decimal SpaceKcWaterCommissionKes,
    decimal LandlordWaterNetShareKes,
    decimal ManagementCommissionPercent,
    decimal ManagementCommissionKes,
    decimal ApprovedExpensesKes,
    decimal NetRemittanceDueKes,
    string Status,
    string? PaymentReference,
    DateTime? PaidAtUtc,
    string? PaidBy);

public record PayoutItemDto(
    Guid Id,
    Guid? PropertyId,
    string ItemType,
    string RecipientName,
    string DestinationType,
    string DestinationAccount,
    decimal GrossAmountKes,
    decimal FeesAndDeductionsKes,
    decimal NetPayoutKes,
    string Description,
    PayoutStatus Status,
    string? ProviderRef,
    string? HoldOrFailureReason,
    DateTime? ProcessedAtUtc);

public record PayoutBatchDto(
    Guid Id,
    string BatchReference,
    string PayoutKind,
    decimal TotalNetAmountKes,
    int ItemCount,
    string Status,
    DateTime ExecutedAtUtc,
    string ExecutedBy,
    List<PayoutItemDto> Items);

public record PendingCaretakerRewardDto(
    Guid ReferralId,
    string PropertyName,
    string LandlordName,
    decimal RewardAmountKes,
    CaretakerReferralStatus Status,
    DateTime? AcceptedAtUtc);

public record PayoutOverviewDto(
    List<PayoutBatchDto> RecentBatches,
    List<PendingCaretakerRewardDto> CaretakerRewardsDue,
    List<OwnerRemittanceStatementDto> RemittanceStatements,
    List<PropertyExpenseDto> Expenses,
    List<ManagementContractDto> Contracts,
    bool IsAccountantReadOnly);

public record TenancyLeaseDocDto(
    Guid Id,
    Guid TenancyId,
    string Title,
    string DocumentCategory,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    DateTime? SignedByTenantAtUtc,
    string UploadedBy,
    DateTime CreatedAt);

public record AccountantExportDatasetDto(
    string GeneratedAtUtc,
    string Period,
    List<OwnerRemittanceStatementDto> Remittances,
    List<WaterCommissionEntryDto> WaterCommissions,
    List<PropertyExpenseDto> Expenses,
    List<PayoutItemDto> PayoutItems);

// ── Queries & Commands ────────────────────────────────────────────────────────

public record GetPayoutFinanceOverviewQuery(Guid? PropertyId = null) : IRequest<PayoutOverviewDto>;

public record GetManagementContractQuery(Guid PropertyId) : IRequest<ManagementContractDto>;

public record SaveManagementContractCommand(
    Guid PropertyId,
    ManagementContractType ContractType,
    decimal CommissionPercent,
    int RemittanceDayOfMonth,
    decimal ExpenseApprovalLimitKes,
    string? ContractFileName = null,
    string? ContractFileDataUrl = null,
    string? Notes = null,
    ManagementCommissionType CommissionModel = ManagementCommissionType.Percentage,
    decimal FixedCommissionAmountKes = 0m) : IRequest<ManagementContractDto>;

public record CommissionEntryDto(
    Guid PropertyId,
    string PropertyName,
    string? OwnerName,
    ManagementContractType ContractType,
    ManagementCommissionType CommissionModel,
    decimal CommissionPercent,
    decimal FixedCommissionAmountKes,
    string BillingPeriod,
    decimal GrossRentCollectedKes,
    decimal CalculatedCommissionKes,
    decimal ApprovedExpensesKes,
    decimal NetRemittanceDueKes,
    string RemittanceStatus);

public record CommissionLedgerDto(
    string BillingPeriod,
    decimal TotalRentCollectedKes,
    decimal TotalCommissionEarnedKes,
    int FullControlPropertiesCount,
    int CollectionOnlyPropertiesCount,
    List<CommissionEntryDto> Entries);

public record ManagerPayoutProfileDto(
    Guid AccountId,
    string AccountName,
    bool HasFullControlContract,
    int FullControlPropertyCount,
    int CollectionOnlyPropertyCount,
    string PayoutMethod,
    string? BankName,
    string? AccountNumber,
    string? AccountReference,
    string? BeneficiaryName,
    PayoutFrequency PayoutSchedule,
    int PayoutDayOfMonth,
    bool IsPayoutHeld,
    DateTime? PayoutHoldUntilUtc,
    DateTime? UpdatedAtUtc,
    List<PayoutItemDto> PayoutHistory);

public record GetCommissionLedgerQuery(string? BillingPeriod = null, Guid? PropertyId = null) : IRequest<CommissionLedgerDto>;

public record GetManagerPayoutProfileQuery : IRequest<ManagerPayoutProfileDto>;

public record SaveManagerPayoutProfileCommand(
    string PayoutMethod,
    string? BankName,
    string? AccountNumber,
    string? AccountReference,
    string? BeneficiaryName,
    PayoutFrequency PayoutSchedule,
    int PayoutDayOfMonth) : IRequest<ManagerPayoutProfileDto>;

public record SubmitPropertyExpenseCommand(
    Guid PropertyId,
    Guid? ApartmentId,
    Guid? MaintenanceRequestId,
    string Category,
    string Description,
    decimal AmountKes,
    DateTime ExpenseDateUtc,
    string? ReceiptFileName = null,
    string? ReceiptDataUrl = null) : IRequest<PropertyExpenseDto>;

public record ReviewPropertyExpenseCommand(
    Guid ExpenseId,
    bool Approve,
    string? RejectionReason = null) : IRequest<PropertyExpenseDto>;

public record GenerateOwnerRemittanceStatementCommand(
    Guid PropertyId,
    string BillingPeriod) : IRequest<OwnerRemittanceStatementDto>;

public record MarkRemittanceStatementPaidCommand(
    Guid StatementId,
    string PaymentReference,
    string? Notes = null) : IRequest<OwnerRemittanceStatementDto>;

public record RunScheduledPayoutsCommand(
    Guid? PropertyId = null,
    bool IncludeOption2Collections = true,
    bool IncludeCaretakerRewards = true) : IRequest<PayoutBatchDto>;

public record SubmitTenantMaintenanceReportCommand(
    MaintenanceCategory Category,
    MaintenancePriority Priority,
    string Description,
    string? Title = null,
    decimal? EstimatedCost = null) : IRequest<Guid>;

public record GetTenancyLeasesQuery(Guid TenancyId) : IRequest<List<TenancyLeaseDocDto>>;

public record UploadTenancyLeaseCommand(
    Guid TenancyId,
    string Title,
    string DocumentCategory,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    string FileDataUrl,
    DateTime? SignedByTenantAtUtc = null) : IRequest<TenancyLeaseDocDto>;

public record GetTenancyLeaseFileQuery(Guid DocumentId) : IRequest<(string FileName, string ContentType, byte[] Bytes)>;

public record DeleteTenancyLeaseCommand(Guid DocumentId) : IRequest<Unit>;

public record GetAccountantExportDatasetQuery(Guid? PropertyId = null, string? BillingPeriod = null) : IRequest<AccountantExportDatasetDto>;

// ── Shared Role Guard Helper ──────────────────────────────────────────────────

internal static class FinanceRoleHelper
{
    public static async Task<bool> IsAccountantReadOnlyAsync(IApplicationDbContext db, ICurrentUserService currentUser, CancellationToken ct)
    {
        if (currentUser.IsInRole("Admin") || currentUser.IsInRole("FinanceOfficer") || currentUser.IsInRole("Owner"))
            return false;
        if (!Guid.TryParse(currentUser.UserId, out var uid)) return false;

        var roles = await db.PropertyRoles.AsNoTracking()
            .Where(r => r.ApplicationUserId == uid && r.Status == PropertyRoleStatus.Active)
            .Select(r => r.RoleType)
            .ToListAsync(ct);

        return roles.Contains(PropertyRoleType.Accountant) &&
               roles.All(rt => rt == PropertyRoleType.Accountant);
    }

    public static async Task EnsureCanWriteFinanceAsync(IApplicationDbContext db, ICurrentUserService currentUser, CancellationToken ct)
    {
        if (await IsAccountantReadOnlyAsync(db, currentUser, ct))
            throw new ForbiddenException("Accountant role is read-only and cannot modify financial records, payouts, or contracts.");
    }
}

// ── Handlers ──────────────────────────────────────────────────────────────────

public class GetManagementContractHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetManagementContractQuery, ManagementContractDto>
{
    public async Task<ManagementContractDto> Handle(GetManagementContractQuery request, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var contract = await db.ManagementContracts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.PropertyId == prop.Id, ct);

        if (contract == null)
        {
            return new ManagementContractDto(
                Guid.Empty, prop.Id, prop.Name, ManagementContractType.CollectionOnly,
                10m, 5, 5000m, null, "Default management terms (unsaved)", prop.CreatedAt,
                ManagementCommissionType.Percentage, 0m);
        }

        return new ManagementContractDto(
            contract.Id, prop.Id, prop.Name, contract.ContractType, contract.CommissionPercent,
            contract.RemittanceDayOfMonth, contract.ExpenseApprovalLimitKes, contract.ContractFileName,
            contract.Notes, contract.UpdatedAt ?? contract.CreatedAt,
            contract.CommissionModel, contract.FixedCommissionAmountKes);
    }
}

public class SaveManagementContractHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<SaveManagementContractCommand, ManagementContractDto>
{
    public async Task<ManagementContractDto> Handle(SaveManagementContractCommand request, CancellationToken ct)
    {
        await FinanceRoleHelper.EnsureCanWriteFinanceAsync(db, currentUser, ct);
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var actor = currentUser.Email ?? currentUser.UserId ?? "Manager";

        var contract = await db.ManagementContracts.FirstOrDefaultAsync(c => c.PropertyId == prop.Id, ct);
        if (contract == null)
        {
            contract = ManagementContract.CreateOrDefault(
                prop.Id, prop.AccountId, request.ContractType, request.CommissionPercent,
                request.RemittanceDayOfMonth, request.ExpenseApprovalLimitKes, request.Notes, actor,
                request.CommissionModel, request.FixedCommissionAmountKes);
            if (!string.IsNullOrWhiteSpace(request.ContractFileDataUrl))
            {
                contract.UpdateTerms(request.ContractType, request.CommissionPercent, request.RemittanceDayOfMonth,
                    request.ExpenseApprovalLimitKes, request.ContractFileName, request.ContractFileDataUrl, request.Notes, actor,
                    request.CommissionModel, request.FixedCommissionAmountKes);
            }
            db.ManagementContracts.Add(contract);
        }
        else
        {
            contract.UpdateTerms(
                request.ContractType, request.CommissionPercent, request.RemittanceDayOfMonth,
                request.ExpenseApprovalLimitKes, request.ContractFileName, request.ContractFileDataUrl,
                request.Notes, actor,
                request.CommissionModel, request.FixedCommissionAmountKes);
        }

        var feeDesc = request.CommissionModel == ManagementCommissionType.FixedFee
            ? $"Fixed KES {request.FixedCommissionAmountKes:N0}"
            : $"{request.CommissionPercent}%";

        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id, prop.AccountId, "ManagementContractUpdated",
            $"Contract set to {request.ContractType}, Commission {feeDesc}, Remittance day {request.RemittanceDayOfMonth}",
            actor));
        await db.SaveChangesAsync(ct);

        return new ManagementContractDto(
            contract.Id, prop.Id, prop.Name, contract.ContractType, contract.CommissionPercent,
            contract.RemittanceDayOfMonth, contract.ExpenseApprovalLimitKes, contract.ContractFileName,
            contract.Notes, contract.UpdatedAt ?? contract.CreatedAt,
            contract.CommissionModel, contract.FixedCommissionAmountKes);
    }
}

public class SubmitPropertyExpenseHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<SubmitPropertyExpenseCommand, PropertyExpenseDto>
{
    public async Task<PropertyExpenseDto> Handle(SubmitPropertyExpenseCommand request, CancellationToken ct)
    {
        await FinanceRoleHelper.EnsureCanWriteFinanceAsync(db, currentUser, ct);
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var contract = await db.ManagementContracts.AsNoTracking().FirstOrDefaultAsync(c => c.PropertyId == prop.Id, ct);

        var actorId = currentUser.UserId ?? "unknown";
        var actorName = currentUser.Email ?? actorId;
        var submitterRole = currentUser.Role ?? "Staff";

        if (Guid.TryParse(currentUser.UserId, out var uid))
        {
            var propRole = await db.PropertyRoles.AsNoTracking()
                .Where(r => r.PropertyId == prop.Id && r.ApplicationUserId == uid && r.Status == PropertyRoleStatus.Active)
                .OrderBy(r => r.RoleType)
                .FirstOrDefaultAsync(ct);
            if (propRole != null) submitterRole = propRole.RoleType.ToString();
        }

        var isCaretaker = string.Equals(submitterRole, nameof(PropertyRoleType.Caretaker), StringComparison.OrdinalIgnoreCase)
                          || currentUser.IsInRole("Staff");
        var isOwnerOrAdmin = currentUser.IsInRole("Admin") || currentUser.IsInRole("Owner") ||
                             string.Equals(submitterRole, nameof(PropertyRoleType.Landlord), StringComparison.OrdinalIgnoreCase);

        var limit = contract?.ExpenseApprovalLimitKes ?? 5000m;
        // Caretaker entries ALWAYS need approval; non-owner expenses above contract limit need approval
        var requiresApproval = isCaretaker || (!isOwnerOrAdmin && request.AmountKes > limit);

        var expense = PropertyExpense.Create(
            prop.Id, request.ApartmentId, request.MaintenanceRequestId,
            request.Category, request.Description, request.AmountKes,
            request.ExpenseDateUtc, request.ReceiptFileName, request.ReceiptDataUrl,
            actorId, actorName, submitterRole, requiresApproval);

        db.PropertyExpenses.Add(expense);

        if (requiresApproval)
        {
            db.ApprovalRequests.Add(ApprovalRequest.Create(
                prop.AccountId ?? Guid.Empty,
                prop.Id,
                rightsArea: "Expenses",
                actionType: "ApprovePropertyExpense",
                title: $"Approve expense KES {request.AmountKes:N0}: {request.Description}",
                requestedByName: actorName,
                requestedByUserId: uidOrZero(currentUser.UserId),
                summaryText: $"{request.Category} - {request.Description}",
                payloadJson: $"{{\"expenseId\":\"{expense.Id}\"}}",
                createdBy: actorName));
        }

        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id, prop.AccountId, "ExpenseLogged",
            $"{request.Category} KES {request.AmountKes:N0} ({expense.Status})", actorName));
        await db.SaveChangesAsync(ct);

        string? unitNo = null;
        if (expense.ApartmentId.HasValue)
            unitNo = await db.Apartments.AsNoTracking().Where(a => a.Id == expense.ApartmentId.Value).Select(a => a.UnitNumber).FirstOrDefaultAsync(ct);

        return MapExpenseDto(expense, prop.Name, unitNo);
    }

    private static Guid uidOrZero(string? uid) => Guid.TryParse(uid, out var g) ? g : Guid.Empty;

    internal static PropertyExpenseDto MapExpenseDto(PropertyExpense e, string propName, string? unitNo) =>
        new(e.Id, e.PropertyId, propName, e.ApartmentId, unitNo, e.MaintenanceRequestId,
            e.Category, e.Description, e.AmountKes, e.ExpenseDateUtc, e.ReceiptFileName,
            e.SubmittedByName, e.SubmittedByRole, e.Status, e.ApprovedBy, e.ApprovedAtUtc, e.RejectionReason);
}

public class ReviewPropertyExpenseHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<ReviewPropertyExpenseCommand, PropertyExpenseDto>
{
    public async Task<PropertyExpenseDto> Handle(ReviewPropertyExpenseCommand request, CancellationToken ct)
    {
        await FinanceRoleHelper.EnsureCanWriteFinanceAsync(db, currentUser, ct);
        var expense = await db.PropertyExpenses
            .Include(e => e.Property)
            .Include(e => e.Apartment)
            .FirstOrDefaultAsync(e => e.Id == request.ExpenseId, ct)
            ?? throw new NotFoundException(nameof(PropertyExpense), request.ExpenseId);

        await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, expense.PropertyId, ct);

        // Caretakers cannot approve their own expenses
        if (expense.SubmittedByUserId == currentUser.UserId && !currentUser.IsInRole("Admin") && !currentUser.IsInRole("Owner"))
            throw new ForbiddenException("Caretaker/submitter cannot approve their own expense.");

        var approver = currentUser.Email ?? currentUser.UserId ?? "Landlord";
        if (request.Approve) expense.Approve(approver);
        else expense.Reject(request.RejectionReason ?? "Declined by owner/manager.", approver);

        db.PropertyActivities.Add(PropertyActivity.Log(
            expense.PropertyId, expense.Property.AccountId, request.Approve ? "ExpenseApproved" : "ExpenseRejected",
            $"Expense KES {expense.AmountKes:N0} ({expense.Description}) marked {expense.Status}", approver));
        await db.SaveChangesAsync(ct);

        return SubmitPropertyExpenseHandler.MapExpenseDto(expense, expense.Property.Name, expense.Apartment?.UnitNumber);
    }
}

public class GenerateOwnerRemittanceStatementHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GenerateOwnerRemittanceStatementCommand, OwnerRemittanceStatementDto>
{
    public async Task<OwnerRemittanceStatementDto> Handle(GenerateOwnerRemittanceStatementCommand request, CancellationToken ct)
    {
        await FinanceRoleHelper.EnsureCanWriteFinanceAsync(db, currentUser, ct);
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);

        var billingPeriod = (request.BillingPeriod ?? string.Empty).Trim();
        var parts = billingPeriod.Split('-');
        if (parts.Length != 2 || !int.TryParse(parts[0], out var year) || !int.TryParse(parts[1], out var month) || month is < 1 or > 12)
            throw new ValidationException("BillingPeriod", "Billing period must follow 'YYYY-MM' format.");

        var periodStart = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        var periodEnd = new DateTime(year, month, DateTime.DaysInMonth(year, month), 23, 59, 59, DateTimeKind.Utc);
        var actor = currentUser.Email ?? currentUser.UserId ?? "Manager";

        var contract = await db.ManagementContracts.AsNoTracking().FirstOrDefaultAsync(c => c.PropertyId == prop.Id, ct);
        var commPct = contract?.CommissionModel == ManagementCommissionType.FixedFee
            ? 0m
            : (contract?.CommissionPercent ?? 10m);

        var grossRent = await db.RentPayments.AsNoTracking()
            .Where(p => p.PropertyId == prop.Id
                     && p.PaymentStatus == RentPaymentStatus.Confirmed
                     && p.PaymentDate >= periodStart
                     && p.PaymentDate <= periodEnd)
            .SumAsync(p => p.Amount, ct);

        var waterRows = await db.WaterCommissionEntries.AsNoTracking()
            .Where(w => w.PropertyId == prop.Id && w.OccurredAtUtc >= periodStart && w.OccurredAtUtc <= periodEnd)
            .ToListAsync(ct);

        var grossWater = waterRows.Sum(w => w.GrossAmountKes);
        var spaceKcCut = waterRows.Sum(w => w.SpaceKcCommissionKes);
        var landlordWaterNet = waterRows.Sum(w => w.LandlordNetShareKes);

        var mgmtFee = contract != null
            ? contract.CalculateManagementFee(grossRent)
            : Math.Round(grossRent * commPct / 100m, 2);

        var approvedExpenses = await db.PropertyExpenses
            .Where(e => e.PropertyId == prop.Id
                     && (e.Status == PropertyExpenseStatus.Approved || e.Status == PropertyExpenseStatus.DeductedInStatement)
                     && e.ExpenseDateUtc >= periodStart
                     && e.ExpenseDateUtc <= periodEnd)
            .ToListAsync(ct);

        var expensesTotal = approvedExpenses.Sum(e => e.AmountKes);

        var stmt = await db.OwnerRemittanceStatements
            .FirstOrDefaultAsync(s => s.PropertyId == prop.Id && s.BillingPeriod == billingPeriod, ct);

        if (stmt == null)
        {
            stmt = OwnerRemittanceStatement.Create(
                prop.Id, contract?.Id, billingPeriod,
                grossRent, grossWater, spaceKcCut, landlordWaterNet,
                commPct, mgmtFee, expensesTotal, actor);
            db.OwnerRemittanceStatements.Add(stmt);
        }
        else
        {
            stmt.Recalculate(grossRent, grossWater, spaceKcCut, landlordWaterNet, commPct, mgmtFee, expensesTotal, actor);
        }

        await db.SaveChangesAsync(ct);

        foreach (var exp in approvedExpenses.Where(e => e.Status == PropertyExpenseStatus.Approved))
            exp.MarkDeductedInStatement(stmt.Id, actor);

        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id, prop.AccountId, "RemittanceStatementGenerated",
            $"Generated owner statement {stmt.StatementReference} ({request.BillingPeriod}) Net: KES {stmt.NetRemittanceDueKes:N2}", actor));
        await db.SaveChangesAsync(ct);

        return MapStatement(stmt, prop.Name);
    }

    internal static OwnerRemittanceStatementDto MapStatement(OwnerRemittanceStatement s, string propName) =>
        new(s.Id, s.PropertyId, propName, s.StatementReference, s.BillingPeriod,
            s.GrossRentCollectedKes, s.GrossWaterCollectedKes, s.SpaceKcWaterCommissionKes,
            s.LandlordWaterNetShareKes, s.ManagementCommissionPercent, s.ManagementCommissionKes,
            s.ApprovedExpensesKes, s.NetRemittanceDueKes, s.Status, s.PaymentReference, s.PaidAtUtc, s.PaidBy);
}

public class MarkRemittanceStatementPaidHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<MarkRemittanceStatementPaidCommand, OwnerRemittanceStatementDto>
{
    public async Task<OwnerRemittanceStatementDto> Handle(MarkRemittanceStatementPaidCommand request, CancellationToken ct)
    {
        await FinanceRoleHelper.EnsureCanWriteFinanceAsync(db, currentUser, ct);
        await StepUpSecurityHelper.RequireStepUpIfConfiguredAsync(db, currentUser, "mark owner remittance statement paid", ct);
        var stmt = await db.OwnerRemittanceStatements
            .Include(s => s.Property).ThenInclude(p => p.Account).ThenInclude(a => a != null ? a.PrimaryPerson : null)
            .FirstOrDefaultAsync(s => s.Id == request.StatementId, ct)
            ?? throw new NotFoundException(nameof(OwnerRemittanceStatement), request.StatementId);

        await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, stmt.PropertyId, ct);
        var actor = currentUser.Email ?? currentUser.UserId ?? "Finance";
        stmt.MarkAsPaid(request.PaymentReference, request.Notes, actor);

        db.PropertyActivities.Add(PropertyActivity.Log(
            stmt.PropertyId, stmt.Property.AccountId, "RemittancePaid",
            $"Remittance {stmt.StatementReference} marked paid (Ref {stmt.PaymentReference})", actor));
        await db.SaveChangesAsync(ct);

        var ownerPhone = stmt.Property.Account?.PrimaryPerson?.PhoneNumber;
        if (smsGateway != null && !string.IsNullOrWhiteSpace(ownerPhone))
        {
            try
            {
                var digits = PhoneNormalizer.NormalizeDigits(ownerPhone);
                await smsGateway.SendSmsWithSenderAsync(
                    digits,
                    $"MajiLedger: Owner remittance {stmt.StatementReference} ({stmt.BillingPeriod}) of KES {stmt.NetRemittanceDueKes:N0} for {stmt.Property.Name} paid. Ref: {stmt.PaymentReference}.",
                    stmt.Property.Account?.ActiveSenderId, ct);
            }
            catch { }
        }

        return GenerateOwnerRemittanceStatementHandler.MapStatement(stmt, stmt.Property.Name);
    }
}

public class RunScheduledPayoutsHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<RunScheduledPayoutsCommand, PayoutBatchDto>
{
    public async Task<PayoutBatchDto> Handle(RunScheduledPayoutsCommand request, CancellationToken ct)
    {
        await FinanceRoleHelper.EnsureCanWriteFinanceAsync(db, currentUser, ct);
        await StepUpSecurityHelper.RequireStepUpIfConfiguredAsync(db, currentUser, "execute scheduled payouts", ct);
        if (!currentUser.IsInRole("Admin") && !currentUser.IsInRole("FinanceOfficer") &&
            !currentUser.IsInRole("Owner") && !currentUser.IsInRole("Manager"))
            throw new ForbiddenException("Only Finance, Admin, Manager, or Owner roles can execute scheduled payouts.");

        var accessibleIds = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);

        var actor = currentUser.Email ?? currentUser.UserId ?? "Finance";
        var batch = PayoutBatch.Create(
            request.IncludeOption2Collections && request.IncludeCaretakerRewards ? "Mixed" :
            request.IncludeCaretakerRewards ? "CaretakerReward" : "Option2Remittance",
            actor);
        db.PayoutBatches.Add(batch);
        await db.SaveChangesAsync(ct);

        var items = new List<PayoutItem>();

        if (request.IncludeOption2Collections)
        {
            var settingsQuery = db.PropertyPaymentSettings
                .Include(s => s.Property).ThenInclude(p => p.Account)
                .Where(s => s.RentCollectionOption == PaymentCollectionOption.Option2SpaceKcPaybill);
            if (!currentUser.IsInRole("Admin") && !currentUser.IsInRole("FinanceOfficer"))
                settingsQuery = settingsQuery.Where(s => accessibleIds.Contains(s.PropertyId));
            if (request.PropertyId.HasValue)
                settingsQuery = settingsQuery.Where(s => s.PropertyId == request.PropertyId.Value);

            var settings = await settingsQuery.ToListAsync(ct);
            foreach (var setting in settings)
            {
                var waterPending = await db.WaterCommissionEntries
                    .Where(w => w.PropertyId == setting.PropertyId && w.SettlementStatus == "Unremitted")
                    .ToListAsync(ct);

                var pendingRentStmts = await db.OwnerRemittanceStatements
                    .Where(s => s.PropertyId == setting.PropertyId && s.Status != "Paid")
                    .ToListAsync(ct);

                var waterGross = waterPending.Sum(w => w.GrossAmountKes);
                var waterFees = waterPending.Sum(w => w.SpaceKcCommissionKes);
                var waterNet = waterPending.Sum(w => w.LandlordNetShareKes);
                var rentNet = pendingRentStmts.Sum(s => Math.Max(0m, s.GrossRentCollectedKes - s.ManagementCommissionKes - s.ApprovedExpensesKes));

                var totalGross = waterGross + pendingRentStmts.Sum(s => s.GrossRentCollectedKes);
                var totalFees = waterFees + pendingRentStmts.Sum(s => s.ManagementCommissionKes + s.ApprovedExpensesKes);
                var totalNet = waterNet + rentNet;

                if (totalNet <= 0m) continue;

                var mgrAccount = setting.Property.Account;
                var contract = await db.ManagementContracts.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.PropertyId == setting.PropertyId, ct);
                var useMgrDest = string.IsNullOrWhiteSpace(setting.PayoutDestinationAccount)
                                 && contract?.ContractType == ManagementContractType.FullControl
                                 && !string.IsNullOrWhiteSpace(mgrAccount?.ManagerPayoutAccountNumber);

                var destType = useMgrDest ? mgrAccount!.ManagerPayoutMethod : setting.PayoutDestinationType;
                var destAcct = useMgrDest ? mgrAccount!.ManagerPayoutAccountNumber! : (setting.PayoutDestinationAccount ?? setting.Property.Name);
                var recipientName = useMgrDest
                    ? (mgrAccount!.ManagerPayoutAccountName ?? mgrAccount.Name)
                    : (setting.PayoutDestinationName ?? setting.Property.Name);

                var isHeld = setting.IsPayoutHeld(DateTime.UtcNow) || (useMgrDest && mgrAccount!.IsManagerPayoutHeld(DateTime.UtcNow));
                var holdUntil = setting.IsPayoutHeld(DateTime.UtcNow) ? setting.PayoutHoldUntilUtc : mgrAccount?.ManagerPayoutHoldUntilUtc;

                if (isHeld)
                {
                    var heldItem = PayoutItem.Create(
                        batch.Id, setting.PropertyId, setting.Property.AccountId, null,
                        "Option2RentAndWater", recipientName, destType, destAcct,
                        totalGross, totalFees, totalNet,
                        $"Option 2 collection payout for {setting.Property.Name} (held by 48h security lock)",
                        PayoutStatus.Held48h, null, $"Payout hold active until {holdUntil:u}", actor);
                    items.Add(heldItem);
                    db.PayoutItems.Add(heldItem);
                }
                else
                {
                    var payRef = $"B2C-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..16].ToUpperInvariant();
                    var paidItem = PayoutItem.Create(
                        batch.Id, setting.PropertyId, setting.Property.AccountId, null,
                        "Option2RentAndWater", recipientName, destType, destAcct,
                        totalGross, totalFees, totalNet,
                        $"Option 2 scheduled payout ({waterPending.Count} water tx + {pendingRentStmts.Count} rent statements)",
                        PayoutStatus.Paid, payRef, null, actor);
                    items.Add(paidItem);
                    db.PayoutItems.Add(paidItem);

                    foreach (var w in waterPending)
                    {
                        w.MarkIncludedInPayout(paidItem.Id);
                        w.MarkRemitted();
                    }
                    foreach (var rs in pendingRentStmts) rs.MarkAsPaid(payRef, $"Paid in payout batch {batch.BatchReference}", actor);
                }
            }
        }

        if (request.IncludeCaretakerRewards)
        {
            var rewardsQuery = db.CaretakerReferrals
                .Where(r => r.Status == CaretakerReferralStatus.RewardDue && r.RewardAmountKes > 0m);
            if (request.PropertyId.HasValue)
                rewardsQuery = rewardsQuery.Where(r => r.PropertyId == request.PropertyId.Value);

            var dueRewards = await rewardsQuery.ToListAsync(ct);
            foreach (var r in dueRewards)
            {
                var caretaker = await db.Persons.AsNoTracking().FirstOrDefaultAsync(p => p.Id == r.CaretakerPersonId, ct);
                var prop = await db.Properties.AsNoTracking().FirstOrDefaultAsync(p => p.Id == r.PropertyId, ct);
                var phone = caretaker?.PhoneNumber ?? r.LandlordPhoneE164;
                var name = caretaker?.FullName ?? "Caretaker";
                var payRef = $"CTK-{Guid.NewGuid():N}"[..14].ToUpperInvariant();

                var item = PayoutItem.Create(
                    batch.Id, r.PropertyId, r.AccountId, r.Id,
                    "CaretakerReward", name, "MpesaPhone", phone,
                    r.RewardAmountKes, 0m, r.RewardAmountKes,
                    $"Caretaker referral thank-you reward for {prop?.Name ?? r.LandlordName}",
                    PayoutStatus.Paid, payRef, null, actor);
                items.Add(item);
                db.PayoutItems.Add(item);

                r.MarkRewardPaid(actor);
                db.PropertyActivities.Add(PropertyActivity.Log(
                    r.PropertyId, r.AccountId, "CaretakerRewardPaid",
                    $"Paid KES {r.RewardAmountKes:N0} referral reward to {name} ({payRef})", actor));

                if (smsGateway != null && !string.IsNullOrWhiteSpace(caretaker?.PhoneNumber))
                {
                    try
                    {
                        await smsGateway.SendSmsAsync(
                            PhoneNormalizer.NormalizeDigits(caretaker.PhoneNumber),
                            $"MajiLedger: Your referral reward of KES {r.RewardAmountKes:N0} for {prop?.Name ?? "referred property"} has been sent (Ref {payRef}). Thank you!", ct);
                    }
                    catch { }
                }
            }
        }

        batch.FinalizeTotals(items.Where(i => i.Status == PayoutStatus.Paid).Sum(i => i.NetPayoutKes), items.Count);
        await db.SaveChangesAsync(ct);

        return MapBatch(batch, items);
    }

    internal static PayoutBatchDto MapBatch(PayoutBatch b, List<PayoutItem> items) =>
        new(b.Id, b.BatchReference, b.PayoutKind, b.TotalNetAmountKes, b.ItemCount, b.Status, b.ExecutedAtUtc, b.ExecutedBy,
            items.Select(i => new PayoutItemDto(
                i.Id, i.PropertyId, i.ItemType, i.RecipientName, i.DestinationType, i.DestinationAccount,
                i.GrossAmountKes, i.FeesAndDeductionsKes, i.NetPayoutKes, i.Description, i.Status,
                i.ProviderRef, i.HoldOrFailureReason, i.ProcessedAtUtc)).ToList());
}

public class GetPayoutFinanceOverviewHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetPayoutFinanceOverviewQuery, PayoutOverviewDto>
{
    public async Task<PayoutOverviewDto> Handle(GetPayoutFinanceOverviewQuery request, CancellationToken ct)
    {
        var accessible = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
        if (request.PropertyId.HasValue && accessible.Contains(request.PropertyId.Value))
            accessible = [request.PropertyId.Value];

        var props = await db.Properties.AsNoTracking()
            .Where(p => accessible.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name, ct);

        var contracts = (await db.ManagementContracts.AsNoTracking()
                .Where(c => accessible.Contains(c.PropertyId))
                .ToListAsync(ct))
            .Select(c => new ManagementContractDto(
                c.Id, c.PropertyId, props.GetValueOrDefault(c.PropertyId, "Property"),
                c.ContractType, c.CommissionPercent, c.RemittanceDayOfMonth,
                c.ExpenseApprovalLimitKes, c.ContractFileName, c.Notes, c.UpdatedAt ?? c.CreatedAt,
                c.CommissionModel, c.FixedCommissionAmountKes))
            .ToList();

        var statements = (await db.OwnerRemittanceStatements.AsNoTracking()
                .Where(s => accessible.Contains(s.PropertyId))
                .OrderByDescending(s => s.BillingPeriod)
                .Take(100)
                .ToListAsync(ct))
            .Select(s => GenerateOwnerRemittanceStatementHandler.MapStatement(s, props.GetValueOrDefault(s.PropertyId, "Property")))
            .ToList();

        var expenses = (await db.PropertyExpenses.AsNoTracking()
                .Include(e => e.Apartment)
                .Where(e => accessible.Contains(e.PropertyId))
                .OrderByDescending(e => e.ExpenseDateUtc)
                .Take(150)
                .ToListAsync(ct))
            .Select(e => SubmitPropertyExpenseHandler.MapExpenseDto(e, props.GetValueOrDefault(e.PropertyId, "Property"), e.Apartment?.UnitNumber))
            .ToList();

        var dueRewards = await db.CaretakerReferrals.AsNoTracking()
            .Where(r => r.Status == CaretakerReferralStatus.RewardDue || r.Status == CaretakerReferralStatus.RewardPaid)
            .OrderByDescending(r => r.CreatedAt)
            .Take(50)
            .Select(r => new PendingCaretakerRewardDto(
                r.Id, props.GetValueOrDefault(r.PropertyId, r.LandlordName),
                r.LandlordName, r.RewardAmountKes, r.Status, r.AcceptedAtUtc))
            .ToListAsync(ct);

        var batches = await db.PayoutBatches.AsNoTracking()
            .Include(b => b.Items)
            .OrderByDescending(b => b.ExecutedAtUtc)
            .Take(20)
            .ToListAsync(ct);

        var batchDtos = batches
            .Select(b => RunScheduledPayoutsHandler.MapBatch(b, b.Items.ToList()))
            .ToList();

        var isAccountant = await FinanceRoleHelper.IsAccountantReadOnlyAsync(db, currentUser, ct);

        return new PayoutOverviewDto(batchDtos, dueRewards, statements, expenses, contracts, isAccountant);
    }
}

public class SubmitTenantMaintenanceReportHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<SubmitTenantMaintenanceReportCommand, Guid>
{
    public async Task<Guid> Handle(SubmitTenantMaintenanceReportCommand request, CancellationToken ct)
    {
        Tenancy? tenancy = null;
        if (currentUser.TenantId.HasValue)
        {
            tenancy = await db.Tenancies
                .Include(t => t.Apartment).ThenInclude(a => a.Building)
                .Where(t => t.TenantId == currentUser.TenantId.Value &&
                            (t.Status == TenancyStatus.Active || t.Status == TenancyStatus.NoticeGiven))
                .OrderByDescending(t => t.StartDate)
                .FirstOrDefaultAsync(ct);
        }

        if (tenancy == null && Guid.TryParse(currentUser.UserId, out var uid))
        {
            tenancy = await db.Tenancies
                .Include(t => t.Apartment).ThenInclude(a => a.Building)
                .Include(t => t.Tenant)
                .Where(t => t.Tenant.UserId == uid &&
                            (t.Status == TenancyStatus.Active || t.Status == TenancyStatus.NoticeGiven))
                .OrderByDescending(t => t.StartDate)
                .FirstOrDefaultAsync(ct);
        }

        if (tenancy == null)
            throw new NotFoundException("ActiveTenancy", currentUser.UserId ?? "unknown");

        var title = string.IsNullOrWhiteSpace(request.Title)
            ? $"{request.Category} issue - Unit {tenancy.Apartment.UnitNumber}"
            : request.Title.Trim();

        var req = MaintenanceRequest.Create(
            tenancy.Apartment.Building.PropertyId,
            request.Category,
            request.Priority,
            title,
            request.Description,
            currentUser.Email ?? currentUser.UserId ?? "Tenant",
            tenancy.Apartment.BuildingId,
            tenancy.ApartmentId,
            tenancy.Id,
            tenancy.TenantId,
            request.EstimatedCost);

        db.MaintenanceRequests.Add(req);
        await db.SaveChangesAsync(ct);
        return req.Id;
    }
}

public class TenancyLeaseDocumentHandlers(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetTenancyLeasesQuery, List<TenancyLeaseDocDto>>,
      IRequestHandler<UploadTenancyLeaseCommand, TenancyLeaseDocDto>,
      IRequestHandler<GetTenancyLeaseFileQuery, (string FileName, string ContentType, byte[] Bytes)>,
      IRequestHandler<DeleteTenancyLeaseCommand, Unit>
{
    public async Task<List<TenancyLeaseDocDto>> Handle(GetTenancyLeasesQuery request, CancellationToken ct)
    {
        return await db.TenancyLeaseDocuments.AsNoTracking()
            .Where(d => d.TenancyId == request.TenancyId && !d.IsDeleted)
            .OrderByDescending(d => d.CreatedAt)
            .Select(d => new TenancyLeaseDocDto(
                d.Id, d.TenancyId, d.Title, d.DocumentCategory, d.FileName,
                d.ContentType, d.FileSizeBytes, d.SignedByTenantAtUtc, d.UploadedBy, d.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<TenancyLeaseDocDto> Handle(UploadTenancyLeaseCommand request, CancellationToken ct)
    {
        await FinanceRoleHelper.EnsureCanWriteFinanceAsync(db, currentUser, ct);
        var tenancy = await db.Tenancies
            .Include(t => t.Apartment).ThenInclude(a => a.Building)
            .FirstOrDefaultAsync(t => t.Id == request.TenancyId, ct)
            ?? throw new NotFoundException(nameof(Tenancy), request.TenancyId);

        var propId = tenancy.Apartment.Building.PropertyId;
        var actor = currentUser.Email ?? currentUser.UserId ?? "Manager";

        var doc = TenancyLeaseDocument.Create(
            tenancy.Id, propId, request.Title, request.DocumentCategory,
            request.FileName, request.ContentType, request.FileSizeBytes,
            request.FileDataUrl, request.SignedByTenantAtUtc, actor);

        db.TenancyLeaseDocuments.Add(doc);
        await db.SaveChangesAsync(ct);

        return new TenancyLeaseDocDto(
            doc.Id, doc.TenancyId, doc.Title, doc.DocumentCategory, doc.FileName,
            doc.ContentType, doc.FileSizeBytes, doc.SignedByTenantAtUtc, doc.UploadedBy, doc.CreatedAt);
    }

    public async Task<(string FileName, string ContentType, byte[] Bytes)> Handle(GetTenancyLeaseFileQuery request, CancellationToken ct)
    {
        var doc = await db.TenancyLeaseDocuments.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == request.DocumentId && !d.IsDeleted, ct)
            ?? throw new NotFoundException(nameof(TenancyLeaseDocument), request.DocumentId);

        var raw = doc.FileDataUrl;
        var commaIdx = raw.IndexOf(',');
        var base64 = commaIdx >= 0 ? raw[(commaIdx + 1)..] : raw;
        var bytes = Convert.FromBase64String(base64);
        return (doc.FileName, doc.ContentType, bytes);
    }

    public async Task<Unit> Handle(DeleteTenancyLeaseCommand request, CancellationToken ct)
    {
        await FinanceRoleHelper.EnsureCanWriteFinanceAsync(db, currentUser, ct);
        var doc = await db.TenancyLeaseDocuments.FirstOrDefaultAsync(d => d.Id == request.DocumentId, ct)
            ?? throw new NotFoundException(nameof(TenancyLeaseDocument), request.DocumentId);
        doc.SoftDelete(currentUser.Email ?? currentUser.UserId ?? "Manager");
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class GetAccountantExportDatasetHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetAccountantExportDatasetQuery, AccountantExportDatasetDto>
{
    public async Task<AccountantExportDatasetDto> Handle(GetAccountantExportDatasetQuery request, CancellationToken ct)
    {
        var overview = await new GetPayoutFinanceOverviewHandler(db, currentUser)
            .Handle(new GetPayoutFinanceOverviewQuery(request.PropertyId), ct);

        var commReport = await new GetFinanceWaterCommissionReportHandler(db, currentUser)
            .Handle(new GetFinanceWaterCommissionReportQuery(request.PropertyId), ct);

        var remittances = string.IsNullOrWhiteSpace(request.BillingPeriod)
            ? overview.RemittanceStatements
            : overview.RemittanceStatements.Where(r => r.BillingPeriod == request.BillingPeriod).ToList();

        var payoutItems = overview.RecentBatches.SelectMany(b => b.Items).ToList();

        return new AccountantExportDatasetDto(
            DateTime.UtcNow.ToString("O"),
            request.BillingPeriod ?? "AllPeriods",
            remittances,
            commReport.Entries,
            overview.Expenses,
            payoutItems);
    }
}

public class GetCommissionLedgerHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetCommissionLedgerQuery, CommissionLedgerDto>
{
    public async Task<CommissionLedgerDto> Handle(GetCommissionLedgerQuery request, CancellationToken ct)
    {
        var accessible = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
        if (request.PropertyId.HasValue)
        {
            accessible = accessible.Contains(request.PropertyId.Value) ? [request.PropertyId.Value] : [];
        }

        var billingPeriod = string.IsNullOrWhiteSpace(request.BillingPeriod)
            ? DateTime.UtcNow.ToString("yyyy-MM", CultureInfo.InvariantCulture)
            : request.BillingPeriod.Trim();

        var parts = billingPeriod.Split('-');
        if (parts.Length != 2 || !int.TryParse(parts[0], out var year) || !int.TryParse(parts[1], out var month) || month is < 1 or > 12)
            throw new ValidationException("BillingPeriod", "Billing period must follow 'YYYY-MM' format.");

        var periodStart = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        var periodEnd = new DateTime(year, month, DateTime.DaysInMonth(year, month), 23, 59, 59, DateTimeKind.Utc);

        var properties = await db.Properties.AsNoTracking()
            .Where(p => accessible.Contains(p.Id) && p.IsActive)
            .OrderBy(p => p.Name)
            .ToListAsync(ct);

        var contracts = await db.ManagementContracts.AsNoTracking()
            .Where(c => accessible.Contains(c.PropertyId) && c.IsActive)
            .ToDictionaryAsync(c => c.PropertyId, ct);

        var ownerships = await db.PropertyOwnerships.AsNoTracking()
            .Include(po => po.Owner)
            .Where(po => accessible.Contains(po.PropertyId) && po.EffectiveTo == null)
            .ToListAsync(ct);
        var ownerByProp = ownerships
            .GroupBy(po => po.PropertyId)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.Role).First().Owner?.FullName);

        var existingStmts = await db.OwnerRemittanceStatements.AsNoTracking()
            .Where(s => accessible.Contains(s.PropertyId) && s.BillingPeriod == billingPeriod)
            .ToDictionaryAsync(s => s.PropertyId, ct);

        var rentByProp = await db.RentPayments.AsNoTracking()
            .Where(p => accessible.Contains(p.PropertyId) &&
                        p.PaymentStatus == RentPaymentStatus.Confirmed &&
                        p.PaymentDate >= periodStart && p.PaymentDate <= periodEnd)
            .GroupBy(p => p.PropertyId)
            .Select(g => new { PropertyId = g.Key, Total = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.PropertyId, x => x.Total, ct);

        var expensesByProp = await db.PropertyExpenses.AsNoTracking()
            .Where(e => accessible.Contains(e.PropertyId) &&
                        (e.Status == PropertyExpenseStatus.Approved || e.Status == PropertyExpenseStatus.DeductedInStatement) &&
                        e.ExpenseDateUtc >= periodStart && e.ExpenseDateUtc <= periodEnd)
            .GroupBy(e => e.PropertyId)
            .Select(g => new { PropertyId = g.Key, Total = g.Sum(x => x.AmountKes) })
            .ToDictionaryAsync(x => x.PropertyId, x => x.Total, ct);

        var entries = new List<CommissionEntryDto>();
        var fullControlCount = 0;
        var collectionOnlyCount = 0;

        foreach (var prop in properties)
        {
            contracts.TryGetValue(prop.Id, out var contract);
            var contractType = contract?.ContractType ?? ManagementContractType.CollectionOnly;
            var commModel = contract?.CommissionModel ?? ManagementCommissionType.Percentage;
            var commPct = contract?.CommissionPercent ?? 10m;
            var fixedFee = contract?.FixedCommissionAmountKes ?? 0m;

            if (contractType == ManagementContractType.FullControl) fullControlCount++;
            else collectionOnlyCount++;

            existingStmts.TryGetValue(prop.Id, out var stmt);
            var grossRent = stmt?.GrossRentCollectedKes ?? rentByProp.GetValueOrDefault(prop.Id, 0m);
            var expenses = stmt?.ApprovedExpensesKes ?? expensesByProp.GetValueOrDefault(prop.Id, 0m);

            var fee = contractType == ManagementContractType.FullControl
                ? (stmt != null ? stmt.ManagementCommissionKes : (contract != null ? contract.CalculateManagementFee(grossRent) : Math.Round(grossRent * 0.10m, 2)))
                : 0m;

            var netDue = contractType == ManagementContractType.FullControl
                ? (stmt?.NetRemittanceDueKes ?? Math.Round(grossRent - fee - expenses, 2))
                : 0m;

            var statusLabel = contractType == ManagementContractType.CollectionOnly
                ? "Paid straight to owner"
                : (stmt?.Status ?? "Calculated (Not yet generated)");

            entries.Add(new CommissionEntryDto(
                prop.Id,
                prop.Name,
                ownerByProp.GetValueOrDefault(prop.Id),
                contractType,
                commModel,
                commPct,
                fixedFee,
                billingPeriod,
                grossRent,
                fee,
                expenses,
                netDue,
                statusLabel));
        }

        return new CommissionLedgerDto(
            billingPeriod,
            entries.Sum(e => e.GrossRentCollectedKes),
            entries.Sum(e => e.CalculatedCommissionKes),
            fullControlCount,
            collectionOnlyCount,
            entries);
    }
}

public static class ManagerAccountHelper
{
    public static async Task<Account> ResolveCallerAccountAsync(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        CancellationToken ct)
    {
        Account? account = null;

        if (Guid.TryParse(currentUser.UserId, out var uid))
        {
            var user = await db.ApplicationUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == uid, ct);
            if (user?.PersonId.HasValue == true)
            {
                account = await db.Accounts
                    .FirstOrDefaultAsync(a => a.PrimaryPersonId == user.PersonId.Value && a.IsActive, ct);
            }

            if (account == null)
            {
                var roleAccountId = await db.PropertyRoles.AsNoTracking()
                    .Where(pr => pr.ApplicationUserId == uid && pr.Status == PropertyRoleStatus.Active)
                    .Select(pr => (Guid?)pr.AccountId)
                    .FirstOrDefaultAsync(ct);
                if (roleAccountId.HasValue)
                    account = await db.Accounts.FirstOrDefaultAsync(a => a.Id == roleAccountId.Value && a.IsActive, ct);
            }
        }

        if (account == null)
        {
            var accessibleIds = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
            if (accessibleIds.Count > 0)
            {
                var prop = await db.Properties
                    .FirstOrDefaultAsync(p => accessibleIds.Contains(p.Id) && p.AccountId != null, ct);
                if (prop?.AccountId != null)
                {
                    account = await db.Accounts.FirstOrDefaultAsync(a => a.Id == prop.AccountId.Value && a.IsActive, ct);
                }
                else if (accessibleIds.Count > 0)
                {
                    var firstProp = await db.Properties.FirstOrDefaultAsync(p => accessibleIds.Contains(p.Id), ct);
                    if (firstProp != null)
                        account = await SetupAccessHelper.EnsureAccountForPropertyAsync(db, firstProp, currentUser, ct);
                }
            }
        }

        return account ?? throw new NotFoundException("Account", currentUser.UserId ?? "unknown");
    }
}

public class GetManagerPayoutProfileHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetManagerPayoutProfileQuery, ManagerPayoutProfileDto>
{
    public async Task<ManagerPayoutProfileDto> Handle(GetManagerPayoutProfileQuery request, CancellationToken ct)
    {
        var accessible = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
        var account = await ManagerAccountHelper.ResolveCallerAccountAsync(db, currentUser, ct);

        var contracts = await db.ManagementContracts.AsNoTracking()
            .Where(c => accessible.Contains(c.PropertyId) && c.IsActive)
            .ToListAsync(ct);

        var fullControlCount = contracts.Count(c => c.ContractType == ManagementContractType.FullControl);
        var collectionOnlyCount = Math.Max(0, accessible.Count - fullControlCount);

        var history = await db.PayoutItems.AsNoTracking()
            .Where(i => (i.AccountId == account.Id || (i.PropertyId.HasValue && accessible.Contains(i.PropertyId.Value))) &&
                        !i.IsDeleted)
            .OrderByDescending(i => i.CreatedAt)
            .Take(100)
            .Select(i => new PayoutItemDto(
                i.Id, i.PropertyId, i.ItemType, i.RecipientName, i.DestinationType,
                i.DestinationAccount, i.GrossAmountKes, i.FeesAndDeductionsKes,
                i.NetPayoutKes, i.Description, i.Status, i.ProviderRef,
                i.HoldOrFailureReason, i.ProcessedAtUtc))
            .ToListAsync(ct);

        return new ManagerPayoutProfileDto(
            account.Id,
            account.Name,
            fullControlCount > 0,
            fullControlCount,
            collectionOnlyCount,
            account.ManagerPayoutMethod,
            account.ManagerPayoutBankName,
            account.ManagerPayoutAccountNumber,
            account.ManagerPayoutAccountReference,
            account.ManagerPayoutAccountName,
            account.ManagerPayoutSchedule,
            account.ManagerPayoutDayOfMonth,
            account.IsManagerPayoutHeld(DateTime.UtcNow),
            account.ManagerPayoutHoldUntilUtc,
            account.ManagerPayoutUpdatedAtUtc,
            history);
    }
}

public class SaveManagerPayoutProfileHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<SaveManagerPayoutProfileCommand, ManagerPayoutProfileDto>
{
    public async Task<ManagerPayoutProfileDto> Handle(SaveManagerPayoutProfileCommand request, CancellationToken ct)
    {
        await FinanceRoleHelper.EnsureCanWriteFinanceAsync(db, currentUser, ct);
        await StepUpSecurityHelper.RequireStepUpIfConfiguredAsync(db, currentUser, "update manager payout details", ct);

        if (string.IsNullOrWhiteSpace(request.AccountNumber))
            throw new ValidationException("AccountNumber", "Enter your bank account number, PayBill shortcode, or M-Pesa number.");

        var account = await ManagerAccountHelper.ResolveCallerAccountAsync(db, currentUser, ct);
        var prevDest = account.ManagerPayoutAccountNumber;
        var actor = currentUser.Email ?? currentUser.UserId ?? "Manager";

        account.UpdateManagerPayoutProfile(
            request.PayoutMethod,
            request.BankName,
            request.AccountNumber,
            request.AccountReference,
            request.BeneficiaryName,
            request.PayoutSchedule,
            request.PayoutDayOfMonth,
            enforce48HourHoldOnChange: true,
            updatedBy: actor);

        if (!string.IsNullOrWhiteSpace(prevDest) &&
            !string.Equals(prevDest.Trim(), request.AccountNumber.Trim(), StringComparison.OrdinalIgnoreCase) &&
            Guid.TryParse(currentUser.UserId, out var uid))
        {
            var alertMsg = $"Manager payout destination changed from {prevDest} to {request.AccountNumber.Trim()}. Automatic payouts held for 48 hours.";
            bool smsSent = false;
            var notifyPhone = await db.ApplicationUsers.AsNoTracking()
                .Where(u => u.Id == uid)
                .Select(u => u.PhoneNumber)
                .FirstOrDefaultAsync(ct);

            if (smsGateway != null && !string.IsNullOrWhiteSpace(notifyPhone))
            {
                try
                {
                    await smsGateway.SendSmsWithSenderAsync(
                        PhoneNormalizer.NormalizeDigits(notifyPhone), alertMsg, account.ActiveSenderId, ct);
                    smsSent = true;
                }
                catch { }
            }

            db.SecurityAlertEvents.Add(SecurityAlertEvent.Create(
                uid, null, "PayoutAccountChanged", "High",
                "Manager payout destination changed — 48h security hold applied",
                alertMsg, smsSent, null, actor));
        }

        await db.SaveChangesAsync(ct);

        return await new GetManagerPayoutProfileHandler(db, currentUser)
            .Handle(new GetManagerPayoutProfileQuery(), ct);
    }
}
