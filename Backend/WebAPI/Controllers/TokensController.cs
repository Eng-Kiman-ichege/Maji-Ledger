using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.Tokens;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/tokens")]
[Produces("application/json")]
[Authorize]
public class TokensController(
    ISender sender,
    IStsTokenService stsTokenService,
    IStsManagementService? stsManagementService = null,
    ISmsGatewayService? smsGateway = null) : ControllerBase
{
    [HttpGet("generated")]
    [ProducesResponseType(typeof(List<GeneratedTokenLogDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGeneratedTokens(
        [FromQuery] string? status = null,
        [FromQuery] string? tokenKind = null,
        [FromQuery] string? search = null,
        [FromQuery] Guid? meterId = null,
        CancellationToken ct = default)
    {
        var result = await sender.Send(new GetGeneratedTokensQuery(status, tokenKind, search, meterId), ct);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(WaterTokenDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new GetTokenQuery(id), ct);
        return Ok(result);
    }

    [HttpGet("by-purchase/{purchaseId:guid}")]
    [ProducesResponseType(typeof(WaterTokenDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByPurchase(Guid purchaseId, CancellationToken ct)
    {
        var result = await sender.Send(new GetTokenByPurchaseQuery(purchaseId), ct);
        return Ok(result);
    }

    [HttpGet("meters/{meterId:guid}/history")]
    [ProducesResponseType(typeof(List<TokenPurchaseHistoryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMeterHistory(Guid meterId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var result = await sender.Send(new GetMeterTokenHistoryQuery(meterId, page, pageSize), ct);
        return Ok(result);
    }

    [HttpPost("issue")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RecordTokenIssued([FromBody] RecordTokenIssuedCommand command, CancellationToken ct)
    {
        var id = await sender.Send(command, ct);
        return Ok(new { tokenId = id });
    }

    [HttpPost("attempts/fail")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RecordAttemptFailed([FromBody] RecordTokenAttemptFailedCommand command, CancellationToken ct)
    {
        await sender.Send(command, ct);
        return NoContent();
    }

    [HttpPost("test-vend")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(TestVendResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> TestVend([FromBody] TestVendRequest request, CancellationToken ct)
    {
        var token = await stsTokenService.GenerateTokenAsync(request.MeterNumber, request.Units, ct);
        var mode = stsTokenService.GetType().Name.Contains("Placeholder", StringComparison.OrdinalIgnoreCase)
            ? "Placeholder"
            : "Live";

        await sender.Send(new RecordGeneratedStsTokenCommand(
            MeterNumber: request.MeterNumber,
            TokenValue: token,
            TokenKind: "TestVend",
            VendingMode: mode,
            AmountOrQuantity: request.Units,
            VendingType: 1,
            VendingQuantity: request.Units,
            IssuedBy: User.Identity?.Name), ct);

        return Ok(new TestVendResponse(request.MeterNumber, request.Units, token, mode));
    }

    [HttpGet("sts/status")]
    [Authorize(Roles = "Admin")]
    public IActionResult GetStsStatus()
    {
        var isLive = stsManagementService is not null;
        return Ok(new
        {
            enabled = isLive,
            mode = isLive ? "Live" : "Placeholder"
        });
    }

    private async Task<IActionResult> ExecuteStsAsync(Func<Task<IActionResult>> action)
    {
        try
        {
            return await action();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (HttpRequestException ex)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { message = $"STS API unreachable: {ex.Message}" });
        }
        catch (TaskCanceledException)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { message = "STS API request timed out." });
        }
    }

    [HttpPost("sts/vend")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(StsVendDetailResult), StatusCodes.Status200OK)]
    public Task<IActionResult> VendStsToken([FromBody] StsVendRequest request, CancellationToken ct) =>
        ExecuteStsAsync(async () =>
        {
            if (stsManagementService is null)
            {
                var token = await stsTokenService.GenerateTokenAsync(request.MeterNumber, request.AmountOrQuantity, ct);
                var placeholderResult = new StsVendDetailResult(
                    token,
                    request.MeterNumber,
                    null,
                    null,
                    request.VendingType == 0 ? request.AmountOrQuantity : null,
                    request.VendingType == 1 ? request.AmountOrQuantity : null,
                    "Placeholder");

                await sender.Send(new RecordGeneratedStsTokenCommand(
                    MeterNumber: placeholderResult.MeterCode,
                    TokenValue: placeholderResult.Token,
                    TokenKind: "Recharge",
                    VendingMode: placeholderResult.Mode,
                    AmountOrQuantity: request.AmountOrQuantity,
                    VendingType: request.VendingType,
                    VendingAmount: placeholderResult.VendingAmount,
                    VendingQuantity: placeholderResult.VendingQuantity,
                    IssuedBy: User.Identity?.Name), ct);

                var (smsSentP, smsRefP, smsErrP) = await TryDispatchVendSmsAsync(
                    request.RecipientPhone, placeholderResult.MeterCode, placeholderResult.Token,
                    placeholderResult.VendingQuantity, placeholderResult.VendingAmount, ct);

                return Ok(new
                {
                    placeholderResult.Token,
                    placeholderResult.MeterCode,
                    placeholderResult.Tariff,
                    placeholderResult.ServiceCharge,
                    placeholderResult.VendingAmount,
                    placeholderResult.VendingQuantity,
                    placeholderResult.Mode,
                    smsSent = smsSentP,
                    smsReference = smsRefP,
                    smsError = smsErrP
                });
            }

            var result = await stsManagementService.VendDetailedAsync(
                request.MeterNumber, request.AmountOrQuantity, request.VendingType, ct);

            await sender.Send(new RecordGeneratedStsTokenCommand(
                MeterNumber: result.MeterCode,
                TokenValue: result.Token,
                TokenKind: "Recharge",
                VendingMode: result.Mode,
                AmountOrQuantity: request.AmountOrQuantity,
                VendingType: request.VendingType,
                VendingAmount: result.VendingAmount,
                VendingQuantity: result.VendingQuantity,
                TariffLabel: result.Tariff,
                ServiceCharge: result.ServiceCharge,
                IssuedBy: User.Identity?.Name), ct);

            var (smsSent, smsRef, smsErr) = await TryDispatchVendSmsAsync(
                request.RecipientPhone, result.MeterCode, result.Token,
                result.VendingQuantity, result.VendingAmount, ct);

            return Ok(new
            {
                result.Token,
                result.MeterCode,
                result.Tariff,
                result.ServiceCharge,
                result.VendingAmount,
                result.VendingQuantity,
                result.Mode,
                smsSent,
                smsReference = smsRef,
                smsError = smsErr
            });
        });

    [HttpGet("sts/contract/{meterNumber}")]
    [Authorize(Roles = "Admin")]
    public Task<IActionResult> GetStsContractInfo(string meterNumber, CancellationToken ct) =>
        ExecuteStsAsync(async () =>
        {
            if (stsManagementService is null)
                return BadRequest(new { message = "Live STS Vending API is not enabled." });
            var raw = await stsManagementService.GetContractInfoRawAsync(meterNumber, ct);
            return Content(raw, "application/json");
        });

    [HttpGet("sts/use-types")]
    [Authorize(Roles = "Admin")]
    public Task<IActionResult> GetStsUseTypes(CancellationToken ct) =>
        ExecuteStsAsync(async () =>
        {
            if (stsManagementService is null)
                return BadRequest(new { message = "Live STS Vending API is not enabled." });
            var raw = await stsManagementService.GetUseTypesRawAsync(ct);
            return Content(raw, "application/json");
        });

    [HttpPost("sts/use-types")]
    [Authorize(Roles = "Admin")]
    public Task<IActionResult> AddStsUseType([FromBody] StsAddUseTypeRequest request, CancellationToken ct) =>
        ExecuteStsAsync(async () =>
        {
            if (stsManagementService is null)
                return BadRequest(new { message = "Live STS Vending API is not enabled." });
            var raw = await stsManagementService.AddUseTypeAsync(
                request.UseTypeId, request.UseTypeName, request.Price, request.Vat, ct);
            return Content(raw, "application/json");
        });

    [HttpPut("sts/use-types")]
    [Authorize(Roles = "Admin")]
    public Task<IActionResult> UpdateStsUseType([FromBody] StsUpdateUseTypeRequest request, CancellationToken ct) =>
        ExecuteStsAsync(async () =>
        {
            if (stsManagementService is null)
                return BadRequest(new { message = "Live STS Vending API is not enabled." });
            var raw = await stsManagementService.UpdateUseTypeAsync(
                request.UseTypeId, request.Price, request.Vat, ct);
            return Content(raw, "application/json");
        });

    [HttpDelete("sts/use-types/{useTypeId}")]
    [Authorize(Roles = "Admin")]
    public Task<IActionResult> DeleteStsUseType(string useTypeId, CancellationToken ct) =>
        ExecuteStsAsync(async () =>
        {
            if (stsManagementService is null)
                return BadRequest(new { message = "Live STS Vending API is not enabled." });
            var raw = await stsManagementService.DeleteUseTypeAsync(useTypeId, ct);
            return Content(raw, "application/json");
        });

    [HttpPost("sts/register-meter")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> RegisterStsMeter([FromBody] StsRegisterMeterRequest request, CancellationToken ct)
    {
        if (stsManagementService is null)
            return BadRequest(new { message = "Live STS Vending API is not enabled." });
        var raw = await stsManagementService.RegisterMeterAsync(
            request.MeterNumber, request.CustomerName, request.Address, request.UseTypeId, ct);
        return Content(raw, "application/json");
    }

    [HttpPost("sts/clear-credit")]
    [Authorize(Roles = "Admin")]
    public Task<IActionResult> GetClearCreditToken([FromBody] StsMeterActionRequest request, CancellationToken ct) =>
        ExecuteStsAsync(async () =>
        {
            if (stsManagementService is null)
                return BadRequest(new { message = "Live STS Vending API is not enabled." });
            var token = await stsManagementService.GetClearCreditTokenAsync(request.MeterNumber, ct);

            await sender.Send(new RecordGeneratedStsTokenCommand(
                MeterNumber: request.MeterNumber,
                TokenValue: token,
                TokenKind: "ClearCredit",
                VendingMode: "Live",
                AmountOrQuantity: 0m,
                IssuedBy: User.Identity?.Name), ct);

            return Ok(new { meterNumber = request.MeterNumber, token });
        });

    [HttpPost("sts/clear-tamper")]
    [Authorize(Roles = "Admin")]
    public Task<IActionResult> GetClearTamperToken([FromBody] StsMeterActionRequest request, CancellationToken ct) =>
        ExecuteStsAsync(async () =>
        {
            if (stsManagementService is null)
                return BadRequest(new { message = "Live STS Vending API is not enabled." });
            var token = await stsManagementService.GetClearTamperTokenAsync(request.MeterNumber, ct);

            await sender.Send(new RecordGeneratedStsTokenCommand(
                MeterNumber: request.MeterNumber,
                TokenValue: token,
                TokenKind: "ClearTamper",
                VendingMode: "Live",
                AmountOrQuantity: 0m,
                IssuedBy: User.Identity?.Name), ct);

            return Ok(new { meterNumber = request.MeterNumber, token });
        });

    private async Task<(bool SmsSent, string? SmsRef, string? SmsError)> TryDispatchVendSmsAsync(
        string? recipientPhone,
        string meterNumber,
        string token,
        decimal? units,
        decimal? amount,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(recipientPhone) || smsGateway is null)
            return (false, null, null);

        try
        {
            var unitsText = units.HasValue ? $" Units: {units.Value:F2} m3." : "";
            var amtText = amount.HasValue ? $" Paid: KES {amount.Value:F2}." : "";
            var msg = $"Maji Ledger: Token for meter {meterNumber} is {token}.{unitsText}{amtText}";
            var smsRef = await smsGateway.SendSmsAsync(recipientPhone.Trim(), msg, ct);
            return (true, smsRef, null);
        }
        catch (Exception ex)
        {
            return (false, null, ex.Message);
        }
    }
}

public record TestVendRequest(string MeterNumber, decimal Units);
public record TestVendResponse(string MeterNumber, decimal Units, string Token, string Mode);
public record StsVendRequest(string MeterNumber, decimal AmountOrQuantity, int VendingType = 1, string? RecipientPhone = null);
public record StsMeterActionRequest(string MeterNumber);
public record StsRegisterMeterRequest(string MeterNumber, string CustomerName, string? Address = null, string? UseTypeId = null);
public record StsAddUseTypeRequest(string UseTypeId, string UseTypeName, decimal Price, decimal Vat = 0);
public record StsUpdateUseTypeRequest(string UseTypeId, decimal Price, decimal Vat = 0);
