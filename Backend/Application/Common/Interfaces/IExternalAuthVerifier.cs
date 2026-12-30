namespace MajiLedger.Application.Common.Interfaces;

public record ExternalUserIdentity(
    string Provider,
    string SubjectId,
    string Email,
    string FullName,
    bool EmailVerified);

public record ExternalAuthVerificationResult(
    bool Succeeded,
    bool IsConfigured,
    string? ErrorMessage,
    ExternalUserIdentity? Identity);

public interface IExternalAuthVerifier
{
    bool IsGoogleConfigured { get; }
    string? GoogleClientId { get; }
    bool IsAppleConfigured { get; }
    string? AppleClientId { get; }

    Task<ExternalAuthVerificationResult> VerifyIdTokenAsync(
        string provider,
        string idToken,
        CancellationToken ct = default);
}
