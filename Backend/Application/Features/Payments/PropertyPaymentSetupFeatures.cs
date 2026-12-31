using System.Globalization;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.Security;
using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.Payments;

// ── Shared FIFO Rent Allocation Helper ────────────────────────────────────────

public static class RentAllocationHelper
{
    public static async Task<RentPayment> RecordMatchedPaymentAsync(
        IApplicationDbContext db,
        Tenancy tenancy,
        decimal amount,
        RentPaymentMethod method,
        DateTime paymentDate,
        string providerReceipt,
        string? payerPhone,
        string? payerName,
        string? notes,
        string recordedBy,
        ISmsGatewayService? smsGateway,
        CancellationToken ct)
    {
        var propertyId = tenancy.Apartment.PropertyId ?? tenancy.Apartment.Building.PropertyId;
        var seq = Random.Shared.Next(10000, 99999);
        var paymentRef = $"PAY-{paymentDate:yyyyMM}-{seq}";
        var receiptNo = $"RCP-{paymentDate:yyyyMM}-{seq}";

        var payment = RentPayment.Create(
            paymentReference: paymentRef,
            tenancyId: tenancy.Id,
            tenantId: tenancy.TenantId,
            propertyId: propertyId,
            apartmentId: tenancy.ApartmentId,
            amount: amount,
            paymentMethod: method,
            paymentDate: paymentDate,
            receiptNumber: receiptNo,
            transactionReference: providerReceipt,
            payerName: payerName,
            payerPhoneNumber: payerPhone,
            notes: notes,
            recordedByUserId: recordedBy,
            initialStatus: RentPaymentStatus.Confirmed);

        db.RentPayments.Add(payment);

        var openCharges = await db.RentCharges
            .Where(c => c.TenancyId == tenancy.Id &&
                        c.Status != RentChargeStatus.Paid &&
                        c.Status != RentChargeStatus.Cancelled)
            .OrderBy(c => c.BillingDate)
            .ThenBy(c => c.DueDate)
            .ToListAsync(ct);

        var remaining = amount;
        foreach (var charge in openCharges)
        {
            if (remaining <= 0m) break;
            var toAllocate = Math.Min(remaining, charge.OutstandingAmount);
            if (toAllocate <= 0m) continue;

            charge.ApplyPayment(toAllocate);
            payment.Allocate(toAllocate);
            db.PaymentAllocations.Add(PaymentAllocation.Create(payment.Id, charge.Id, toAllocate, paymentDate, recordedBy));
            remaining -= toAllocate;
        }

        if (remaining > 0m)
        {
            var creditRef = $"CRD-{paymentDate:yyyyMM}-{Random.Shared.Next(10000, 99999)}";
            db.TenantCredits.Add(TenantCredit.Create(
                creditRef, tenancy.TenantId, propertyId, remaining,
                $"Overpayment credit from {providerReceipt}",
                tenancyId: tenancy.Id,
                sourcePaymentId: payment.Id));
        }

        await db.SaveChangesAsync(ct);

        if (smsGateway != null && !string.IsNullOrWhiteSpace(tenancy.Tenant?.PhoneNumber ?? payerPhone))
        {
            try
            {
                var targetPhone = PhoneNormalizer.NormalizeDigits(tenancy.Tenant?.PhoneNumber ?? payerPhone!);
                var balanceAfter = await db.RentCharges.AsNoTracking()
                    .Where(c => c.TenancyId == tenancy.Id && c.Status != RentChargeStatus.Paid && c.Status != RentChargeStatus.Cancelled)
                    .SumAsync(c => c.Amount - c.AmountPaid, ct);
                var senderId = Domain.Entities.Account.DefaultSharedSenderId;
                var propAccountId = tenancy.Apartment.Building.Property?.AccountId;
                if (propAccountId.HasValue)
                {
                    senderId = await db.Accounts.AsNoTracking()
                        .Where(a => a.Id == propAccountId.Value)
                        .Select(a => a.ActiveSenderId)
                        .FirstOrDefaultAsync(ct) ?? Domain.Entities.Account.DefaultSharedSenderId;
                }

                var sms =
                    $"MajiLedger: Received KES {amount:N0} for {tenancy.Apartment.UnitNumber}. " +
                    $"Receipt {receiptNo} (Ref {providerReceipt}). Balance: KES {balanceAfter:N0}. Moving out? Reply EXIT.";
                await smsGateway.SendSmsWithSenderAsync(targetPhone, sms, senderId, ct);
            }
            catch
            {
                // Keep confirmed payment durable even if receipt SMS dispatch fails
            }
        }

        return payment;
    }

    public static async Task<Apartment?> ResolveUnitByReferenceAsync(
        IApplicationDbContext db,
        Guid? propertyIdScope,
        string reference,
        string? ownPrefix,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reference))
            return null;

        var clean = reference.Trim();
        if (!string.IsNullOrWhiteSpace(ownPrefix) &&
            clean.StartsWith(ownPrefix + "-", StringComparison.OrdinalIgnoreCase))
        {
            clean = clean[(ownPrefix.Length + 1)..].Trim();
        }
        else if (clean.StartsWith("H2O-", StringComparison.OrdinalIgnoreCase))
        {
            clean = clean[4..].Trim();
        }

        var query = db.Apartments
            .Include(a => a.Building).ThenInclude(b => b.Property)
            .Include(a => a.Tenancies.Where(t => t.Status == TenancyStatus.Active)).ThenInclude(t => t.Tenant)
            .Where(a => !a.IsArchived && !a.IsDeleted);

        if (propertyIdScope.HasValue)
            query = query.Where(a => a.PropertyId == propertyIdScope.Value);

        var candidates = await query.ToListAsync(ct);

        // Exact unit label match, or PropertyCode-UnitNumber match
        return candidates.FirstOrDefault(a =>
                   a.UnitNumber.Equals(clean, StringComparison.OrdinalIgnoreCase) ||
                   (!string.IsNullOrWhiteSpace(a.Building.Property.PropertyCode) &&
                    clean.Equals($"{a.Building.Property.PropertyCode}-{a.UnitNumber}", StringComparison.OrdinalIgnoreCase)));
    }
}

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record PropertyPaymentSettingDto(
    Guid Id,
    Guid PropertyId,
    string PropertyName,
    PaymentCollectionOption RentCollectionOption,
    bool IsConfigured,
    string? OwnShortCode,
    bool OwnShortCodeIsTill,
    string? OwnAccountReferencePrefix,
    string SpaceKcPaybillNumber,
    bool UseUnitLabelAsDefaultAccountNumber,
    PayoutFrequency PayoutSchedule,
    int PayoutDayOfMonth,
    string PayoutDestinationType,
    string? PayoutDestinationAccount,
    string? PayoutDestinationName,
    bool IsPayoutHeld,
    DateTime? PayoutHoldUntilUtc,
    WaterCommissionModel WaterCommissionModel,
    decimal WaterCommissionRateValue,
    string? MeterAgreementReference,
    string SampleUnitPaymentInstruction);

public record WaterCommissionEntryDto(
    Guid Id,
    Guid PropertyId,
    string PropertyName,
    Guid WaterPurchaseId,
    string UnitNumber,
    string ProviderRef,
    decimal GrossAmountKes,
    WaterCommissionModel CommissionModel,
    decimal CommissionRateValue,
    decimal SpaceKcCommissionKes,
    decimal LandlordNetShareKes,
    string? MeterAgreementReference,
    string SettlementStatus,
    DateTime OccurredAtUtc);

public record WaterCommissionReportDto(
    decimal TotalGrossWaterKes,
    decimal TotalSpaceKcCommissionKes,
    decimal TotalLandlordNetShareKes,
    int TransactionCount,
    List<WaterCommissionEntryDto> Entries);

public record MpesaStatementRowInput(
    string ProviderReceipt,
    DateTime PaidAtUtc,
    decimal AmountKes,
    string? AccountReference,
    string? PayerPhone,
    string? PayerName);

public record MpesaStatementItemDto(
    Guid Id,
    Guid PropertyId,
    string ProviderReceipt,
    DateTime PaidAtUtc,
    decimal AmountKes,
    string? AccountReference,
    string? PayerPhone,
    string? PayerName,
    string MatchStatus,
    string? MatchedUnitLabel,
    Guid? MatchedRentPaymentId);

public record PropertyPaymentOverviewDto(
    PropertyPaymentSettingDto Setting,
    List<PropertyBriefOptionDto> PortfolioProperties,
    WaterCommissionReportDto WaterCommissions,
    List<MpesaStatementItemDto> StatementImports);

// ── Queries & Commands ────────────────────────────────────────────────────────

public record GetPropertyPaymentOverviewQuery(Guid? PropertyId = null) : IRequest<PropertyPaymentOverviewDto?>;

public record SavePropertyPaymentSetupCommand(
    Guid PropertyId,
    PaymentCollectionOption RentCollectionOption,
    string? OwnShortCode,
    bool OwnShortCodeIsTill,
    string? OwnAccountReferencePrefix,
    bool UseUnitLabelAsDefaultAccountNumber,
    PayoutFrequency PayoutSchedule,
    int PayoutDayOfMonth,
    string PayoutDestinationType,
    string? PayoutDestinationAccount,
    string? PayoutDestinationName) : IRequest<PropertyPaymentSettingDto>;

public record UpdateWaterCommissionAgreementCommand(
    Guid PropertyId,
    WaterCommissionModel Model,
    decimal RateValue,
    string? MeterAgreementReference) : IRequest<PropertyPaymentSettingDto>;

public record UploadOption1MpesaStatementCommand(
    Guid PropertyId,
    List<MpesaStatementRowInput> Rows) : IRequest<List<MpesaStatementItemDto>>;

public record ManuallyMatchStatementItemCommand(
    Guid StatementItemId,
    Guid ApartmentId) : IRequest<MpesaStatementItemDto>;

public record GetFinanceWaterCommissionReportQuery(
    Guid? PropertyId = null,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null) : IRequest<WaterCommissionReportDto>;

// ── Handlers ──────────────────────────────────────────────────────────────────

public static class PaymentSettingMapper
{
    public static async Task<PropertyPaymentSetting> EnsureSettingAsync(
        IApplicationDbContext db,
        Property prop,
        CancellationToken ct)
    {
        var setting = await db.PropertyPaymentSettings.FirstOrDefaultAsync(s => s.PropertyId == prop.Id, ct);
        if (setting != null) return setting;

        setting = PropertyPaymentSetting.CreateDefault(prop.Id, prop.AccountId, "System");
        var livePaybill = (await db.SystemSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "SpaceKcPaybillShortCode", ct))?.Value;
        if (!string.IsNullOrWhiteSpace(livePaybill) && !string.Equals(livePaybill, PropertyPaymentSetting.DefaultSpaceKcPaybill, StringComparison.Ordinal))
        {
            setting.UpdatePaymentSetup(
                setting.RentCollectionOption, setting.OwnShortCode, setting.OwnShortCodeIsTill,
                setting.OwnAccountReferencePrefix, livePaybill, setting.UseUnitLabelAsDefaultAccountNumber,
                setting.PayoutSchedule, setting.PayoutDayOfMonth, setting.PayoutDestinationType,
                setting.PayoutDestinationAccount, setting.PayoutDestinationName, false, "System");
        }
        db.PropertyPaymentSettings.Add(setting);
        await db.SaveChangesAsync(ct);
        return setting;
    }

    public static PropertyPaymentSettingDto ToDto(PropertyPaymentSetting s, string propName) =>
        new(
            s.Id,
            s.PropertyId,
            propName,
            s.RentCollectionOption,
            s.IsConfigured,
            s.OwnShortCode,
            s.OwnShortCodeIsTill,
            s.OwnAccountReferencePrefix,
            s.SpaceKcPaybillNumber,
            s.UseUnitLabelAsDefaultAccountNumber,
            s.PayoutSchedule,
            s.PayoutDayOfMonth,
            s.PayoutDestinationType,
            s.PayoutDestinationAccount,
            s.PayoutDestinationName,
            s.IsPayoutHeld(DateTime.UtcNow),
            s.PayoutHoldUntilUtc,
            s.WaterCommissionModel,
            s.WaterCommissionRateValue,
            s.MeterAgreementReference,
            s.FormatPaymentInstructions("A101"));
}

public class GetPropertyPaymentOverviewHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetPropertyPaymentOverviewQuery, PropertyPaymentOverviewDto?>
{
    public async Task<PropertyPaymentOverviewDto?> Handle(GetPropertyPaymentOverviewQuery request, CancellationToken ct)
    {
        var accessible = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
        if (accessible.Count == 0) return null;

        var portfolio = await db.Properties.AsNoTracking()
            .Where(p => accessible.Contains(p.Id) && p.IsActive)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new PropertyBriefOptionDto(p.Id, p.Name, p.SetupStatus, p.VerificationLevel))
            .ToListAsync(ct);
        if (portfolio.Count == 0) return null;

        var selectedId = request.PropertyId.HasValue && accessible.Contains(request.PropertyId.Value)
            ? request.PropertyId.Value
            : portfolio[0].Id;

        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, selectedId, ct);
        var setting = await PaymentSettingMapper.EnsureSettingAsync(db, prop, ct);

        var commissionReport = await new GetFinanceWaterCommissionReportHandler(db, currentUser)
            .Handle(new GetFinanceWaterCommissionReportQuery(prop.Id), ct);

        var imports = await db.MpesaStatementImportItems.AsNoTracking()
            .Where(i => i.PropertyId == prop.Id)
            .OrderByDescending(i => i.PaidAtUtc)
            .Take(100)
            .Select(i => new MpesaStatementItemDto(
                i.Id, i.PropertyId, i.ProviderReceipt, i.PaidAtUtc, i.AmountKes,
                i.AccountReference, i.PayerPhone, i.PayerName, i.MatchStatus,
                i.MatchedUnitLabel, i.MatchedRentPaymentId))
            .ToListAsync(ct);

        return new PropertyPaymentOverviewDto(
            PaymentSettingMapper.ToDto(setting, prop.Name),
            portfolio,
            commissionReport,
            imports);
    }
}

public class SavePropertyPaymentSetupHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<SavePropertyPaymentSetupCommand, PropertyPaymentSettingDto>
{
    public async Task<PropertyPaymentSettingDto> Handle(SavePropertyPaymentSetupCommand request, CancellationToken ct)
    {
        await StepUpSecurityHelper.RequireStepUpIfConfiguredAsync(db, currentUser, "update property payout and payment setup", ct);
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var setting = await PaymentSettingMapper.EnsureSettingAsync(db, prop, ct);

        if (request.RentCollectionOption == PaymentCollectionOption.Option1OwnPaybillOrTill &&
            string.IsNullOrWhiteSpace(request.OwnShortCode))
        {
            throw new ValidationException("Enter your own PayBill or Buy Goods Till number for Option 1.");
        }

        var spaceKcPaybill = (await db.SystemSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "SpaceKcPaybillShortCode", ct))?.Value
            ?? PropertyPaymentSetting.DefaultSpaceKcPaybill;

        var actor = currentUser.Email ?? currentUser.UserId ?? "Manager";
        setting.UpdatePaymentSetup(
            request.RentCollectionOption,
            request.OwnShortCode,
            request.OwnShortCodeIsTill,
            request.OwnAccountReferencePrefix,
            spaceKcPaybill,
            request.UseUnitLabelAsDefaultAccountNumber,
            request.PayoutSchedule,
            request.PayoutDayOfMonth,
            request.PayoutDestinationType,
            request.PayoutDestinationAccount,
            request.PayoutDestinationName,
            enforce48HourHoldOnChange: true,
            actor);

        // Keep PaymentProviderConfig in sync for Daraja shortcode matching
        var activeCode = request.RentCollectionOption == PaymentCollectionOption.Option1OwnPaybillOrTill
            ? request.OwnShortCode!.Trim()
            : spaceKcPaybill;

        if (!await db.PaymentProviderConfigs.AnyAsync(c => c.PropertyId == prop.Id && c.BusinessShortCode == activeCode && c.IsActive, ct))
        {
            db.PaymentProviderConfigs.Add(PaymentProviderConfig.Create(
                PaymentProviderType.MpesaPaybill,
                activeCode,
                request.RentCollectionOption == PaymentCollectionOption.Option1OwnPaybillOrTill
                    ? $"{prop.Name} Direct PayBill"
                    : $"{prop.Name} (SpaceKC)",
                EnvironmentType.Production,
                prop.Id,
                actor));
        }

        var isHeld = setting.IsPayoutHeld(DateTime.UtcNow);
        var holdMsg = isHeld
            ? $" (48h security hold active until {setting.PayoutHoldUntilUtc:u})"
            : string.Empty;

        if (isHeld)
        {
            Guid? actorUid = Guid.TryParse(currentUser.UserId, out var g) ? g : null;
            db.SecurityAlertEvents.Add(SecurityAlertEvent.Create(
                actorUid, prop.Id, "PayoutHoldTriggered", "Warning",
                $"48-Hour Payout Hold Activated ({prop.Name})",
                $"Payout destination updated by {actor}. Scheduled payouts are locked until {setting.PayoutHoldUntilUtc:u}.",
                false, null, actor));
        }

        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id, prop.AccountId, "PaymentSetupUpdated",
            $"Updated rent payment setup to {request.RentCollectionOption}{holdMsg}", actor));

        await db.SaveChangesAsync(ct);
        return PaymentSettingMapper.ToDto(setting, prop.Name);
    }
}

public class UpdateWaterCommissionAgreementHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<UpdateWaterCommissionAgreementCommand, PropertyPaymentSettingDto>
{
    public async Task<PropertyPaymentSettingDto> Handle(UpdateWaterCommissionAgreementCommand request, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        if (!currentUser.IsInRole("Admin") && !currentUser.IsInRole("FinanceOfficer") && !currentUser.IsInRole("SalesLead"))
            throw new ForbiddenException("Only SpaceKC Finance, Sales Lead, or Admin can modify water commission agreements.");

        var setting = await PaymentSettingMapper.EnsureSettingAsync(db, prop, ct);
        var actor = currentUser.Email ?? currentUser.UserId ?? "Finance";
        setting.UpdateWaterCommission(request.Model, request.RateValue, request.MeterAgreementReference, actor);

        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id, prop.AccountId, "WaterCommissionUpdated",
            $"Water commission set to {request.RateValue} ({request.Model})", actor, request.MeterAgreementReference));

        await db.SaveChangesAsync(ct);
        return PaymentSettingMapper.ToDto(setting, prop.Name);
    }
}

public class UploadOption1MpesaStatementHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<UploadOption1MpesaStatementCommand, List<MpesaStatementItemDto>>
{
    public async Task<List<MpesaStatementItemDto>> Handle(UploadOption1MpesaStatementCommand request, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var setting = await PaymentSettingMapper.EnsureSettingAsync(db, prop, ct);
        var actor = currentUser.Email ?? currentUser.UserId ?? "Manager";
        var results = new List<MpesaStatementItemDto>();

        var activeTenancies = await db.Tenancies
            .Include(t => t.Apartment).ThenInclude(a => a.Building)
            .Include(t => t.Tenant)
            .Where(t => t.Status == TenancyStatus.Active && t.Apartment.PropertyId == prop.Id)
            .ToListAsync(ct);

        foreach (var row in request.Rows)
        {
            if (string.IsNullOrWhiteSpace(row.ProviderReceipt) || row.AmountKes <= 0m)
                continue;

            var receipt = row.ProviderReceipt.Trim().ToUpperInvariant();
            var item = MpesaStatementImportItem.Create(
                prop.Id, receipt, row.PaidAtUtc, row.AmountKes,
                row.AccountReference, row.PayerPhone, row.PayerName, actor);

            var alreadyExists = await db.RentPayments.AnyAsync(p => p.TransactionReference == receipt, ct) ||
                                await db.MpesaStatementImportItems.AnyAsync(i => i.PropertyId == prop.Id && i.ProviderReceipt == receipt, ct);

            if (alreadyExists)
            {
                item.MarkDuplicate();
                db.MpesaStatementImportItems.Add(item);
                await db.SaveChangesAsync(ct);
                results.Add(new MpesaStatementItemDto(item.Id, prop.Id, item.ProviderReceipt, item.PaidAtUtc, item.AmountKes, item.AccountReference, item.PayerPhone, item.PayerName, item.MatchStatus, item.MatchedUnitLabel, item.MatchedRentPaymentId));
                continue;
            }

            // 1. Match by unit label or AccountReference prefix-unit
            Tenancy? matchedTenancy = null;
            if (!string.IsNullOrWhiteSpace(row.AccountReference))
            {
                var matchedApt = await RentAllocationHelper.ResolveUnitByReferenceAsync(db, prop.Id, row.AccountReference, setting.OwnAccountReferencePrefix, ct);
                if (matchedApt != null)
                    matchedTenancy = activeTenancies.FirstOrDefault(t => t.ApartmentId == matchedApt.Id);
            }

            // 2. Fallback match by payer phone number
            if (matchedTenancy == null && !string.IsNullOrWhiteSpace(row.PayerPhone))
            {
                try
                {
                    var e164 = PhoneNormalizer.ToE164(row.PayerPhone);
                    var digits = PhoneNormalizer.NormalizeDigits(row.PayerPhone);
                    matchedTenancy = activeTenancies.FirstOrDefault(t =>
                        t.Tenant.PhoneNumber == e164 || t.Tenant.PhoneNumber == digits);
                }
                catch { /* ignore invalid phone in CSV */ }
            }

            if (matchedTenancy != null)
            {
                var payment = await RentAllocationHelper.RecordMatchedPaymentAsync(
                    db, matchedTenancy, row.AmountKes, RentPaymentMethod.Mpesa,
                    row.PaidAtUtc, receipt, row.PayerPhone, row.PayerName,
                    "Option 1 M-Pesa statement auto-match", actor, smsGateway, ct);
                item.MarkMatched(matchedTenancy.ApartmentId, matchedTenancy.Apartment.UnitNumber, matchedTenancy.Id, payment.Id);
            }

            db.MpesaStatementImportItems.Add(item);
            await db.SaveChangesAsync(ct);
            results.Add(new MpesaStatementItemDto(item.Id, prop.Id, item.ProviderReceipt, item.PaidAtUtc, item.AmountKes, item.AccountReference, item.PayerPhone, item.PayerName, item.MatchStatus, item.MatchedUnitLabel, item.MatchedRentPaymentId));
        }

        return results;
    }
}

public class ManuallyMatchStatementItemHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<ManuallyMatchStatementItemCommand, MpesaStatementItemDto>
{
    public async Task<MpesaStatementItemDto> Handle(ManuallyMatchStatementItemCommand request, CancellationToken ct)
    {
        var item = await db.MpesaStatementImportItems.FirstOrDefaultAsync(i => i.Id == request.StatementItemId, ct)
            ?? throw new NotFoundException(nameof(MpesaStatementImportItem), request.StatementItemId);

        await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, item.PropertyId, ct);
        if (item.MatchStatus == "Matched")
            throw new ConflictException("Statement item is already matched.");

        var tenancy = await db.Tenancies
            .Include(t => t.Apartment).ThenInclude(a => a.Building)
            .Include(t => t.Tenant)
            .FirstOrDefaultAsync(t => t.ApartmentId == request.ApartmentId && t.Status == TenancyStatus.Active, ct)
            ?? throw new ValidationException("Selected unit does not have an active tenancy to allocate rent payment.");

        var actor = currentUser.Email ?? currentUser.UserId ?? "Manager";
        var payment = await RentAllocationHelper.RecordMatchedPaymentAsync(
            db, tenancy, item.AmountKes, RentPaymentMethod.Mpesa,
            item.PaidAtUtc, item.ProviderReceipt, item.PayerPhone, item.PayerName,
            "Option 1 M-Pesa statement manual match", actor, smsGateway, ct);

        item.MarkMatched(tenancy.ApartmentId, tenancy.Apartment.UnitNumber, tenancy.Id, payment.Id);
        await db.SaveChangesAsync(ct);

        return new MpesaStatementItemDto(
            item.Id, item.PropertyId, item.ProviderReceipt, item.PaidAtUtc, item.AmountKes,
            item.AccountReference, item.PayerPhone, item.PayerName, item.MatchStatus,
            item.MatchedUnitLabel, item.MatchedRentPaymentId);
    }
}

public class GetFinanceWaterCommissionReportHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetFinanceWaterCommissionReportQuery, WaterCommissionReportDto>
{
    public async Task<WaterCommissionReportDto> Handle(GetFinanceWaterCommissionReportQuery request, CancellationToken ct)
    {
        var query = db.WaterCommissionEntries.AsNoTracking().Include(e => e.Property).AsQueryable();

        if (!currentUser.IsInRole("Admin") && !currentUser.IsInRole("FinanceOfficer"))
        {
            var accessible = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
            query = query.Where(e => accessible.Contains(e.PropertyId));
        }

        if (request.PropertyId.HasValue)
            query = query.Where(e => e.PropertyId == request.PropertyId.Value);
        if (request.FromUtc.HasValue)
            query = query.Where(e => e.OccurredAtUtc >= request.FromUtc.Value);
        if (request.ToUtc.HasValue)
            query = query.Where(e => e.OccurredAtUtc <= request.ToUtc.Value);

        var rows = await query.OrderByDescending(e => e.OccurredAtUtc).Take(250).ToListAsync(ct);
        var entries = rows.Select(e => new WaterCommissionEntryDto(
            e.Id, e.PropertyId, e.Property.Name, e.WaterPurchaseId, e.UnitNumber, e.ProviderRef,
            e.GrossAmountKes, e.CommissionModel, e.CommissionRateValue, e.SpaceKcCommissionKes,
            e.LandlordNetShareKes, e.MeterAgreementReference, e.SettlementStatus, e.OccurredAtUtc)).ToList();

        return new WaterCommissionReportDto(
            rows.Sum(e => e.GrossAmountKes),
            rows.Sum(e => e.SpaceKcCommissionKes),
            rows.Sum(e => e.LandlordNetShareKes),
            rows.Count,
            entries);
    }
}
