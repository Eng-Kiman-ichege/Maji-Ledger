using MajiLedger.Application.Features.Imports;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/imports")]
[Produces("application/json")]
[Authorize]
public class ImportsController(ISender sender, IConfiguration configuration) : ControllerBase
{
    public record BulkImportRequest(
        Guid PropertyId,
        string ImportType,
        List<Dictionary<string, string?>> Rows,
        Dictionary<string, string>? ColumnMapping = null,
        bool SendWelcomeSms = false,
        string? SiteOriginUrl = null);

    public record AddSingleTenantRequest(
        Guid PropertyId,
        Guid UnitId,
        string FullName,
        string PhoneNumber,
        string? Email = null,
        string? NationalId = null,
        decimal? MonthlyRent = null,
        decimal? SecurityDeposit = null,
        DateTime? StartDate = null,
        bool SendWelcomeSms = true);

    public record SendTenantInviteRequest(Guid PropertyId, string PhoneNumber, Guid? ApartmentId = null, string? SiteOriginUrl = null);

    public record SubmitTenantSelfRegRequest(
        string FullName,
        string PhoneNumber,
        Guid? ApartmentId,
        string? Email,
        string? NationalId,
        DateTime? MoveInDate,
        string? Notes);

    public record ApproveSelfRegRequest(
        Guid? OverrideApartmentId = null,
        decimal? MonthlyRent = null,
        decimal? SecurityDeposit = null,
        bool SendWelcomeSms = true);

    public record RejectSelfRegRequest(string Reason);

    [HttpGet("templates/{importType}")]
    public async Task<IActionResult> GetTemplate(string importType, CancellationToken ct)
    {
        var result = await sender.Send(new GetImportTemplateQuery(importType), ct);
        return Ok(result);
    }

    [HttpPost("validate")]
    public async Task<IActionResult> Validate([FromBody] BulkImportRequest req, CancellationToken ct)
    {
        var result = await sender.Send(new ValidateBulkImportCommand(req.PropertyId, req.ImportType, req.Rows, req.ColumnMapping), ct);
        return Ok(result);
    }

    [HttpPost("commit")]
    public async Task<IActionResult> Commit([FromBody] BulkImportRequest req, CancellationToken ct)
    {
        var result = await sender.Send(new CommitBulkImportCommand(
            req.PropertyId,
            req.ImportType,
            req.Rows,
            req.ColumnMapping,
            req.SendWelcomeSms,
            req.SiteOriginUrl ?? configuration["Frontend:PublicUrl"]), ct);
        return Ok(result);
    }

    [HttpPost("tenants/single")]
    public async Task<IActionResult> AddSingleTenant([FromBody] AddSingleTenantRequest req, CancellationToken ct)
    {
        var id = await sender.Send(new AddSingleTenantToUnitCommand(
            req.PropertyId, req.UnitId, req.FullName, req.PhoneNumber, req.Email, req.NationalId,
            req.MonthlyRent, req.SecurityDeposit, req.StartDate, req.SendWelcomeSms, configuration["Frontend:PublicUrl"]), ct);
        return Ok(new { tenantId = id });
    }

    [HttpPost("tenants/self-reg-invite")]
    public async Task<IActionResult> SendSelfRegInvite([FromBody] SendTenantInviteRequest req, CancellationToken ct)
    {
        var res = await sender.Send(new SendTenantSelfRegInviteCommand(
            req.PropertyId, req.PhoneNumber, req.ApartmentId, req.SiteOriginUrl ?? configuration["Frontend:PublicUrl"]), ct);
        return Ok(res);
    }

    [AllowAnonymous]
    [HttpGet("tenant-self-register/{token}")]
    public async Task<IActionResult> GetPublicSelfReg(string token, CancellationToken ct)
    {
        var res = await sender.Send(new GetTenantSelfRegDetailsQuery(token), ct);
        return Ok(res);
    }

    [AllowAnonymous]
    [HttpPost("tenant-self-register/{token}")]
    public async Task<IActionResult> SubmitPublicSelfReg(string token, [FromBody] SubmitTenantSelfRegRequest req, CancellationToken ct)
    {
        await sender.Send(new SubmitTenantSelfRegCommand(
            token, req.FullName, req.PhoneNumber, req.ApartmentId, req.Email, req.NationalId, req.MoveInDate, req.Notes), ct);
        return Ok(new { submitted = true });
    }

    [HttpPost("tenant-self-register/{requestId:guid}/approve")]
    public async Task<IActionResult> ApproveSelfReg(Guid requestId, [FromBody] ApproveSelfRegRequest req, CancellationToken ct)
    {
        var tenantId = await sender.Send(new ApproveTenantSelfRegCommand(
            requestId, req.OverrideApartmentId, req.MonthlyRent, req.SecurityDeposit, req.SendWelcomeSms, configuration["Frontend:PublicUrl"]), ct);
        return Ok(new { tenantId });
    }

    [HttpPost("tenant-self-register/{requestId:guid}/reject")]
    public async Task<IActionResult> RejectSelfReg(Guid requestId, [FromBody] RejectSelfRegRequest req, CancellationToken ct)
    {
        await sender.Send(new RejectTenantSelfRegCommand(requestId, req.Reason), ct);
        return NoContent();
    }
}
