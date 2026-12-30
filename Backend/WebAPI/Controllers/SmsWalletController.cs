using MajiLedger.Application.Features.SmsWallet;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/sms-wallet")]
[Produces("application/json")]
[Authorize]
public class SmsWalletController(ISender sender) : ControllerBase
{
    public record TopUpRequest(decimal AmountKes, string PhoneNumber, Guid? AccountId = null);

    [HttpGet("overview")]
    public async Task<IActionResult> GetOverview([FromQuery] Guid? accountId = null, CancellationToken ct = default)
    {
        var result = await sender.Send(new GetSmsWalletOverviewQuery(accountId), ct);
        return result == null ? NoContent() : Ok(result);
    }

    [HttpGet("preview")]
    public async Task<IActionResult> PreviewBulkCost([FromQuery] int recipients, [FromQuery] Guid? accountId = null, CancellationToken ct = default)
    {
        var result = await sender.Send(new PreviewBulkSmsCostQuery(recipients, accountId), ct);
        return Ok(result);
    }

    [HttpPost("topup/stk-push")]
    public async Task<IActionResult> InitiateTopUp([FromBody] TopUpRequest req, CancellationToken ct)
    {
        var result = await sender.Send(new InitiateSmsWalletTopUpCommand(req.AmountKes, req.PhoneNumber, req.AccountId), ct);
        return Ok(result);
    }

    [HttpPost("topup/{checkoutId}/sync")]
    public async Task<IActionResult> SyncTopUp(string checkoutId, CancellationToken ct)
    {
        var result = await sender.Send(new SyncSmsWalletTopUpCommand(checkoutId), ct);
        return Ok(result);
    }
}
