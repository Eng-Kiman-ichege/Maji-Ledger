using MajiLedger.Application.Features.Security;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/security")]
[Produces("application/json")]
[Authorize]
public class SecurityController(ISender sender) : ControllerBase
{
    [HttpGet("overview")]
    [ProducesResponseType(typeof(SecurityOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOverview(CancellationToken ct)
        => Ok(await sender.Send(new GetSecurityOverviewQuery(), ct));

    public record PinSetupBody(string NewPin, string? CurrentPinOrOtp = null);

    [HttpPost("pin")]
    [ProducesResponseType(typeof(SecurityOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ConfigurePin([FromBody] PinSetupBody body, CancellationToken ct)
        => Ok(await sender.Send(new ConfigurePinTwoFactorCommand(body.NewPin, body.CurrentPinOrOtp), ct));

    [HttpPost("authenticator/begin")]
    [ProducesResponseType(typeof(AuthenticatorSetupInitDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> BeginAuthenticator(CancellationToken ct)
        => Ok(await sender.Send(new BeginAuthenticatorSetupCommand(), ct));

    public record TotpCodeBody(string Code);

    [HttpPost("authenticator/confirm")]
    [ProducesResponseType(typeof(SecurityOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ConfirmAuthenticator([FromBody] TotpCodeBody body, CancellationToken ct)
        => Ok(await sender.Send(new ConfirmAuthenticatorSetupCommand(body.Code), ct));

    [HttpPost("disable")]
    [ProducesResponseType(typeof(SecurityOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Disable([FromBody] TotpCodeBody body, CancellationToken ct)
        => Ok(await sender.Send(new DisableTwoFactorCommand(body.Code), ct));

    [HttpPost("step-up")]
    [ProducesResponseType(typeof(StepUpVerificationResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> VerifyStepUp([FromBody] TotpCodeBody body, CancellationToken ct)
        => Ok(await sender.Send(new VerifyStepUpCommand(body.Code), ct));

    public record PolicyBody(int IdleTimeoutMinutes, decimal LargeRefundAlertThresholdKes);

    [HttpPost("policy")]
    [ProducesResponseType(typeof(SecurityOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdatePolicy([FromBody] PolicyBody body, CancellationToken ct)
        => Ok(await sender.Send(new UpdateSecurityPolicyCommand(body.IdleTimeoutMinutes, body.LargeRefundAlertThresholdKes), ct));

    public record RevokeSessionBody(Guid? SessionId = null, bool SignOutAllOtherDevices = false);

    [HttpPost("sessions/revoke")]
    public async Task<IActionResult> RevokeSessions([FromBody] RevokeSessionBody body, CancellationToken ct)
        => Ok(new { revokedCount = await sender.Send(new RevokeDeviceSessionCommand(body.SessionId, body.SignOutAllOtherDevices), ct) });

    [HttpPost("alerts/{id:guid}/acknowledge")]
    public async Task<IActionResult> AcknowledgeAlert(Guid id, CancellationToken ct)
    {
        await sender.Send(new AcknowledgeSecurityAlertCommand(id), ct);
        return NoContent();
    }
}
