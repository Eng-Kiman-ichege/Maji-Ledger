using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/setup")]
[Produces("application/json")]
[Authorize]
public class SetupChecklistController(ISender sender, IConfiguration configuration) : ControllerBase
{
    public record ConfirmPropertyRequest(
        string Name,
        PropertyType Type,
        string? County,
        string? Town,
        string? PhysicalAddress,
        double? Latitude,
        double? Longitude);

    public record GenerateUnitsRequest(
        Guid? BuildingId,
        string Prefix,
        int StartNumber,
        int Count,
        string? Floor,
        string? UnitCategory,
        decimal MonthlyRent,
        decimal DepositAmount,
        bool ReplaceBlankPlaceholders = true);

    public record UpdateUnitRequest(
        string UnitNumber,
        string? UnitCategory,
        decimal MonthlyRent,
        decimal DepositAmount,
        string? Floor);

    public record InviteTeamRequest(
        string FullName,
        string PhoneNumber,
        string? Email,
        string TemplateKey,
        string? CustomRoleName,
        Dictionary<string, PermissionAccessLevel>? CustomLevels,
        string? SiteOriginUrl = null);

    [HttpGet("checklist")]
    [ProducesResponseType(typeof(PropertySetupChecklistDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetChecklist([FromQuery] Guid? propertyId = null, CancellationToken ct = default)
    {
        var result = await sender.Send(new GetSetupChecklistQuery(propertyId), ct);
        return result == null ? NoContent() : Ok(result);
    }

    [HttpPost("properties/{propertyId:guid}/confirm")]
    public async Task<IActionResult> ConfirmProperty(Guid propertyId, [FromBody] ConfirmPropertyRequest req, CancellationToken ct)
    {
        await sender.Send(new ConfirmPropertySetupCommand(
            propertyId, req.Name, req.Type, req.County, req.Town, req.PhysicalAddress, req.Latitude, req.Longitude), ct);
        return NoContent();
    }

    [HttpPost("properties/{propertyId:guid}/units/generate-range")]
    public async Task<IActionResult> GenerateUnitRange(Guid propertyId, [FromBody] GenerateUnitsRequest req, CancellationToken ct)
    {
        var created = await sender.Send(new GenerateUnitRangeCommand(
            propertyId, req.BuildingId, req.Prefix, req.StartNumber, req.Count, req.Floor, req.UnitCategory, req.MonthlyRent, req.DepositAmount, req.ReplaceBlankPlaceholders), ct);
        return Ok(new { createdCount = created });
    }

    [HttpPut("units/{unitId:guid}")]
    public async Task<IActionResult> UpdateUnit(Guid unitId, [FromBody] UpdateUnitRequest req, CancellationToken ct)
    {
        await sender.Send(new UpdateUnitDetailsCommand(unitId, req.UnitNumber, req.UnitCategory, req.MonthlyRent, req.DepositAmount, req.Floor), ct);
        return NoContent();
    }

    [HttpPost("units/{unitId:guid}/archive")]
    public async Task<IActionResult> ArchiveUnit(Guid unitId, CancellationToken ct)
    {
        await sender.Send(new ArchiveUnitCommand(unitId), ct);
        return NoContent();
    }

    [HttpPost("units/{unitId:guid}/unarchive")]
    public async Task<IActionResult> UnarchiveUnit(Guid unitId, CancellationToken ct)
    {
        await sender.Send(new UnarchiveUnitCommand(unitId), ct);
        return NoContent();
    }

    [HttpPost("properties/{propertyId:guid}/complete-first-invoices")]
    public async Task<IActionResult> CompleteFirstInvoices(Guid propertyId, CancellationToken ct)
    {
        await sender.Send(new MarkFirstInvoicesCompleteCommand(propertyId), ct);
        return NoContent();
    }

    [HttpPost("properties/{propertyId:guid}/invite-team")]
    public async Task<IActionResult> InviteTeam(Guid propertyId, [FromBody] InviteTeamRequest req, CancellationToken ct)
    {
        var result = await sender.Send(new InviteTeamMemberBySmsCommand(
            propertyId,
            req.FullName,
            req.PhoneNumber,
            req.Email,
            req.TemplateKey,
            req.CustomRoleName,
            req.CustomLevels,
            req.SiteOriginUrl ?? configuration["Frontend:PublicUrl"]), ct);
        return Ok(result);
    }
}
