using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using MajiLedger.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace MajiLedger.Infrastructure.Security;

/// <summary>
/// Validates Google Identity ID tokens via Google tokeninfo and Apple Sign-In JWTs via Apple's JWKS endpoint.
/// Never fakes external identity claims when provider Client IDs are not configured.
/// </summary>
public class ExternalAuthVerifier(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<ExternalAuthVerifier> logger) : IExternalAuthVerifier
{
    public string? GoogleClientId => NullIfEmpty(configuration["OAuth:Google:ClientId"] ?? configuration["OAUTH_GOOGLE_CLIENT_ID"]);
    public bool IsGoogleConfigured => !string.IsNullOrWhiteSpace(GoogleClientId);

    public string? AppleClientId => NullIfEmpty(configuration["OAuth:Apple:ClientId"] ?? configuration["OAUTH_APPLE_CLIENT_ID"]);
    public bool IsAppleConfigured => !string.IsNullOrWhiteSpace(AppleClientId);

    public async Task<ExternalAuthVerificationResult> VerifyIdTokenAsync(
        string provider,
        string idToken,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(idToken))
            return new ExternalAuthVerificationResult(false, true, "Provider and ID token are required.", null);

        var p = provider.Trim();
        if (p.Equals("Google", StringComparison.OrdinalIgnoreCase))
            return await VerifyGoogleAsync(idToken.Trim(), ct);
        if (p.Equals("Apple", StringComparison.OrdinalIgnoreCase))
            return await VerifyAppleAsync(idToken.Trim(), ct);

        return new ExternalAuthVerificationResult(false, false, $"Unsupported OAuth provider '{provider}'. Use Google or Apple.", null);
    }

    private async Task<ExternalAuthVerificationResult> VerifyGoogleAsync(string idToken, CancellationToken ct)
    {
        if (!IsGoogleConfigured)
        {
            return new ExternalAuthVerificationResult(
                false,
                false,
                "Google Sign-In is not configured on this server (missing OAuth:Google:ClientId). Use Phone OTP or Email/Password sign-in.",
                null);
        }

        try
        {
            using var response = await httpClient.GetAsync(
                $"https://oauth2.googleapis.com/tokeninfo?id_token={Uri.EscapeDataString(idToken)}", ct);
            if (!response.IsSuccessStatusCode)
            {
                return new ExternalAuthVerificationResult(false, true, "Google token verification failed or token has expired.", null);
            }

            var json = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var aud = root.TryGetProperty("aud", out var audEl) ? audEl.GetString() : null;
            var sub = root.TryGetProperty("sub", out var subEl) ? subEl.GetString() : null;
            var email = root.TryGetProperty("email", out var emEl) ? emEl.GetString() : null;
            var name = root.TryGetProperty("name", out var nmEl) ? nmEl.GetString() : null;
            var verifiedStr = root.TryGetProperty("email_verified", out var evEl) ? evEl.ToString() : "false";
            var emailVerified = string.Equals(verifiedStr, "true", StringComparison.OrdinalIgnoreCase);

            if (!string.Equals(aud, GoogleClientId, StringComparison.Ordinal))
                return new ExternalAuthVerificationResult(false, true, "Google token audience does not match MajiLedger client configuration.", null);

            if (string.IsNullOrWhiteSpace(sub) || string.IsNullOrWhiteSpace(email))
                return new ExternalAuthVerificationResult(false, true, "Google token did not return an email identity.", null);

            return new ExternalAuthVerificationResult(
                true,
                true,
                null,
                new ExternalUserIdentity("Google", sub, email.Trim().ToLowerInvariant(), string.IsNullOrWhiteSpace(name) ? email : name.Trim(), emailVerified));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Google ID token verification encountered an error.");
            return new ExternalAuthVerificationResult(false, true, "Could not verify Google token with Google servers.", null);
        }
    }

    private async Task<ExternalAuthVerificationResult> VerifyAppleAsync(string idToken, CancellationToken ct)
    {
        if (!IsAppleConfigured)
        {
            return new ExternalAuthVerificationResult(
                false,
                false,
                "Apple Sign-In is not configured on this server (missing OAuth:Apple:ClientId). Use Phone OTP or Email/Password sign-in.",
                null);
        }

        try
        {
            var jwksJson = await httpClient.GetStringAsync("https://appleid.apple.com/auth/keys", ct);
            var jwks = new JsonWebKeySet(jwksJson);

            var handler = new JwtSecurityTokenHandler();
            var validationParams = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = "https://appleid.apple.com",
                ValidateAudience = true,
                ValidAudience = AppleClientId,
                ValidateLifetime = true,
                IssuerSigningKeys = jwks.GetSigningKeys()
            };

            var principal = handler.ValidateToken(idToken, validationParams, out _);
            var sub = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? principal.FindFirst("sub")?.Value;
            var email = principal.FindFirst(ClaimTypes.Email)?.Value ?? principal.FindFirst("email")?.Value;
            var name = principal.FindFirst(ClaimTypes.Name)?.Value ?? email;

            if (string.IsNullOrWhiteSpace(sub) || string.IsNullOrWhiteSpace(email))
                return new ExternalAuthVerificationResult(false, true, "Apple identity token did not include a verified email claim.", null);

            return new ExternalAuthVerificationResult(
                true,
                true,
                null,
                new ExternalUserIdentity("Apple", sub, email.Trim().ToLowerInvariant(), name ?? email, true));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Apple identity token verification failed.");
            return new ExternalAuthVerificationResult(false, true, "Apple identity token verification failed or expired.", null);
        }
    }

    private static string? NullIfEmpty(string? val) =>
        string.IsNullOrWhiteSpace(val) ? null : val.Trim();
}
