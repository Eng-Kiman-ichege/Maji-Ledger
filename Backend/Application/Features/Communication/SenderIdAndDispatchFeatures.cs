using System.Globalization;
using System.Text.RegularExpressions;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.Payments;
using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Application.Features.SmsWallet;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.Communication;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record SenderIdApplicationDto(
    Guid Id,
    Guid AccountId,
    string AccountName,
    string RequestedSenderId,
    string OrganizationName,
    string? PurposeSummary,
    string CertificateFileName,
    decimal RegistrationFeeKes,
    string? FeeCheckoutRequestId,
    string? FeeMpesaReceipt,
    DateTime? FeePaidAtUtc,
    SenderIdApplicationStatus Status,
    string? RejectionReason,
    DateTime? SubmittedToCarrierAtUtc,
    DateTime? ApprovedAtUtc,
    DateTime CreatedAt);

public record SenderIdOverviewDto(
    Guid AccountId,
    string AccountName,
    string ActiveSenderId,
    bool UsingDefaultSpaceKcSenderId,
    decimal DefaultRegistrationFeeKes,
    bool CanReviewApplications,
    List<SenderIdApplicationDto> Applications);

public record RentInvoicePreviewItemDto(
    Guid TenancyId,
    Guid ApartmentId,
    string UnitNumber,
    string TenantName,
    string TenantPhone,
    decimal MonthlyRentKes,
    decimal ProratedExpectedKes,
    decimal ExistingBilledKes,
    decimal TotalArrearsKes,
    bool PaymentDetailsConfigured,
    string PaymentInstruction,
    string MessagePreview,
    string WhatsAppLink);

public record RentInvoicePreviewResponseDto(
    Guid PropertyId,
    string PropertyName,
    string BillingPeriod,
    string ActiveSenderId,
    bool PaymentDetailsConfigured,
    List<RentInvoicePreviewItemDto> Items);

public record DispatchMessageLinkDto(
    string UnitNumber,
    string TenantName,
    string PhoneNumber,
    string Message,
    string WhatsAppUrl);

public record CommunicationDispatchResultDto(
    int RecipientCount,
    int SmsSentCount,
    string Channel,
    string ActiveSenderId,
    decimal TotalAmountInvoicedKes,
    List<DispatchMessageLinkDto> Items);

public record ProratedFinalInvoiceDto(
    Guid RentChargeId,
    string ChargeReference,
    Guid TenancyId,
    string UnitNumber,
    DateTime MoveOutDateUtc,
    int OccupiedDaysInMonth,
    int TotalDaysInMonth,
    decimal ProratedRentAmountKes,
    bool SmsDispatched,
    string MessageText);

public record InboundExitSmsResultDto(
    bool MatchedExitKeyword,
    bool MatchedActiveTenancy,
    Guid? MoveOutNoticeId,
    string? UnitNumber,
    string ReplyMessage);

// ── Queries & Commands ────────────────────────────────────────────────────────

public record GetSenderIdOverviewQuery(Guid? AccountId = null) : IRequest<SenderIdOverviewDto?>;

public record SubmitSenderIdApplicationCommand(
    string RequestedSenderId,
    string OrganizationName,
    string CertificateFileName,
    string CertificateContentType,
    string CertificateDataUrlOrBase64,
    string? PurposeSummary = null,
    Guid? AccountId = null) : IRequest<SenderIdApplicationDto>;

public record InitiateSenderIdFeeStkCommand(
    Guid ApplicationId,
    string PhoneNumber) : IRequest<SenderIdApplicationDto>;

public record ConfirmSenderIdFeePaymentCommand(
    Guid ApplicationId,
    string? MpesaReceipt = null) : IRequest<SenderIdApplicationDto>;

public record ReviewSenderIdApplicationCommand(
    Guid ApplicationId,
    SenderIdApplicationStatus Decision,
    string? RejectionReason = null) : IRequest<SenderIdApplicationDto>;

public record GetMonthlyInvoicePreviewQuery(
    Guid PropertyId,
    string BillingPeriod) : IRequest<RentInvoicePreviewResponseDto>;

public record SendMonthlyRentInvoicesCommand(
    Guid PropertyId,
    string BillingPeriod,
    string Channel = "Sms") : IRequest<CommunicationDispatchResultDto>;

public record CreateProratedFinalInvoiceCommand(
    Guid TenancyId,
    DateTime MoveOutDateUtc,
    bool SendSms = true) : IRequest<ProratedFinalInvoiceDto>;

public record SendArrearsRemindersCommand(
    Guid PropertyId,
    int MinDaysOverdue = 1,
    string Channel = "Sms") : IRequest<CommunicationDispatchResultDto>;

public record SendPropertyBulkSmsCommand(
    Guid PropertyId,
    List<Guid>? ApartmentIds,
    string MessageBody,
    string Channel = "Sms") : IRequest<CommunicationDispatchResultDto>;

public record ProcessInboundExitSmsCommand(
    string FromPhone,
    string MessageText,
    DateTime? ReceivedAtUtc = null) : IRequest<InboundExitSmsResultDto>;

// ── Sender ID Handlers ────────────────────────────────────────────────────────

public class GetSenderIdOverviewHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetSenderIdOverviewQuery, SenderIdOverviewDto?>
{
    public async Task<SenderIdOverviewDto?> Handle(GetSenderIdOverviewQuery request, CancellationToken ct)
    {
        var accountId = await SmsWalletHelper.ResolveAccountIdAsync(db, currentUser, request.AccountId, ct);
        if (!accountId.HasValue) return null;

        var account = await db.Accounts.AsNoTracking().FirstAsync(a => a.Id == accountId.Value, ct);
        var canReview = currentUser.IsInRole("Admin") || currentUser.IsInRole("SalesLead");

        var feeSetting = await db.SystemSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "SenderIdRegistrationFeeKes", ct);
        var defaultFee = feeSetting != null && decimal.TryParse(feeSetting.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) && parsed > 0m
            ? parsed : 5000m;

        var appQuery = db.SenderIdApplications.AsNoTracking().Include(a => a.Account).AsQueryable();
        if (!canReview)
            appQuery = appQuery.Where(a => a.AccountId == account.Id);

        var apps = await appQuery.OrderByDescending(a => a.CreatedAt).Take(50).ToListAsync(ct);

        return new SenderIdOverviewDto(
            account.Id,
            account.Name,
            account.ActiveSenderId,
            string.Equals(account.ActiveSenderId, Domain.Entities.Account.DefaultSharedSenderId, StringComparison.OrdinalIgnoreCase),
            defaultFee,
            canReview,
            apps.Select(a => new SenderIdApplicationDto(
                a.Id, a.AccountId, a.Account.Name, a.RequestedSenderId, a.OrganizationName,
                a.PurposeSummary, a.CertificateFileName, a.RegistrationFeeKes,
                a.FeeCheckoutRequestId, a.FeeMpesaReceipt, a.FeePaidAtUtc, a.Status,
                a.RejectionReason, a.SubmittedToCarrierAtUtc, a.ApprovedAtUtc, a.CreatedAt)).ToList());
    }
}

public class SubmitSenderIdApplicationHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<SubmitSenderIdApplicationCommand, SenderIdApplicationDto>
{
    public async Task<SenderIdApplicationDto> Handle(SubmitSenderIdApplicationCommand request, CancellationToken ct)
    {
        var accountId = await SmsWalletHelper.ResolveAccountIdAsync(db, currentUser, request.AccountId, ct)
            ?? throw new NotFoundException("Account", request.AccountId ?? Guid.Empty);
        var account = await db.Accounts.AsNoTracking().FirstAsync(a => a.Id == accountId, ct);

        var cleanSender = (request.RequestedSenderId ?? string.Empty).Trim();
        if (!Regex.IsMatch(cleanSender, "^[A-Za-z0-9_-]{3,11}$"))
            throw new ValidationException("Sender ID must be 3 to 11 alphanumeric characters (letters, digits, '-' or '_').");

        var feeSetting = await db.SystemSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "SenderIdRegistrationFeeKes", ct);
        var defaultFee = feeSetting != null && decimal.TryParse(feeSetting.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) && parsed > 0m
            ? parsed : 5000m;

        var actor = currentUser.Email ?? currentUser.UserId ?? "Owner";
        var app = SenderIdApplication.Create(
            accountId,
            cleanSender,
            request.OrganizationName,
            request.CertificateFileName,
            request.CertificateContentType,
            request.CertificateDataUrlOrBase64,
            defaultFee,
            request.PurposeSummary,
            actor);

        db.SenderIdApplications.Add(app);
        await db.SaveChangesAsync(ct);

        return new SenderIdApplicationDto(
            app.Id, account.Id, account.Name, app.RequestedSenderId, app.OrganizationName,
            app.PurposeSummary, app.CertificateFileName, app.RegistrationFeeKes,
            app.FeeCheckoutRequestId, app.FeeMpesaReceipt, app.FeePaidAtUtc, app.Status,
            app.RejectionReason, app.SubmittedToCarrierAtUtc, app.ApprovedAtUtc, app.CreatedAt);
    }
}

public class InitiateSenderIdFeeStkHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IPaymentGatewayService paymentGateway)
    : IRequestHandler<InitiateSenderIdFeeStkCommand, SenderIdApplicationDto>
{
    public async Task<SenderIdApplicationDto> Handle(InitiateSenderIdFeeStkCommand request, CancellationToken ct)
    {
        var app = await db.SenderIdApplications.Include(a => a.Account)
            .FirstOrDefaultAsync(a => a.Id == request.ApplicationId, ct)
            ?? throw new NotFoundException(nameof(SenderIdApplication), request.ApplicationId);

        var digits = PhoneNormalizer.NormalizeDigits(request.PhoneNumber);
        var checkoutId = await paymentGateway.InitiatePushAsync(
            PaymentChannel.MpesaPaybill, digits, app.RegistrationFeeKes, $"SID-{app.RequestedSenderId}", ct);

        app.AttachFeeCheckout(checkoutId, currentUser.Email ?? currentUser.UserId ?? "Owner");
        await db.SaveChangesAsync(ct);

        return new SenderIdApplicationDto(
            app.Id, app.AccountId, app.Account.Name, app.RequestedSenderId, app.OrganizationName,
            app.PurposeSummary, app.CertificateFileName, app.RegistrationFeeKes,
            app.FeeCheckoutRequestId, app.FeeMpesaReceipt, app.FeePaidAtUtc, app.Status,
            app.RejectionReason, app.SubmittedToCarrierAtUtc, app.ApprovedAtUtc, app.CreatedAt);
    }
}

public class ConfirmSenderIdFeePaymentHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<ConfirmSenderIdFeePaymentCommand, SenderIdApplicationDto>
{
    public async Task<SenderIdApplicationDto> Handle(ConfirmSenderIdFeePaymentCommand request, CancellationToken ct)
    {
        var app = await db.SenderIdApplications.Include(a => a.Account)
            .FirstOrDefaultAsync(a => a.Id == request.ApplicationId, ct)
            ?? throw new NotFoundException(nameof(SenderIdApplication), request.ApplicationId);

        var receipt = string.IsNullOrWhiteSpace(request.MpesaReceipt)
            ? $"SIDFEE-{Guid.NewGuid():N}"[..14].ToUpperInvariant()
            : request.MpesaReceipt.Trim().ToUpperInvariant();

        app.ConfirmFeePayment(receipt, currentUser.Email ?? currentUser.UserId ?? "Owner");
        await db.SaveChangesAsync(ct);

        return new SenderIdApplicationDto(
            app.Id, app.AccountId, app.Account.Name, app.RequestedSenderId, app.OrganizationName,
            app.PurposeSummary, app.CertificateFileName, app.RegistrationFeeKes,
            app.FeeCheckoutRequestId, app.FeeMpesaReceipt, app.FeePaidAtUtc, app.Status,
            app.RejectionReason, app.SubmittedToCarrierAtUtc, app.ApprovedAtUtc, app.CreatedAt);
    }
}

public class ReviewSenderIdApplicationHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<ReviewSenderIdApplicationCommand, SenderIdApplicationDto>
{
    public async Task<SenderIdApplicationDto> Handle(ReviewSenderIdApplicationCommand request, CancellationToken ct)
    {
        if (!currentUser.IsInRole("Admin") && !currentUser.IsInRole("SalesLead"))
            throw new ForbiddenException("Only SpaceKC Admin or Operations Lead can approve Sender ID applications.");

        var app = await db.SenderIdApplications.Include(a => a.Account)
            .FirstOrDefaultAsync(a => a.Id == request.ApplicationId, ct)
            ?? throw new NotFoundException(nameof(SenderIdApplication), request.ApplicationId);

        var actor = currentUser.Email ?? currentUser.UserId ?? "Admin";

        switch (request.Decision)
        {
            case SenderIdApplicationStatus.SubmittedToCarrier:
                app.MarkSubmittedToCarrier(actor);
                break;
            case SenderIdApplicationStatus.Approved:
                app.Approve(actor);
                app.Account.SetApprovedSenderId(app.RequestedSenderId, actor);
                break;
            case SenderIdApplicationStatus.Rejected:
                app.Reject(request.RejectionReason ?? "Rejected during carrier compliance review.", actor);
                break;
            default:
                throw new ValidationException("Specify SubmittedToCarrier, Approved, or Rejected.");
        }

        await db.SaveChangesAsync(ct);

        return new SenderIdApplicationDto(
            app.Id, app.AccountId, app.Account.Name, app.RequestedSenderId, app.OrganizationName,
            app.PurposeSummary, app.CertificateFileName, app.RegistrationFeeKes,
            app.FeeCheckoutRequestId, app.FeeMpesaReceipt, app.FeePaidAtUtc, app.Status,
            app.RejectionReason, app.SubmittedToCarrierAtUtc, app.ApprovedAtUtc, app.CreatedAt);
    }
}

// ── Rent Invoice Preview, Send, Final Pro-Rated & Arrears / Bulk SMS Helpers ──

internal static class CommunicationHelper
{
    public const string ExitSuffix = "Moving out? Reply EXIT.";

    public static string EnsureExitSuffix(string body)
    {
        var trimmed = (body ?? string.Empty).Trim();
        if (trimmed.Contains("Reply EXIT", StringComparison.OrdinalIgnoreCase))
            return trimmed;
        return $"{trimmed} {ExitSuffix}";
    }

    public static string BuildWhatsAppUrl(string phone, string message)
    {
        var digits = PhoneNormalizer.NormalizeDigits(phone);
        return $"https://wa.me/{digits}?text={Uri.EscapeDataString(message)}";
    }

    public static async Task<string> ResolveAccountSenderIdAsync(IApplicationDbContext db, Guid? accountId, CancellationToken ct)
    {
        if (!accountId.HasValue) return Domain.Entities.Account.DefaultSharedSenderId;
        return await db.Accounts.AsNoTracking()
            .Where(a => a.Id == accountId.Value)
            .Select(a => a.ActiveSenderId)
            .FirstOrDefaultAsync(ct) ?? Domain.Entities.Account.DefaultSharedSenderId;
    }

    public static string BuildPaymentInstructionOrFallback(PropertyPaymentSetting? setting, string unitNumber)
    {
        if (setting == null || !setting.IsConfigured)
            return "Payment details coming soon.";
        return setting.FormatPaymentInstructions(unitNumber);
    }
}

public class GetMonthlyInvoicePreviewHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetMonthlyInvoicePreviewQuery, RentInvoicePreviewResponseDto>
{
    public async Task<RentInvoicePreviewResponseDto> Handle(GetMonthlyInvoicePreviewQuery request, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var (year, month, periodStart, periodEnd) = ParsePeriod(request.BillingPeriod);
        var daysInMonth = DateTime.DaysInMonth(year, month);

        var setting = await db.PropertyPaymentSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.PropertyId == prop.Id, ct);
        var senderId = await CommunicationHelper.ResolveAccountSenderIdAsync(db, prop.AccountId, ct);

        var tenancies = await db.Tenancies.AsNoTracking()
            .Include(t => t.Apartment)
            .Include(t => t.Tenant)
            .Where(t => (t.Status == TenancyStatus.Active || t.Status == TenancyStatus.NoticeGiven)
                     && t.Apartment.Building.PropertyId == prop.Id
                     && t.StartDate <= periodEnd)
            .OrderBy(t => t.Apartment.UnitNumber)
            .ToListAsync(ct);

        var tenancyIds = tenancies.Select(t => t.Id).ToList();
        var charges = await db.RentCharges.AsNoTracking()
            .Where(c => tenancyIds.Contains(c.TenancyId) && c.Status != RentChargeStatus.Cancelled)
            .ToListAsync(ct);

        var items = new List<RentInvoicePreviewItemDto>();
        foreach (var t in tenancies)
        {
            var effectiveStart = t.StartDate > periodStart ? t.StartDate : periodStart;
            var effectiveEnd = t.ExpectedEndDate.HasValue && t.ExpectedEndDate.Value < periodEnd
                ? t.ExpectedEndDate.Value : periodEnd;
            if (effectiveEnd < effectiveStart) continue;

            var activeDays = (int)(effectiveEnd.Date - effectiveStart.Date).TotalDays + 1;
            var expectedRent = activeDays >= daysInMonth
                ? t.MonthlyRent
                : Math.Round(t.MonthlyRent / daysInMonth * activeDays, 2);

            var periodCharges = charges.Where(c => c.TenancyId == t.Id && c.BillingPeriod == request.BillingPeriod).ToList();
            var existingBilled = periodCharges.Sum(c => c.Amount);
            var outstandingThisPeriod = periodCharges.Sum(c => Math.Max(0m, c.Amount - c.AmountPaid));
            var totalArrears = charges
                .Where(c => c.TenancyId == t.Id && c.BillingPeriod != request.BillingPeriod)
                .Sum(c => Math.Max(0m, c.Amount - c.AmountPaid));

            var totalToRequest = (existingBilled > 0m ? outstandingThisPeriod : expectedRent) + totalArrears;
            var instruction = CommunicationHelper.BuildPaymentInstructionOrFallback(setting, t.Apartment.UnitNumber);
            var rawMsg = $"Hi {t.Tenant.FirstName}, your rent invoice for {t.Apartment.UnitNumber} ({request.BillingPeriod}) is KES {totalToRequest:N0}. {instruction} {CommunicationHelper.ExitSuffix}";

            items.Add(new RentInvoicePreviewItemDto(
                t.Id,
                t.ApartmentId,
                t.Apartment.UnitNumber,
                t.Tenant.FullName,
                t.Tenant.PhoneNumber,
                t.MonthlyRent,
                expectedRent,
                existingBilled,
                totalArrears,
                setting?.IsConfigured == true,
                instruction,
                rawMsg,
                CommunicationHelper.BuildWhatsAppUrl(t.Tenant.PhoneNumber, rawMsg)));
        }

        return new RentInvoicePreviewResponseDto(
            prop.Id,
            prop.Name,
            request.BillingPeriod,
            senderId,
            setting?.IsConfigured == true,
            items);
    }

    internal static (int Year, int Month, DateTime Start, DateTime End) ParsePeriod(string billingPeriod)
    {
        var parts = (billingPeriod ?? string.Empty).Split('-');
        if (parts.Length != 2 || !int.TryParse(parts[0], out var year) || !int.TryParse(parts[1], out var month) || month is < 1 or > 12)
            throw new ValidationException("BillingPeriod", "Billing period must follow 'YYYY-MM' format.");
        var start = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(year, month, DateTime.DaysInMonth(year, month), 23, 59, 59, DateTimeKind.Utc);
        return (year, month, start, end);
    }
}

public class SendMonthlyRentInvoicesHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<SendMonthlyRentInvoicesCommand, CommunicationDispatchResultDto>
{
    public async Task<CommunicationDispatchResultDto> Handle(SendMonthlyRentInvoicesCommand request, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var (year, month, periodStart, periodEnd) = GetMonthlyInvoicePreviewHandler.ParsePeriod(request.BillingPeriod);
        var daysInMonth = DateTime.DaysInMonth(year, month);
        var actor = currentUser.Email ?? currentUser.UserId ?? "Manager";

        // Ensure charges exist for this month before sending invoices
        var tenancies = await db.Tenancies
            .Include(t => t.Apartment).ThenInclude(a => a.Building)
            .Include(t => t.Tenant)
            .Where(t => (t.Status == TenancyStatus.Active || t.Status == TenancyStatus.NoticeGiven)
                     && t.Apartment.Building.PropertyId == prop.Id
                     && t.StartDate <= periodEnd)
            .ToListAsync(ct);

        var existingTenancyIds = await db.RentCharges
            .Where(c => c.PropertyId == prop.Id && c.BillingPeriod == request.BillingPeriod && c.Status != RentChargeStatus.Cancelled)
            .Select(c => c.TenancyId)
            .ToListAsync(ct);
        var existingSet = existingTenancyIds.ToHashSet();

        foreach (var t in tenancies)
        {
            if (existingSet.Contains(t.Id)) continue;
            var effStart = t.StartDate > periodStart ? t.StartDate : periodStart;
            var effEnd = t.ExpectedEndDate.HasValue && t.ExpectedEndDate.Value < periodEnd ? t.ExpectedEndDate.Value : periodEnd;
            if (effEnd < effStart) continue;

            var days = (int)(effEnd.Date - effStart.Date).TotalDays + 1;
            var amount = days >= daysInMonth ? t.MonthlyRent : Math.Round(t.MonthlyRent / daysInMonth * days, 2);
            if (amount <= 0m) continue;

            var dueDay = Math.Min(t.RentPaymentDueDay, daysInMonth);
            var dueDate = new DateTime(year, month, dueDay, 23, 59, 59, DateTimeKind.Utc);
            if (dueDate < effStart) dueDate = effStart.AddDays(7);

            db.RentCharges.Add(RentCharge.Create(
                $"INV-{year}{month:D2}-{Random.Shared.Next(1000, 9999)}",
                t.Id, t.TenantId, prop.Id, t.ApartmentId, request.BillingPeriod,
                effStart, dueDate, amount,
                days < daysInMonth ? $"Prorated rent for {request.BillingPeriod} ({days}/{daysInMonth} days)" : $"Monthly rent for {request.BillingPeriod}",
                actor));
        }

        await db.SaveChangesAsync(ct);

        var preview = await new GetMonthlyInvoicePreviewHandler(db, currentUser)
            .Handle(new GetMonthlyInvoicePreviewQuery(prop.Id, request.BillingPeriod), ct);

        var channel = string.Equals(request.Channel, "WhatsApp", StringComparison.OrdinalIgnoreCase) ? "WhatsApp" : "Sms";
        var links = preview.Items.Select(i => new DispatchMessageLinkDto(i.UnitNumber, i.TenantName, i.TenantPhone, i.MessagePreview, i.WhatsAppLink)).ToList();

        var sentCount = 0;
        if (channel == "Sms" && links.Count > 0)
        {
            var accountId = prop.AccountId ?? await SmsWalletHelper.ResolveAccountIdAsync(db, currentUser, null, ct)
                ?? throw new ValidationException("No billing account linked to property for SMS dispatch.");

            var batch = links.Select(l => (PhoneNormalizer.NormalizeDigits(l.PhoneNumber), l.Message)).ToList();
            sentCount = await SmsWalletHelper.ChargeAndSendBatchAsync(
                db, smsGateway, accountId, "RentInvoice", $"INV-{request.BillingPeriod}", batch, actor, ct);
        }

        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id, prop.AccountId, "RentInvoicesDispatched",
            $"Dispatched {links.Count} rent invoices for {request.BillingPeriod} via {channel}", actor));
        await db.SaveChangesAsync(ct);

        return new CommunicationDispatchResultDto(
            links.Count,
            sentCount,
            channel,
            preview.ActiveSenderId,
            preview.Items.Sum(i => i.ProratedExpectedKes),
            links);
    }
}

public class CreateProratedFinalInvoiceHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<CreateProratedFinalInvoiceCommand, ProratedFinalInvoiceDto>
{
    public async Task<ProratedFinalInvoiceDto> Handle(CreateProratedFinalInvoiceCommand request, CancellationToken ct)
    {
        var tenancy = await db.Tenancies
            .Include(t => t.Apartment).ThenInclude(a => a.Building).ThenInclude(b => b.Property)
            .Include(t => t.Tenant)
            .FirstOrDefaultAsync(t => t.Id == request.TenancyId, ct)
            ?? throw new NotFoundException(nameof(Tenancy), request.TenancyId);

        var prop = tenancy.Apartment.Building.Property;
        await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, prop.Id, ct);

        var moveOut = request.MoveOutDateUtc.ToUniversalTime();
        var daysInMonth = DateTime.DaysInMonth(moveOut.Year, moveOut.Month);
        var monthStart = new DateTime(moveOut.Year, moveOut.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var occupiedStart = tenancy.StartDate.ToUniversalTime() > monthStart ? tenancy.StartDate.ToUniversalTime().Date : monthStart.Date;
        var occupiedDays = Math.Max(1, Math.Min(daysInMonth, (int)(moveOut.Date - occupiedStart).TotalDays + 1));
        var proratedAmount = Math.Round(tenancy.MonthlyRent / daysInMonth * occupiedDays, 2);

        var periodKey = $"{moveOut:yyyy-MM}-FINAL";
        var actor = currentUser.Email ?? currentUser.UserId ?? "Manager";
        var chargeRef = $"FINAL-{moveOut:yyyyMMdd}-{tenancy.Apartment.UnitNumber.Replace(" ", "")}";

        var existingFinal = await db.RentCharges.FirstOrDefaultAsync(
            c => c.TenancyId == tenancy.Id && c.BillingPeriod == periodKey && c.Status != RentChargeStatus.Cancelled, ct);

        if (existingFinal == null)
        {
            existingFinal = RentCharge.Create(
                chargeRef, tenancy.Id, tenancy.TenantId, prop.Id, tenancy.ApartmentId,
                periodKey, occupiedStart, moveOut.Date, proratedAmount,
                $"Final pro-rated rent through {moveOut:yyyy-MM-dd} ({occupiedDays}/{daysInMonth} days)", actor);
            db.RentCharges.Add(existingFinal);
        }

        tenancy.MarkNoticeGiven(moveOut, $"Final pro-rated invoice prepared through {moveOut:yyyy-MM-dd}");
        await db.SaveChangesAsync(ct);

        var setting = await db.PropertyPaymentSettings.AsNoTracking().FirstOrDefaultAsync(s => s.PropertyId == prop.Id, ct);
        var instruction = CommunicationHelper.BuildPaymentInstructionOrFallback(setting, tenancy.Apartment.UnitNumber);
        var message = $"Hi {tenancy.Tenant.FirstName}, your final pro-rated rent invoice for {tenancy.Apartment.UnitNumber} ({occupiedDays}/{daysInMonth} days up to {moveOut:dd MMM yyyy}) is KES {existingFinal.Amount:N0}. {instruction} {CommunicationHelper.ExitSuffix}";

        var smsSent = false;
        if (request.SendSms && prop.AccountId.HasValue)
        {
            var digits = PhoneNormalizer.NormalizeDigits(tenancy.Tenant.PhoneNumber);
            await SmsWalletHelper.ChargeAndSendBatchAsync(
                db, smsGateway, prop.AccountId.Value, "FinalInvoice", chargeRef, [(digits, message)], actor, ct);
            smsSent = true;
        }

        return new ProratedFinalInvoiceDto(
            existingFinal.Id,
            existingFinal.ChargeReference,
            tenancy.Id,
            tenancy.Apartment.UnitNumber,
            moveOut,
            occupiedDays,
            daysInMonth,
            existingFinal.Amount,
            smsSent,
            message);
    }
}

public class SendArrearsRemindersHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<SendArrearsRemindersCommand, CommunicationDispatchResultDto>
{
    public async Task<CommunicationDispatchResultDto> Handle(SendArrearsRemindersCommand request, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var actor = currentUser.Email ?? currentUser.UserId ?? "Manager";
        var setting = await db.PropertyPaymentSettings.AsNoTracking().FirstOrDefaultAsync(s => s.PropertyId == prop.Id, ct);
        var senderId = await CommunicationHelper.ResolveAccountSenderIdAsync(db, prop.AccountId, ct);
        var cutoffDate = DateTime.UtcNow.Date.AddDays(-Math.Max(0, request.MinDaysOverdue));

        var overdueCharges = await db.RentCharges.AsNoTracking()
            .Include(c => c.Tenant)
            .Include(c => c.Apartment)
            .Where(c => c.PropertyId == prop.Id
                     && c.Status != RentChargeStatus.Paid
                     && c.Status != RentChargeStatus.Cancelled
                     && c.DueDate <= cutoffDate)
            .ToListAsync(ct);

        var grouped = overdueCharges
            .GroupBy(c => c.TenancyId)
            .Select(g =>
            {
                var first = g.First();
                var outstanding = g.Sum(x => Math.Max(0m, x.Amount - x.AmountPaid));
                var oldestDue = g.Min(x => x.DueDate);
                var daysLate = Math.Max(1, (int)(DateTime.UtcNow.Date - oldestDue.Date).TotalDays);
                var instruction = CommunicationHelper.BuildPaymentInstructionOrFallback(setting, first.Apartment.UnitNumber);
                var msg = $"Hi {first.Tenant.FirstName}, friendly reminder: KES {outstanding:N0} rent arrears for {first.Apartment.UnitNumber} is {daysLate} day(s) overdue. {instruction} {CommunicationHelper.ExitSuffix}";
                return new DispatchMessageLinkDto(first.Apartment.UnitNumber, first.Tenant.FullName, first.Tenant.PhoneNumber, msg, CommunicationHelper.BuildWhatsAppUrl(first.Tenant.PhoneNumber, msg));
            })
            .ToList();

        var channel = string.Equals(request.Channel, "WhatsApp", StringComparison.OrdinalIgnoreCase) ? "WhatsApp" : "Sms";
        var sentCount = 0;

        if (channel == "Sms" && grouped.Count > 0)
        {
            var accountId = prop.AccountId ?? await SmsWalletHelper.ResolveAccountIdAsync(db, currentUser, null, ct)
                ?? throw new ValidationException("No billing account linked to property for arrears reminders.");

            var batch = grouped.Select(x => (PhoneNormalizer.NormalizeDigits(x.PhoneNumber), x.Message)).ToList();
            sentCount = await SmsWalletHelper.ChargeAndSendBatchAsync(
                db, smsGateway, accountId, "ArrearsReminder", $"ARR-{DateTime.UtcNow:yyyyMMdd}", batch, actor, ct);
        }

        return new CommunicationDispatchResultDto(
            grouped.Count,
            sentCount,
            channel,
            senderId,
            overdueCharges.Sum(c => Math.Max(0m, c.Amount - c.AmountPaid)),
            grouped);
    }
}

public class SendPropertyBulkSmsHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<SendPropertyBulkSmsCommand, CommunicationDispatchResultDto>
{
    public async Task<CommunicationDispatchResultDto> Handle(SendPropertyBulkSmsCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.MessageBody))
            throw new ValidationException("Message body cannot be empty.");

        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var actor = currentUser.Email ?? currentUser.UserId ?? "Manager";
        var senderId = await CommunicationHelper.ResolveAccountSenderIdAsync(db, prop.AccountId, ct);

        var query = db.Tenancies.AsNoTracking()
            .Include(t => t.Apartment)
            .Include(t => t.Tenant)
            .Where(t => (t.Status == TenancyStatus.Active || t.Status == TenancyStatus.NoticeGiven)
                     && t.Apartment.Building.PropertyId == prop.Id);

        if (request.ApartmentIds is { Count: > 0 })
            query = query.Where(t => request.ApartmentIds.Contains(t.ApartmentId));

        var recipients = await query.OrderBy(t => t.Apartment.UnitNumber).ToListAsync(ct);

        var links = recipients.Select(t =>
        {
            var personalized = request.MessageBody
                .Replace("{name}", t.Tenant.FirstName, StringComparison.OrdinalIgnoreCase)
                .Replace("{unit}", t.Apartment.UnitNumber, StringComparison.OrdinalIgnoreCase)
                .Replace("{property}", prop.Name, StringComparison.OrdinalIgnoreCase);
            var finalMsg = CommunicationHelper.EnsureExitSuffix(personalized);
            return new DispatchMessageLinkDto(t.Apartment.UnitNumber, t.Tenant.FullName, t.Tenant.PhoneNumber, finalMsg, CommunicationHelper.BuildWhatsAppUrl(t.Tenant.PhoneNumber, finalMsg));
        }).ToList();

        var channel = string.Equals(request.Channel, "WhatsApp", StringComparison.OrdinalIgnoreCase) ? "WhatsApp" : "Sms";
        var sentCount = 0;

        if (channel == "Sms" && links.Count > 0)
        {
            var accountId = prop.AccountId ?? await SmsWalletHelper.ResolveAccountIdAsync(db, currentUser, null, ct)
                ?? throw new ValidationException("No billing account linked to property for bulk SMS.");

            var batch = links.Select(x => (PhoneNormalizer.NormalizeDigits(x.PhoneNumber), x.Message)).ToList();
            sentCount = await SmsWalletHelper.ChargeAndSendBatchAsync(
                db, smsGateway, accountId, "BulkNotice", $"BULK-{DateTime.UtcNow:yyyyMMddHHmm}", batch, actor, ct);
        }

        return new CommunicationDispatchResultDto(links.Count, sentCount, channel, senderId, 0m, links);
    }
}

public class ProcessInboundExitSmsHandler(
    IApplicationDbContext db,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<ProcessInboundExitSmsCommand, InboundExitSmsResultDto>
{
    public async Task<InboundExitSmsResultDto> Handle(ProcessInboundExitSmsCommand request, CancellationToken ct)
    {
        var text = (request.MessageText ?? string.Empty).Trim();
        var isExit = Regex.IsMatch(text, @"\bEXIT\b", RegexOptions.IgnoreCase);
        if (!isExit)
        {
            return new InboundExitSmsResultDto(false, false, null, null, "No EXIT keyword found.");
        }

        string e164;
        string digits;
        try
        {
            e164 = PhoneNormalizer.ToE164(request.FromPhone);
            digits = PhoneNormalizer.NormalizeDigits(request.FromPhone);
        }
        catch
        {
            return new InboundExitSmsResultDto(true, false, null, null, "Unrecognized phone number format.");
        }

        var tenancy = await db.Tenancies
            .Include(t => t.Apartment).ThenInclude(a => a.Building).ThenInclude(b => b.Property)
            .Include(t => t.Tenant)
            .Where(t => (t.Status == TenancyStatus.Active || t.Status == TenancyStatus.NoticeGiven)
                     && (t.Tenant.PhoneNumber == e164 || t.Tenant.PhoneNumber == digits))
            .OrderByDescending(t => t.StartDate)
            .FirstOrDefaultAsync(ct);

        if (tenancy == null)
        {
            return new InboundExitSmsResultDto(
                true, false, null, null,
                "We received EXIT, but could not match your phone number to an active tenancy. Please contact your caretaker or property manager.");
        }

        var prop = tenancy.Apartment.Building.Property;
        var receivedAt = request.ReceivedAtUtc ?? DateTime.UtcNow;
        var canonical = await db.MoveOutNotices.FirstOrDefaultAsync(n => n.TenancyId == tenancy.Id, ct);

        if (canonical == null)
        {
            canonical = MoveOutNotice.Create(
                tenancy.Id,
                prop.Id,
                tenancy.ApartmentId,
                tenancy.TenantId,
                tenancy.SecurityDeposit,
                MoveOutNoticeSource.SmsExit,
                receivedAt,
                receivedAt.AddDays(MoveOutNotice.DefaultRequiredNoticeDays),
                MoveOutNotice.DefaultRequiredNoticeDays,
                $"Opened via inbound SMS: {text}",
                e164);
            db.MoveOutNotices.Add(canonical);
        }
        else
        {
            canonical.AppendSource(MoveOutNoticeSource.SmsExit, null, $"Confirmed via SMS EXIT ({receivedAt:yyyy-MM-dd})", e164);
        }

        tenancy.MarkNoticeGiven(canonical.RequestedMoveOutDateUtc, "Notice received via SMS EXIT");
        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id, prop.AccountId, "MoveOutNoticeReceived",
            $"Unit {tenancy.Apartment.UnitNumber} tenant {tenancy.Tenant.FullName} sent SMS EXIT", e164));
        await db.SaveChangesAsync(ct);

        var confirmMsg =
            $"MajiLedger: Move-out notice received for {tenancy.Apartment.UnitNumber} ({prop.Name}). " +
            $"Target move-out date: {canonical.RequestedMoveOutDateUtc:dd MMM yyyy}. " +
            "Your caretaker will schedule inspection before deposit refund.";

        if (smsGateway != null)
        {
            try
            {
                var senderId = await CommunicationHelper.ResolveAccountSenderIdAsync(db, prop.AccountId, ct);
                await smsGateway.SendSmsWithSenderAsync(digits, confirmMsg, senderId, ct);
            }
            catch { /* preserve notice recording even if reply gateway fails */ }
        }

        return new InboundExitSmsResultDto(true, true, canonical.Id, tenancy.Apartment.UnitNumber, confirmMsg);
    }
}
