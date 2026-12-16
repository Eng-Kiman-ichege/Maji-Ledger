using MajiLedger.Application.Features.Tariffs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/tariffs")]
[Produces("application/json")]
[Authorize]
public class TariffsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(List<WaterTariffDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] Guid? propertyId, [FromQuery] Guid? apartmentId, CancellationToken ct)
    {
        var result = await sender.Send(new GetTariffsQuery(propertyId, apartmentId), ct);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(WaterTariffDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new GetTariffQuery(id), ct);
        return Ok(result);
    }

    [HttpPost("flat")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CreateFlat([FromBody] CreateFlatTariffCommand command, CancellationToken ct)
    {
        var id = await sender.Send(command with { CreatedBy = command.CreatedBy ?? User.Identity?.Name }, ct);
        return CreatedAtAction(nameof(GetById), new { id }, id);
    }

    [HttpPost("tiered")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CreateTiered([FromBody] CreateTieredTariffCommand command, CancellationToken ct)
    {
        var id = await sender.Send(command with { CreatedBy = command.CreatedBy ?? User.Identity?.Name }, ct);
        return CreatedAtAction(nameof(GetById), new { id }, id);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateTariffRequest request, CancellationToken ct)
    {
        await sender.Send(new UpdateTariffCommand(
            id,
            request.Name,
            request.UnitRate,
            request.BaseCharge,
            request.IsTiered,
            request.BillingCycle,
            request.PropertyId,
            request.ApartmentId,
            request.Description,
            request.Tiers,
            User.Identity?.Name), ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        await sender.Send(new DeactivateTariffCommand(id, User.Identity?.Name), ct);
        return NoContent();
    }
}

public record UpdateTariffRequest(
    string Name,
    decimal UnitRate,
    decimal BaseCharge = 0,
    bool IsTiered = false,
    MajiLedger.Domain.Enums.BillingCycle BillingCycle = MajiLedger.Domain.Enums.BillingCycle.PerUnit,
    Guid? PropertyId = null,
    Guid? ApartmentId = null,
    string? Description = null,
    List<CreateTieredTariffTierInput>? Tiers = null);
