using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.Tokens;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record WaterTokenDto(
    Guid Id,
    Guid WaterPurchaseId,
    string StsToken,
    WaterTokenStatus Status,
    decimal UnitsCalculated,
    DateTime IssuedAt,
    string RecipientPhone,
    bool SmsSent);

public record TokenPurchaseHistoryDto(
    Guid PurchaseId,
    Guid PaymentId,
    decimal AmountPaid,
    decimal UnitsIssued,
    string? StsToken,
    WaterTokenStatus? TokenStatus,
    DateTime PaidAt);

public record GeneratedTokenLogDto(
    Guid Id,
    string Reference,
    string TokenValue,
    string TokenKind,
    string VendingMode,
    Guid? MeterId,
    string MeterNumber,
    Guid? PropertyId,
    string? PropertyName,
    string? BuildingName,
    Guid? ApartmentId,
    string? UnitNumber,
    string? CustomerName,
    string? PhoneNumber,
    decimal Amount,
    decimal UnitsCalculated,
    decimal? UnitRateApplied,
    string? TariffLabel,
    decimal? ServiceCharge,
    string Status,
    string? FailureReason,
    string? IssuedBy,
    DateTime IssuedAt);

// ── Queries ───────────────────────────────────────────────────────────────────

public record GetTokenQuery(Guid WaterTokenId) : IRequest<WaterTokenDto>;

public record GetTokenByPurchaseQuery(Guid WaterPurchaseId) : IRequest<WaterTokenDto>;

public record GetMeterTokenHistoryQuery(Guid MeterId, int PageSize = 20, int Page = 1)
    : IRequest<List<TokenPurchaseHistoryDto>>;

public record GetGeneratedTokensQuery(
    string? Status = null,
    string? TokenKind = null,
    string? Search = null,
    Guid? MeterId = null) : IRequest<List<GeneratedTokenLogDto>>;

// ── Commands ──────────────────────────────────────────────────────────────────

public record RecordGeneratedStsTokenCommand(
    string MeterNumber,
    string TokenValue,
    string TokenKind,
    string VendingMode,
    decimal AmountOrQuantity,
    int VendingType = 1,
    decimal? VendingAmount = null,
    decimal? VendingQuantity = null,
    string? TariffLabel = null,
    decimal? ServiceCharge = null,
    string? IssuedBy = null) : IRequest<Guid>;

/// <summary>
/// Records a successful STS token generation. Called by the token issuance background service.
/// </summary>
public record RecordTokenIssuedCommand(
    Guid WaterPurchaseId,
    string StsToken,
    string? StsRequestRef,
    decimal UnitsCalculated,
    string StsRequestPayload,
    string StsResponsePayload,
    int AttemptNumber) : IRequest<Guid>;   // returns WaterTokenId

/// <summary>
/// Records a failed STS token generation attempt (retry-safe).
/// </summary>
public record RecordTokenAttemptFailedCommand(
    Guid WaterPurchaseId,
    int AttemptNumber,
    string StsRequestPayload,
    string FailureReason,
    string? StsResponsePayload = null) : IRequest<Unit>;

/// <summary>
/// Records an SMS delivery attempt for a water token.
/// </summary>
public record RecordSmsDeliveryCommand(
    Guid WaterTokenId,
    string RecipientPhone,
    string MessageBody,
    string GatewayProvider) : IRequest<Guid>;   // returns SmsDeliveryRecordId

/// <summary>
/// Updates an SMS delivery record with the gateway confirmation reference.
/// </summary>
public record UpdateSmsDeliveryCommand(
    Guid SmsDeliveryRecordId,
    string GatewayRef,
    bool Delivered) : IRequest<Unit>;

// ── Handlers ──────────────────────────────────────────────────────────────────

public class GetTokenHandler(IApplicationDbContext db)
    : IRequestHandler<GetTokenQuery, WaterTokenDto>
{
    public async Task<WaterTokenDto> Handle(GetTokenQuery request, CancellationToken ct)
    {
        var t = await db.WaterTokens
            .Include(x => x.WaterPurchase)
            .Include(x => x.SmsDeliveries)
            .FirstOrDefaultAsync(x => x.Id == request.WaterTokenId, ct)
            ?? throw new NotFoundException(nameof(WaterToken), request.WaterTokenId);

        return TokenDtoMapper.MapToDto(t);
    }
}

public class GetTokenByPurchaseHandler(IApplicationDbContext db)
    : IRequestHandler<GetTokenByPurchaseQuery, WaterTokenDto>
{
    public async Task<WaterTokenDto> Handle(GetTokenByPurchaseQuery request, CancellationToken ct)
    {
        var t = await db.WaterTokens
            .Include(x => x.WaterPurchase)
            .Include(x => x.SmsDeliveries)
            .FirstOrDefaultAsync(x => x.WaterPurchaseId == request.WaterPurchaseId, ct)
            ?? throw new NotFoundException(nameof(WaterToken), request.WaterPurchaseId);

        return TokenDtoMapper.MapToDto(t);
    }
}

public class GetMeterTokenHistoryHandler(IApplicationDbContext db)
    : IRequestHandler<GetMeterTokenHistoryQuery, List<TokenPurchaseHistoryDto>>
{
    public async Task<List<TokenPurchaseHistoryDto>> Handle(GetMeterTokenHistoryQuery request, CancellationToken ct)
        => await db.WaterPurchases
            .Where(wp => wp.MeterId == request.MeterId)
            .Include(wp => wp.Payment)
            .Include(wp => wp.WaterToken)
            .OrderByDescending(wp => wp.Payment.PaidAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(wp => new TokenPurchaseHistoryDto(
                wp.Id,
                wp.PaymentId,
                wp.Payment.AmountConfirmed,
                wp.UnitsCalculated,
                wp.WaterToken != null ? wp.WaterToken.StsToken : null,
                wp.WaterToken != null ? wp.WaterToken.Status : null,
                wp.Payment.PaidAt))
            .ToListAsync(ct);
}

public class RecordTokenIssuedHandler(IApplicationDbContext db)
    : IRequestHandler<RecordTokenIssuedCommand, Guid>
{
    public async Task<Guid> Handle(RecordTokenIssuedCommand cmd, CancellationToken ct)
    {
        // Idempotency: if a token already exists for this purchase, return it
        var existing = await db.WaterTokens
            .FirstOrDefaultAsync(t => t.WaterPurchaseId == cmd.WaterPurchaseId, ct);
        if (existing is not null)
            return existing.Id;

        var purchase = await db.WaterPurchases.FindAsync([cmd.WaterPurchaseId], ct)
            ?? throw new NotFoundException(nameof(WaterPurchase), cmd.WaterPurchaseId);

        // Update units calculated from STS response
        purchase.SetUnitsCalculated(cmd.UnitsCalculated);

        var token = WaterToken.Issue(cmd.WaterPurchaseId, cmd.StsToken, cmd.StsRequestRef);
        db.WaterTokens.Add(token);

        // Record the successful attempt
        db.TokenGenerationAttempts.Add(TokenGenerationAttempt.RecordSuccess(
            cmd.WaterPurchaseId, cmd.AttemptNumber, cmd.StsRequestPayload, cmd.StsResponsePayload));

        purchase.MarkTokenIssued();
        await db.SaveChangesAsync(ct);
        return token.Id;
    }
}

public class RecordTokenAttemptFailedHandler(IApplicationDbContext db)
    : IRequestHandler<RecordTokenAttemptFailedCommand, Unit>
{
    public async Task<Unit> Handle(RecordTokenAttemptFailedCommand cmd, CancellationToken ct)
    {
        db.TokenGenerationAttempts.Add(TokenGenerationAttempt.RecordFailure(
            cmd.WaterPurchaseId, cmd.AttemptNumber, cmd.StsRequestPayload,
            cmd.StsResponsePayload, cmd.FailureReason));

        // If this was the final attempt, mark the purchase as failed
        var failedCount = await db.TokenGenerationAttempts
            .CountAsync(t => t.WaterPurchaseId == cmd.WaterPurchaseId && !t.Succeeded, ct);

        if (failedCount >= 3)   // configurable in future — hardcoded for MVP
        {
            var purchase = await db.WaterPurchases.FindAsync([cmd.WaterPurchaseId], ct);
            purchase?.MarkTokenFailed();
        }

        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class RecordSmsDeliveryHandler(IApplicationDbContext db)
    : IRequestHandler<RecordSmsDeliveryCommand, Guid>
{
    public async Task<Guid> Handle(RecordSmsDeliveryCommand cmd, CancellationToken ct)
    {
        if (!await db.WaterTokens.AnyAsync(t => t.Id == cmd.WaterTokenId, ct))
            throw new NotFoundException(nameof(WaterToken), cmd.WaterTokenId);

        var record = SmsDeliveryRecord.Queue(cmd.WaterTokenId, cmd.RecipientPhone, cmd.MessageBody);
        db.SmsDeliveryRecords.Add(record);
        await db.SaveChangesAsync(ct);
        return record.Id;
    }
}

public class UpdateSmsDeliveryHandler(IApplicationDbContext db)
    : IRequestHandler<UpdateSmsDeliveryCommand, Unit>
{
    public async Task<Unit> Handle(UpdateSmsDeliveryCommand cmd, CancellationToken ct)
    {
        var record = await db.SmsDeliveryRecords.FindAsync([cmd.SmsDeliveryRecordId], ct)
            ?? throw new NotFoundException(nameof(SmsDeliveryRecord), cmd.SmsDeliveryRecordId);

        if (cmd.Delivered)
            record.MarkDelivered();
        else
            record.MarkFailed();

        if (!string.IsNullOrWhiteSpace(cmd.GatewayRef))
            record.MarkSent(cmd.GatewayRef);

        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class RecordGeneratedStsTokenHandler(IApplicationDbContext db)
    : IRequestHandler<RecordGeneratedStsTokenCommand, Guid>
{
    public async Task<Guid> Handle(RecordGeneratedStsTokenCommand cmd, CancellationToken ct)
    {
        var meterNo = cmd.MeterNumber.Trim();
        var meter = await db.Meters
            .Include(m => m.Tariff).ThenInclude(t => t != null ? t.Tiers : null)
            .Include(m => m.CurrentApartment).ThenInclude(a => a != null ? a.Building : null).ThenInclude(b => b != null ? b.Property : null)
            .FirstOrDefaultAsync(m => m.MeterNumber == meterNo, ct);

        var apt = meter?.CurrentApartment;
        var bld = apt?.Building;
        var prop = bld?.Property;

        decimal? effectiveRate = null;
        string? resolvedTariffLabel = cmd.TariffLabel;

        if (meter != null)
        {
            var activeTariffs = await db.WaterTariffs
                .Include(t => t.Tiers)
                .Where(t => t.IsActive && (t.EffectiveTo == null || t.EffectiveTo > DateTime.UtcNow))
                .AsNoTracking()
                .ToListAsync(ct);

            var tariff = meter.Tariff
                ?? (apt != null ? activeTariffs.FirstOrDefault(t => t.ApartmentId == apt.Id) : null)
                ?? (prop != null ? activeTariffs.FirstOrDefault(t => t.PropertyId == prop.Id && t.ApartmentId == null) : null)
                ?? activeTariffs.FirstOrDefault(t => t.PropertyId == null && t.ApartmentId == null);

            if (tariff != null)
            {
                effectiveRate = !tariff.IsTiered
                    ? tariff.UnitRate
                    : tariff.Tiers.OrderBy(t => t.TierOrder).FirstOrDefault()?.RatePerUnit;
                resolvedTariffLabel ??= tariff.Name;
            }
        }

        decimal units = 0m;
        decimal amount = 0m;

        if (cmd.TokenKind is "ClearCredit" or "ClearTamper")
        {
            units = 0m;
            amount = 0m;
        }
        else if (cmd.VendingType == 0)
        {
            amount = cmd.VendingAmount ?? cmd.AmountOrQuantity;
            units = cmd.VendingQuantity ?? (effectiveRate is > 0 ? Math.Round(amount / effectiveRate.Value, 4) : 0m);
        }
        else
        {
            units = cmd.VendingQuantity ?? cmd.AmountOrQuantity;
            amount = cmd.VendingAmount ?? (effectiveRate is > 0 ? Math.Round(units * effectiveRate.Value, 2) : 0m);
        }

        var now = DateTime.UtcNow;
        var reference = $"STS-{now:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

        Guid? waterTxId = null;
        if (cmd.TokenKind == "Recharge" && meter != null && amount > 0)
        {
            Guid? tenantId = null;
            if (apt != null)
            {
                tenantId = await db.Tenancies
                    .AsNoTracking()
                    .Where(tn => tn.ApartmentId == apt.Id && tn.Status == TenancyStatus.Active)
                    .Select(tn => (Guid?)tn.TenantId)
                    .FirstOrDefaultAsync(ct);
            }

            var unitPrice = effectiveRate ?? (units > 0 ? Math.Round(amount / units, 2) : amount);
            var tx = WaterTransaction.Create(
                transactionReference: reference,
                propertyId: prop?.Id,
                unitId: apt?.Id,
                waterMeterId: meter.Id,
                amount: amount,
                unitsPurchased: units,
                unitPrice: unitPrice,
                paymentMethod: WaterPaymentMethod.Other,
                phoneNumber: "Direct STS",
                transactionDate: now,
                tenantId: tenantId,
                paymentStatus: WaterTransactionPaymentStatus.Confirmed,
                tokenStatus: WaterTransactionTokenStatus.Generated,
                notes: $"Direct STS Vend ({cmd.VendingMode})");
            tx.SetTokenGenerated(cmd.TokenValue);
            db.WaterTransactions.Add(tx);
            waterTxId = tx.Id;
        }

        var log = StsTokenLog.Create(
            meterNumber: meterNo,
            tokenValue: cmd.TokenValue,
            tokenKind: cmd.TokenKind,
            vendingMode: cmd.VendingMode,
            amount: amount,
            unitsCalculated: units,
            reference: reference,
            meterId: meter?.Id,
            propertyId: prop?.Id,
            propertyName: prop?.Name,
            buildingName: bld?.Name,
            apartmentId: apt?.Id,
            unitNumber: apt?.UnitNumber,
            waterTransactionId: waterTxId,
            unitRateApplied: effectiveRate,
            tariffLabel: resolvedTariffLabel,
            serviceCharge: cmd.ServiceCharge,
            status: "Generated",
            issuedBy: cmd.IssuedBy,
            issuedAt: now);

        db.StsTokenLogs.Add(log);
        await db.SaveChangesAsync(ct);
        return log.Id;
    }
}

public class GetGeneratedTokensHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetGeneratedTokensQuery, List<GeneratedTokenLogDto>>
{
    public async Task<List<GeneratedTokenLogDto>> Handle(GetGeneratedTokensQuery request, CancellationToken ct)
    {
        var logsQuery = db.StsTokenLogs.AsNoTracking();
        var txQuery = db.WaterTransactions
            .Include(t => t.Property)
            .Include(t => t.Unit)
            .Include(t => t.WaterMeter)
            .Include(t => t.Tenant)
            .Where(t => t.PaymentStatus == WaterTransactionPaymentStatus.Confirmed)
            .AsNoTracking();

        if (currentUser.Role == "Owner")
        {
            var allowed = currentUser.AuthorizedPropertyIds;
            logsQuery = logsQuery.Where(l => l.PropertyId != null && allowed.Contains(l.PropertyId.Value));
            txQuery = txQuery.Where(t => t.PropertyId.HasValue && allowed.Contains(t.PropertyId.Value));
        }

        if (request.MeterId.HasValue)
        {
            logsQuery = logsQuery.Where(l => l.MeterId == request.MeterId.Value);
            txQuery = txQuery.Where(t => t.WaterMeterId == request.MeterId.Value);
        }

        var stsLogs = await logsQuery.ToListAsync(ct);
        var linkedTxIds = stsLogs
            .Where(l => l.WaterTransactionId.HasValue)
            .Select(l => l.WaterTransactionId!.Value)
            .ToHashSet();

        var waterTxs = await txQuery.ToListAsync(ct);

        var combined = new List<GeneratedTokenLogDto>(stsLogs.Count + waterTxs.Count);

        foreach (var l in stsLogs)
        {
            combined.Add(new GeneratedTokenLogDto(
                l.Id,
                l.Reference,
                l.TokenValue,
                l.TokenKind,
                l.VendingMode,
                l.MeterId,
                l.MeterNumber,
                l.PropertyId,
                l.PropertyName,
                l.BuildingName,
                l.ApartmentId,
                l.UnitNumber,
                l.IssuedBy ?? "Operator",
                "Direct STS",
                l.Amount,
                l.UnitsCalculated,
                l.UnitRateApplied,
                l.TariffLabel,
                l.ServiceCharge,
                l.Status,
                null,
                l.IssuedBy,
                l.IssuedAt));
        }

        foreach (var t in waterTxs)
        {
            if (linkedTxIds.Contains(t.Id))
                continue;

            combined.Add(new GeneratedTokenLogDto(
                t.Id,
                t.TransactionReference,
                t.TokenValue ?? string.Empty,
                "PaymentVend",
                t.PaymentMethod.ToString(),
                t.WaterMeterId,
                t.WaterMeter.MeterNumber,
                t.PropertyId,
                t.Property?.Name ?? "Direct / Unassigned",
                null,
                t.UnitId,
                t.Unit?.UnitNumber ?? "Unassigned Unit",
                t.Tenant?.FullName ?? "Tenant",
                t.PhoneNumber,
                t.Amount,
                t.UnitsPurchased,
                t.UnitPrice,
                null,
                null,
                t.TokenStatus.ToString(),
                t.FailureReason,
                t.Tenant?.FullName,
                t.TransactionDate));
        }

        IEnumerable<GeneratedTokenLogDto> filtered = combined.OrderByDescending(x => x.IssuedAt);

        if (!string.IsNullOrWhiteSpace(request.Status))
            filtered = filtered.Where(x => string.Equals(x.Status, request.Status.Trim(), StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(request.TokenKind))
            filtered = filtered.Where(x => string.Equals(x.TokenKind, request.TokenKind.Trim(), StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var q = request.Search.Trim();
            filtered = filtered.Where(x =>
                x.TokenValue.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.MeterNumber.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.Reference.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (x.PropertyName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (x.UnitNumber?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (x.CustomerName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (x.PhoneNumber?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return filtered.ToList();
    }
}

// ── Mapper ────────────────────────────────────────────────────────────────────

file static class TokenDtoMapper
{
    internal static WaterTokenDto MapToDto(WaterToken t) =>
        new(t.Id,
            t.WaterPurchaseId,
            t.StsToken,
            t.Status,
            t.WaterPurchase?.UnitsCalculated ?? 0,
            t.IssuedAt,
            t.SmsDeliveries.FirstOrDefault()?.RecipientPhone ?? "",
            t.SmsDeliveries.Any(s => s.Status == SmsDeliveryStatus.Delivered));
}
