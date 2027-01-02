using System.Security.Cryptography;
using System.Text;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.Payments;

// ── DTOs ──────────────────────────────────────────────────────────────────────

/// <summary>
/// Returned to the customer after a payment initiation — contains the
/// provider-side reference needed to poll for status or for STK Push display.
/// </summary>
public record PaymentInitiationDto(
    Guid AttemptId,
    string? ProviderCheckoutId,
    PaymentAttemptStatus Status,
    DateTime ExpiresAt);

/// <summary>
/// Full payment summary returned to admins or for reconciliation purposes.
/// </summary>
public record PaymentAttemptDto(
    Guid Id,
    Guid MeterId,
    string MeterNumber,
    PaymentChannel Channel,
    string CustomerPhone,
    decimal RequestedAmount,
    PaymentAttemptStatus Status,
    string? ProviderCheckoutId,
    string? FailureReason,
    DateTime InitiatedAt,
    DateTime ExpiresAt,
    DateTime? CompletedAt,
    // Token info (present only on confirmed + token issued)
    string? WaterToken,
    decimal? UnitsIssued);

/// <summary>
/// Scan-to-Pay landing page payload — everything a customer needs to see.
/// </summary>
public record ScanToPayLandingDto(
    Guid MeterId,
    string MaskedMeterIdentifier,
    string PropertyName,
    string? BuildingName,
    string? UnitNumber,
    string PaymentProviderDisplayName,
    string BusinessShortCode,
    PaymentProviderType ProviderType,
    decimal BaseCharge = 0,
    decimal UnitRate = 0,
    bool IsTiered = false,
    string? TariffName = null);

// ── Queries ───────────────────────────────────────────────────────────────────

public record GetScanToPayLandingQuery(string PublicToken) : IRequest<ScanToPayLandingDto>;

public record GetPaymentAttemptQuery(Guid AttemptId) : IRequest<PaymentAttemptDto>;

public record GetPaymentHistoryQuery(Guid MeterId, int PageSize = 20, int Page = 1)
    : IRequest<List<PaymentAttemptDto>>;

public record GetAllPaymentsQuery(int PageSize = 50, int Page = 1)
    : IRequest<List<PaymentAttemptDto>>;

// ── Commands ──────────────────────────────────────────────────────────────────

/// <summary>Initiates a payment via QR Scan-to-Pay flow.</summary>
public record InitiateQrPaymentCommand(
    string PublicToken,
    string CustomerPhone,
    decimal Amount) : IRequest<PaymentInitiationDto>;

/// <summary>Initiates a payment via direct Paybill/USSD (no QR).</summary>
public record InitiateDirectPaymentCommand(
    Guid MeterId,
    Guid PaymentProviderConfigId,
    PaymentChannel Channel,
    string CustomerPhone,
    decimal Amount) : IRequest<PaymentInitiationDto>;

/// <summary>Provider callback — confirms or fails a payment attempt.</summary>
public record ConfirmPaymentCommand(
    string ProviderCheckoutId,
    string ProviderRef,
    decimal AmountConfirmed,
    DateTime PaidAt,
    bool Succeeded,
    string? FailureReason) : IRequest<Unit>;

/// <summary>Direct Paybill / USSD reconciliation payment.</summary>
public record ProcessPaybillPaymentCommand(
    string BusinessShortCode,
    string MeterNumber,
    string ProviderRef,
    decimal Amount,
    string CustomerPhone,
    DateTime PaidAt,
    PaymentChannel Channel = PaymentChannel.MpesaPaybill) : IRequest<PaymentAttemptDto>;

public record C2BPaybillRouteResultDto(
    string MatchedKind,
    string Reference,
    string ReceiptNumber,
    decimal Amount,
    string? WaterToken,
    decimal? UnitsIssued,
    Guid? RentPaymentId);

/// <summary>
/// Routes an incoming C2B PayBill / Till notification cleanly across:
/// 1) Water prepaid top-ups (routed via SpaceKC PayBill matching MeterNumber, H2O-{Unit}, or unit label on Option 1 properties)
/// 2) Rent collection (matching unit label, PropertyCode-Unit, or Prefix-Unit on Option 2 SpaceKC PayBill or Option 1 Own PayBill)
/// </summary>
public record ProcessC2BPaybillPaymentCommand(
    string BusinessShortCode,
    string BillRefNumber,
    string ProviderRef,
    decimal Amount,
    string CustomerPhone,
    DateTime PaidAt,
    string? PayerName = null,
    PaymentChannel Channel = PaymentChannel.MpesaPaybill) : IRequest<C2BPaybillRouteResultDto>;

// ── Handlers ──────────────────────────────────────────────────────────────────

public class GetScanToPayLandingHandler(IApplicationDbContext db)
    : IRequestHandler<GetScanToPayLandingQuery, ScanToPayLandingDto>
{
    public async Task<ScanToPayLandingDto> Handle(GetScanToPayLandingQuery request, CancellationToken ct)
    {
        var qr = await db.QrCodeRegistrations
            .Include(q => q.Meter).ThenInclude(m => m.Tariff)
            .Include(q => q.Meter).ThenInclude(m => m.CurrentApartment)
                .ThenInclude(a => a != null ? a.Building : null)
                    .ThenInclude(b => b != null ? b.Property : null)
                        .ThenInclude(p => p != null ? p.Tariffs : null)
            .Include(q => q.PaymentProviderConfig)
            .FirstOrDefaultAsync(q => q.PublicToken == request.PublicToken, ct)
            ?? throw new NotFoundException("QrCode", request.PublicToken);

        if (qr.Status == QrCodeStatus.Disabled)
            throw new ConflictException("This QR code has been temporarily disabled by property management. Please contact the property manager.");

        if (qr.Status == QrCodeStatus.Revoked)
            throw new ConflictException("This QR code is permanently revoked and is no longer active for billing. Please contact the property manager.");

        if (qr.Meter.Status != MeterStatus.Active)
            throw new ConflictException($"Meter '{qr.Meter.MaskedIdentifier}' is not active.");

        var meter = qr.Meter;
        var apt = meter.CurrentApartment;
        var building = apt?.Building;
        var property = building?.Property;

        if (!qr.PaymentProviderConfig.IsActive)
            throw new ConflictException("The payment configuration for this meter has been deactivated. Please contact the property manager.");

        if (qr.PaymentProviderConfig.PropertyId.HasValue && (property == null || qr.PaymentProviderConfig.PropertyId != property.Id))
            throw new ConflictException("The payment configuration does not match the property assigned to this meter. Please contact the property manager.");

        var tariff = meter.Tariff
            ?? (apt != null
                ? await db.WaterTariffs.FirstOrDefaultAsync(
                    t => t.ApartmentId == apt.Id && t.IsActive && (t.EffectiveTo == null || t.EffectiveTo > DateTime.UtcNow), ct)
                : null)
            ?? property?.Tariffs.FirstOrDefault(t => t.ApartmentId == null && t.IsActive && (t.EffectiveTo == null || t.EffectiveTo > DateTime.UtcNow))
            ?? await db.WaterTariffs.FirstOrDefaultAsync(t => t.PropertyId == null && t.ApartmentId == null && t.IsActive && (t.EffectiveTo == null || t.EffectiveTo > DateTime.UtcNow), ct);

        return new ScanToPayLandingDto(
            meter.Id,
            meter.MaskedIdentifier,
            property?.Name ?? "Direct Water Meter",
            building?.Name,
            apt?.UnitNumber ?? meter.MeterNumber,
            qr.PaymentProviderConfig.DisplayName,
            qr.PaymentProviderConfig.BusinessShortCode,
            qr.PaymentProviderConfig.ProviderType,
            tariff?.BaseCharge ?? 0,
            tariff?.UnitRate ?? 0,
            tariff?.IsTiered ?? false,
            tariff?.Name);
    }
}

public class GetPaymentAttemptHandler(IApplicationDbContext db)
    : IRequestHandler<GetPaymentAttemptQuery, PaymentAttemptDto>
{
    public async Task<PaymentAttemptDto> Handle(GetPaymentAttemptQuery request, CancellationToken ct)
    {
        var a = await db.PaymentAttempts
            .Include(x => x.Meter)
            .Include(x => x.Payment).ThenInclude(p => p != null ? p.WaterPurchase : null)
                .ThenInclude(wp => wp != null ? wp.WaterToken : null)
            .FirstOrDefaultAsync(x => x.Id == request.AttemptId, ct)
            ?? throw new NotFoundException(nameof(PaymentAttempt), request.AttemptId);

        return PaymentDtoMapper.MapToDto(a);
    }
}

public class GetPaymentHistoryHandler(IApplicationDbContext db)
    : IRequestHandler<GetPaymentHistoryQuery, List<PaymentAttemptDto>>
{
    public async Task<List<PaymentAttemptDto>> Handle(GetPaymentHistoryQuery request, CancellationToken ct)
    {
        var attempts = await db.PaymentAttempts
            .Where(a => a.MeterId == request.MeterId)
            .Include(a => a.Meter)
            .Include(a => a.Payment).ThenInclude(p => p != null ? p.WaterPurchase : null)
                .ThenInclude(wp => wp != null ? wp.WaterToken : null)
            .OrderByDescending(a => a.InitiatedAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return attempts.Select(PaymentDtoMapper.MapToDto).ToList();
    }
}

public class GetAllPaymentsHandler(IApplicationDbContext db)
    : IRequestHandler<GetAllPaymentsQuery, List<PaymentAttemptDto>>
{
    public async Task<List<PaymentAttemptDto>> Handle(GetAllPaymentsQuery request, CancellationToken ct)
    {
        var attempts = await db.PaymentAttempts
            .Include(a => a.Meter)
            .Include(a => a.Payment).ThenInclude(p => p != null ? p.WaterPurchase : null)
                .ThenInclude(wp => wp != null ? wp.WaterToken : null)
            .OrderByDescending(a => a.InitiatedAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return attempts.Select(PaymentDtoMapper.MapToDto).ToList();
    }
}

public class InitiateQrPaymentHandler(
    IApplicationDbContext db,
    IPaymentGatewayService? paymentGateway = null,
    ITariffCalculatorService? tariffCalculator = null)
    : IRequestHandler<InitiateQrPaymentCommand, PaymentInitiationDto>
{
    private readonly IPaymentGatewayService? _paymentGateway = paymentGateway;
    private readonly ITariffCalculatorService _tariffCalculator = tariffCalculator ?? new MajiLedger.Application.Services.TariffCalculatorService();

    public async Task<PaymentInitiationDto> Handle(InitiateQrPaymentCommand cmd, CancellationToken ct)
    {
        var qr = await db.QrCodeRegistrations
            .Include(q => q.Meter).ThenInclude(m => m.Tariff)
            .Include(q => q.Meter).ThenInclude(m => m.CurrentApartment)
                .ThenInclude(a => a != null ? a.Building : null)
                    .ThenInclude(b => b != null ? b.Property : null)
                        .ThenInclude(p => p != null ? p.Tariffs : null)
            .Include(q => q.PaymentProviderConfig)
            .FirstOrDefaultAsync(q => q.PublicToken == cmd.PublicToken, ct)
            ?? throw new NotFoundException("QrCode", cmd.PublicToken);

        if (qr.Status == QrCodeStatus.Disabled)
            throw new ConflictException("Payment cannot be initiated because this QR code has been temporarily disabled. Please contact the property manager.");

        if (qr.Status == QrCodeStatus.Revoked)
            throw new ConflictException("Payment cannot be initiated because this QR code is permanently revoked. Please contact the property manager.");

        if (qr.Meter.Status != MeterStatus.Active)
            throw new ConflictException($"Meter '{qr.Meter.MaskedIdentifier}' is not active.");

        var meter = qr.Meter;
        var property = meter.CurrentApartment?.Building?.Property;

        if (!qr.PaymentProviderConfig.IsActive)
            throw new ConflictException("Payment cannot be initiated because the payment configuration for this meter has been deactivated. Please contact the property manager.");

        // Prevent cross-property / wrong-property destination routing
        if (qr.PaymentProviderConfig.PropertyId.HasValue && (property == null || qr.PaymentProviderConfig.PropertyId != property.Id))
            throw new ConflictException("The payment configuration does not match the property assigned to this meter. Please contact the property manager.");

        // Check tariff base charge & calculate units to validate minimum payment
        var apt = meter.CurrentApartment;
        var tariff = meter.Tariff
            ?? (apt != null
                ? await db.WaterTariffs.FirstOrDefaultAsync(
                    t => t.ApartmentId == apt.Id && t.IsActive && (t.EffectiveTo == null || t.EffectiveTo > DateTime.UtcNow), ct)
                : null)
            ?? property?.Tariffs.FirstOrDefault(t => t.ApartmentId == null && t.IsActive && (t.EffectiveTo == null || t.EffectiveTo > DateTime.UtcNow))
            ?? await db.WaterTariffs.FirstOrDefaultAsync(t => t.PropertyId == null && t.ApartmentId == null && t.IsActive && (t.EffectiveTo == null || t.EffectiveTo > DateTime.UtcNow), ct);

        if (tariff != null)
        {
            if (tariff.BaseCharge > 0 && cmd.Amount < tariff.BaseCharge)
                throw new ValidationException($"Payment amount KES {cmd.Amount:F2} is insufficient to cover base standing charge of KES {tariff.BaseCharge:F2}.");

            var calc = _tariffCalculator.CalculateUnits(tariff, cmd.Amount);
            if (calc.UnitsCalculated <= 0)
                throw new ValidationException("Payment amount is insufficient to purchase any water units.");
        }

        var checkoutId = _paymentGateway != null
            ? await _paymentGateway.InitiatePushAsync(PaymentChannel.ScanToPay, cmd.CustomerPhone, cmd.Amount, meter.MeterNumber, ct)
            : $"ws_CO_{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid():N}"[..32];

        var attempt = PaymentAttempt.Initiate(
            qr.MeterId,
            qr.PaymentProviderConfigId,
            PaymentChannel.ScanToPay,
            cmd.CustomerPhone,
            cmd.Amount,
            qr.Id);

        attempt.SetProviderCheckoutId(checkoutId);
        db.PaymentAttempts.Add(attempt);
        await db.SaveChangesAsync(ct);

        return new PaymentInitiationDto(attempt.Id, checkoutId, attempt.Status, attempt.ExpiresAt);
    }
}

public class InitiateDirectPaymentHandler(
    IApplicationDbContext db,
    IPaymentGatewayService? paymentGateway = null)
    : IRequestHandler<InitiateDirectPaymentCommand, PaymentInitiationDto>
{
    private readonly IPaymentGatewayService? _paymentGateway = paymentGateway;

    public async Task<PaymentInitiationDto> Handle(InitiateDirectPaymentCommand cmd, CancellationToken ct)
    {
        var meter = await db.Meters
            .Include(m => m.CurrentApartment).ThenInclude(a => a != null ? a.Building : null)
            .FirstOrDefaultAsync(m => m.Id == cmd.MeterId, ct)
            ?? throw new NotFoundException(nameof(Meter), cmd.MeterId);

        if (meter.Status != MeterStatus.Active)
            throw new ConflictException($"Meter '{meter.MaskedIdentifier}' is not active.");

        var config = await db.PaymentProviderConfigs
            .FirstOrDefaultAsync(p => p.Id == cmd.PaymentProviderConfigId && p.IsActive, ct)
            ?? throw new NotFoundException(nameof(PaymentProviderConfig), cmd.PaymentProviderConfigId);

        var propertyId = meter.CurrentApartment?.Building?.PropertyId;
        if (config.PropertyId.HasValue && propertyId.HasValue && config.PropertyId.Value != propertyId.Value)
            throw new ConflictException("The selected payment provider is not authorized for this meter's property.");

        var checkoutId = _paymentGateway != null
            ? await _paymentGateway.InitiatePushAsync(cmd.Channel, cmd.CustomerPhone, cmd.Amount, meter.MeterNumber, ct)
            : $"ws_CO_{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid():N}"[..32];

        var attempt = PaymentAttempt.Initiate(
            cmd.MeterId,
            cmd.PaymentProviderConfigId,
            cmd.Channel,
            cmd.CustomerPhone,
            cmd.Amount);

        attempt.SetProviderCheckoutId(checkoutId);
        db.PaymentAttempts.Add(attempt);
        await db.SaveChangesAsync(ct);

        return new PaymentInitiationDto(attempt.Id, checkoutId, attempt.Status, attempt.ExpiresAt);
    }
}

public class ConfirmPaymentHandler(
    IApplicationDbContext db,
    IPaymentFulfillmentService fulfillment)
    : IRequestHandler<ConfirmPaymentCommand, Unit>
{
    public async Task<Unit> Handle(ConfirmPaymentCommand cmd, CancellationToken ct)
    {
        // Match on ProviderCheckoutId
        var attempt = await db.PaymentAttempts
            .Include(a => a.Meter)
            .FirstOrDefaultAsync(a => a.ProviderCheckoutId == cmd.ProviderCheckoutId, ct)
            ?? throw new NotFoundException(nameof(PaymentAttempt), cmd.ProviderCheckoutId);

        if (attempt.IsTerminal && attempt.Status == PaymentAttemptStatus.Confirmed)
        {
            // Already confirmed — run fulfillment idempotently in case of retry
            await fulfillment.ProcessConfirmedPaymentAsync(attempt, cmd.ProviderRef, cmd.AmountConfirmed, cmd.PaidAt, ct);
            return Unit.Value;
        }

        if (!cmd.Succeeded)
        {
            attempt.Fail(cmd.FailureReason ?? "Provider declined.");
            await db.SaveChangesAsync(ct);
            return Unit.Value;
        }

        await fulfillment.ProcessConfirmedPaymentAsync(attempt, cmd.ProviderRef, cmd.AmountConfirmed, cmd.PaidAt, ct);
        return Unit.Value;
    }
}

public class ProcessPaybillPaymentHandler(
    IApplicationDbContext db,
    IPaymentFulfillmentService fulfillment)
    : IRequestHandler<ProcessPaybillPaymentCommand, PaymentAttemptDto>
{
    public async Task<PaymentAttemptDto> Handle(ProcessPaybillPaymentCommand cmd, CancellationToken ct)
    {
        var rawRef = (cmd.MeterNumber ?? string.Empty).Trim();
        var cleanMeterRef = rawRef.StartsWith("H2O-", StringComparison.OrdinalIgnoreCase)
            ? rawRef[4..].Trim()
            : rawRef.StartsWith("WATER-", StringComparison.OrdinalIgnoreCase)
                ? rawRef[6..].Trim()
                : rawRef;
        var cleanMeterUpper = cleanMeterRef.Replace(" ", string.Empty).ToUpperInvariant();

        var meter = await db.Meters
            .Include(m => m.CurrentApartment).ThenInclude(a => a != null ? a.Building : null)
                .ThenInclude(b => b != null ? b.Property : null)
            .FirstOrDefaultAsync(m => !m.IsDeleted && (m.MeterNumber.ToUpper() == cleanMeterUpper || m.MeterNumber.ToUpper() == cleanMeterRef.ToUpper()), ct);

        if (meter == null)
        {
            var unitMatch = await RentAllocationHelper.ResolveUnitByReferenceAsync(db, null, cleanMeterRef, null, ct);
            if (unitMatch != null)
            {
                meter = await db.Meters
                    .Include(m => m.CurrentApartment).ThenInclude(a => a != null ? a.Building : null)
                        .ThenInclude(b => b != null ? b.Property : null)
                    .Where(m => m.CurrentApartmentId == unitMatch.Id && m.Status == MeterStatus.Active && !m.IsDeleted)
                    .FirstOrDefaultAsync(ct);
            }
        }

        if (meter == null)
            throw new NotFoundException("Meter", cleanMeterRef);

        if (meter.Status != MeterStatus.Active)
            throw new ConflictException($"Meter '{meter.MeterNumber}' is not active.");

        var propertyId = meter.CurrentApartment?.Building?.PropertyId;

        // Resolve active PaymentProviderConfigs matching BusinessShortCode
        var configs = await db.PaymentProviderConfigs
            .Where(p => p.BusinessShortCode == cmd.BusinessShortCode && p.IsActive)
            .ToListAsync(ct);

        PaymentProviderConfig? matchingConfig = configs.FirstOrDefault(c => c.PropertyId == propertyId)
            ?? configs.FirstOrDefault(c => c.PropertyId == null);

        if (matchingConfig == null)
        {
            // Check if incoming shortcode is the designated SpaceKC PayBill for water top-ups on this property or globally
            var spaceKcPaybill = (await db.SystemSettings.AsNoTracking()
                .FirstOrDefaultAsync(s => s.Key == "SpaceKcPaybillShortCode", ct))?.Value;
            string? expectedWaterShortcode = spaceKcPaybill;
            if (propertyId.HasValue)
            {
                var propSetting = await db.PropertyPaymentSettings.AsNoTracking()
                    .FirstOrDefaultAsync(s => s.PropertyId == propertyId.Value && !s.IsDeleted, ct);
                expectedWaterShortcode = propSetting?.SpaceKcPaybillNumber ?? spaceKcPaybill;
            }

            if ((!string.IsNullOrWhiteSpace(expectedWaterShortcode) &&
                 expectedWaterShortcode.Equals(cmd.BusinessShortCode, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(spaceKcPaybill) &&
                 spaceKcPaybill.Equals(cmd.BusinessShortCode, StringComparison.OrdinalIgnoreCase)))
            {
                matchingConfig = PaymentProviderConfig.Create(
                    PaymentProviderType.MpesaPaybill,
                    cmd.BusinessShortCode,
                    $"SpaceKC Water PayBill {cmd.BusinessShortCode}",
                    EnvironmentType.Production,
                    propertyId: null);
                db.PaymentProviderConfigs.Add(matchingConfig);
                await db.SaveChangesAsync(ct);
            }
        }

        if (matchingConfig == null)
        {
            if (configs.Count == 0)
                throw new NotFoundException(nameof(PaymentProviderConfig), cmd.BusinessShortCode);
            throw new ConflictException($"Paybill shortcode '{cmd.BusinessShortCode}' is not authorized for the property of meter '{cmd.MeterNumber}'.");
        }

        // Idempotency: if payment already exists with this ProviderRef
        var existingPayment = await db.Payments
            .Include(p => p.PaymentAttempt).ThenInclude(a => a.Meter)
            .Include(p => p.WaterPurchase).ThenInclude(wp => wp != null ? wp.WaterToken : null)
            .FirstOrDefaultAsync(p => p.ProviderRef == cmd.ProviderRef, ct);

        if (existingPayment != null)
        {
            return PaymentDtoMapper.MapToDto(existingPayment.PaymentAttempt);
        }

        // Create PaymentAttempt
        var attempt = PaymentAttempt.Initiate(
            meter.Id,
            matchingConfig.Id,
            cmd.Channel,
            cmd.CustomerPhone,
            cmd.Amount);

        attempt.SetProviderCheckoutId(cmd.ProviderRef);
        db.PaymentAttempts.Add(attempt);
        await db.SaveChangesAsync(ct);

        // Process confirmed payment through the unified fulfillment workflow
        await fulfillment.ProcessConfirmedPaymentAsync(attempt, cmd.ProviderRef, cmd.Amount, cmd.PaidAt, ct);

        // Reload attempt with related payment/purchase/token
        var loadedAttempt = await db.PaymentAttempts
            .Include(a => a.Meter)
            .Include(a => a.Payment).ThenInclude(p => p != null ? p.WaterPurchase : null)
                .ThenInclude(wp => wp != null ? wp.WaterToken : null)
            .FirstAsync(a => a.Id == attempt.Id, ct);

        return PaymentDtoMapper.MapToDto(loadedAttempt);
    }
}

public class ProcessC2BPaybillPaymentHandler(
    IApplicationDbContext db,
    IPaymentFulfillmentService fulfillment,
    ISmsGatewayService smsGateway)
    : IRequestHandler<ProcessC2BPaybillPaymentCommand, C2BPaybillRouteResultDto>
{
    public async Task<C2BPaybillRouteResultDto> Handle(ProcessC2BPaybillPaymentCommand cmd, CancellationToken ct)
    {
        var paybillHandler = new ProcessPaybillPaymentHandler(db, fulfillment);
        var shortCode = cmd.BusinessShortCode.Trim();
        var billRef = cmd.BillRefNumber.Trim();

        // 1) Explicit MeterNumber or explicit H2O-/WATER- unit water top-up -> Water PayBill flow
        var isExplicitWaterPrefix = billRef.StartsWith("H2O-", StringComparison.OrdinalIgnoreCase) ||
                                    billRef.StartsWith("WATER-", StringComparison.OrdinalIgnoreCase);
        var strippedRef = billRef.StartsWith("WATER-", StringComparison.OrdinalIgnoreCase)
            ? billRef[6..].Trim()
            : billRef;

        var strippedCompact = strippedRef.Replace(" ", string.Empty).ToUpperInvariant();
        var directMeter = await db.Meters.AsNoTracking()
            .FirstOrDefaultAsync(m => !m.IsDeleted && m.Status == MeterStatus.Active && (m.MeterNumber.ToUpper() == strippedRef.ToUpper() || m.MeterNumber.ToUpper() == strippedCompact), ct);

        if (directMeter != null || isExplicitWaterPrefix)
        {
            var waterRes = await paybillHandler.Handle(new ProcessPaybillPaymentCommand(
                shortCode,
                strippedRef,
                cmd.ProviderRef,
                cmd.Amount,
                cmd.CustomerPhone,
                cmd.PaidAt,
                cmd.Channel), ct);

            return new C2BPaybillRouteResultDto(
                "Water",
                waterRes.MeterNumber,
                cmd.ProviderRef,
                cmd.Amount,
                waterRes.WaterToken,
                waterRes.UnitsIssued,
                null);
        }

        // 2) Match property settings for Option 1 (Own PayBill) or Option 2 (SpaceKC PayBill)
        var settings = await db.PropertyPaymentSettings.AsNoTracking()
            .Where(s => !s.IsDeleted)
            .ToListAsync(ct);

        var spaceKcDefault = (await db.SystemSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "SpaceKcPaybillShortCode", ct))?.Value
            ?? PropertyPaymentSetting.DefaultSpaceKcPaybill;

        // Find matching properties whose configured PayBill/SpaceKC PayBill matches incoming shortcode
        var candidateSettings = settings.Where(s =>
            (s.RentCollectionOption == PaymentCollectionOption.Option1OwnPaybillOrTill &&
             !string.IsNullOrWhiteSpace(s.OwnShortCode) &&
             s.OwnShortCode.Equals(shortCode, StringComparison.OrdinalIgnoreCase)) ||
            (s.SpaceKcPaybillNumber.Equals(shortCode, StringComparison.OrdinalIgnoreCase))).ToList();

        Apartment? matchedUnit = null;
        PropertyPaymentSetting? matchedSetting = null;

        foreach (var setting in candidateSettings)
        {
            var unit = await RentAllocationHelper.ResolveUnitByReferenceAsync(
                db, setting.PropertyId, billRef, setting.OwnAccountReferencePrefix, ct);
            if (unit != null)
            {
                matchedUnit = unit;
                matchedSetting = setting;
                break;
            }
        }

        // Fallback when SpaceKC default PayBill receives a PropertyCode-UnitNumber even before PropertyPaymentSetting is customized
        if (matchedUnit == null && shortCode.Equals(spaceKcDefault, StringComparison.OrdinalIgnoreCase))
        {
            matchedUnit = await RentAllocationHelper.ResolveUnitByReferenceAsync(db, null, billRef, null, ct);
            if (matchedUnit != null)
            {
                var propId = matchedUnit.PropertyId ?? matchedUnit.Building.PropertyId;
                matchedSetting = settings.FirstOrDefault(s => s.PropertyId == propId);
            }
        }

        if (matchedUnit != null)
        {
            var activeTenancy = matchedUnit.Tenancies.FirstOrDefault(t => t.Status == TenancyStatus.Active);
            var isOption1Direct = matchedSetting?.RentCollectionOption == PaymentCollectionOption.Option1OwnPaybillOrTill &&
                                  string.Equals(matchedSetting.OwnShortCode, shortCode, StringComparison.OrdinalIgnoreCase);
            var isOption2Rent = (matchedSetting == null || matchedSetting.RentCollectionOption == PaymentCollectionOption.Option2SpaceKcPaybill) &&
                                shortCode.Equals(matchedSetting?.SpaceKcPaybillNumber ?? spaceKcDefault, StringComparison.OrdinalIgnoreCase);

            if (activeTenancy != null && (isOption1Direct || isOption2Rent))
            {
                // Idempotency on RentPayment TransactionReference
                var existingRent = await db.RentPayments.AsNoTracking()
                    .FirstOrDefaultAsync(p => p.TransactionReference == cmd.ProviderRef && p.PaymentStatus != RentPaymentStatus.Reversed, ct);
                if (existingRent != null)
                {
                    return new C2BPaybillRouteResultDto(
                        "Rent",
                        matchedUnit.UnitNumber,
                        existingRent.ReceiptNumber ?? cmd.ProviderRef,
                        existingRent.Amount,
                        null,
                        null,
                        existingRent.Id);
                }

                var rentPayment = await RentAllocationHelper.RecordMatchedPaymentAsync(
                    db,
                    activeTenancy,
                    cmd.Amount,
                    RentPaymentMethod.Mpesa,
                    cmd.PaidAt,
                    cmd.ProviderRef,
                    cmd.CustomerPhone,
                    cmd.PayerName ?? activeTenancy.Tenant?.FullName,
                    isOption2Rent ? $"Matched via SpaceKC PayBill {shortCode} (Unit {matchedUnit.UnitNumber})" : $"Matched via Direct PayBill {shortCode}",
                    "System-C2B",
                    smsGateway,
                    ct);

                return new C2BPaybillRouteResultDto(
                    "Rent",
                    matchedUnit.UnitNumber,
                    rentPayment.ReceiptNumber ?? cmd.ProviderRef,
                    cmd.Amount,
                    null,
                    null,
                    rentPayment.Id);
            }

            // Otherwise if unit has an active water meter and payment arrived on SpaceKC PayBill, vend water
            var unitMeter = await db.Meters.AsNoTracking()
                .FirstOrDefaultAsync(m => m.CurrentApartmentId == matchedUnit.Id && m.Status == MeterStatus.Active && !m.IsDeleted, ct);
            if (unitMeter != null && shortCode.Equals(matchedSetting?.SpaceKcPaybillNumber ?? spaceKcDefault, StringComparison.OrdinalIgnoreCase))
            {
                var waterRes = await paybillHandler.Handle(new ProcessPaybillPaymentCommand(
                    shortCode,
                    unitMeter.MeterNumber,
                    cmd.ProviderRef,
                    cmd.Amount,
                    cmd.CustomerPhone,
                    cmd.PaidAt,
                    cmd.Channel), ct);

                return new C2BPaybillRouteResultDto(
                    "Water",
                    unitMeter.MeterNumber,
                    cmd.ProviderRef,
                    cmd.Amount,
                    waterRes.WaterToken,
                    waterRes.UnitsIssued,
                    null);
            }
        }

        // Default fallback preserves legacy error behavior
        var fallback = await paybillHandler.Handle(new ProcessPaybillPaymentCommand(
            shortCode,
            billRef,
            cmd.ProviderRef,
            cmd.Amount,
            cmd.CustomerPhone,
            cmd.PaidAt,
            cmd.Channel), ct);

        return new C2BPaybillRouteResultDto(
            "Water",
            fallback.MeterNumber,
            cmd.ProviderRef,
            cmd.Amount,
            fallback.WaterToken,
            fallback.UnitsIssued,
            null);
    }
}

/// <summary>
/// Resolves Safaricom Daraja Production C2B MSISDN values (plain, masked, or SHA-256 hashed)
/// back to a valid 2547XXXXXXXX SMS destination so water tokens always reach the payer or unit tenant.
/// </summary>
public static class C2BPhoneResolver
{
    public static async Task<string> ResolveRecipientPhoneAsync(
        IApplicationDbContext db,
        string? rawMsisdn,
        string billRefOrMeterNumber,
        CancellationToken ct = default)
    {
        var raw = (rawMsisdn ?? string.Empty).Trim();
        var isHexHash = raw.Length == 64 && raw.All(c => Uri.IsHexDigit(c));
        var isMasked = raw.Contains('*');

        if (!string.IsNullOrWhiteSpace(raw) && !isHexHash && !isMasked)
        {
            var digits = new string(raw.Where(char.IsDigit).ToArray());
            if ((digits.StartsWith("254") && digits.Length == 12) ||
                (digits.StartsWith("0") && digits.Length == 10 && (digits[1] == '7' || digits[1] == '1')) ||
                ((digits.StartsWith("7") || digits.StartsWith("1")) && digits.Length == 9))
            {
                return PhoneNormalizer.NormalizeDigits(raw);
            }
        }

        // Gather known active MajiLedger numbers to match Safaricom SHA-256 hashes or masked numbers
        var candidateRaw = new List<string>();
        candidateRaw.AddRange(await db.Tenants.AsNoTracking().Where(t => !t.IsDeleted && t.PhoneNumber != null).Select(t => t.PhoneNumber!).ToListAsync(ct));
        candidateRaw.AddRange(await db.Persons.AsNoTracking().Where(p => p.IsActive).Select(p => p.PhoneNumber).ToListAsync(ct));
        candidateRaw.AddRange(await db.Owners.AsNoTracking().Where(o => o.IsActive).Select(o => o.PhoneNumber).ToListAsync(ct));
        candidateRaw.AddRange(await db.ApplicationUsers.AsNoTracking().Where(u => u.IsActive && u.PhoneNumber != null).Select(u => u.PhoneNumber!).ToListAsync(ct));
        candidateRaw.AddRange(await db.PaymentAttempts.AsNoTracking().Where(a => !string.IsNullOrEmpty(a.CustomerPhone)).Select(a => a.CustomerPhone).Distinct().ToListAsync(ct));
        candidateRaw.AddRange(await db.SmsDeliveryRecords.AsNoTracking().Where(s => !string.IsNullOrEmpty(s.RecipientPhone)).Select(s => s.RecipientPhone).Distinct().ToListAsync(ct));

        var normalizedSet = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in candidateRaw)
        {
            try { normalizedSet.Add(PhoneNormalizer.NormalizeDigits(p)); }
            catch { }
        }

        if (isHexHash)
        {
            var targetHash = raw.ToLowerInvariant();
            foreach (var digits254 in normalizedSet)
            {
                if (Sha256Hex(digits254) == targetHash ||
                    Sha256Hex("+" + digits254) == targetHash ||
                    (digits254.StartsWith("254") && Sha256Hex("0" + digits254[3..]) == targetHash))
                {
                    return digits254;
                }
            }
        }

        if (isMasked)
        {
            var starParts = raw.Split('*', StringSplitOptions.RemoveEmptyEntries);
            var prefixDigits = starParts.Length > 0 ? new string(starParts[0].Where(char.IsDigit).ToArray()) : string.Empty;
            var suffixDigits = starParts.Length > 1 ? new string(starParts[^1].Where(char.IsDigit).ToArray()) : string.Empty;
            foreach (var digits254 in normalizedSet)
            {
                var okPrefix = string.IsNullOrEmpty(prefixDigits) || digits254.StartsWith(prefixDigits, StringComparison.Ordinal);
                var okSuffix = string.IsNullOrEmpty(suffixDigits) || digits254.EndsWith(suffixDigits, StringComparison.Ordinal);
                if (okPrefix && okSuffix)
                    return digits254;
            }
        }

        // Unit / meter fallback: look up active tenant or primary property owner on that meter
        var cleanRef = (billRefOrMeterNumber ?? string.Empty).Trim();
        if (cleanRef.StartsWith("H2O-", StringComparison.OrdinalIgnoreCase)) cleanRef = cleanRef[4..].Trim();
        if (cleanRef.StartsWith("WATER-", StringComparison.OrdinalIgnoreCase)) cleanRef = cleanRef[6..].Trim();
        var cleanUpper = cleanRef.Replace(" ", string.Empty).ToUpperInvariant();

        var meter = await db.Meters.AsNoTracking()
            .Include(m => m.CurrentApartment).ThenInclude(a => a != null ? a.Building : null)
            .FirstOrDefaultAsync(m => !m.IsDeleted && (m.MeterNumber.ToUpper() == cleanUpper || m.MeterNumber.ToUpper() == cleanRef.ToUpper()), ct);

        if (meter?.CurrentApartmentId != null)
        {
            var activeTenantPhone = await db.Tenancies.AsNoTracking()
                .Where(t => t.ApartmentId == meter.CurrentApartmentId && t.Status == TenancyStatus.Active)
                .Select(t => t.Tenant.PhoneNumber)
                .FirstOrDefaultAsync(ct);

            if (!string.IsNullOrWhiteSpace(activeTenantPhone))
            {
                try { return PhoneNormalizer.NormalizeDigits(activeTenantPhone); }
                catch { }
            }

            if (meter.CurrentApartment?.Building?.PropertyId is Guid pid)
            {
                var ownerPhone = await db.PropertyOwnerships.AsNoTracking()
                    .Where(o => o.PropertyId == pid && o.Role == OwnershipRole.PrimaryOwner && o.EffectiveTo == null)
                    .Select(o => o.Owner.PhoneNumber)
                    .FirstOrDefaultAsync(ct);

                if (!string.IsNullOrWhiteSpace(ownerPhone))
                {
                    try { return PhoneNormalizer.NormalizeDigits(ownerPhone); }
                    catch { }
                }
            }
        }

        return string.Empty;
    }

    private static string Sha256Hex(string input) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();
}

// ── Mapper helper ─────────────────────────────────────────────────────────────

file static class PaymentDtoMapper
{
    internal static PaymentAttemptDto MapToDto(PaymentAttempt a) =>
        new(a.Id,
            a.MeterId,
            a.Meter?.MeterNumber ?? "",
            a.Channel,
            a.CustomerPhone,
            a.RequestedAmount,
            a.Status,
            a.ProviderCheckoutId,
            a.FailureReason,
            a.InitiatedAt,
            a.ExpiresAt,
            a.CompletedAt,
            a.Payment?.WaterPurchase?.WaterToken?.StsToken,
            a.Payment?.WaterPurchase?.UnitsCalculated);
}
