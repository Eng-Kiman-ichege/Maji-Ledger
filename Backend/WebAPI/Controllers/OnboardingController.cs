using MajiLedger.Application.Features.Onboarding;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/onboarding")]
[Produces("application/json")]
public class OnboardingController(ISender sender, IConfiguration configuration) : ControllerBase
{
    public record SendOtpRequest(string PhoneNumber);
    public record VerifyOtpRequest(string PhoneNumber, string Code);

    /// <summary>
    /// Sends a 6-digit SMS verification code to the applicant's WhatsApp/mobile phone in Step 1.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("send-otp")]
    [ProducesResponseType(typeof(SendOnboardingOtpResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SendOtp([FromBody] SendOtpRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new SendOnboardingOtpCommand(request.PhoneNumber), ct);
        return Ok(result);
    }

    /// <summary>
    /// Verifies the 6-digit SMS OTP code and returns a short-lived verification token for submission.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("verify-otp")]
    [ProducesResponseType(typeof(VerifyOnboardingOtpResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> VerifyOtp([FromBody] VerifyOtpRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new VerifyOnboardingOtpCommand(request.PhoneNumber, request.Code), ct);
        return Ok(result);
    }

    /// <summary>
    /// Completes 3-step self-serve onboarding: creates free account & property, sends SMS login link, and notifies sales team.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("submit")]
    [ProducesResponseType(typeof(SubmitOnboardingResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Submit([FromBody] SubmitOnboardingCommand command, CancellationToken ct)
    {
        var enriched = command with
        {
            SiteOriginUrl = string.IsNullOrWhiteSpace(command.SiteOriginUrl)
                ? configuration["Frontend:PublicUrl"]
                : command.SiteOriginUrl,
            SalesNotifyPhone = configuration["Onboarding:SalesNotifyPhone"]
        };
        var result = await sender.Send(enriched, ct);
        return Ok(result);
    }

    /// <summary>
    /// Retrieves owner handover invite details from a caretaker referral SMS link.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("owner-invite/{token}")]
    [ProducesResponseType(typeof(OwnerInviteDetailsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOwnerInvite(string token, CancellationToken ct)
    {
        var result = await sender.Send(new GetOwnerInviteQuery(token), ct);
        return Ok(result);
    }

    /// <summary>
    /// Dispatches a 6-digit verification SMS to the invited landlord's phone number.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("owner-invite/{token}/send-otp")]
    [ProducesResponseType(typeof(SendOwnerInviteOtpResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SendOwnerInviteOtp(string token, CancellationToken ct)
    {
        var result = await sender.Send(new SendOwnerInviteOtpCommand(token), ct);
        return Ok(result);
    }

    /// <summary>
    /// Verifies OTP and hands over the pending caretaker-created property to the Landlord.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("owner-invite/{token}/accept")]
    [ProducesResponseType(typeof(AcceptOwnerInviteResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> AcceptOwnerInvite(string token, [FromBody] AcceptOwnerInviteCommand body, CancellationToken ct)
    {
        var result = await sender.Send(body with { Token = token }, ct);
        return Ok(result);
    }

    /// <summary>
    /// Lists Get Started Free onboarding submissions for authorized administrators.
    /// </summary>
    [Authorize(Roles = "Admin,SalesLead")]
    [HttpGet("submissions")]
    [ProducesResponseType(typeof(List<OnboardingSubmissionSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSubmissions([FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        var result = await sender.Send(new GetOnboardingSubmissionsQuery(pageSize), ct);
        return Ok(result);
    }
}
