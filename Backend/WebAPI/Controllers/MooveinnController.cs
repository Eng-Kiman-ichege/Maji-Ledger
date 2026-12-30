using MajiLedger.Application.Features.Mooveinn;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/mooveinn")]
[Produces("application/json")]
public class MooveinnController(ISender sender) : ControllerBase
{
    // ── Public Mooveinn Marketplace Endpoints ─────────────────────────────────

    [HttpGet("public/listings")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(List<MooveinnListingDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchPublic(
        [FromQuery] string? search = null,
        [FromQuery] string? county = null,
        [FromQuery] decimal? maxRentKes = null,
        [FromQuery] int? minVerificationLevel = null,
        CancellationToken ct = default)
        => Ok(await sender.Send(new SearchPublicMooveinnListingsQuery(search, county, maxRentKes, minVerificationLevel), ct));

    [HttpPost("public/enquiries")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(MooveinnEnquiryDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> SubmitEnquiry([FromBody] SubmitMooveinnEnquiryCommand cmd, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await sender.Send(cmd, ct));

    public record ReportListingBody(string Reason, string? ReporterPhone = null, string? Details = null);

    [HttpPost("listings/{listingId:guid}/report")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(MooveinnListingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ReportListing(Guid listingId, [FromBody] ReportListingBody body, CancellationToken ct)
        => Ok(await sender.Send(new ReportMooveinnListingCommand(listingId, body.Reason, body.ReporterPhone, body.Details), ct));

    // ── MajiLedger Dashboard Sync, Caretaker Suggestions & Enquiry Inbox ─────

    [HttpGet("dashboard/overview")]
    [Authorize]
    [ProducesResponseType(typeof(MooveinnDashboardOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboardOverview([FromQuery] Guid? propertyId = null, CancellationToken ct = default)
        => Ok(await sender.Send(new GetMooveinnDashboardOverviewQuery(propertyId), ct));

    [HttpPost("dashboard/listings")]
    [Authorize]
    [ProducesResponseType(typeof(MooveinnListingDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> PublishVacancy([FromBody] PublishMajiLedgerVacancyListingCommand cmd, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await sender.Send(cmd, ct));

    public record ApproveSuggestionBody(bool Approve);

    [HttpPost("dashboard/listings/{listingId:guid}/approve-suggestion")]
    [Authorize]
    [ProducesResponseType(typeof(MooveinnListingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ApproveCaretakerSuggestion(Guid listingId, [FromBody] ApproveSuggestionBody body, CancellationToken ct)
        => Ok(await sender.Send(new ApproveCaretakerMooveinnSuggestionCommand(listingId, body.Approve), ct));

    public record ModerateListingBody(bool Approve, string? Notes = null);

    [HttpPost("dashboard/listings/{listingId:guid}/moderate")]
    [Authorize]
    [ProducesResponseType(typeof(MooveinnListingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ModerateStandalone(Guid listingId, [FromBody] ModerateListingBody body, CancellationToken ct)
        => Ok(await sender.Send(new ModerateStandaloneListingCommand(listingId, body.Approve, body.Notes), ct));

    public record UpdateEnquiryBody(MooveinnEnquiryStatus Status, string? Notes = null);

    [HttpPost("dashboard/enquiries/{enquiryId:guid}/status")]
    [Authorize]
    [ProducesResponseType(typeof(MooveinnEnquiryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateEnquiryStatus(Guid enquiryId, [FromBody] UpdateEnquiryBody body, CancellationToken ct)
        => Ok(await sender.Send(new UpdateMooveinnEnquiryStatusCommand(enquiryId, body.Status, body.Notes), ct));

    [HttpPost("dashboard/listers/{listerId:guid}/invite")]
    [Authorize]
    [ProducesResponseType(typeof(MooveinnListerProfileDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> InviteToMajiLedger(Guid listerId, CancellationToken ct)
        => Ok(await sender.Send(new InviteStandaloneListerToMajiLedgerCommand(listerId, Request.Headers.Origin.FirstOrDefault()), ct));

    [HttpPost("listings/{listingId:guid}/renew-or-close")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(MooveinnListingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> RenewOrClose(
        Guid listingId,
        [FromQuery] bool closeTenantPlaced = false,
        [FromHeader(Name = "X-Mooveinn-Token")] string? standaloneToken = null,
        CancellationToken ct = default)
        => Ok(await sender.Send(new RenewOrCloseMooveinnListingCommand(listingId, closeTenantPlaced, standaloneToken), ct));

    // ── Standalone Mooveinn Auth & Lister Portal (Separate Login, Phone Linked) ──

    [HttpPost("standalone/register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(StandaloneAuthResponseDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> RegisterStandalone([FromBody] RegisterStandaloneListerCommand cmd, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await sender.Send(cmd, ct));

    [HttpPost("standalone/login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(StandaloneAuthResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> LoginStandalone([FromBody] LoginStandaloneListerCommand cmd, CancellationToken ct)
        => Ok(await sender.Send(cmd, ct));

    [HttpGet("standalone/me")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(StandalonePortalOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> StandaloneOverview(
        [FromHeader(Name = "X-Mooveinn-Token")] string standaloneToken,
        CancellationToken ct)
        => Ok(await sender.Send(new GetStandalonePortalOverviewQuery(standaloneToken), ct));

    public record VerifyIdPinBody(string IdType, string IdNumber, string DeclaredFullName, double PinLatitude, double PinLongitude);

    [HttpPost("standalone/verify-id-pin")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(MooveinnListerProfileDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> VerifyStandaloneIdPin(
        [FromHeader(Name = "X-Mooveinn-Token")] string standaloneToken,
        [FromBody] VerifyIdPinBody body,
        CancellationToken ct)
        => Ok(await sender.Send(new VerifyStandaloneIdAndPinCommand(standaloneToken, body.IdType, body.IdNumber, body.DeclaredFullName, body.PinLatitude, body.PinLongitude), ct));

    public record PublishStandaloneBody(
        string Title,
        string? Description,
        string County,
        string Town,
        string EstateOrArea,
        string? UnitNumberLabel,
        int Bedrooms,
        decimal MonthlyRentKes,
        decimal DepositKes,
        string? WaterBillingSummary,
        double? PinLatitude,
        double? PinLongitude,
        List<string>? PhotoDataUrls);

    [HttpPost("standalone/listings")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(MooveinnListingDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> PublishStandaloneListing(
        [FromHeader(Name = "X-Mooveinn-Token")] string standaloneToken,
        [FromBody] PublishStandaloneBody body,
        CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await sender.Send(new PublishStandaloneListingCommand(
            standaloneToken, body.Title, body.Description, body.County, body.Town, body.EstateOrArea,
            body.UnitNumberLabel, body.Bedrooms, body.MonthlyRentKes, body.DepositKes,
            body.WaterBillingSummary ?? "Direct municipal / borehole billing",
            body.PinLatitude, body.PinLongitude, body.PhotoDataUrls), ct));
}
