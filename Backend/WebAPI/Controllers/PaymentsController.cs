using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.Payments;
using MajiLedger.Application.Features.SmsWallet;
using MajiLedger.Domain.Enums;
using MajiLedger.WebAPI.Services;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/payments")]
[Produces("application/json")]
[Authorize]
public class PaymentsController(
    ISender sender,
    IApplicationDbContext db,
    ILogger<PaymentsController> logger,
    IDarajaManagementService? darajaManagement = null,
    IPaymentWebhookQueue? webhookQueue = null) : ControllerBase
{
    /// <summary>
    /// Scan-to-Pay public landing page endpoint.
    /// Returns verified property, building, apartment, masked meter, and payment options for a QR token.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("scan/{publicToken}")]
    [ProducesResponseType(typeof(ScanToPayLandingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetScanToPayDetails(string publicToken, CancellationToken ct)
    {
        var result = await sender.Send(new GetScanToPayLandingQuery(publicToken), ct);
        return Ok(result);
    }

    /// <summary>
    /// Initiates a payment from the customer Scan-to-Pay page.
    /// Triggers STK Push / mobile payment prompt.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("initiate-qr")]
    [ProducesResponseType(typeof(PaymentInitiationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> InitiateQrPayment([FromBody] InitiateQrPaymentCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return Ok(result);
    }

    /// <summary>
    /// Polls status of a payment attempt.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("attempts/{attemptId:guid}")]
    [ProducesResponseType(typeof(PaymentAttemptDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAttempt(Guid attemptId, CancellationToken ct)
    {
        var result = await sender.Send(new GetPaymentAttemptQuery(attemptId), ct);
        return Ok(result);
    }

    /// <summary>
    /// Gets all payment attempts across the platform.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(List<PaymentAttemptDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        var result = await sender.Send(new GetAllPaymentsQuery(pageSize, page), ct);
        return Ok(result);
    }

    /// <summary>
    /// Gets payment history for a given meter.
    /// </summary>
    [HttpGet("meters/{meterId:guid}/history")]
    [ProducesResponseType(typeof(List<PaymentAttemptDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMeterHistory(Guid meterId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var result = await sender.Send(new GetPaymentHistoryQuery(meterId, page, pageSize), ct);
        return Ok(result);
    }

    /// <summary>
    /// Initiates a direct Paybill/USSD payment without QR scan.
    /// </summary>
    [HttpPost("initiate-direct")]
    [ProducesResponseType(typeof(PaymentInitiationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> InitiateDirectPayment([FromBody] InitiateDirectPaymentCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return Ok(result);
    }

    /// <summary>
    /// Reconciles an incoming Paybill or USSD confirmed payment against the registered meter hierarchy.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("paybill")]
    [HttpPost("c2b")]
    [ProducesResponseType(typeof(PaymentAttemptDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ProcessPaybill([FromBody] ProcessPaybillPaymentCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return Ok(result);
    }

    /// <summary>
    /// Webhook callback endpoint for mobile money payment confirmations (e.g., M-Pesa C2B / STK callback).
    /// </summary>
    [AllowAnonymous]
    [HttpPost("callback")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ConfirmCallback([FromBody] ConfirmPaymentCommand command, CancellationToken ct)
    {
        await sender.Send(command, ct);
        return Ok(new { status = "success", message = "Callback processed successfully." });
    }

    /// <summary>
    /// Native Safaricom M-Pesa Daraja STK Push callback webhook.
    /// Parses Body.stkCallback payload and runs idempotent water token + SMS fulfillment.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("daraja/stk-callback")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> DarajaStkCallback([FromBody] JsonElement payload, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            if (!payload.TryGetProperty("Body", out var body) || !body.TryGetProperty("stkCallback", out var stk))
            {
                logger.LogWarning("Daraja STK callback received unexpected payload: {Payload}", payload.GetRawText());
                return Ok(new { ResultCode = 0, ResultDesc = "Accepted" });
            }

            var checkoutId = stk.TryGetProperty("CheckoutRequestID", out var crProp) ? crProp.GetString() : null;
            var resultCode = stk.TryGetProperty("ResultCode", out var rcProp)
                ? (rcProp.ValueKind == JsonValueKind.Number ? rcProp.GetInt32() : int.TryParse(rcProp.GetString(), out var rc) ? rc : -1)
                : -1;
            var resultDesc = stk.TryGetProperty("ResultDesc", out var rdProp) ? rdProp.GetString() : "Daraja callback";

            if (string.IsNullOrWhiteSpace(checkoutId))
            {
                return Ok(new { ResultCode = 0, ResultDesc = "Accepted" });
            }

            // Decouple fulfillment from HTTP socket aborts so slow downstream API calls never cancel token/SMS dispatch
            using var fulfillmentCts = new CancellationTokenSource(TimeSpan.FromSeconds(50));
            var runToken = fulfillmentCts.Token;

            if (resultCode != 0)
            {
                if (await db.SmsWalletTransactions.AsNoTracking().AnyAsync(t => t.ExternalCheckoutId == checkoutId && t.Status == "Pending", runToken))
                {
                    await sender.Send(new ConfirmSmsWalletTopUpCallbackCommand(
                        CheckoutId: checkoutId,
                        ReceiptRef: $"DARAJA-FAIL-{checkoutId}",
                        AmountConfirmed: 0m,
                        Succeeded: false,
                        FailureReason: resultDesc ?? $"Daraja error code {resultCode}"), runToken);
                }
                else
                {
                    await sender.Send(new ConfirmPaymentCommand(
                        ProviderCheckoutId: checkoutId,
                        ProviderRef: $"DARAJA-FAIL-{checkoutId}",
                        AmountConfirmed: 0m,
                        PaidAt: DateTime.UtcNow,
                        Succeeded: false,
                        FailureReason: resultDesc ?? $"Daraja error code {resultCode}"), runToken);
                }

                logger.LogInformation("Daraja STK failure callback processed: CheckoutID={CheckoutId}, Code={Code}, ElapsedMs={ElapsedMs}",
                    checkoutId, resultCode, sw.ElapsedMilliseconds);
                return Ok(new DarajaAckResponse(0, "Accepted"));
            }

            decimal amount = 0m;
            string receipt = $"MPESA-{checkoutId}";
            var paidAt = DateTime.UtcNow;

            if (stk.TryGetProperty("CallbackMetadata", out var meta) &&
                meta.TryGetProperty("Item", out var items) &&
                items.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in items.EnumerateArray())
                {
                    var name = item.TryGetProperty("Name", out var nProp) ? nProp.GetString() : null;
                    if (!item.TryGetProperty("Value", out var valProp)) continue;

                    switch (name)
                    {
                        case "Amount":
                            amount = valProp.ValueKind == JsonValueKind.Number
                                ? valProp.GetDecimal()
                                : decimal.TryParse(valProp.GetString(), CultureInfo.InvariantCulture, out var parsedAmt) ? parsedAmt : 0m;
                            break;
                        case "MpesaReceiptNumber":
                            receipt = valProp.GetString() ?? receipt;
                            break;
                        case "TransactionDate":
                            var dtStr = valProp.ValueKind == JsonValueKind.Number ? valProp.GetRawText() : valProp.GetString();
                            if (!string.IsNullOrWhiteSpace(dtStr) &&
                                DateTime.TryParseExact(dtStr.Trim(), "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var eatTime))
                            {
                                paidAt = DateTime.SpecifyKind(eatTime.AddHours(-3), DateTimeKind.Utc);
                            }
                            break;
                    }
                }
            }

            if (amount <= 0)
            {
                var attempt = await db.PaymentAttempts.FirstOrDefaultAsync(a => a.ProviderCheckoutId == checkoutId, runToken);
                if (attempt != null) amount = attempt.RequestedAmount;
            }

            if (await db.SmsWalletTransactions.AsNoTracking().AnyAsync(t => t.ExternalCheckoutId == checkoutId && t.Status == "Pending", runToken))
            {
                await sender.Send(new ConfirmSmsWalletTopUpCallbackCommand(
                    CheckoutId: checkoutId,
                    ReceiptRef: receipt,
                    AmountConfirmed: amount,
                    Succeeded: true,
                    FailureReason: null), runToken);
            }
            else
            {
                await sender.Send(new ConfirmPaymentCommand(
                    ProviderCheckoutId: checkoutId,
                    ProviderRef: receipt,
                    AmountConfirmed: amount,
                    PaidAt: paidAt,
                    Succeeded: true,
                    FailureReason: null), runToken);
            }

            logger.LogInformation("Daraja STK callback completed: CheckoutID={CheckoutId}, Receipt={Receipt}, ElapsedMs={ElapsedMs}",
                checkoutId, receipt, sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error processing Daraja STK callback payload after {ElapsedMs}ms.", sw.ElapsedMilliseconds);
        }

        return Ok(new DarajaAckResponse(0, "Accepted"));
    }

    /// <summary>
    /// Safaricom M-Pesa Daraja C2B Validation webhook.
    /// Rejects unrecognized meter numbers before M-Pesa completes the Paybill transfer.
    /// Exposed at both keyword-free /api/v1/collections/paybill/validate and legacy daraja/c2b/validation.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("/api/v1/collections/paybill/validate")]
    [HttpPost("daraja/c2b/validation")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> DarajaC2BValidation([FromBody] JsonElement payload, CancellationToken ct)
    {
        var transId = GetJsonText(payload, "TransID") ?? "unknown";
        var billRef = GetJsonText(payload, "BillRefNumber")?.Trim() ?? string.Empty;
        var shortCode = GetJsonText(payload, "BusinessShortCode")?.Trim() ?? string.Empty;
        var transAmountStr = GetJsonText(payload, "TransAmount");

        logger.LogInformation("Daraja C2B Validation hit: TransID={TransID}, ShortCode={ShortCode}, BillRef={BillRef}, Amount={Amount}",
            transId, shortCode, billRef, transAmountStr);

        if (string.IsNullOrWhiteSpace(billRef) ||
            !decimal.TryParse(transAmountStr, CultureInfo.InvariantCulture, out var amount) ||
            amount <= 0)
        {
            logger.LogWarning("Daraja C2B Validation rejected invalid amount/ref: ShortCode={ShortCode}, BillRef={BillRef}, Amount={Amount}",
                shortCode, billRef, transAmountStr);
            return Ok(new DarajaAckResponse("C2B00013", "Invalid Amount or Account Reference"));
        }

        var cleanMeter = billRef.StartsWith("H2O-", StringComparison.OrdinalIgnoreCase)
            ? billRef[4..].Trim()
            : billRef.StartsWith("WATER-", StringComparison.OrdinalIgnoreCase)
                ? billRef[6..].Trim()
                : billRef;
        var cleanUpper = cleanMeter.Replace(" ", string.Empty).ToUpperInvariant();

        var meterExists = await db.Meters.AsNoTracking()
            .AnyAsync(m => !m.IsDeleted && (m.MeterNumber.ToUpper() == cleanUpper || m.MeterNumber.ToUpper() == cleanMeter.ToUpper()) && m.Status == MeterStatus.Active, ct);

        if (!meterExists)
        {
            var resolvedUnit = await RentAllocationHelper.ResolveUnitByReferenceAsync(db, null, cleanMeter, null, ct);
            var hasUnitMatch = resolvedUnit != null &&
                (resolvedUnit.Tenancies.Any(t => t.Status == TenancyStatus.Active) ||
                 await db.Meters.AsNoTracking().AnyAsync(m => !m.IsDeleted && m.CurrentApartmentId == resolvedUnit.Id && m.Status == MeterStatus.Active, ct));

            if (!hasUnitMatch)
            {
                logger.LogWarning("Daraja C2B Validation rejected unknown account: ShortCode={ShortCode}, BillRef={BillRef}",
                    shortCode, billRef);
                return Ok(new DarajaAckResponse("C2B00012", "Invalid Meter or Unit Account Number"));
            }
        }

        logger.LogInformation("Daraja C2B Validation accepted: ShortCode={ShortCode}, BillRef={BillRef}, Amount={Amount}",
            shortCode, billRef, amount);
        return Ok(new DarajaAckResponse(0, "Accepted"));
    }

    /// <summary>
    /// Safaricom M-Pesa Daraja C2B Confirmation webhook.
    /// Reconciles incoming Paybill C2B payments across prepaid water meters and Option 1 / Option 2 rent units.
    /// Exposed at both keyword-free /api/v1/collections/paybill/confirm and legacy daraja/c2b/confirmation.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("/api/v1/collections/paybill/confirm")]
    [HttpPost("daraja/c2b/confirmation")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> DarajaC2BConfirmation([FromBody] JsonElement payload, CancellationToken ct)
    {
        try
        {
            var transId = GetJsonText(payload, "TransID") ?? $"C2B-{Guid.NewGuid():N}"[..16];
            var shortCode = GetJsonText(payload, "BusinessShortCode") ?? string.Empty;
            var billRef = (GetJsonText(payload, "BillRefNumber") ?? string.Empty).Trim();
            var msisdn = GetJsonText(payload, "MSISDN") ?? string.Empty;
            var firstName = GetJsonText(payload, "FirstName");
            var middleName = GetJsonText(payload, "MiddleName");
            var lastName = GetJsonText(payload, "LastName");
            var payerName = string.Join(" ", new[] { firstName, middleName, lastName }.Where(s => !string.IsNullOrWhiteSpace(s)));
            var amountStr = GetJsonText(payload, "TransAmount");
            var transTimeStr = GetJsonText(payload, "TransTime");

            logger.LogInformation(
                "Daraja C2B Confirmation hit: TransID={TransID}, ShortCode={ShortCode}, BillRef={BillRef}, Amount={Amount}, MsisdnLen={MsisdnLen}",
                transId, shortCode, billRef, amountStr, msisdn.Length);

            decimal.TryParse(amountStr, CultureInfo.InvariantCulture, out var amount);
            var paidAt = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(transTimeStr) &&
                DateTime.TryParseExact(transTimeStr.Trim(), "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var eatTime))
            {
                paidAt = DateTime.SpecifyKind(eatTime.AddHours(-3), DateTimeKind.Utc);
            }

            if (amount > 0 && !string.IsNullOrWhiteSpace(billRef) && !string.IsNullOrWhiteSpace(shortCode))
            {
                var trimmedPayer = string.IsNullOrWhiteSpace(payerName) ? null : payerName;

                if (webhookQueue != null)
                {
                    await webhookQueue.EnqueueC2BAsync(new QueuedC2BWebhook(
                        ShortCode: shortCode,
                        BillRefNumber: billRef,
                        TransId: transId,
                        Amount: amount,
                        RawMsisdn: msisdn,
                        PaidAtUtc: paidAt,
                        PayerName: trimmedPayer));

                    logger.LogInformation(
                        "Daraja C2B Confirmation queued immediately: TransID={TransID}, ShortCode={ShortCode}, BillRef={BillRef}, Amount={Amount}",
                        transId, shortCode, billRef, amount);
                }
                else
                {
                    using var fulfillmentCts = new CancellationTokenSource(TimeSpan.FromSeconds(50));
                    var resolvedPhone = await C2BPhoneResolver.ResolveRecipientPhoneAsync(db, msisdn, billRef, fulfillmentCts.Token);
                    var result = await sender.Send(new ProcessC2BPaybillPaymentCommand(
                        BusinessShortCode: shortCode,
                        BillRefNumber: billRef,
                        ProviderRef: transId,
                        Amount: amount,
                        CustomerPhone: resolvedPhone,
                        PaidAt: paidAt,
                        PayerName: trimmedPayer,
                        Channel: PaymentChannel.MpesaPaybill), fulfillmentCts.Token);

                    logger.LogInformation(
                        "Daraja C2B Confirmation processed: TransID={TransID}, MatchedKind={Kind}, Ref={Ref}, TokenIssued={HasToken}, Units={Units}",
                        transId, result.MatchedKind, result.Reference, !string.IsNullOrWhiteSpace(result.WaterToken), result.UnitsIssued);
                }
            }
            else
            {
                logger.LogWarning(
                    "Daraja C2B Confirmation ignored incomplete payload: TransID={TransID}, ShortCode={ShortCode}, BillRef={BillRef}, Amount={Amount}",
                    transId, shortCode, billRef, amountStr);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error processing Daraja C2B confirmation payload.");
        }

        return Ok(new DarajaAckResponse(0, "Accepted"));
    }

    /// <summary>
    /// Queries Daraja STK Push status for an in-flight PaymentAttempt and completes fulfillment if paid.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("attempts/{attemptId:guid}/sync-stk")]
    [ProducesResponseType(typeof(PaymentAttemptDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SyncStkStatus(Guid attemptId, CancellationToken ct)
    {
        var attempt = await db.PaymentAttempts
            .Include(a => a.Meter)
            .FirstOrDefaultAsync(a => a.Id == attemptId, ct);

        if (attempt == null)
            return NotFound();

        if (attempt.Status == PaymentAttemptStatus.Initiated &&
            darajaManagement != null &&
            !string.IsNullOrWhiteSpace(attempt.ProviderCheckoutId))
        {
            var queryResult = await darajaManagement.QueryStkPushStatusAsync(attempt.ProviderCheckoutId, ct);
            if (queryResult.IsCompleted)
            {
                using var fulfillmentCts = new CancellationTokenSource(TimeSpan.FromSeconds(50));
                await sender.Send(new ConfirmPaymentCommand(
                    ProviderCheckoutId: attempt.ProviderCheckoutId,
                    ProviderRef: $"STK-{attempt.ProviderCheckoutId}",
                    AmountConfirmed: attempt.RequestedAmount,
                    PaidAt: DateTime.UtcNow,
                    Succeeded: queryResult.Succeeded,
                    FailureReason: queryResult.Succeeded ? null : (queryResult.ResultDescription ?? "M-Pesa transaction declined")), fulfillmentCts.Token);
            }
        }

        var updated = await sender.Send(new GetPaymentAttemptQuery(attemptId), CancellationToken.None);
        return Ok(updated);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("daraja/test-oauth")]
    public async Task<IActionResult> TestDarajaOAuth(CancellationToken ct)
    {
        if (darajaManagement == null)
            return BadRequest(new { message = "Live M-Pesa Daraja gateway is disabled. Set MpesaDaraja:Enabled = true and configure credentials in User Secrets." });

        var result = await darajaManagement.TestConnectionAsync(ct);
        return Ok(result);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("daraja/stk-query")]
    public async Task<IActionResult> QueryDarajaStk([FromBody] DarajaStkQueryRequest request, CancellationToken ct)
    {
        if (darajaManagement == null)
            return BadRequest(new { message = "Live M-Pesa Daraja gateway is disabled. Set MpesaDaraja:Enabled = true in configuration." });

        var result = await darajaManagement.QueryStkPushStatusAsync(request.CheckoutRequestId, ct);
        return Ok(result);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("daraja/register-c2b")]
    public async Task<IActionResult> RegisterDarajaC2B([FromBody] DarajaRegisterC2BRequest? request, CancellationToken ct)
    {
        if (darajaManagement == null)
            return BadRequest(new { message = "Live M-Pesa Daraja gateway is disabled. Set MpesaDaraja:Enabled = true in configuration." });

        var result = await darajaManagement.RegisterC2BUrlsAsync(
            request?.ValidationUrl,
            request?.ConfirmationUrl,
            request?.ResponseType,
            ct);
        return Ok(result);
    }

    private static string? GetJsonText(JsonElement el, string propName)
    {
        if (el.ValueKind != JsonValueKind.Object)
            return null;

        if (!el.TryGetProperty(propName, out var prop))
        {
            bool found = false;
            foreach (var candidate in el.EnumerateObject())
            {
                if (string.Equals(candidate.Name, propName, StringComparison.OrdinalIgnoreCase))
                {
                    prop = candidate.Value;
                    found = true;
                    break;
                }
            }
            if (!found) return null;
        }

        return prop.ValueKind switch
        {
            JsonValueKind.String => prop.GetString(),
            JsonValueKind.Number => prop.GetRawText(),
            _ => null
        };
    }
}

public sealed record DarajaAckResponse(
    [property: JsonPropertyName("ResultCode")] object ResultCode,
    [property: JsonPropertyName("ResultDesc")] string ResultDesc);

public record DarajaStkQueryRequest(string CheckoutRequestId);
public record DarajaRegisterC2BRequest(string? ValidationUrl = null, string? ConfirmationUrl = null, string? ResponseType = null);
