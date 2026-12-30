using MajiLedger.Application.Features.FieldOps;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/field-ops")]
[Produces("application/json")]
[Authorize]
public class FieldOpsController(ISender sender) : ControllerBase
{
    // ── Meter Stock & Replacements ───────────────────────────────────────────

    [HttpGet("stock")]
    [ProducesResponseType(typeof(MeterStockOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStock([FromQuery] MeterStockStatus? status = null, [FromQuery] string? search = null, CancellationToken ct = default)
        => Ok(await sender.Send(new GetMeterStockOverviewQuery(status, search), ct));

    [HttpPost("stock/receive")]
    [ProducesResponseType(typeof(List<MeterStockItemDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> ReceiveStock([FromBody] ReceiveMeterStockBatchCommand cmd, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await sender.Send(cmd, ct));

    [HttpPost("stock/assign")]
    public async Task<IActionResult> AssignStock([FromBody] AssignMeterStockToInstallerCommand cmd, CancellationToken ct)
        => Ok(new { assignedCount = await sender.Send(cmd, ct) });

    [HttpPost("stock/replace")]
    [ProducesResponseType(typeof(MeterStockItemDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ReportFaultAndReplace([FromBody] ReportFaultAndReplaceMeterCommand cmd, CancellationToken ct)
        => Ok(await sender.Send(cmd, ct));

    // ── Field-Agent Mobile Install Flow ──────────────────────────────────────

    [HttpGet("installs/workbench")]
    [ProducesResponseType(typeof(FieldInstallWorkbenchDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetWorkbench([FromQuery] Guid? propertyId = null, CancellationToken ct = default)
        => Ok(await sender.Send(new GetFieldInstallWorkbenchQuery(propertyId), ct));

    [HttpPost("installs/schedule")]
    [ProducesResponseType(typeof(FieldInstallJobDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> ScheduleInstall([FromBody] ScheduleFieldInstallJobCommand cmd, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await sender.Send(cmd, ct));

    public record PinBody(double Latitude, double Longitude);

    [HttpPost("installs/{jobId:guid}/pin")]
    public async Task<IActionResult> ConfirmPin(Guid jobId, [FromBody] PinBody body, CancellationToken ct)
        => Ok(await sender.Send(new ConfirmInstallPinCommand(jobId, body.Latitude, body.Longitude), ct));

    public record PhotosBody(List<GeotaggedSitePhotoInput> Photos);

    [HttpPost("installs/{jobId:guid}/photos")]
    public async Task<IActionResult> AddPhotos(Guid jobId, [FromBody] PhotosBody body, CancellationToken ct)
        => Ok(await sender.Send(new AddInstallGeotaggedPhotosCommand(jobId, body.Photos), ct));

    public record UnitCheckBody(int VerifiedUnitCount, List<string>? MissingUnitLabels = null);

    [HttpPost("installs/{jobId:guid}/unit-check")]
    public async Task<IActionResult> ConfirmUnitCheck(Guid jobId, [FromBody] UnitCheckBody body, CancellationToken ct)
        => Ok(await sender.Send(new ConfirmInstallUnitCheckCommand(jobId, body.VerifiedUnitCount, body.MissingUnitLabels), ct));

    public record AgreementBody(
        WaterCommissionModel CommissionModel,
        decimal CommissionRateValue,
        string SignerName,
        string? AgreementReference = null);

    [HttpPost("installs/{jobId:guid}/agreement")]
    public async Task<IActionResult> SignAgreement(Guid jobId, [FromBody] AgreementBody body, CancellationToken ct)
        => Ok(await sender.Send(new SignInstallDigitalAgreementCommand(
            jobId, body.CommissionModel, body.CommissionRateValue, body.SignerName, body.AgreementReference), ct));

    public record ProofBody(string DocumentTitle, string FileName, string FileDataUrl);

    [HttpPost("installs/{jobId:guid}/proof")]
    public async Task<IActionResult> UploadProof(Guid jobId, [FromBody] ProofBody body, CancellationToken ct)
        => Ok(await sender.Send(new UploadInstallProofOfRightCommand(jobId, body.DocumentTitle, body.FileName, body.FileDataUrl), ct));

    public record ScansBody(List<UnitMeterScanInput> Scans);

    [HttpPost("installs/{jobId:guid}/scan-meters")]
    public async Task<IActionResult> ScanMeters(Guid jobId, [FromBody] ScansBody body, CancellationToken ct)
        => Ok(await sender.Send(new ScanAndInstallMetersCommand(jobId, body.Scans), ct));

    public record CompleteBody(string? CompletionNotes = null);

    [HttpPost("installs/{jobId:guid}/complete")]
    public async Task<IActionResult> CompleteInstall(Guid jobId, [FromBody] CompleteBody? body, CancellationToken ct)
        => Ok(await sender.Send(new CompleteFieldInstallJobCommand(jobId, body?.CompletionNotes), ct));
}
