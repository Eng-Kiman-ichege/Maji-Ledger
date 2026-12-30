using System.Text.Json;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.Security;
using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.Tenancies;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record InspectionPhotoDto(
    Guid Id,
    Guid TenancyId,
    string Stage,
    string RoomOrArea,
    string PhotoDataUrl,
    string ConditionRating,
    decimal EstimatedRepairCostKes,
    string? Caption,
    DateTime CapturedAtUtc,
    string CapturedBy);

public record InspectionComparisonPairDto(
    string RoomOrArea,
    InspectionPhotoDto? MoveInPhoto,
    InspectionPhotoDto? MoveOutPhoto,
    decimal TotalEstimatedRepairKes);

public record DeductionLineItemDto(
    string Category,
    string Description,
    decimal AmountKes);

public record MoveOutNoticeDto(
    Guid Id,
    Guid TenancyId,
    Guid PropertyId,
    string PropertyName,
    Guid ApartmentId,
    string UnitNumber,
    Guid TenantId,
    string TenantName,
    string TenantPhone,
    MoveOutNoticeSource PrimarySource,
    List<string> SourcesSeen,
    DateTime NoticeGivenAtUtc,
    DateTime RequestedMoveOutDateUtc,
    int RequiredNoticeDays,
    bool NoticePeriodMet,
    decimal ShortNoticePenaltyKes,
    MoveOutNoticeStatus Status,
    string? Notes,
    decimal DepositHeldKes,
    decimal RentArrearsAndProratedKes,
    decimal WaterArrearsAndFinalKes,
    decimal InspectionDeductionsKes,
    decimal RefundAmountKes,
    DepositDecisionStatus DepositDecisionStatus,
    string? DisputeReason,
    string? RefundMpesaPhone,
    string? RefundMpesaReceipt,
    DateTime? RefundDispatchedAtUtc,
    List<DeductionLineItemDto> DeductionItems,
    List<InspectionComparisonPairDto> PhotoComparisons);

public record MoveOutEligibleTenancyDto(
    Guid TenancyId,
    Guid PropertyId,
    string PropertyName,
    string UnitNumber,
    string TenantName,
    string TenantPhone,
    decimal MonthlyRentKes,
    decimal SecurityDepositKes,
    TenancyStatus Status);

public record MoveOutWorkbenchDto(
    List<MoveOutNoticeDto> Notices,
    List<MoveOutEligibleTenancyDto> EligibleTenancies);

// ── Queries & Commands ────────────────────────────────────────────────────────

public record GetMoveOutWorkbenchQuery(Guid? PropertyId = null) : IRequest<MoveOutWorkbenchDto>;

public record GetMyTenantMoveOutStatusQuery : IRequest<MoveOutNoticeDto?>;

public record SubmitMoveOutNoticeCommand(
    Guid? TenancyId,
    MoveOutNoticeSource Source,
    DateTime? RequestedMoveOutDateUtc,
    string? Notes = null,
    int RequiredNoticeDays = MoveOutNotice.DefaultRequiredNoticeDays) : IRequest<MoveOutNoticeDto>;

public record ReceiveWhatsAppMoveOutCommand(
    string FromPhone,
    string MessageText,
    DateTime? RequestedMoveOutDateUtc = null) : IRequest<MoveOutNoticeDto?>;

public record UploadInspectionPhotoCommand(
    Guid TenancyId,
    string Stage,
    string RoomOrArea,
    string PhotoDataUrl,
    string ConditionRating,
    decimal EstimatedRepairCostKes = 0m,
    string? Caption = null) : IRequest<InspectionPhotoDto>;

public record ProposeDepositSettlementCommand(
    Guid NoticeId,
    decimal? ShortNoticePenaltyKes = null,
    List<DeductionLineItemDto>? ExtraDeductions = null,
    bool AutoIncludeProratedRent = true) : IRequest<MoveOutNoticeDto>;

public record RespondToDepositSettlementCommand(
    Guid NoticeId,
    bool Accept,
    string? DisputeReason = null) : IRequest<MoveOutNoticeDto>;

public record CompleteDepositRefundAndSettleCommand(
    Guid NoticeId,
    string RefundMpesaPhone,
    string? OverrideMpesaRef = null) : IRequest<MoveOutNoticeDto>;

// ── Helpers & Mapper ──────────────────────────────────────────────────────────

internal static class MoveOutMapper
{
    public static async Task<MoveOutNoticeDto> MapNoticeAsync(
        IApplicationDbContext db,
        MoveOutNotice n,
        CancellationToken ct)
    {
        var photos = await db.UnitInspectionPhotos.AsNoTracking()
            .Where(p => p.TenancyId == n.TenancyId)
            .OrderBy(p => p.CapturedAtUtc)
            .ToListAsync(ct);

        var photoDtos = photos.Select(p => new InspectionPhotoDto(
            p.Id, p.TenancyId, p.Stage, p.RoomOrArea, p.PhotoDataUrl,
            p.ConditionRating, p.EstimatedRepairCostKes, p.Caption, p.CapturedAtUtc, p.CapturedBy)).ToList();

        var pairs = photoDtos
            .GroupBy(p => p.RoomOrArea.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var moveIn = g.FirstOrDefault(x => x.Stage == "MoveIn");
                var moveOut = g.LastOrDefault(x => x.Stage == "MoveOut");
                return new InspectionComparisonPairDto(
                    g.Key,
                    moveIn,
                    moveOut,
                    g.Where(x => x.Stage == "MoveOut").Sum(x => x.EstimatedRepairCostKes));
            })
            .ToList();

        var breakdown = new List<DeductionLineItemDto>();
        if (!string.IsNullOrWhiteSpace(n.DeductionBreakdownJson))
        {
            try
            {
                breakdown = JsonSerializer.Deserialize<List<DeductionLineItemDto>>(n.DeductionBreakdownJson) ?? [];
            }
            catch { }
        }

        return new MoveOutNoticeDto(
            n.Id, n.TenancyId, n.PropertyId, n.Property.Name, n.ApartmentId, n.Apartment.UnitNumber,
            n.TenantId, n.Tenant.FullName, n.Tenant.PhoneNumber, n.PrimarySource,
            n.SourcesHistory.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
            n.NoticeGivenAtUtc, n.RequestedMoveOutDateUtc, n.RequiredNoticeDays, n.NoticePeriodMet,
            n.ShortNoticePenaltyKes, n.Status, n.Notes, n.DepositHeldKes,
            n.RentArrearsAndProratedKes, n.WaterArrearsAndFinalKes, n.InspectionDeductionsKes,
            n.RefundAmountKes, n.DepositDecisionStatus, n.DisputeReason,
            n.RefundMpesaPhone, n.RefundMpesaReceipt, n.RefundDispatchedAtUtc,
            breakdown, pairs);
    }

    public static async Task<Tenancy?> ResolveCallerActiveTenancyAsync(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        CancellationToken ct)
    {
        if (currentUser.TenantId.HasValue)
        {
            var t = await db.Tenancies
                .Include(x => x.Apartment).ThenInclude(a => a.Building).ThenInclude(b => b.Property)
                .Include(x => x.Tenant)
                .Where(x => x.TenantId == currentUser.TenantId.Value &&
                            (x.Status == TenancyStatus.Active || x.Status == TenancyStatus.NoticeGiven))
                .OrderByDescending(x => x.StartDate)
                .FirstOrDefaultAsync(ct);
            if (t != null) return t;
        }

        if (Guid.TryParse(currentUser.UserId, out var uid))
        {
            return await db.Tenancies
                .Include(x => x.Apartment).ThenInclude(a => a.Building).ThenInclude(b => b.Property)
                .Include(x => x.Tenant)
                .Where(x => x.Tenant.UserId == uid &&
                            (x.Status == TenancyStatus.Active || x.Status == TenancyStatus.NoticeGiven))
                .OrderByDescending(x => x.StartDate)
                .FirstOrDefaultAsync(ct);
        }

        return null;
    }
}

// ── Handlers ──────────────────────────────────────────────────────────────────

public class GetMoveOutWorkbenchHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetMoveOutWorkbenchQuery, MoveOutWorkbenchDto>
{
    public async Task<MoveOutWorkbenchDto> Handle(GetMoveOutWorkbenchQuery request, CancellationToken ct)
    {
        var accessible = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
        if (request.PropertyId.HasValue && accessible.Contains(request.PropertyId.Value))
            accessible = [request.PropertyId.Value];

        var notices = await db.MoveOutNotices.AsNoTracking()
            .Include(n => n.Property)
            .Include(n => n.Apartment)
            .Include(n => n.Tenant)
            .Where(n => accessible.Contains(n.PropertyId))
            .OrderByDescending(n => n.NoticeGivenAtUtc)
            .Take(100)
            .ToListAsync(ct);

        var noticeDtos = new List<MoveOutNoticeDto>();
        foreach (var n in notices)
            noticeDtos.Add(await MoveOutMapper.MapNoticeAsync(db, n, ct));

        var noticeTenancyIds = notices.Select(n => n.TenancyId).ToHashSet();

        var eligible = await db.Tenancies.AsNoTracking()
            .Include(t => t.Apartment).ThenInclude(a => a.Building).ThenInclude(b => b.Property)
            .Include(t => t.Tenant)
            .Where(t => accessible.Contains(t.Apartment.Building.PropertyId)
                     && (t.Status == TenancyStatus.Active || t.Status == TenancyStatus.NoticeGiven))
            .OrderBy(t => t.Apartment.UnitNumber)
            .ToListAsync(ct);

        var eligibleDtos = eligible
            .Where(t => !noticeTenancyIds.Contains(t.Id))
            .Select(t => new MoveOutEligibleTenancyDto(
                t.Id, t.Apartment.Building.PropertyId, t.Apartment.Building.Property.Name,
                t.Apartment.UnitNumber, t.Tenant.FullName, t.Tenant.PhoneNumber,
                t.MonthlyRent, t.SecurityDeposit, t.Status))
            .ToList();

        return new MoveOutWorkbenchDto(noticeDtos, eligibleDtos);
    }
}

public class GetMyTenantMoveOutStatusHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetMyTenantMoveOutStatusQuery, MoveOutNoticeDto?>
{
    public async Task<MoveOutNoticeDto?> Handle(GetMyTenantMoveOutStatusQuery request, CancellationToken ct)
    {
        var tenancy = await MoveOutMapper.ResolveCallerActiveTenancyAsync(db, currentUser, ct);
        if (tenancy == null) return null;

        var notice = await db.MoveOutNotices.AsNoTracking()
            .Include(n => n.Property)
            .Include(n => n.Apartment)
            .Include(n => n.Tenant)
            .FirstOrDefaultAsync(n => n.TenancyId == tenancy.Id, ct);

        return notice == null ? null : await MoveOutMapper.MapNoticeAsync(db, notice, ct);
    }
}

public class SubmitMoveOutNoticeHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<SubmitMoveOutNoticeCommand, MoveOutNoticeDto>
{
    public async Task<MoveOutNoticeDto> Handle(SubmitMoveOutNoticeCommand request, CancellationToken ct)
    {
        Tenancy? tenancy;
        if (request.TenancyId.HasValue)
        {
            tenancy = await db.Tenancies
                .Include(t => t.Apartment).ThenInclude(a => a.Building).ThenInclude(b => b.Property)
                .Include(t => t.Tenant)
                .FirstOrDefaultAsync(t => t.Id == request.TenancyId.Value, ct)
                ?? throw new NotFoundException(nameof(Tenancy), request.TenancyId.Value);

            if (!currentUser.HasPropertyAccess(tenancy.Apartment.Building.PropertyId) &&
                currentUser.TenantId != tenancy.TenantId &&
                tenancy.Tenant.UserId?.ToString() != currentUser.UserId)
            {
                await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, tenancy.Apartment.Building.PropertyId, ct);
            }
        }
        else
        {
            tenancy = await MoveOutMapper.ResolveCallerActiveTenancyAsync(db, currentUser, ct)
                ?? throw new NotFoundException("ActiveTenancy", currentUser.UserId ?? "Tenant");
        }

        if (tenancy.Status is not (TenancyStatus.Active or TenancyStatus.NoticeGiven))
            throw new ConflictException($"Cannot log move-out notice for a tenancy in '{tenancy.Status}' status.");

        var prop = tenancy.Apartment.Building.Property;
        var actor = currentUser.Email ?? currentUser.UserId ?? request.Source.ToString();
        var now = DateTime.UtcNow;

        var existing = await db.MoveOutNotices
            .Include(n => n.Property)
            .Include(n => n.Apartment)
            .Include(n => n.Tenant)
            .FirstOrDefaultAsync(n => n.TenancyId == tenancy.Id, ct);

        if (existing == null)
        {
            existing = MoveOutNotice.Create(
                tenancy.Id, prop.Id, tenancy.ApartmentId, tenancy.TenantId,
                tenancy.SecurityDeposit, request.Source, now,
                request.RequestedMoveOutDateUtc, request.RequiredNoticeDays,
                request.Notes, actor);
            db.MoveOutNotices.Add(existing);
            // Navigation fix for mapper before reload
            typeof(MoveOutNotice).GetProperty(nameof(MoveOutNotice.Property))!.SetValue(existing, prop);
            typeof(MoveOutNotice).GetProperty(nameof(MoveOutNotice.Apartment))!.SetValue(existing, tenancy.Apartment);
            typeof(MoveOutNotice).GetProperty(nameof(MoveOutNotice.Tenant))!.SetValue(existing, tenancy.Tenant);
        }
        else
        {
            existing.AppendSource(request.Source, request.RequestedMoveOutDateUtc, request.Notes, actor);
        }

        tenancy.MarkNoticeGiven(existing.RequestedMoveOutDateUtc, $"Notice logged via {request.Source}");
        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id, prop.AccountId, "MoveOutNoticeLogged",
            $"Unit {tenancy.Apartment.UnitNumber} move-out notice logged ({request.Source}; sources: {existing.SourcesHistory})",
            actor));
        await db.SaveChangesAsync(ct);

        return await MoveOutMapper.MapNoticeAsync(db, existing, ct);
    }
}

public class ReceiveWhatsAppMoveOutHandler(
    IApplicationDbContext db)
    : IRequestHandler<ReceiveWhatsAppMoveOutCommand, MoveOutNoticeDto?>
{
    public async Task<MoveOutNoticeDto?> Handle(ReceiveWhatsAppMoveOutCommand request, CancellationToken ct)
    {
        var e164 = PhoneNormalizer.ToE164(request.FromPhone);
        var digits = PhoneNormalizer.NormalizeDigits(request.FromPhone);

        var tenancy = await db.Tenancies
            .Include(t => t.Apartment).ThenInclude(a => a.Building).ThenInclude(b => b.Property)
            .Include(t => t.Tenant)
            .Where(t => (t.Status == TenancyStatus.Active || t.Status == TenancyStatus.NoticeGiven)
                     && (t.Tenant.PhoneNumber == e164 || t.Tenant.PhoneNumber == digits))
            .OrderByDescending(t => t.StartDate)
            .FirstOrDefaultAsync(ct);

        if (tenancy == null) return null;

        var prop = tenancy.Apartment.Building.Property;
        var now = DateTime.UtcNow;
        var existing = await db.MoveOutNotices
            .Include(n => n.Property)
            .Include(n => n.Apartment)
            .Include(n => n.Tenant)
            .FirstOrDefaultAsync(n => n.TenancyId == tenancy.Id, ct);

        if (existing == null)
        {
            existing = MoveOutNotice.Create(
                tenancy.Id, prop.Id, tenancy.ApartmentId, tenancy.TenantId,
                tenancy.SecurityDeposit, MoveOutNoticeSource.WhatsApp, now,
                request.RequestedMoveOutDateUtc, MoveOutNotice.DefaultRequiredNoticeDays,
                $"WhatsApp notice: {request.MessageText}", e164);
            db.MoveOutNotices.Add(existing);
            typeof(MoveOutNotice).GetProperty(nameof(MoveOutNotice.Property))!.SetValue(existing, prop);
            typeof(MoveOutNotice).GetProperty(nameof(MoveOutNotice.Apartment))!.SetValue(existing, tenancy.Apartment);
            typeof(MoveOutNotice).GetProperty(nameof(MoveOutNotice.Tenant))!.SetValue(existing, tenancy.Tenant);
        }
        else
        {
            existing.AppendSource(MoveOutNoticeSource.WhatsApp, request.RequestedMoveOutDateUtc, request.MessageText, e164);
        }

        tenancy.MarkNoticeGiven(existing.RequestedMoveOutDateUtc, "Notice received via WhatsApp");
        await db.SaveChangesAsync(ct);
        return await MoveOutMapper.MapNoticeAsync(db, existing, ct);
    }
}

public class UploadInspectionPhotoHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<UploadInspectionPhotoCommand, InspectionPhotoDto>
{
    public async Task<InspectionPhotoDto> Handle(UploadInspectionPhotoCommand request, CancellationToken ct)
    {
        var tenancy = await db.Tenancies
            .Include(t => t.Apartment).ThenInclude(a => a.Building)
            .FirstOrDefaultAsync(t => t.Id == request.TenancyId, ct)
            ?? throw new NotFoundException(nameof(Tenancy), request.TenancyId);

        var propId = tenancy.Apartment.Building.PropertyId;
        await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, propId, ct);

        var actor = currentUser.Email ?? currentUser.UserId ?? "Caretaker";
        var notice = await db.MoveOutNotices.FirstOrDefaultAsync(n => n.TenancyId == tenancy.Id, ct);

        var photo = UnitInspectionPhoto.Create(
            tenancy.Id, notice?.Id, propId, tenancy.ApartmentId,
            request.Stage, request.RoomOrArea, request.PhotoDataUrl,
            request.ConditionRating, request.EstimatedRepairCostKes, request.Caption, actor);

        db.UnitInspectionPhotos.Add(photo);

        if (notice != null && string.Equals(photo.Stage, "MoveOut", StringComparison.OrdinalIgnoreCase))
            notice.ScheduleInspection(actor);

        await db.SaveChangesAsync(ct);

        return new InspectionPhotoDto(
            photo.Id, photo.TenancyId, photo.Stage, photo.RoomOrArea, photo.PhotoDataUrl,
            photo.ConditionRating, photo.EstimatedRepairCostKes, photo.Caption, photo.CapturedAtUtc, photo.CapturedBy);
    }
}

public class ProposeDepositSettlementHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<ProposeDepositSettlementCommand, MoveOutNoticeDto>
{
    public async Task<MoveOutNoticeDto> Handle(ProposeDepositSettlementCommand request, CancellationToken ct)
    {
        var notice = await db.MoveOutNotices
            .Include(n => n.Tenancy)
            .Include(n => n.Property).ThenInclude(p => p.Account)
            .Include(n => n.Apartment)
            .Include(n => n.Tenant)
            .FirstOrDefaultAsync(n => n.Id == request.NoticeId, ct)
            ?? throw new NotFoundException(nameof(MoveOutNotice), request.NoticeId);

        await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, notice.PropertyId, ct);
        var actor = currentUser.Email ?? currentUser.UserId ?? "Manager";
        var breakdown = new List<DeductionLineItemDto>();

        // 1. Open unpaid rent charges
        var unpaidRentCharges = await db.RentCharges.AsNoTracking()
            .Where(c => c.TenancyId == notice.TenancyId && c.Status != RentChargeStatus.Paid && c.Status != RentChargeStatus.Cancelled)
            .ToListAsync(ct);
        decimal rentOutstanding = unpaidRentCharges.Sum(c => Math.Max(0m, c.Amount - c.AmountPaid));
        if (rentOutstanding > 0m)
            breakdown.Add(new DeductionLineItemDto("RentArrears", "Unpaid rent ledger balance", rentOutstanding));

        // Optional automatic pro-rated rent if move-out month is not yet billed
        if (request.AutoIncludeProratedRent)
        {
            var moveOut = notice.RequestedMoveOutDateUtc;
            var monthPeriod = $"{moveOut:yyyy-MM}";
            var alreadyBilledMonth = unpaidRentCharges.Any(c => c.BillingPeriod == monthPeriod || c.BillingPeriod == $"{monthPeriod}-FINAL") ||
                await db.RentCharges.AsNoTracking().AnyAsync(c =>
                    c.TenancyId == notice.TenancyId &&
                    (c.BillingPeriod == monthPeriod || c.BillingPeriod == $"{monthPeriod}-FINAL") &&
                    c.Status != RentChargeStatus.Cancelled, ct);

            if (!alreadyBilledMonth && notice.Tenancy.MonthlyRent > 0m)
            {
                var daysInMonth = DateTime.DaysInMonth(moveOut.Year, moveOut.Month);
                var startInMonth = notice.Tenancy.StartDate > new DateTime(moveOut.Year, moveOut.Month, 1, 0, 0, 0, DateTimeKind.Utc)
                    ? notice.Tenancy.StartDate.Date
                    : new DateTime(moveOut.Year, moveOut.Month, 1);
                var occupiedDays = Math.Max(1, Math.Min(daysInMonth, (int)(moveOut.Date - startInMonth).TotalDays + 1));
                var prorated = Math.Round(notice.Tenancy.MonthlyRent / daysInMonth * occupiedDays, 2);
                rentOutstanding += prorated;
                breakdown.Add(new DeductionLineItemDto("FinalProratedRent", $"Pro-rated final rent ({occupiedDays}/{daysInMonth} days)", prorated));
            }
        }

        // 2. Unbilled/open manual water readings for this tenancy
        var manualWater = await db.ManualMeterReadings.AsNoTracking()
            .Where(r => r.TenancyId == notice.TenancyId && !r.LinkedRentChargeId.HasValue && r.CalculatedCostKes > 0m)
            .ToListAsync(ct);
        decimal waterTotal = manualWater.Sum(w => w.CalculatedCostKes);
        if (waterTotal > 0m)
            breakdown.Add(new DeductionLineItemDto("WaterBalance", $"Final manual water readings ({manualWater.Count})", waterTotal));

        // 3. Move-out photo repair estimates + custom extra deductions
        var inspectionPhotos = await db.UnitInspectionPhotos.AsNoTracking()
            .Where(p => p.TenancyId == notice.TenancyId && p.Stage == "MoveOut" && p.EstimatedRepairCostKes > 0m)
            .ToListAsync(ct);
        decimal inspectionTotal = 0m;
        foreach (var p in inspectionPhotos)
        {
            inspectionTotal += p.EstimatedRepairCostKes;
            breakdown.Add(new DeductionLineItemDto("Inspection", $"{p.RoomOrArea}: {p.Caption ?? p.ConditionRating}", p.EstimatedRepairCostKes));
        }

        if (request.ExtraDeductions != null)
        {
            foreach (var extra in request.ExtraDeductions.Where(x => x.AmountKes > 0m))
            {
                inspectionTotal += extra.AmountKes;
                breakdown.Add(extra);
            }
        }

        var shortNotice = request.ShortNoticePenaltyKes ?? 0m;
        if (shortNotice > 0m)
            breakdown.Add(new DeductionLineItemDto("ShortNoticePenalty", $"Short notice fee (< {notice.RequiredNoticeDays} days)", shortNotice));

        notice.ProposeSettlement(
            rentOutstanding,
            waterTotal,
            inspectionTotal,
            shortNotice,
            JsonSerializer.Serialize(breakdown),
            actor);

        await db.SaveChangesAsync(ct);

        if (smsGateway != null && !string.IsNullOrWhiteSpace(notice.Tenant.PhoneNumber))
        {
            try
            {
                var digits = PhoneNormalizer.NormalizeDigits(notice.Tenant.PhoneNumber);
                var sms =
                    $"MajiLedger: Your deposit settlement for {notice.Apartment.UnitNumber} is ready. " +
                    $"Deposit KES {notice.DepositHeldKes:N0}, deductions KES {rentOutstanding + waterTotal + inspectionTotal + shortNotice:N0}, " +
                    $"refund due: KES {notice.RefundAmountKes:N0}. Sign in to Accept or Dispute.";
                await smsGateway.SendSmsWithSenderAsync(digits, sms, notice.Property.Account?.ActiveSenderId, ct);
            }
            catch { }
        }

        return await MoveOutMapper.MapNoticeAsync(db, notice, ct);
    }
}

public class RespondToDepositSettlementHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<RespondToDepositSettlementCommand, MoveOutNoticeDto>
{
    public async Task<MoveOutNoticeDto> Handle(RespondToDepositSettlementCommand request, CancellationToken ct)
    {
        var notice = await db.MoveOutNotices
            .Include(n => n.Property)
            .Include(n => n.Apartment)
            .Include(n => n.Tenant)
            .FirstOrDefaultAsync(n => n.Id == request.NoticeId, ct)
            ?? throw new NotFoundException(nameof(MoveOutNotice), request.NoticeId);

        var actor = currentUser.Email ?? currentUser.UserId ?? "Tenant";
        if (request.Accept)
            notice.AcceptSettlement(actor);
        else
            notice.DisputeSettlement(request.DisputeReason ?? "Tenant disputed deduction items.", actor);

        db.PropertyActivities.Add(PropertyActivity.Log(
            notice.PropertyId, notice.Property.AccountId,
            request.Accept ? "DepositSettlementAccepted" : "DepositSettlementDisputed",
            $"Unit {notice.Apartment.UnitNumber} tenant {(request.Accept ? "accepted" : "disputed")} refund of KES {notice.RefundAmountKes:N0}",
            actor));
        await db.SaveChangesAsync(ct);

        return await MoveOutMapper.MapNoticeAsync(db, notice, ct);
    }
}

public class CompleteDepositRefundAndSettleHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<CompleteDepositRefundAndSettleCommand, MoveOutNoticeDto>
{
    public async Task<MoveOutNoticeDto> Handle(CompleteDepositRefundAndSettleCommand request, CancellationToken ct)
    {
        await StepUpSecurityHelper.RequireStepUpIfConfiguredAsync(db, currentUser, "complete move-out deposit refund to M-Pesa", ct);

        var notice = await db.MoveOutNotices
            .Include(n => n.Tenancy)
            .Include(n => n.Property).ThenInclude(p => p.Account)
            .Include(n => n.Apartment)
            .Include(n => n.Tenant)
            .FirstOrDefaultAsync(n => n.Id == request.NoticeId, ct)
            ?? throw new NotFoundException(nameof(MoveOutNotice), request.NoticeId);

        await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, notice.PropertyId, ct);

        if (notice.DepositDecisionStatus == DepositDecisionStatus.Disputed)
            throw new ConflictException("Deposit settlement is currently disputed by the tenant. Update/re-propose settlement so the tenant accepts before sending refund.");

        var actor = currentUser.Email ?? currentUser.UserId ?? "Manager";
        var e164 = PhoneNormalizer.ToE164(string.IsNullOrWhiteSpace(request.RefundMpesaPhone) ? notice.Tenant.PhoneNumber : request.RefundMpesaPhone);
        var mpesaRef = string.IsNullOrWhiteSpace(request.OverrideMpesaRef)
            ? $"B2CREF-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..16].ToUpperInvariant()
            : request.OverrideMpesaRef.Trim().ToUpperInvariant();

        notice.CompleteRefundAndSettle(e164, mpesaRef, actor);
        notice.Tenancy.Terminate(notice.RequestedMoveOutDateUtc, $"Move-out completed; deposit refund {mpesaRef}");
        notice.Apartment.MarkVacant(actor);

        db.PropertyActivities.Add(PropertyActivity.Log(
            notice.PropertyId, notice.Property.AccountId, "DepositRefundDispatched",
            $"Refunded KES {notice.RefundAmountKes:N0} via M-Pesa {e164} (Ref {mpesaRef}) for {notice.Apartment.UnitNumber}",
            actor));
        await db.SaveChangesAsync(ct);

        Guid? actorUid = Guid.TryParse(currentUser.UserId, out var g) ? g : null;
        await StepUpSecurityHelper.CheckAndTriggerLargeRefundAlertAsync(
            db, smsGateway, notice.PropertyId, actorUid, notice.RefundAmountKes, notice.Apartment.UnitNumber, mpesaRef, ct);

        if (smsGateway != null)
        {
            try
            {
                await smsGateway.SendSmsWithSenderAsync(
                    PhoneNormalizer.NormalizeDigits(e164),
                    $"MajiLedger: Your security deposit refund of KES {notice.RefundAmountKes:N0} for {notice.Apartment.UnitNumber} ({notice.Property.Name}) has been sent to M-Pesa {e164} (Ref {mpesaRef}). Thank you for staying with us!",
                    notice.Property.Account?.ActiveSenderId, ct);
            }
            catch { }
        }

        return await MoveOutMapper.MapNoticeAsync(db, notice, ct);
    }
}
