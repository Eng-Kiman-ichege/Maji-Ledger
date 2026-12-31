using System.Diagnostics;
using System.Text.Json;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MajiLedger.Application.Services;

public class PaymentFulfillmentService(
    IApplicationDbContext db,
    ITariffCalculatorService tariffCalculator,
    IStsTokenService stsTokenService,
    ISmsGatewayService smsGateway,
    ILogger<PaymentFulfillmentService>? logger = null) : IPaymentFulfillmentService
{
    public async Task<WaterPurchase> ProcessConfirmedPaymentAsync(
        PaymentAttempt attempt,
        string providerRef,
        decimal amountConfirmed,
        DateTime paidAt,
        CancellationToken ct = default)
    {
        var totalSw = Stopwatch.StartNew();
        // 1. Idempotency Check: Does a payment with this ProviderRef or PaymentAttemptId already exist?
        var existingPayment = await db.Payments
            .Include(p => p.WaterPurchase)
                .ThenInclude(wp => wp != null ? wp.WaterToken : null)
            .FirstOrDefaultAsync(p => p.ProviderRef == providerRef || p.PaymentAttemptId == attempt.Id, ct);

        if (existingPayment?.WaterPurchase?.WaterToken != null)
        {
            if (attempt.Status != PaymentAttemptStatus.Confirmed)
            {
                attempt.Confirm();
                await db.SaveChangesAsync(ct);
            }
            return existingPayment.WaterPurchase;
        }

        // 2. Confirm the Payment Attempt if not already confirmed
        if (attempt.Status != PaymentAttemptStatus.Confirmed)
        {
            attempt.Confirm();
        }

        // 3. Create or attach Payment
        Payment payment;
        if (existingPayment != null)
        {
            payment = existingPayment;
        }
        else
        {
            payment = Payment.Confirm(attempt.Id, providerRef, amountConfirmed, paidAt);
            db.Payments.Add(payment);
            await db.SaveChangesAsync(ct);
        }

        // 4. Resolve Meter and Active Tariff Schedule
        var meter = await db.Meters
            .Include(m => m.Tariff).ThenInclude(t => t != null ? t.Tiers : null)
            .Include(m => m.CurrentApartment).ThenInclude(a => a != null ? a.Building : null)
                .ThenInclude(b => b != null ? b.Property : null)
                    .ThenInclude(p => p != null ? p.Tariffs : null)
            .FirstOrDefaultAsync(m => m.Id == attempt.MeterId, ct)
            ?? throw new NotFoundException(nameof(Meter), attempt.MeterId);

        // Lookup priority: meter override -> apartment active tariff -> property active tariff -> global active tariff
        WaterTariff? tariff = meter.Tariff;
        if ((tariff == null || !tariff.IsActive) && meter.CurrentApartmentId.HasValue)
        {
            tariff = meter.CurrentApartment?.Building?.Property?.Tariffs
                .FirstOrDefault(t => t.ApartmentId == meter.CurrentApartmentId.Value && t.IsActive && (t.EffectiveTo == null || t.EffectiveTo > DateTime.UtcNow));
        }
        if (tariff == null || !tariff.IsActive)
        {
            tariff = meter.CurrentApartment?.Building?.Property?.Tariffs
                .FirstOrDefault(t => t.ApartmentId == null && t.IsActive && (t.EffectiveTo == null || t.EffectiveTo > DateTime.UtcNow))
                ?? meter.CurrentApartment?.Building?.Property?.Tariffs
                    .FirstOrDefault(t => t.IsActive && (t.EffectiveTo == null || t.EffectiveTo > DateTime.UtcNow));
        }
        if (tariff == null || !tariff.IsActive)
        {
            tariff = await db.WaterTariffs
                .Include(t => t.Tiers)
                .FirstOrDefaultAsync(t => t.PropertyId == null && t.IsActive && (t.EffectiveTo == null || t.EffectiveTo > DateTime.UtcNow), ct);
        }

        decimal amountApplied = amountConfirmed;
        decimal unitsCalculated = 0;
        Guid? tariffId = null;

        if (tariff != null)
        {
            tariffId = tariff.Id;
            var calc = tariffCalculator.CalculateUnits(tariff, amountConfirmed);
            amountApplied = calc.NetAmountApplied;
            unitsCalculated = calc.UnitsCalculated;
        }
        else
        {
            // Default rate fallback (1 m³ per 100 KES) if no tariff schedule configured
            unitsCalculated = Math.Round(amountConfirmed / 100m, 4);
        }

        // 5. Create or load WaterPurchase
        var purchase = await db.WaterPurchases
            .Include(wp => wp.WaterToken)
            .FirstOrDefaultAsync(wp => wp.PaymentId == payment.Id, ct);

        if (purchase == null)
        {
            purchase = WaterPurchase.Create(payment.Id, attempt.MeterId, amountApplied, unitsCalculated, tariffId);
            db.WaterPurchases.Add(purchase);
            await db.SaveChangesAsync(ct);
        }

        // 5b. Synchronize WaterTransaction for the Water Ledger (including direct/unassigned meters)
        Guid? propId = meter.CurrentApartment?.Building?.PropertyId ?? meter.CurrentApartment?.PropertyId;
        Guid? unitId = meter.CurrentApartmentId;
        Guid? tenantId = null;

        if (unitId.HasValue && unitId.Value != Guid.Empty)
        {
            tenantId = await db.Tenancies
                .AsNoTracking()
                .Where(tn => tn.ApartmentId == unitId.Value && tn.Status == TenancyStatus.Active)
                .Select(tn => (Guid?)tn.TenantId)
                .FirstOrDefaultAsync(ct);
        }

        if (!tenantId.HasValue && !string.IsNullOrWhiteSpace(attempt.CustomerPhone))
        {
            var digits = new string(attempt.CustomerPhone.Where(char.IsDigit).ToArray());
            if (digits.Length >= 9)
            {
                var suffix = digits[^9..];
                var matches = await db.Tenants
                    .AsNoTracking()
                    .Where(t => !t.IsDeleted && t.PhoneNumber.Contains(suffix))
                    .OrderBy(t => t.Id)
                    .Select(t => (Guid?)t.Id)
                    .Take(2)
                    .ToListAsync(ct);
                if (matches.Count == 1)
                    tenantId = matches[0];
            }
        }

        var wtx = await db.WaterTransactions
            .FirstOrDefaultAsync(w => w.ExternalTransactionReference == providerRef, ct);

        if (wtx == null)
        {
            var txRef = $"WTX-{paidAt:yyyyMM}-{payment.Id.ToString("N")[..8].ToUpperInvariant()}";
            if (await db.WaterTransactions.AnyAsync(w => w.TransactionReference == txRef, ct))
            {
                txRef = $"WTX-{paidAt:yyyyMM}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
            }

            wtx = WaterTransaction.Create(
                transactionReference: txRef,
                propertyId: propId,
                unitId: unitId,
                waterMeterId: meter.Id,
                amount: amountConfirmed,
                unitsPurchased: unitsCalculated,
                unitPrice: unitsCalculated > 0 ? Math.Round(amountConfirmed / unitsCalculated, 2) : amountConfirmed,
                paymentMethod: attempt.Channel == PaymentChannel.AirtelPaybill ? WaterPaymentMethod.AirtelMoney : WaterPaymentMethod.Mpesa,
                phoneNumber: attempt.CustomerPhone,
                transactionDate: paidAt,
                tenantId: tenantId,
                externalTransactionReference: providerRef,
                paymentStatus: WaterTransactionPaymentStatus.Confirmed,
                tokenStatus: purchase.WaterToken != null
                    ? (purchase.WaterToken.Status == WaterTokenStatus.Delivered
                        ? WaterTransactionTokenStatus.Delivered
                        : WaterTransactionTokenStatus.Generated)
                    : WaterTransactionTokenStatus.Pending);

            if (purchase.WaterToken != null)
            {
                wtx.SetTokenGenerated(purchase.WaterToken.StsToken);
                if (purchase.WaterToken.Status == WaterTokenStatus.Delivered)
                    wtx.SetTokenDelivered();
            }

            db.WaterTransactions.Add(wtx);
            await db.SaveChangesAsync(ct);
        }
        else
        {
            if (wtx.PaymentStatus != WaterTransactionPaymentStatus.Confirmed)
                wtx.ConfirmPayment(providerRef);
            if ((!wtx.PropertyId.HasValue && propId.HasValue) ||
                (!wtx.UnitId.HasValue && unitId.HasValue) ||
                (!wtx.TenantId.HasValue && tenantId.HasValue))
            {
                wtx.AssignLocation(propId, unitId, tenantId);
            }
            if (purchase.WaterToken != null)
            {
                wtx.SetTokenGenerated(purchase.WaterToken.StsToken);
                if (purchase.WaterToken.Status == WaterTokenStatus.Delivered)
                    wtx.SetTokenDelivered();
            }
            await db.SaveChangesAsync(ct);
        }

        // 5c. Record Water Commission Split (SpaceKC cut vs Landlord net share)
        if (propId.HasValue && propId.Value != Guid.Empty &&
            !await db.WaterCommissionEntries.AnyAsync(c => c.WaterPurchaseId == purchase.Id, ct))
        {
            var paySetting = await db.PropertyPaymentSettings
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.PropertyId == propId.Value, ct);

            var propAccountId = paySetting?.AccountId ?? meter.CurrentApartment?.Building?.Property?.AccountId;
            var commModel = paySetting?.WaterCommissionModel ?? WaterCommissionModel.Percentage;
            var commRate = paySetting?.WaterCommissionRateValue ?? 10m;
            var agreementRef = paySetting?.MeterAgreementReference;
            var unitLabel = meter.CurrentApartment?.UnitNumber ?? meter.MeterNumber;

            var commEntry = WaterCommissionEntry.CalculateAndCreate(
                propId.Value,
                propAccountId,
                purchase.Id,
                wtx.Id,
                unitId,
                unitLabel,
                providerRef,
                amountConfirmed,
                commModel,
                commRate,
                agreementRef,
                paidAt);

            db.WaterCommissionEntries.Add(commEntry);
            await db.SaveChangesAsync(ct);
        }

        // 6. STS Token Generation
        // Do not blindly retry token generation if a token was already issued for this purchase!
        if (purchase.WaterToken != null)
        {
            return purchase;
        }

        var requestPayload = JsonSerializer.Serialize(new
        {
            meterNumber = meter.MeterNumber,
            units = unitsCalculated,
            amount = amountConfirmed,
            currency = payment.Currency,
            purchaseId = purchase.Id,
            timestamp = DateTime.UtcNow
        });

        try
        {
            var stsSw = Stopwatch.StartNew();
            var stsToken = await stsTokenService.GenerateTokenAsync(meter.MeterNumber, unitsCalculated, ct);
            stsSw.Stop();
            var stsResponsePayload = JsonSerializer.Serialize(new
            {
                token = stsToken,
                issuedAt = DateTime.UtcNow,
                status = "SUCCESS"
            });

            var stsRequestRef = $"STS-{purchase.Id:N}"[..16].ToUpperInvariant();
            var waterToken = WaterToken.Issue(purchase.Id, stsToken, stsRequestRef);
            db.WaterTokens.Add(waterToken);

            db.TokenGenerationAttempts.Add(TokenGenerationAttempt.RecordSuccess(
                purchase.Id, 1, requestPayload, stsResponsePayload));

            purchase.MarkTokenIssued();
            wtx?.SetTokenGenerated(stsToken);

            // 7. SMS Delivery
            if (!string.IsNullOrWhiteSpace(attempt.CustomerPhone))
            {
                var message = $"MajiLedger: Token for meter {meter.MeterNumber} is {stsToken}. Units: {unitsCalculated:F2} m3. Paid: KES {amountConfirmed:F2}.";
                var smsRecord = SmsDeliveryRecord.Queue(waterToken.Id, attempt.CustomerPhone, message);
                db.SmsDeliveryRecords.Add(smsRecord);
                await db.SaveChangesAsync(ct);

                var smsSw = Stopwatch.StartNew();
                try
                {
                    var gatewayRef = await smsGateway.SendSmsAsync(attempt.CustomerPhone, message, ct);
                    smsSw.Stop();
                    smsRecord.MarkSent(gatewayRef);
                    smsRecord.MarkDelivered();
                    waterToken.MarkDelivered();
                    wtx?.SetTokenDelivered();
                    await db.SaveChangesAsync(ct);

                    totalSw.Stop();
                    logger?.LogInformation(
                        "Payment fulfillment complete: Meter={Meter}, Ref={Ref}, StsMs={StsMs}, SmsMs={SmsMs}, TotalMs={TotalMs}",
                        meter.MeterNumber, providerRef, stsSw.ElapsedMilliseconds, smsSw.ElapsedMilliseconds, totalSw.ElapsedMilliseconds);
                }
                catch (Exception ex)
                {
                    smsSw.Stop();
                    logger?.LogWarning(ex,
                        "SMS delivery failed after token issuance: Meter={Meter}, Ref={Ref}, StsMs={StsMs}, SmsMs={SmsMs}",
                        meter.MeterNumber, providerRef, stsSw.ElapsedMilliseconds, smsSw.ElapsedMilliseconds);
                    // SMS delivery failed, but token issuance remains confirmed and valid
                    smsRecord.MarkFailed();
                    waterToken.MarkDeliveryFailed();
                    await db.SaveChangesAsync(ct);
                }
            }
            else
            {
                await db.SaveChangesAsync(ct);
                totalSw.Stop();
                logger?.LogInformation(
                    "Payment fulfillment complete (no phone for SMS): Meter={Meter}, Ref={Ref}, StsMs={StsMs}, TotalMs={TotalMs}",
                    meter.MeterNumber, providerRef, stsSw.ElapsedMilliseconds, totalSw.ElapsedMilliseconds);
            }
        }
        catch (Exception ex)
        {
            // STS failed: keep confirmed payment safe, record failure attempt, place transaction in recoverable TokenFailed state
            db.TokenGenerationAttempts.Add(TokenGenerationAttempt.RecordFailure(
                purchase.Id, 1, requestPayload, null, ex.Message));
            purchase.MarkTokenFailed();
            wtx?.FailToken(ex.Message);
            await db.SaveChangesAsync(ct);
        }

        return purchase;
    }
}
