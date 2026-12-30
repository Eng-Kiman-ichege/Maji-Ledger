using MajiLedger.Application.Features.WaterLedger;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/water/manual-register")]
[Produces("application/json")]
[Authorize]
public class ManualWaterRegisterController(ISender sender) : ControllerBase
{
    public record SetRateRequest(decimal RatePerCubicMeterKes);

    public record RecordManualReadingRequest(
        Guid PropertyId,
        Guid ApartmentId,
        decimal CurrentReading,
        string EntryMethod = "CameraScan",
        string? PhotoDataUrl = null,
        DateTime? PhotoCapturedAtUtc = null,
        string? Notes = null);

    public record SendBillsSmsRequest(Guid PropertyId, List<Guid>? ReadingIds = null);

    [HttpGet]
    public async Task<IActionResult> GetRegister([FromQuery] Guid? propertyId = null, CancellationToken ct = default)
    {
        var result = await sender.Send(new GetManualWaterRegisterQuery(propertyId), ct);
        return result == null ? NoContent() : Ok(result);
    }

    [HttpGet("{readingId:guid}/photo")]
    public async Task<IActionResult> GetPhoto(Guid readingId, CancellationToken ct)
    {
        var dataUrl = await sender.Send(new GetManualReadingPhotoQuery(readingId), ct);
        return dataUrl == null ? NotFound() : Ok(new { photoDataUrl = dataUrl });
    }

    [HttpPost("properties/{propertyId:guid}/rate")]
    public async Task<IActionResult> SetRate(Guid propertyId, [FromBody] SetRateRequest req, CancellationToken ct)
    {
        await sender.Send(new SetManualWaterRateCommand(propertyId, req.RatePerCubicMeterKes), ct);
        return NoContent();
    }

    [HttpPost("readings")]
    public async Task<IActionResult> RecordReading([FromBody] RecordManualReadingRequest req, CancellationToken ct)
    {
        var result = await sender.Send(new RecordManualMeterReadingCommand(
            req.PropertyId, req.ApartmentId, req.CurrentReading, req.EntryMethod, req.PhotoDataUrl, req.PhotoCapturedAtUtc, req.Notes), ct);
        return Ok(result);
    }

    [HttpPost("send-sms-bills")]
    public async Task<IActionResult> SendSmsBills([FromBody] SendBillsSmsRequest req, CancellationToken ct)
    {
        var result = await sender.Send(new SendManualWaterBillsSmsCommand(req.PropertyId, req.ReadingIds), ct);
        return Ok(result);
    }
}
