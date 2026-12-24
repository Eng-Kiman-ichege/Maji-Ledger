using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.AdminControl;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/admin/control")]
[Produces("application/json")]
[Authorize(Roles = "Admin")]
public class AdminControlController(
    ISender sender,
    IConfiguration configuration,
    ISmsGatewayService? smsGateway = null,
    ISmsGatewayAdminService? smsAdmin = null) : ControllerBase
{
    [HttpGet("dashboard")]
    [ProducesResponseType(typeof(AdminExecutiveDashboardDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetExecutiveDashboard(CancellationToken ct)
    {
        var result = await sender.Send(new GetAdminExecutiveDashboardQuery(), ct);
        return Ok(result);
    }

    [HttpGet("audit-logs")]
    [ProducesResponseType(typeof(List<AuditLogSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAuditLogs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? entityType = null,
        [FromQuery] string? performedBy = null,
        CancellationToken ct = default)
    {
        var result = await sender.Send(new GetAuditLogsQuery(page, pageSize, entityType, performedBy), ct);
        return Ok(result);
    }

    [HttpGet("integrations")]
    [ProducesResponseType(typeof(List<IntegrationStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetIntegrations(CancellationToken ct)
    {
        var result = await sender.Send(new GetIntegrationStatusQuery(), ct);
        return Ok(result);
    }

    [HttpGet("integrations/sms-logs")]
    [ProducesResponseType(typeof(List<SmsDeliveryLogDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSmsLogs([FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        var result = await sender.Send(new GetSmsDeliveryLogsQuery(pageSize), ct);
        return Ok(result);
    }

    [HttpGet("integrations/sms-sender")]
    public async Task<IActionResult> GetSmsSender(CancellationToken ct)
    {
        var settings = await sender.Send(new GetSystemSettingsQuery(), ct);
        var overrideSender = settings.FirstOrDefault(s => s.Key == "SmsGateway:SenderId")?.Value;
        var configuredSender = configuration["SmsGateway:SenderId"] ?? string.Empty;
        var fallbackSender = configuration["SmsGateway:FallbackSenderId"] ?? string.Empty;
        var activeSender = !string.IsNullOrWhiteSpace(overrideSender) ? overrideSender.Trim() : configuredSender.Trim();

        return Ok(new
        {
            senderId = activeSender,
            configuredSenderId = configuredSender.Trim(),
            fallbackSenderId = fallbackSender.Trim(),
            provider = configuration["SmsGateway:Provider"] ?? "AdvantaAfrica",
            enabled = bool.TryParse(configuration["SmsGateway:Enabled"], out var en) && en,
            maxLength = 11
        });
    }

    [HttpPut("integrations/sms-sender")]
    public async Task<IActionResult> UpdateSmsSender([FromBody] UpdateSmsSenderRequest req, CancellationToken ct)
    {
        var trimmed = (req.SenderId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return BadRequest(new { message = "Sender ID cannot be empty." });
        if (trimmed.Length > 11)
            return BadRequest(new { message = "Kenyan SMS Sender IDs can be at most 11 characters (e.g. 'SpaceKc')." });

        await sender.Send(new UpdateSystemSettingCommand("SmsGateway:SenderId", trimmed), ct);
        return Ok(new { senderId = trimmed });
    }

    [HttpPost("integrations/test-sms")]
    public async Task<IActionResult> TestSms([FromBody] TestSmsRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.PhoneNumber) || string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { message = "Phone number and message are required." });

        if (smsAdmin != null)
        {
            var detail = await smsAdmin.SendSmsDetailedAsync(request.PhoneNumber, request.Message, ct);
            return detail.Success ? Ok(detail) : BadRequest(new { message = detail.ErrorMessage ?? "SMS failed", detail });
        }

        if (smsGateway != null)
        {
            var refId = await smsGateway.SendSmsAsync(request.PhoneNumber, request.Message, ct);
            return Ok(new SmsSendDetailResult(
                Success: true,
                Provider: "Placeholder",
                Environment: "Simulated",
                RecipientPhone: request.PhoneNumber,
                MessageId: refId,
                Status: "Simulated (SmsGateway:Enabled is false)",
                Cost: null,
                ErrorMessage: null));
        }

        return BadRequest(new { message = "No SMS gateway registered." });
    }
}

public record TestSmsRequest(string PhoneNumber, string Message);
public record UpdateSmsSenderRequest(string SenderId);

[ApiController]
[Route("api/v1/admin/settings")]
[Produces("application/json")]
[Authorize(Roles = "Admin")]
public class SystemSettingsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(List<SystemSettingDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSettings([FromQuery] string? category = null, CancellationToken ct = default)
    {
        var result = await sender.Send(new GetSystemSettingsQuery(category), ct);
        return Ok(result);
    }

    [HttpPut]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateSetting([FromBody] UpdateSettingRequest req, CancellationToken ct)
    {
        await sender.Send(new UpdateSystemSettingCommand(req.Key, req.Value), ct);
        return NoContent();
    }
}

public record UpdateSettingRequest(string Key, string Value);
