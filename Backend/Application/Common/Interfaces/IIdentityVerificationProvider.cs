namespace MajiLedger.Application.Common.Interfaces;

public record IdVerificationResult(
    bool Verified,
    string ProviderName,
    string ProviderReference,
    string MatchedLegalName,
    string MaskedIdNumber,
    string Message);

public interface IIdentityVerificationProvider
{
    Task<IdVerificationResult> VerifyIdentityAsync(
        string idType,
        string idNumber,
        string declaredFullName,
        CancellationToken cancellationToken = default);
}
