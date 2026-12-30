using MajiLedger.Application.Features.Verification;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/verification")]
[Produces("application/json")]
[Authorize]
public class VerificationController(ISender sender) : ControllerBase
{
    [HttpGet("overview")]
    [ProducesResponseType(typeof(VerificationOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOverview([FromQuery] Guid? propertyId = null, CancellationToken ct = default)
        => Ok(await sender.Send(new GetVerificationOverviewQuery(propertyId), ct));

    [HttpPost("id-check")]
    [ProducesResponseType(typeof(PropertyVerificationStateDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> RunIdCheck([FromBody] RunPropertyIdCheckCommand cmd, CancellationToken ct)
        => Ok(await sender.Send(cmd, ct));

    [HttpPost("documents/upload")]
    [ProducesResponseType(typeof(VaultDocumentSummaryDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> UploadEncryptedDoc([FromBody] UploadEncryptedVerificationDocCommand cmd, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await sender.Send(cmd, ct));

    public record ProofReviewBody(bool Approve, string? Notes = null);

    [HttpPost("properties/{propertyId:guid}/review-proof")]
    [ProducesResponseType(typeof(PropertyVerificationStateDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ReviewProof(Guid propertyId, [FromBody] ProofReviewBody body, CancellationToken ct)
        => Ok(await sender.Send(new ReviewVerificationProofCommand(propertyId, body.Approve, body.Notes), ct));

    [HttpPost("documents/{id:guid}/decrypt")]
    [ProducesResponseType(typeof(DecryptedDocumentDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> DecryptDoc(Guid id, CancellationToken ct)
        => Ok(await sender.Send(new DecryptVerificationDocumentQuery(id), ct));

    [HttpPost("documents/purge-expired")]
    public async Task<IActionResult> PurgeExpired(CancellationToken ct)
        => Ok(new { purgedCount = await sender.Send(new PurgeExpiredVaultDocumentsCommand(), ct) });

    [HttpPost("properties/{propertyId:guid}/evaluate-fraud")]
    [ProducesResponseType(typeof(List<FraudFlagDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> EvaluateFraud(Guid propertyId, CancellationToken ct)
        => Ok(await sender.Send(new EvaluatePropertyFraudRulesCommand(propertyId), ct));

    public record ResolveFlagBody(FraudFlagStatus Decision, string? Notes = null);

    [HttpPost("fraud-flags/{flagId:guid}/resolve")]
    [ProducesResponseType(typeof(FraudFlagDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ResolveFlag(Guid flagId, [FromBody] ResolveFlagBody body, CancellationToken ct)
        => Ok(await sender.Send(new ResolveFraudFlagCommand(flagId, body.Decision, body.Notes), ct));
}
