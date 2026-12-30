using System.Globalization;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.Permissions;
using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Application.Features.SmsWallet;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.WaterLedger;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record ManualRegisterUnitDto(
    Guid ApartmentId,
    string UnitNumber,
    string? TenantName,
    string? TenantPhoneE164,
    Guid? ActiveTenancyId,
    decimal? LastReading,
    DateTime? LastReadingDateUtc,
    bool HasPrepaidMeter,
    string? PrepaidMeterNumber);

public record ManualReadingRowDto(
    Guid Id,
    Guid ApartmentId,
    string UnitNumber,
    string? TenantName,
    string? TenantPhoneE164,
    decimal PreviousReading,
    decimal CurrentReading,
    decimal ConsumptionCubicMeters,
    decimal RatePerCubicMeterKes,
    decimal CalculatedCostKes,
    DateTime ReadingTakenAtUtc,
    string EntryMethod,
    bool HasPhoto,
    string RecordedByName,
    Guid? LinkedRentChargeId,
    bool SmsBillSent,
    DateTime? SmsBillSentAtUtc,
    string? Notes);

public record ManualWaterRegisterOverviewDto(
    Guid PropertyId,
    string PropertyName,
    Guid AccountId,
    PropertySetupStatus SetupStatus,
    decimal RatePerCubicMeterKes,
    bool CanEditRate,
    bool CanSendSmsBills,
    bool CanSeeSmsCosts,
    int SmsMessagesRemaining,
    decimal? SmsUnitCostKes,
    List<PropertyBriefOptionDto> PortfolioProperties,
    List<ManualRegisterUnitDto> Units,
    List<ManualReadingRowDto> Readings);

public record SendWaterSmsBillsResultDto(
    int SentCount,
    int MessagesRemaining,
    string Message);

// ── Queries & Commands ────────────────────────────────────────────────────────

public record GetManualWaterRegisterQuery(Guid? PropertyId = null) : IRequest<ManualWaterRegisterOverviewDto?>;

public record GetManualReadingPhotoQuery(Guid ReadingId) : IRequest<string?>;

public record SetManualWaterRateCommand(Guid PropertyId, decimal RatePerCubicMeterKes) : IRequest<Unit>;

public record RecordManualMeterReadingCommand(
    Guid PropertyId,
    Guid ApartmentId,
    decimal CurrentReading,
    string EntryMethod = "CameraScan",
    string? PhotoDataUrl = null,
    DateTime? PhotoCapturedAtUtc = null,
    string? Notes = null) : IRequest<ManualReadingRowDto>;

public record SendManualWaterBillsSmsCommand(
    Guid PropertyId,
    List<Guid>? ReadingIds = null) : IRequest<SendWaterSmsBillsResultDto>;

// ── Helper ────────────────────────────────────────────────────────────────────

internal static class ManualRateHelper
{
    public const decimal DefaultRatePerCubicMeterKes = 150m;

    public static async Task<decimal> GetPropertyRateAsync(
        IApplicationDbContext db,
        Guid propertyId,
        CancellationToken ct)
    {
        var setting = await db.SystemSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == $"ManualWaterRate:{propertyId}", ct);
        if (setting != null && decimal.TryParse(setting.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var sRate) && sRate >= 0m)
            return sRate;

        var tariff = await db.WaterTariffs.AsNoTracking()
            .Include(t => t.Tiers)
            .FirstOrDefaultAsync(t => t.PropertyId == propertyId && t.IsActive, ct);
        var tierRate = tariff?.Tiers.OrderBy(x => x.TierOrder).FirstOrDefault()?.RatePerUnit;
        return tierRate ?? DefaultRatePerCubicMeterKes;
    }
}

// ── Handlers ──────────────────────────────────────────────────────────────────

public class GetManualWaterRegisterHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetManualWaterRegisterQuery, ManualWaterRegisterOverviewDto?>
{
    public async Task<ManualWaterRegisterOverviewDto?> Handle(GetManualWaterRegisterQuery request, CancellationToken ct)
    {
        var accessibleIds = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
        if (accessibleIds.Count == 0) return null;

        var portfolio = await db.Properties.AsNoTracking()
            .Where(p => accessibleIds.Contains(p.Id) && p.IsActive)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new PropertyBriefOptionDto(p.Id, p.Name, p.SetupStatus, p.VerificationLevel))
            .ToListAsync(ct);

        if (portfolio.Count == 0) return null;

        var selectedId = request.PropertyId.HasValue && accessibleIds.Contains(request.PropertyId.Value)
            ? request.PropertyId.Value
            : portfolio[0].Id;

        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, selectedId, ct);
        var account = await SetupAccessHelper.EnsureAccountForPropertyAsync(db, prop, currentUser, ct);
        var accountId = account?.Id ?? Guid.Empty;

        var rate = await ManualRateHelper.GetPropertyRateAsync(db, prop.Id, ct);
        var waterLevel = await PermissionMatrixEvaluator.GetUserAreaLevelAsync(db, currentUser, prop.Id, "WaterMetersReadings", ct);
        var smsLevel = await PermissionMatrixEvaluator.GetUserAreaLevelAsync(db, currentUser, prop.Id, "MessagingSmsWallet", ct);

        var hideCosts = accountId != Guid.Empty && await SmsWalletHelper.ShouldHideCostsFromCallerAsync(db, currentUser, accountId, ct);
        var canEditRate = !hideCosts && waterLevel >= PermissionAccessLevel.Manage;
        var canSendSms = smsLevel >= PermissionAccessLevel.View || waterLevel >= PermissionAccessLevel.Manage;

        Domain.Entities.SmsWallet? wallet = accountId != Guid.Empty ? await SmsWalletHelper.EnsureWalletAsync(db, accountId, ct) : null;

        var units = await db.Apartments.AsNoTracking()
            .Include(a => a.Tenancies.Where(t => t.Status == TenancyStatus.Active)).ThenInclude(t => t.Tenant)
            .Where(a => a.PropertyId == prop.Id && !a.IsDeleted && !a.IsArchived)
            .OrderBy(a => a.UnitNumber)
            .ToListAsync(ct);

        var unitIds = units.Select(u => u.Id).ToList();
        var prepaidMeters = await db.Meters.AsNoTracking()
            .Where(m => m.CurrentApartmentId != null &&
                        unitIds.Contains(m.CurrentApartmentId.Value) &&
                        (m.Type == MeterType.Prepaid || m.Type == MeterType.Smart) &&
                        m.Status != MeterStatus.Decommissioned)
            .Select(m => new { ApartmentId = m.CurrentApartmentId!.Value, m.MeterNumber })
            .ToListAsync(ct);
        var prepaidByUnit = prepaidMeters
            .GroupBy(x => x.ApartmentId)
            .ToDictionary(g => g.Key, g => g.First().MeterNumber);

        var readings = await db.ManualMeterReadings.AsNoTracking()
            .Include(r => r.Apartment)
            .Include(r => r.Tenant)
            .Where(r => r.PropertyId == prop.Id)
            .OrderByDescending(r => r.ReadingTakenAtUtc)
            .Take(200)
            .ToListAsync(ct);

        var latestByUnit = readings
            .GroupBy(r => r.ApartmentId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.ReadingTakenAtUtc).First());

        var unitDtos = units.Select(u =>
        {
            var activeTenancy = u.Tenancies.FirstOrDefault(t => t.Status == TenancyStatus.Active);
            latestByUnit.TryGetValue(u.Id, out var lastR);
            var hasPrepaid = prepaidByUnit.TryGetValue(u.Id, out var prepaidNum);
            return new ManualRegisterUnitDto(
                u.Id,
                u.UnitNumber,
                activeTenancy?.Tenant?.FullName,
                activeTenancy?.Tenant?.PhoneNumber,
                activeTenancy?.Id,
                lastR?.CurrentReading ?? 0m,
                lastR?.ReadingTakenAtUtc,
                hasPrepaid,
                prepaidNum);
        }).ToList();

        var readingDtos = readings.Select(r => new ManualReadingRowDto(
            r.Id,
            r.ApartmentId,
            r.Apartment.UnitNumber,
            r.Tenant?.FullName,
            r.Tenant?.PhoneNumber,
            r.PreviousReading,
            r.CurrentReading,
            r.ConsumptionCubicMeters,
            r.RatePerCubicMeterKes,
            r.CalculatedCostKes,
            r.ReadingTakenAtUtc,
            r.EntryMethod,
            !string.IsNullOrWhiteSpace(r.PhotoDataUrl),
            r.RecordedByName,
            r.LinkedRentChargeId,
            r.SmsBillSent,
            r.SmsBillSentAtUtc,
            r.Notes)).ToList();

        return new ManualWaterRegisterOverviewDto(
            prop.Id,
            prop.Name,
            accountId,
            prop.SetupStatus,
            rate,
            canEditRate,
            canSendSms,
            !hideCosts,
            wallet?.MessagesRemaining ?? 0,
            hideCosts ? null : wallet?.UnitCostKes,
            portfolio,
            unitDtos,
            readingDtos);
    }
}

public class GetManualReadingPhotoHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetManualReadingPhotoQuery, string?>
{
    public async Task<string?> Handle(GetManualReadingPhotoQuery request, CancellationToken ct)
    {
        var r = await db.ManualMeterReadings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.ReadingId, ct)
            ?? throw new NotFoundException(nameof(ManualMeterReading), request.ReadingId);

        await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, r.PropertyId, ct);
        return r.PhotoDataUrl;
    }
}

public class SetManualWaterRateHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<SetManualWaterRateCommand, Unit>
{
    public async Task<Unit> Handle(SetManualWaterRateCommand request, CancellationToken ct)
    {
        if (request.RatePerCubicMeterKes < 0m)
            throw new ValidationException("Rate per cubic metre cannot be negative.");

        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        if (prop.AccountId.HasValue && await SmsWalletHelper.ShouldHideCostsFromCallerAsync(db, currentUser, prop.AccountId.Value, ct))
            throw new ForbiddenException("Only Landlords or Property Agents can change the water rate per cubic metre.");

        var key = $"ManualWaterRate:{prop.Id}";
        var actor = currentUser.Email ?? currentUser.UserId ?? "Manager";
        var setting = await db.SystemSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        var valStr = request.RatePerCubicMeterKes.ToString("F2", CultureInfo.InvariantCulture);

        if (setting == null)
            db.SystemSettings.Add(SystemSetting.Create(key, valStr, SettingCategory.Water, $"Manual water rate per m3 for {prop.Name}", false, actor));
        else
            setting.Update(valStr, actor);

        db.PropertyActivities.Add(PropertyActivity.Log(prop.Id, prop.AccountId, "ManualWaterRateUpdated", $"Set manual water rate to KES {request.RatePerCubicMeterKes:N2}/m³", actor));
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class RecordManualMeterReadingHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<RecordManualMeterReadingCommand, ManualReadingRowDto>
{
    public async Task<ManualReadingRowDto> Handle(RecordManualMeterReadingCommand request, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        await PermissionMatrixEvaluator.EnsureAreaLevelAsync(db, currentUser, prop.Id, "WaterMetersReadings", PermissionAccessLevel.Manage, ct);

        var account = await SetupAccessHelper.EnsureAccountForPropertyAsync(db, prop, currentUser, ct)
            ?? throw new ValidationException("Workspace account not found.");

        var apt = await db.Apartments
            .Include(a => a.Tenancies.Where(t => t.Status == TenancyStatus.Active)).ThenInclude(t => t.Tenant)
            .FirstOrDefaultAsync(a => a.Id == request.ApartmentId && a.PropertyId == prop.Id && !a.IsArchived, ct)
            ?? throw new NotFoundException(nameof(Apartment), request.ApartmentId);

        // Skip manual scanning on units already fitted with MajiLedger prepaid/smart meters
        var hasPrepaid = await db.Meters.AsNoTracking()
            .AnyAsync(m => m.CurrentApartmentId == apt.Id && (m.Type == MeterType.Prepaid || m.Type == MeterType.Smart) && m.Status != MeterStatus.Decommissioned, ct);
        if (hasPrepaid)
            throw new ValidationException($"Unit '{apt.UnitNumber}' has a prepaid MajiLedger meter and needs no manual reading.");

        var lastReadingRecord = await db.ManualMeterReadings.AsNoTracking()
            .Where(r => r.ApartmentId == apt.Id)
            .OrderByDescending(r => r.ReadingTakenAtUtc)
            .FirstOrDefaultAsync(ct);

        var previous = lastReadingRecord?.CurrentReading ?? 0m;
        if (request.CurrentReading < previous)
        {
            throw new ValidationException(
                $"Today's reading ({request.CurrentReading}) cannot be lower than the previous reading ({previous}) for {apt.UnitNumber}.");
        }

        var rate = await ManualRateHelper.GetPropertyRateAsync(db, prop.Id, ct);
        var activeTenancy = apt.Tenancies.FirstOrDefault(t => t.Status == TenancyStatus.Active);

        Guid.TryParse(currentUser.UserId, out var uid);
        var actorUser = uid != Guid.Empty ? await db.ApplicationUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == uid, ct) : null;
        var recorderName = actorUser?.FullName ?? currentUser.Email ?? "Caretaker";

        var reading = ManualMeterReading.Create(
            prop.Id,
            account.Id,
            apt.Id,
            activeTenancy?.TenantId,
            activeTenancy?.Id,
            previous,
            request.CurrentReading,
            rate,
            request.EntryMethod,
            recorderName,
            currentUser.UserId,
            request.PhotoDataUrl,
            request.PhotoCapturedAtUtc,
            request.Notes);

        db.ManualMeterReadings.Add(reading);
        await db.SaveChangesAsync(ct);

        // Carry cost directly to the tenant's record and invoice
        if (reading.CalculatedCostKes > 0m && activeTenancy != null)
        {
            var period = reading.ReadingTakenAtUtc.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            var charge = RentCharge.Create(
                $"H2O-{reading.ReadingTakenAtUtc:yyyyMMdd}-{Guid.NewGuid():N}"[..18].ToUpperInvariant(),
                activeTenancy.Id,
                activeTenancy.TenantId,
                prop.Id,
                apt.Id,
                period,
                reading.ReadingTakenAtUtc.Date,
                reading.ReadingTakenAtUtc.Date.AddDays(7),
                reading.CalculatedCostKes,
                $"Water meter bill ({apt.UnitNumber}): {reading.PreviousReading:N2} -> {reading.CurrentReading:N2} ({reading.ConsumptionCubicMeters:N2} m³ @ KES {rate:N2})",
                recorderName);
            db.RentCharges.Add(charge);
            await db.SaveChangesAsync(ct);

            reading.LinkRentCharge(charge.Id);
        }

        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id,
            account.Id,
            "ManualMeterRecorded",
            $"Water reading {apt.UnitNumber}: {reading.PreviousReading} -> {reading.CurrentReading} ({reading.ConsumptionCubicMeters} m³, KES {reading.CalculatedCostKes:N0})",
            recorderName,
            activeTenancy?.Tenant != null ? $"Charged to tenant {activeTenancy.Tenant.FullName}" : "Vacant unit reading"));
        await db.SaveChangesAsync(ct);

        return new ManualReadingRowDto(
            reading.Id,
            apt.Id,
            apt.UnitNumber,
            activeTenancy?.Tenant?.FullName,
            activeTenancy?.Tenant?.PhoneNumber,
            reading.PreviousReading,
            reading.CurrentReading,
            reading.ConsumptionCubicMeters,
            reading.RatePerCubicMeterKes,
            reading.CalculatedCostKes,
            reading.ReadingTakenAtUtc,
            reading.EntryMethod,
            !string.IsNullOrWhiteSpace(reading.PhotoDataUrl),
            reading.RecordedByName,
            reading.LinkedRentChargeId,
            reading.SmsBillSent,
            reading.SmsBillSentAtUtc,
            reading.Notes);
    }
}

public class SendManualWaterBillsSmsHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<SendManualWaterBillsSmsCommand, SendWaterSmsBillsResultDto>
{
    public async Task<SendWaterSmsBillsResultDto> Handle(SendManualWaterBillsSmsCommand request, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var account = await SetupAccessHelper.EnsureAccountForPropertyAsync(db, prop, currentUser, ct)
            ?? throw new ValidationException("Account not found for SMS wallet billing.");

        var waterLevel = await PermissionMatrixEvaluator.GetUserAreaLevelAsync(db, currentUser, prop.Id, "WaterMetersReadings", ct);
        var smsLevel = await PermissionMatrixEvaluator.GetUserAreaLevelAsync(db, currentUser, prop.Id, "MessagingSmsWallet", ct);
        if (smsLevel < PermissionAccessLevel.View && waterLevel < PermissionAccessLevel.Manage)
            throw new ForbiddenException("You do not have permission to send unit water SMS bills.");

        var query = db.ManualMeterReadings
            .Include(r => r.Apartment)
            .Include(r => r.Tenant)
            .Where(r => r.PropertyId == prop.Id && r.TenantId != null);

        if (request.ReadingIds != null && request.ReadingIds.Count > 0)
            query = query.Where(r => request.ReadingIds.Contains(r.Id));
        else
            query = query.Where(r => !r.SmsBillSent);

        var candidates = await query.ToListAsync(ct);
        var sendable = candidates
            .Where(r => r.Tenant != null && !string.IsNullOrWhiteSpace(r.Tenant.PhoneNumber))
            .ToList();

        if (sendable.Count == 0)
            throw new ValidationException("No pending readings with an active tenant phone number were found to bill.");

        var messages = sendable.Select(r =>
        {
            var digits = PhoneNormalizer.NormalizeDigits(r.Tenant!.PhoneNumber);
            var body =
                $"{prop.Name} Water Bill ({r.Apartment.UnitNumber}): Prev {r.PreviousReading:N1}, Today {r.CurrentReading:N1}, " +
                $"Used {r.ConsumptionCubicMeters:N2}m3 @ KES {r.RatePerCubicMeterKes:N0}. Amount Due: KES {r.CalculatedCostKes:N0}.";
            return (digits, body);
        }).ToList();

        var actor = currentUser.Email ?? currentUser.UserId ?? "Staff";
        var sentCount = await SmsWalletHelper.ChargeAndSendBatchAsync(
            db,
            smsGateway,
            account.Id,
            "WaterBill",
            $"H2OBATCH-{DateTime.UtcNow:yyyyMMddHHmm}",
            messages,
            actor,
            ct);

        var now = DateTime.UtcNow;
        foreach (var r in sendable)
            r.MarkSmsBillSent(now);

        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id,
            account.Id,
            "WaterBillsSmsSent",
            $"Sent {sentCount} unit water bills via SMS",
            actor));

        await db.SaveChangesAsync(ct);

        var wallet = await SmsWalletHelper.EnsureWalletAsync(db, account.Id, ct);
        return new SendWaterSmsBillsResultDto(
            sentCount,
            wallet.MessagesRemaining,
            $"Sent {sentCount} water bill SMS messages. {wallet.MessagesRemaining} SMS remaining.");
    }
}
