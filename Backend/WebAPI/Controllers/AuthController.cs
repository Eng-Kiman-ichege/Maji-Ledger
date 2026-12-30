using MajiLedger.Application.Features.Auth;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/auth")]
[Produces("application/json")]
public class AuthController(ISender sender) : ControllerBase
{
    public record LoginRequest(string Email, string Password);
    public record SendPhoneOtpRequest(string PhoneNumber);
    public record VerifyPhoneOtpLoginRequest(string PhoneNumber, string Code);
    public record ExternalLoginRequest(string Provider, string IdToken);

    [AllowAnonymous]
    [HttpGet("providers")]
    [ProducesResponseType(typeof(AuthProvidersDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProviders(CancellationToken ct)
    {
        var result = await sender.Send(new GetAuthProvidersQuery(), ct);
        return Ok(result);
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new LoginCommand(request.Email, request.Password), ct);
        return Ok(result);
    }

    [AllowAnonymous]
    [HttpPost("send-login-otp")]
    [ProducesResponseType(typeof(SendLoginOtpResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SendLoginOtp([FromBody] SendPhoneOtpRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new SendLoginOtpCommand(request.PhoneNumber), ct);
        return Ok(result);
    }

    [AllowAnonymous]
    [HttpPost("verify-login-otp")]
    [ProducesResponseType(typeof(LoginResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> VerifyLoginOtp([FromBody] VerifyPhoneOtpLoginRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new VerifyLoginOtpCommand(request.PhoneNumber, request.Code), ct);
        return Ok(result);
    }

    [AllowAnonymous]
    [HttpPost("external-login")]
    [ProducesResponseType(typeof(ExternalLoginResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExternalLogin([FromBody] ExternalLoginRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new ExternalLoginCommand(request.Provider, request.IdToken), ct);
        return Ok(result);
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetCurrentUser(CancellationToken ct)
    {
        var user = await sender.Send(new GetCurrentUserQuery(), ct);
        if (user == null) return Unauthorized();
        return Ok(user);
    }

    [AllowAnonymous]
    [HttpPost("seed-admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> SeedAdmin(CancellationToken ct)
    {
        await sender.Send(new SeedDefaultAdminCommand(), ct);
        return Ok(new { message = "Default administrator verified / created." });
    }

    [AllowAnonymous]
    [HttpPost("seed-demo")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> SeedDemo(CancellationToken ct)
    {
        await sender.Send(new SeedDemoDataCommand(), ct);
        return Ok(new { message = "Demonstration dataset seeded successfully: 3 properties, buildings, smart meters, payments, and owner accounts." });
    }
}
