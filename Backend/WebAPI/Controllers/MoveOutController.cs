using MajiLedger.Application.Features.Tenancies;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/move-out")]
[Produces("application/json")]
[Authorize]
public class MoveOutController(ISender sender) : ControllerBase
{
    [HttpGet("workbench")]
    [ProducesResponseType(typeof(MoveOutWorkbenchDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetWorkbench([FromQuery] Guid? propertyId = null, CancellationToken ct = default)
        => Ok(await sender.Send(new GetMoveOutWorkbenchQuery(propertyId), ct));

    [HttpGet("my-notice")]
    [ProducesResponseType(typeof(MoveOutNoticeDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyNotice(CancellationToken ct)
        => Ok(await sender.Send(new GetMyTenantMoveOutStatusQuery(), ct));

    public record SubmitNoticeBody(
        Guid? TenancyId,
        MoveOutNoticeSource Source,
        DateTime? RequestedMoveOutDateUtc,
        string? Notes = null,
        int RequiredNoticeDays = 30);

    [HttpPost("notices")]
    [ProducesResponseType(typeof(MoveOutNoticeDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SubmitNotice([FromBody] SubmitNoticeBody body, CancellationToken ct)
        => Ok(await sender.Send(new SubmitMoveOutNoticeCommand(
            body.TenancyId, body.Source, body.RequestedMoveOutDateUtc, body.Notes, body.RequiredNoticeDays), ct));

    public record WhatsAppWebhookBody(string FromPhone, string MessageText, DateTime? RequestedMoveOutDateUtc = null);

    [AllowAnonymous]
    [HttpPost("whatsapp-webhook")]
    [ProducesResponseType(typeof(MoveOutNoticeDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> WhatsAppWebhook([FromBody] WhatsAppWebhookBody body, CancellationToken ct)
        => Ok(await sender.Send(new ReceiveWhatsAppMoveOutCommand(body.FromPhone, body.MessageText, body.RequestedMoveOutDateUtc), ct));

    public record UploadPhotoBody(
        Guid TenancyId,
        string Stage,
        string RoomOrArea,
        string PhotoDataUrl,
        string ConditionRating = "Good",
        decimal EstimatedRepairCostKes = 0m,
        string? Caption = null);

    [HttpPost("inspection-photos")]
    [ProducesResponseType(typeof(InspectionPhotoDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> UploadInspectionPhoto([FromBody] UploadPhotoBody body, CancellationToken ct)
    {
        var dto = await sender.Send(new UploadInspectionPhotoCommand(
            body.TenancyId, body.Stage, body.RoomOrArea, body.PhotoDataUrl,
            body.ConditionRating, body.EstimatedRepairCostKes, body.Caption), ct);
        return StatusCode(StatusCodes.Status201Created, dto);
    }

    public record ProposeSettlementBody(
        decimal? ShortNoticePenaltyKes = null,
        List<DeductionLineItemDto>? ExtraDeductions = null,
        bool AutoIncludeProratedRent = true);

    [HttpPost("notices/{id:guid}/propose-settlement")]
    [ProducesResponseType(typeof(MoveOutNoticeDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ProposeSettlement(Guid id, [FromBody] ProposeSettlementBody? body, CancellationToken ct)
        => Ok(await sender.Send(new ProposeDepositSettlementCommand(
            id, body?.ShortNoticePenaltyKes, body?.ExtraDeductions, body?.AutoIncludeProratedRent ?? true), ct));

    public record RespondSettlementBody(bool Accept, string? DisputeReason = null);

    [HttpPost("notices/{id:guid}/respond")]
    [ProducesResponseType(typeof(MoveOutNoticeDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> RespondToSettlement(Guid id, [FromBody] RespondSettlementBody body, CancellationToken ct)
        => Ok(await sender.Send(new RespondToDepositSettlementCommand(id, body.Accept, body.DisputeReason), ct));

    public record RefundMpesaBody(string RefundMpesaPhone, string? OverrideMpesaRef = null);

    [HttpPost("notices/{id:guid}/refund-mpesa")]
    [ProducesResponseType(typeof(MoveOutNoticeDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> RefundAndSettle(Guid id, [FromBody] RefundMpesaBody body, CancellationToken ct)
        => Ok(await sender.Send(new CompleteDepositRefundAndSettleCommand(id, body.RefundMpesaPhone, body.OverrideMpesaRef), ct));
}
