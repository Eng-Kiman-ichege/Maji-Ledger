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
    IStsManagementService? stsManagementService = null) : ControllerBase
{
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

    [HttpPost("sts/vend")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(StsVendDetailResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> VendStsToken([FromBody] StsVendRequest request, CancellationToken ct)
    {
        if (stsManagementService is null)
        {
            var token = await stsTokenService.GenerateTokenAsync(request.MeterNumber, request.AmountOrQuantity, ct);
            return Ok(new StsVendDetailResult(
                token, request.MeterNumber, null, null, null, request.AmountOrQuantity, "Placeholder"));
        }

        var result = await stsManagementService.VendDetailedAsync(
            request.MeterNumber, request.AmountOrQuantity, request.VendingType, ct);
        return Ok(result);
    }

    [HttpGet("sts/contract/{meterNumber}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetStsContractInfo(string meterNumber, CancellationToken ct)
    {
        if (stsManagementService is null)
            return BadRequest(new { message = "Live STS Vending API is not enabled." });
        var raw = await stsManagementService.GetContractInfoRawAsync(meterNumber, ct);
        return Content(raw, "application/json");
    }

    [HttpGet("sts/use-types")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetStsUseTypes(CancellationToken ct)
    {
        if (stsManagementService is null)
            return BadRequest(new { message = "Live STS Vending API is not enabled." });
        var raw = await stsManagementService.GetUseTypesRawAsync(ct);
        return Content(raw, "application/json");
    }

    [HttpPost("sts/use-types")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> AddStsUseType([FromBody] StsAddUseTypeRequest request, CancellationToken ct)
    {
        if (stsManagementService is null)
            return BadRequest(new { message = "Live STS Vending API is not enabled." });
        var raw = await stsManagementService.AddUseTypeAsync(
            request.UseTypeId, request.UseTypeName, request.Price, request.Vat, ct);
        return Content(raw, "application/json");
    }

    [HttpPut("sts/use-types")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateStsUseType([FromBody] StsUpdateUseTypeRequest request, CancellationToken ct)
    {
        if (stsManagementService is null)
            return BadRequest(new { message = "Live STS Vending API is not enabled." });
        var raw = await stsManagementService.UpdateUseTypeAsync(
            request.UseTypeId, request.Price, request.Vat, ct);
        return Content(raw, "application/json");
    }

    [HttpDelete("sts/use-types/{useTypeId}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteStsUseType(string useTypeId, CancellationToken ct)
    {
        if (stsManagementService is null)
            return BadRequest(new { message = "Live STS Vending API is not enabled." });
        var raw = await stsManagementService.DeleteUseTypeAsync(useTypeId, ct);
        return Content(raw, "application/json");
    }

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
    public async Task<IActionResult> GetClearCreditToken([FromBody] StsMeterActionRequest request, CancellationToken ct)
    {
        if (stsManagementService is null)
            return BadRequest(new { message = "Live STS Vending API is not enabled." });
        var token = await stsManagementService.GetClearCreditTokenAsync(request.MeterNumber, ct);
        return Ok(new { meterNumber = request.MeterNumber, token });
    }

    [HttpPost("sts/clear-tamper")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetClearTamperToken([FromBody] StsMeterActionRequest request, CancellationToken ct)
    {
        if (stsManagementService is null)
            return BadRequest(new { message = "Live STS Vending API is not enabled." });
        var token = await stsManagementService.GetClearTamperTokenAsync(request.MeterNumber, ct);
        return Ok(new { meterNumber = request.MeterNumber, token });
    }
}

public record TestVendRequest(string MeterNumber, decimal Units);
public record TestVendResponse(string MeterNumber, decimal Units, string Token, string Mode);
public record StsVendRequest(string MeterNumber, decimal AmountOrQuantity, int VendingType = 1);
public record StsMeterActionRequest(string MeterNumber);
public record StsRegisterMeterRequest(string MeterNumber, string CustomerName, string? Address = null, string? UseTypeId = null);
public record StsAddUseTypeRequest(string UseTypeId, string UseTypeName, decimal Price, decimal Vat = 0);
public record StsUpdateUseTypeRequest(string UseTypeId, decimal Price, decimal Vat = 0);
