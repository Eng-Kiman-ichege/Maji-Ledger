using MajiLedger.Application.Features.SalesPipeline;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/sales")]
[Produces("application/json")]
[Authorize(Roles = "Admin,SalesLead,SalesAgent,FieldAgent,Support,FinanceOfficer")]
public class SalesController(ISender sender) : ControllerBase
{
    public record UpdateStageRequest(
        SalesLeadStage Stage,
        string? LostReason = null,
        DateTime? NextFollowUpUtc = null,
        Guid? AssignedAgentUserId = null,
        string? Notes = null);

    public record UploadDocRequest(string DocumentKind, string FileName, string DataUrl);
    public record TerritoryRequest(string CountiesCsv);

    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard(
        [FromQuery] SalesLeadStage? stage = null,
        [FromQuery] SalesLeadSource? source = null,
        [FromQuery] string? search = null,
        [FromQuery] Guid? agentId = null,
        CancellationToken ct = default)
    {
        var result = await sender.Send(new GetSalesDashboardQuery(stage, source, search, agentId), ct);
        return Ok(result);
    }

    [HttpPost("leads")]
    public async Task<IActionResult> CreateLead([FromBody] CreateSalesLeadCommand cmd, CancellationToken ct)
    {
        var result = await sender.Send(cmd, ct);
        return Ok(result);
    }

    [HttpPatch("leads/{leadId:guid}/stage")]
    public async Task<IActionResult> UpdateStage(Guid leadId, [FromBody] UpdateStageRequest req, CancellationToken ct)
    {
        var result = await sender.Send(new UpdateSalesLeadStageCommand(
            leadId, req.Stage, req.LostReason, req.NextFollowUpUtc, req.AssignedAgentUserId, req.Notes), ct);
        return Ok(result);
    }

    [HttpPost("leads/{leadId:guid}/documents")]
    public async Task<IActionResult> UploadDocument(Guid leadId, [FromBody] UploadDocRequest req, CancellationToken ct)
    {
        var result = await sender.Send(new UploadSalesLeadDocumentCommand(leadId, req.DocumentKind, req.FileName, req.DataUrl), ct);
        return Ok(result);
    }

    [HttpGet("leads/{leadId:guid}/documents/{kind}")]
    public async Task<IActionResult> DownloadDocument(Guid leadId, string kind, CancellationToken ct)
    {
        var result = await sender.Send(new GetSalesLeadDocumentQuery(leadId, kind), ct);
        return Ok(result);
    }

    [Authorize(Roles = "Admin,SalesLead")]
    [HttpPut("team/{userId:guid}/territory")]
    public async Task<IActionResult> SaveTerritory(Guid userId, [FromBody] TerritoryRequest req, CancellationToken ct)
    {
        await sender.Send(new SaveAgentTerritoryCommand(userId, req.CountiesCsv), ct);
        return NoContent();
    }

    [Authorize(Roles = "Admin,FinanceOfficer,SalesLead")]
    [HttpPost("referrals/{referralId:guid}/mark-paid")]
    public async Task<IActionResult> MarkReferralPaid(Guid referralId, CancellationToken ct)
    {
        await sender.Send(new MarkCaretakerReferralPaidCommand(referralId), ct);
        return NoContent();
    }
}
