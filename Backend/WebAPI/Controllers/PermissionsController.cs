using MajiLedger.Application.Features.Permissions;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/permissions")]
[Produces("application/json")]
[Authorize]
public class PermissionsController(ISender sender, IConfiguration configuration) : ControllerBase
{
    public record CreateCustomRoleRequest(
        Guid AccountId,
        string Name,
        string? Description,
        Dictionary<string, PermissionAccessLevel> Matrix);

    public record AssignRoleRequest(
        Guid PropertyId,
        Guid? ExistingRoleId,
        string FullName,
        string PhoneNumber,
        string? Email,
        string RoleName,
        string? TemplateKey,
        PropertyRoleType RoleType,
        Dictionary<string, PermissionAccessLevel> Matrix,
        bool SendSmsNotification = true,
        string? SiteOriginUrl = null);

    public record SubmitApprovalDto(
        Guid PropertyId,
        string RightsArea,
        string ActionType,
        string Title,
        string? SummaryText = null,
        string? PayloadJson = null);

    public record ProcessApprovalDto(bool Approve, string? Notes = null);

    [HttpGet("overview")]
    public async Task<IActionResult> GetOverview([FromQuery] Guid? propertyId = null, CancellationToken ct = default)
    {
        var result = await sender.Send(new GetPermissionOverviewQuery(propertyId), ct);
        return result == null ? NoContent() : Ok(result);
    }

    [HttpPost("custom-roles")]
    public async Task<IActionResult> CreateCustomRole([FromBody] CreateCustomRoleRequest req, CancellationToken ct)
    {
        var result = await sender.Send(new CreateCustomRoleDefinitionCommand(req.AccountId, req.Name, req.Description, req.Matrix), ct);
        return Ok(result);
    }

    [HttpPost("roles")]
    public async Task<IActionResult> AssignOrUpdateRole([FromBody] AssignRoleRequest req, CancellationToken ct)
    {
        var result = await sender.Send(new AssignOrUpdatePropertyRoleCommand(
            req.PropertyId, req.ExistingRoleId, req.FullName, req.PhoneNumber, req.Email,
            req.RoleName, req.TemplateKey, req.RoleType, req.Matrix, req.SendSmsNotification,
            req.SiteOriginUrl ?? configuration["Frontend:PublicUrl"]), ct);
        return Ok(result);
    }

    [HttpPost("roles/{roleId:guid}/revoke")]
    public async Task<IActionResult> RevokeRole(Guid roleId, CancellationToken ct)
    {
        await sender.Send(new RevokePropertyRoleCommand(roleId), ct);
        return NoContent();
    }

    [HttpPost("approvals")]
    public async Task<IActionResult> SubmitApproval([FromBody] SubmitApprovalDto req, CancellationToken ct)
    {
        var result = await sender.Send(new SubmitApprovalRequestCommand(
            req.PropertyId, req.RightsArea, req.ActionType, req.Title, req.SummaryText, req.PayloadJson), ct);
        return Ok(result);
    }

    [HttpPost("approvals/{requestId:guid}/process")]
    public async Task<IActionResult> ProcessApproval(Guid requestId, [FromBody] ProcessApprovalDto req, CancellationToken ct)
    {
        var result = await sender.Send(new ProcessApprovalRequestCommand(requestId, req.Approve, req.Notes), ct);
        return Ok(result);
    }
}
