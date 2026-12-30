using MajiLedger.Application.Features.Payments;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/property-payments")]
[Produces("application/json")]
[Authorize]
public class PropertyPaymentsController(ISender sender) : ControllerBase
{
    public record SavePaymentSetupRequest(
        PaymentCollectionOption RentCollectionOption,
        string? OwnShortCode,
        bool OwnShortCodeIsTill,
        string? OwnAccountReferencePrefix,
        bool UseUnitLabelAsDefaultAccountNumber,
        PayoutFrequency PayoutSchedule,
        int PayoutDayOfMonth,
        string PayoutDestinationType,
        string? PayoutDestinationAccount,
        string? PayoutDestinationName);

    public record UpdateWaterCommissionRequest(
        WaterCommissionModel Model,
        decimal RateValue,
        string? MeterAgreementReference);

    public record UploadStatementRequest(List<MpesaStatementRowInput> Rows);
    public record ManualMatchRequest(Guid ApartmentId);

    [HttpGet("overview")]
    public async Task<IActionResult> GetOverview([FromQuery] Guid? propertyId = null, CancellationToken ct = default)
    {
        var result = await sender.Send(new GetPropertyPaymentOverviewQuery(propertyId), ct);
        return result == null ? NoContent() : Ok(result);
    }

    [HttpPut("properties/{propertyId:guid}/setup")]
    public async Task<IActionResult> SaveSetup(Guid propertyId, [FromBody] SavePaymentSetupRequest req, CancellationToken ct)
    {
        var result = await sender.Send(new SavePropertyPaymentSetupCommand(
            propertyId, req.RentCollectionOption, req.OwnShortCode, req.OwnShortCodeIsTill,
            req.OwnAccountReferencePrefix, req.UseUnitLabelAsDefaultAccountNumber,
            req.PayoutSchedule, req.PayoutDayOfMonth, req.PayoutDestinationType,
            req.PayoutDestinationAccount, req.PayoutDestinationName), ct);
        return Ok(result);
    }

    [Authorize(Roles = "Admin,FinanceOfficer,SalesLead")]
    [HttpPut("properties/{propertyId:guid}/water-commission")]
    public async Task<IActionResult> UpdateWaterCommission(Guid propertyId, [FromBody] UpdateWaterCommissionRequest req, CancellationToken ct)
    {
        var result = await sender.Send(new UpdateWaterCommissionAgreementCommand(
            propertyId, req.Model, req.RateValue, req.MeterAgreementReference), ct);
        return Ok(result);
    }

    [HttpPost("properties/{propertyId:guid}/statement-upload")]
    public async Task<IActionResult> UploadStatement(Guid propertyId, [FromBody] UploadStatementRequest req, CancellationToken ct)
    {
        var result = await sender.Send(new UploadOption1MpesaStatementCommand(propertyId, req.Rows), ct);
        return Ok(result);
    }

    [HttpPost("statement-items/{itemId:guid}/match")]
    public async Task<IActionResult> MatchItem(Guid itemId, [FromBody] ManualMatchRequest req, CancellationToken ct)
    {
        var result = await sender.Send(new ManuallyMatchStatementItemCommand(itemId, req.ApartmentId), ct);
        return Ok(result);
    }

    [HttpGet("commissions/report")]
    public async Task<IActionResult> GetCommissionReport(
        [FromQuery] Guid? propertyId = null,
        [FromQuery] DateTime? fromUtc = null,
        [FromQuery] DateTime? toUtc = null,
        CancellationToken ct = default)
    {
        var result = await sender.Send(new GetFinanceWaterCommissionReportQuery(propertyId, fromUtc, toUtc), ct);
        return Ok(result);
    }
}
