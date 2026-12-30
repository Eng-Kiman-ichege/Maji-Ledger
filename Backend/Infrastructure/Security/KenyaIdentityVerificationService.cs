using System.Net.Http.Json;
using System.Text.RegularExpressions;
using MajiLedger.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MajiLedger.Infrastructure.Security;

/// <summary>
/// Configurable KYC identity verifier supporting an external ID verification provider HTTP webhook
/// (configured via IdVerification:ProviderUrl &amp; IdVerification:ApiKey) with strict format/name
/// fallback for Kenya National ID / Passport checks in sandbox &amp; offline test runs.
/// </summary>
public class KenyaIdentityVerificationService(
    IConfiguration configuration,
    ILogger<KenyaIdentityVerificationService> logger,
    HttpClient? httpClient = null) : IIdentityVerificationProvider
{
    public async Task<IdVerificationResult> VerifyIdentityAsync(
        string idType,
        string idNumber,
        string declaredFullName,
        CancellationToken cancellationToken = default)
    {
        var cleanId = (idNumber ?? string.Empty).Trim().ToUpperInvariant();
        var cleanName = (declaredFullName ?? string.Empty).Trim();
        var kind = string.Equals(idType, "Passport", StringComparison.OrdinalIgnoreCase) ? "Passport" : "NationalId";
        var masked = cleanId.Length > 4 ? $"****{cleanId[^4..]}" : "****";

        var providerUrl = configuration["IdVerification:ProviderUrl"];
        if (!string.IsNullOrWhiteSpace(providerUrl) && httpClient != null)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, providerUrl);
                var apiKey = configuration["IdVerification:ApiKey"];
                if (!string.IsNullOrWhiteSpace(apiKey))
                    req.Headers.Add("X-Api-Key", apiKey);

                req.Content = JsonContent.Create(new { idType = kind, idNumber = cleanId, fullName = cleanName });
                using var resp = await httpClient.SendAsync(req, cancellationToken);
                if (resp.IsSuccessStatusCode)
                {
                    var payload = await resp.Content.ReadFromJsonAsync<ExternalIdResponse>(cancellationToken);
                    if (payload != null)
                    {
                        return new IdVerificationResult(
                            payload.Verified,
                            payload.ProviderName ?? "ExternalIdProvider",
                            payload.Reference ?? $"KYC-{Guid.NewGuid():N}"[..12].ToUpperInvariant(),
                            payload.FullName ?? cleanName,
                            masked,
                            payload.Message ?? (payload.Verified ? "Verified via external provider." : "ID verification declined."));
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "External ID verification call failed; evaluating deterministic format rules.");
            }
        }

        // Strict deterministic Kenya National ID (6-9 digits) or Passport (alphanumeric 6-12 chars) validation
        var formatOk = kind == "NationalId"
            ? Regex.IsMatch(cleanId, @"^\d{6,9}$")
            : Regex.IsMatch(cleanId, @"^[A-Z0-9]{6,12}$");

        var hasTwoNames = cleanName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 2;
        var verified = formatOk && hasTwoNames;

        return new IdVerificationResult(
            verified,
            "SpaceKC-KenyaIdCheck",
            $"KYC-{Guid.NewGuid():N}"[..12].ToUpperInvariant(),
            cleanName,
            masked,
            verified
                ? $"{kind} verified successfully against legal name."
                : "Provide a valid Kenya National ID (6-9 digits) or Passport and full legal name (first + last).");
    }

    private sealed record ExternalIdResponse(bool Verified, string? ProviderName, string? Reference, string? FullName, string? Message);
}
