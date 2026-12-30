using MajiLedger.Application.Features.Communication;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/communication")]
[Produces("application/json")]
[Authorize]
public class CommunicationController(ISender sender) : ControllerBase
{
    // ── Branded Alphanumeric Sender IDs ──────────────────────────────────────

    [HttpGet("sender-id/overview")]
    [ProducesResponseType(typeof(SenderIdOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSenderIdOverview([FromQuery] Guid? accountId, CancellationToken ct)
    {
        var overview = await sender.Send(new GetSenderIdOverviewQuery(accountId), ct);
        return Ok(overview);
    }

    public record SubmitSenderIdBody(
        string RequestedSenderId,
        string OrganizationName,
        string CertificateFileName,
        string CertificateContentType,
        string CertificateDataUrlOrBase64,
        string? PurposeSummary = null,
        Guid? AccountId = null);

    [HttpPost("sender-id/apply")]
    [ProducesResponseType(typeof(SenderIdApplicationDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> SubmitSenderIdApplication([FromBody] SubmitSenderIdBody body, CancellationToken ct)
    {
        var dto = await sender.Send(new SubmitSenderIdApplicationCommand(
            body.RequestedSenderId,
            body.OrganizationName,
            body.CertificateFileName,
            body.CertificateContentType,
            body.CertificateDataUrlOrBase64,
            body.PurposeSummary,
            body.AccountId), ct);
        return StatusCode(StatusCodes.Status201Created, dto);
    }

    public record PaySenderIdFeeBody(string PhoneNumber);

    [HttpPost("sender-id/{id:guid}/pay-fee")]
    [ProducesResponseType(typeof(SenderIdApplicationDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> PaySenderIdFee(Guid id, [FromBody] PaySenderIdFeeBody body, CancellationToken ct)
        => Ok(await sender.Send(new InitiateSenderIdFeeStkCommand(id, body.PhoneNumber), ct));

    public record ConfirmSenderIdFeeBody(string? MpesaReceipt = null);

    [HttpPost("sender-id/{id:guid}/confirm-fee")]
    [ProducesResponseType(typeof(SenderIdApplicationDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ConfirmSenderIdFee(Guid id, [FromBody] ConfirmSenderIdFeeBody? body, CancellationToken ct)
        => Ok(await sender.Send(new ConfirmSenderIdFeePaymentCommand(id, body?.MpesaReceipt), ct));

    public record ReviewSenderIdBody(
        MajiLedger.Domain.Enums.SenderIdApplicationStatus Decision,
        string? RejectionReason = null);

    [HttpPost("sender-id/{id:guid}/review")]
    [ProducesResponseType(typeof(SenderIdApplicationDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ReviewSenderId(Guid id, [FromBody] ReviewSenderIdBody body, CancellationToken ct)
        => Ok(await sender.Send(new ReviewSenderIdApplicationCommand(id, body.Decision, body.RejectionReason), ct));

    // ── Monthly Invoice Preview, Send, Final Pro-Rated, Arrears & Bulk SMS ───

    [HttpGet("invoices/preview")]
    [ProducesResponseType(typeof(RentInvoicePreviewResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> PreviewInvoices([FromQuery] Guid propertyId, [FromQuery] string billingPeriod, CancellationToken ct)
        => Ok(await sender.Send(new GetMonthlyInvoicePreviewQuery(propertyId, billingPeriod), ct));

    public record SendInvoicesBody(Guid PropertyId, string BillingPeriod, string Channel = "Sms");

    [HttpPost("invoices/send")]
    [ProducesResponseType(typeof(CommunicationDispatchResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SendInvoices([FromBody] SendInvoicesBody body, CancellationToken ct)
        => Ok(await sender.Send(new SendMonthlyRentInvoicesCommand(body.PropertyId, body.BillingPeriod, body.Channel), ct));

    public record ProratedFinalInvoiceBody(Guid TenancyId, DateTime MoveOutDateUtc, bool SendSms = true);

    [HttpPost("invoices/final-prorated")]
    [ProducesResponseType(typeof(ProratedFinalInvoiceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateFinalProratedInvoice([FromBody] ProratedFinalInvoiceBody body, CancellationToken ct)
        => Ok(await sender.Send(new CreateProratedFinalInvoiceCommand(body.TenancyId, body.MoveOutDateUtc, body.SendSms), ct));

    public record SendArrearsBody(Guid PropertyId, int MinDaysOverdue = 1, string Channel = "Sms");

    [HttpPost("arrears-reminders/send")]
    [ProducesResponseType(typeof(CommunicationDispatchResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SendArrearsReminders([FromBody] SendArrearsBody body, CancellationToken ct)
        => Ok(await sender.Send(new SendArrearsRemindersCommand(body.PropertyId, body.MinDaysOverdue, body.Channel), ct));

    public record BulkSmsBody(Guid PropertyId, List<Guid>? ApartmentIds, string MessageBody, string Channel = "Sms");

    [HttpPost("bulk-sms/send")]
    [ProducesResponseType(typeof(CommunicationDispatchResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SendBulkSms([FromBody] BulkSmsBody body, CancellationToken ct)
        => Ok(await sender.Send(new SendPropertyBulkSmsCommand(body.PropertyId, body.ApartmentIds, body.MessageBody, body.Channel), ct));

    // ── Inbound SMS Webhook ("Moving out? Reply EXIT") ───────────────────────

    public record InboundSmsBody(string FromPhone, string MessageText, DateTime? ReceivedAtUtc = null);

    [AllowAnonymous]
    [HttpPost("inbound-sms")]
    [ProducesResponseType(typeof(InboundExitSmsResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> InboundSmsWebhook([FromBody] InboundSmsBody body, CancellationToken ct)
        => Ok(await sender.Send(new ProcessInboundExitSmsCommand(body.FromPhone, body.MessageText, body.ReceivedAtUtc), ct));
}
