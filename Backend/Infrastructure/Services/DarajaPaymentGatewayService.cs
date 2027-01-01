using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MajiLedger.Infrastructure.Services;

public class DarajaOptions
{
    public const string SectionName = "MpesaDaraja";

    public bool Enabled { get; set; }
    /// <summary>"Sandbox" or "Production".</summary>
    public string Environment { get; set; } = "Sandbox";
    /// <summary>Optional override; defaults to sandbox.safaricom.co.ke or api.safaricom.co.ke.</summary>
    public string BaseUrl { get; set; } = string.Empty;
    public string ConsumerKey { get; set; } = string.Empty;
    public string ConsumerSecret { get; set; } = string.Empty;
    public string BusinessShortCode { get; set; } = string.Empty;
    public string Passkey { get; set; } = string.Empty;
    /// <summary>"CustomerPayBillOnline" (Paybill) or "CustomerBuyGoodsOnline" (Till).</summary>
    public string TransactionType { get; set; } = "CustomerPayBillOnline";
    public string CallbackUrl { get; set; } = string.Empty;
    public string AccountReferencePrefix { get; set; } = string.Empty;
    public string C2BShortCode { get; set; } = string.Empty;
    public string C2BValidationUrl { get; set; } = string.Empty;
    public string C2BConfirmationUrl { get; set; } = string.Empty;
    public string C2BResponseType { get; set; } = "Completed";
    public int TimeoutSeconds { get; set; } = 30;

    public string ResolveBaseUrl()
    {
        if (!string.IsNullOrWhiteSpace(BaseUrl))
            return BaseUrl.TrimEnd('/');

        return string.Equals(Environment, "Production", StringComparison.OrdinalIgnoreCase)
            ? "https://api.safaricom.co.ke"
            : "https://sandbox.safaricom.co.ke";
    }
}

/// <summary>
/// Live HTTP adapter for Safaricom M-Pesa Daraja (OAuth2, Lipa Na M-Pesa Online STK Push, STK Query, and C2B RegisterURL).
/// </summary>
public class DarajaPaymentGatewayService : IPaymentGatewayService, IDarajaManagementService
{
    private readonly HttpClient _httpClient;
    private readonly DarajaOptions _options;
    private readonly ILogger<DarajaPaymentGatewayService> _logger;

    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private string? _cachedToken;
    private DateTimeOffset _tokenExpiresAtUtc = DateTimeOffset.MinValue;

    public string ConfiguredEnvironment => _options.Environment;
    public string ConfiguredShortCode => _options.BusinessShortCode;

    public DarajaPaymentGatewayService(
        HttpClient httpClient,
        IOptions<DarajaOptions> options,
        ILogger<DarajaPaymentGatewayService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        if (_httpClient.BaseAddress is null)
        {
            _httpClient.BaseAddress = new Uri(_options.ResolveBaseUrl() + "/");
            _httpClient.Timeout = TimeSpan.FromSeconds(Math.Max(5, _options.TimeoutSeconds));
        }
    }

    public async Task<string> InitiatePushAsync(
        PaymentChannel channel,
        string customerPhone,
        decimal amount,
        string accountReference,
        CancellationToken cancellationToken = default)
    {
        var result = await InitiateStkPushDetailedAsync(
            customerPhone,
            amount,
            accountReference,
            $"Maji Ledger {channel}",
            cancellationToken);

        return result.CheckoutRequestId;
    }

    public async Task WarmUpAsync(CancellationToken ct = default)
    {
        EnsureOAuthConfigured();
        _ = await GetAccessTokenAsync(ct);
    }

    public async Task<DarajaOAuthTestResult> TestConnectionAsync(CancellationToken ct = default)
    {
        EnsureOAuthConfigured();
        var (token, expiresAt) = await AcquireAccessTokenAsync(forceRefresh: true, ct);
        var masked = token.Length > 6 ? $"{token[..4]}...{token[^2..]}" : "***";
        return new DarajaOAuthTestResult(
            Success: true,
            Environment: _options.Environment,
            BaseUrl: _options.ResolveBaseUrl(),
            ShortCode: _options.BusinessShortCode,
            ExpiresAtUtc: expiresAt,
            Message: $"Authenticated with Safaricom Daraja ({_options.Environment}). Access token {masked} valid until {expiresAt:u}.");
    }

    public async Task<DarajaStkPushResult> InitiateStkPushDetailedAsync(
        string customerPhone,
        decimal amount,
        string accountReference,
        string? transactionDesc = null,
        CancellationToken ct = default)
    {
        EnsureStkConfigured();

        var msisdn = NormalizeKenyanMsisdn(customerPhone);
        var wholeAmount = Math.Max(1, (int)Math.Ceiling(amount));
        var timestamp = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(3)).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        var rawPassword = $"{_options.BusinessShortCode.Trim()}{_options.Passkey}{timestamp}";
        var password = Convert.ToBase64String(Encoding.UTF8.GetBytes(rawPassword));

        var rawRef = string.IsNullOrWhiteSpace(_options.AccountReferencePrefix)
            ? accountReference
            : $"{_options.AccountReferencePrefix}{accountReference}";
        var sanitizedRef = new string(rawRef.Where(char.IsLetterOrDigit).ToArray());
        if (string.IsNullOrWhiteSpace(sanitizedRef)) sanitizedRef = "MajiWater";
        if (sanitizedRef.Length > 12) sanitizedRef = sanitizedRef[..12];

        var desc = string.IsNullOrWhiteSpace(transactionDesc) ? "Water Token" : transactionDesc.Trim();
        if (desc.Length > 13) desc = desc[..13];

        var payload = new
        {
            BusinessShortCode = _options.BusinessShortCode.Trim(),
            Password = password,
            Timestamp = timestamp,
            TransactionType = string.IsNullOrWhiteSpace(_options.TransactionType) ? "CustomerPayBillOnline" : _options.TransactionType.Trim(),
            Amount = wholeAmount,
            PartyA = msisdn,
            PartyB = _options.BusinessShortCode.Trim(),
            PhoneNumber = msisdn,
            CallBackURL = _options.CallbackUrl.Trim(),
            AccountReference = sanitizedRef,
            TransactionDesc = desc
        };

        var (statusCode, isSuccess, body) = await PostAuthorizedJsonAsync("mpesa/stkpush/v1/processrequest", payload, ct);

        if (!isSuccess)
        {
            _logger.LogError("Daraja STK Push HTTP {Status}: {Body}", statusCode, body);
            throw BuildDarajaGatewayException("M-Pesa Daraja STK Push", statusCode, body);
        }

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        var responseCode = GetJsonString(root, "ResponseCode");
        var responseDesc = GetJsonString(root, "ResponseDescription");
        var checkoutId = GetJsonString(root, "CheckoutRequestID");
        var merchantId = GetJsonString(root, "MerchantRequestID");
        var customerMessage = GetJsonString(root, "CustomerMessage");

        if (responseCode != "0" || string.IsNullOrWhiteSpace(checkoutId))
        {
            throw new ExternalGatewayException($"M-Pesa Daraja rejected STK Push ({responseCode}): {responseDesc ?? body}", statusCode, responseCode);
        }

        _logger.LogInformation("Daraja STK Push initiated: CheckoutRequestID={CheckoutId}, Phone={Phone}, Amount={Amount}",
            checkoutId, msisdn, wholeAmount);

        return new DarajaStkPushResult(
            merchantId ?? string.Empty,
            checkoutId,
            responseCode,
            responseDesc ?? "Success",
            customerMessage ?? "Success. Request accepted for processing");
    }

    public async Task<DarajaStkQueryResult> QueryStkPushStatusAsync(string checkoutRequestId, CancellationToken ct = default)
    {
        EnsureStkConfigured();
        if (string.IsNullOrWhiteSpace(checkoutRequestId))
            throw new ArgumentException("CheckoutRequestId is required.", nameof(checkoutRequestId));

        var timestamp = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(3)).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        var rawPassword = $"{_options.BusinessShortCode.Trim()}{_options.Passkey}{timestamp}";
        var password = Convert.ToBase64String(Encoding.UTF8.GetBytes(rawPassword));
        var payload = new
        {
            BusinessShortCode = _options.BusinessShortCode.Trim(),
            Password = password,
            Timestamp = timestamp,
            CheckoutRequestID = checkoutRequestId.Trim()
        };

        var (statusCode, _, body) = await PostAuthorizedJsonAsync("mpesa/stkpushquery/v1/query", payload, ct);

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        // Daraja returns errorCode 500.001.1001 ("The transaction is being processed" / "still under processing")
        // or ResultCode 4999 while awaiting customer PIN entry.
        var errorCode = GetJsonString(root, "errorCode");
        if (!string.IsNullOrWhiteSpace(errorCode))
        {
            var errMsg = GetJsonString(root, "errorMessage") ?? body;
            if (IsProcessingPendingMessage(errMsg))
            {
                return new DarajaStkQueryResult(false, false, checkoutRequestId, null, errMsg, body);
            }
            throw BuildDarajaGatewayException("Daraja STK Query", statusCode, body);
        }

        var resultCode = GetJsonString(root, "ResultCode");
        var resultDesc = GetJsonString(root, "ResultDesc") ?? GetJsonString(root, "ResponseDescription");

        if (string.IsNullOrWhiteSpace(resultCode) ||
            resultCode == "4999" ||
            IsProcessingPendingMessage(resultDesc))
        {
            return new DarajaStkQueryResult(false, false, checkoutRequestId, resultCode, resultDesc, body);
        }

        var succeeded = resultCode == "0";
        return new DarajaStkQueryResult(true, succeeded, checkoutRequestId, resultCode, resultDesc, body);
    }

    public async Task<DarajaRegisterC2BResult> RegisterC2BUrlsAsync(
        string? validationUrl = null,
        string? confirmationUrl = null,
        string? responseType = null,
        CancellationToken ct = default)
    {
        EnsureOAuthConfigured();

        var shortCode = !string.IsNullOrWhiteSpace(_options.C2BShortCode)
            ? _options.C2BShortCode.Trim()
            : _options.BusinessShortCode.Trim();
        var valUrl = !string.IsNullOrWhiteSpace(validationUrl) ? validationUrl.Trim() : _options.C2BValidationUrl.Trim();
        var confUrl = !string.IsNullOrWhiteSpace(confirmationUrl) ? confirmationUrl.Trim() : _options.C2BConfirmationUrl.Trim();
        var respType = !string.IsNullOrWhiteSpace(responseType) ? responseType.Trim()
            : (string.IsNullOrWhiteSpace(_options.C2BResponseType) ? "Completed" : _options.C2BResponseType.Trim());

        if (string.IsNullOrWhiteSpace(shortCode))
            throw new ExternalGatewayException("MpesaDaraja:BusinessShortCode or MpesaDaraja:C2BShortCode must be configured.");
        if (string.IsNullOrWhiteSpace(valUrl) || string.IsNullOrWhiteSpace(confUrl))
            throw new ValidationException("C2B ValidationUrl and ConfirmationUrl are required to register URLs with Safaricom Daraja.");

        ValidatePublicHttpsUrl(valUrl, "C2B ValidationUrl");
        ValidatePublicHttpsUrl(confUrl, "C2B ConfirmationUrl");

        var endpoint = string.Equals(_options.Environment, "Production", StringComparison.OrdinalIgnoreCase)
            ? "mpesa/c2b/v2/registerurl"
            : "mpesa/c2b/v1/registerurl";

        var payload = new
        {
            ShortCode = shortCode,
            ResponseType = respType,
            ConfirmationURL = confUrl,
            ValidationURL = valUrl
        };

        var (statusCode, isSuccess, body) = await PostAuthorizedJsonAsync(endpoint, payload, ct);

        if (!isSuccess)
        {
            throw BuildDarajaGatewayException("Daraja C2B RegisterURL", statusCode, body);
        }

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        var code = GetJsonString(root, "ResponseCode") ?? "0";
        var desc = GetJsonString(root, "ResponseDescription") ?? "Success";

        return new DarajaRegisterC2BResult(code is "0" or "00000000", code, desc, shortCode, valUrl, confUrl);
    }

    public static string NormalizeKenyanMsisdn(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            throw new ArgumentException("Phone number is required.", nameof(phone));

        var digits = new string(phone.Where(char.IsDigit).ToArray());

        if (digits.StartsWith("254") && digits.Length == 12)
            return digits;

        if (digits.StartsWith("0") && digits.Length == 10)
            return "254" + digits[1..];

        if ((digits.StartsWith("7") || digits.StartsWith("1")) && digits.Length == 9)
            return "254" + digits;

        throw new ArgumentException($"Invalid Kenyan M-Pesa phone number '{phone}'. Use 07XXXXXXXX, 01XXXXXXXX, or 2547XXXXXXXX.", nameof(phone));
    }

    private async Task<(int StatusCode, bool IsSuccess, string Body)> PostAuthorizedJsonAsync(
        string relativeUrl,
        object payload,
        CancellationToken ct)
    {
        var jsonPayload = JsonSerializer.Serialize(payload);
        var token = await GetAccessTokenAsync(ct);

        var result = await SendOnceAsync(relativeUrl, jsonPayload, token, ct);
        if (!result.IsSuccess && IsInvalidAccessTokenError(result.StatusCode, result.Body))
        {
            InvalidateCachedToken();
            var fresh = await AcquireAccessTokenAsync(forceRefresh: true, ct);
            result = await SendOnceAsync(relativeUrl, jsonPayload, fresh.Token, ct);
        }

        return result;
    }

    private async Task<(int StatusCode, bool IsSuccess, string Body)> SendOnceAsync(
        string relativeUrl,
        string jsonPayload,
        string token,
        CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, relativeUrl);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            req.Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            try
            {
                using var resp = await _httpClient.SendAsync(req, ct);
                var body = await resp.Content.ReadAsStringAsync(ct);
                return ((int)resp.StatusCode, resp.IsSuccessStatusCode, body);
            }
            catch (HttpRequestException ex) when (attempt < 2 && ex.InnerException is System.Net.Sockets.SocketException && !ct.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Transient Daraja socket/DNS error on {RelativeUrl}; retrying once in 250ms.", relativeUrl);
                await Task.Delay(250, ct);
            }
        }
    }

    private void InvalidateCachedToken()
    {
        _cachedToken = null;
        _tokenExpiresAtUtc = DateTimeOffset.MinValue;
    }

    private static bool IsInvalidAccessTokenError(int statusCode, string body)
    {
        if (statusCode == 401)
            return true;
        if (string.IsNullOrWhiteSpace(body))
            return false;
        return body.Contains("404.001.03", StringComparison.OrdinalIgnoreCase) ||
               body.Contains("Invalid Access Token", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsProcessingPendingMessage(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return false;
        return message.Contains("being processed", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("under processing", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<string> GetAccessTokenAsync(CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(_cachedToken) && DateTimeOffset.UtcNow < _tokenExpiresAtUtc)
            return _cachedToken;

        var (token, _) = await AcquireAccessTokenAsync(forceRefresh: false, ct);
        return token;
    }

    private async Task<(string Token, DateTimeOffset ExpiresAtUtc)> AcquireAccessTokenAsync(bool forceRefresh, CancellationToken ct)
    {
        await _tokenLock.WaitAsync(ct);
        try
        {
            if (!forceRefresh && !string.IsNullOrWhiteSpace(_cachedToken) && DateTimeOffset.UtcNow < _tokenExpiresAtUtc)
                return (_cachedToken, _tokenExpiresAtUtc);

            var credentials = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{_options.ConsumerKey.Trim()}:{_options.ConsumerSecret.Trim()}"));
            HttpResponseMessage? resp = null;
            string body = string.Empty;
            for (var attempt = 1; ; attempt++)
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, "oauth/v1/generate?grant_type=client_credentials");
                req.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);

                try
                {
                    resp = await _httpClient.SendAsync(req, ct);
                    body = await resp.Content.ReadAsStringAsync(ct);
                    break;
                }
                catch (HttpRequestException ex) when (attempt < 2 && ex.InnerException is System.Net.Sockets.SocketException && !ct.IsCancellationRequested)
                {
                    _logger.LogWarning(ex, "Transient Daraja OAuth DNS/socket error; retrying once in 250ms.");
                    await Task.Delay(250, ct);
                }
            }

            using (resp)
            {
                if (!resp.IsSuccessStatusCode)
                {
                    _logger.LogError("Daraja OAuth failed ({Status}): {Body}", (int)resp.StatusCode, body);
                    throw BuildDarajaGatewayException("Daraja OAuth authentication", (int)resp.StatusCode, body);
                }

                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;
                var accessToken = GetJsonString(root, "access_token");
                var expiresInStr = GetJsonString(root, "expires_in");

                if (string.IsNullOrWhiteSpace(accessToken))
                    throw new ExternalGatewayException($"Daraja OAuth response did not include access_token: {body}", (int)resp.StatusCode);

                var expiresSeconds = int.TryParse(expiresInStr, out var secs) && secs > 120 ? secs - 60 : 3000;
                _cachedToken = accessToken;
                _tokenExpiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(expiresSeconds);

                return (_cachedToken, _tokenExpiresAtUtc);
            }
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private void EnsureOAuthConfigured()
    {
        if (string.IsNullOrWhiteSpace(_options.ConsumerKey) || string.IsNullOrWhiteSpace(_options.ConsumerSecret))
            throw new ExternalGatewayException("MpesaDaraja:ConsumerKey and MpesaDaraja:ConsumerSecret must be configured in User Secrets or environment variables.");
    }

    private void EnsureStkConfigured()
    {
        EnsureOAuthConfigured();
        if (string.IsNullOrWhiteSpace(_options.BusinessShortCode) || string.IsNullOrWhiteSpace(_options.Passkey))
            throw new ExternalGatewayException("MpesaDaraja:BusinessShortCode and MpesaDaraja:Passkey must be configured.");
        if (string.IsNullOrWhiteSpace(_options.CallbackUrl))
            throw new ExternalGatewayException("MpesaDaraja:CallbackUrl must be configured with a public HTTPS URL (e.g. your tunnel or domain + /api/v1/payments/daraja/stk-callback).");
    }

    private static void ValidatePublicHttpsUrl(string url, string label)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            uri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationException(
                $"Safaricom Daraja requires a public HTTPS URL for {label} (received '{url}'). Open the portal via your HTTPS DevTunnel or enter your public HTTPS base URL instead of localhost.");
        }
    }

    private static ExternalGatewayException BuildDarajaGatewayException(string operation, int statusCode, string body)
    {
        var (errorCode, err) = ParseDarajaError(body);
        var message = $"{operation} failed ({statusCode}): {err}";

        if (string.Equals(errorCode, "404.001.03", StringComparison.OrdinalIgnoreCase) ||
            err.Contains("Invalid Access Token", StringComparison.OrdinalIgnoreCase))
        {
            message += " — OAuth authentication succeeded, so verify on developer.safaricom.co.ke (My Apps → Products tab) that 'Lipa Na M-Pesa Sandbox' / 'M-Pesa Express' is attached and active for this app.";
        }
        else if (string.Equals(errorCode, "500.003.1001", StringComparison.OrdinalIgnoreCase) ||
                 err.Contains("currently unreachable", StringComparison.OrdinalIgnoreCase))
        {
            message += " — Safaricom's Sandbox C2B simulator is temporarily unavailable upstream (STK Push testing does not depend on C2B registration).";
        }
        else if (err.Contains("Invalid ValidationURL", StringComparison.OrdinalIgnoreCase) ||
                 err.Contains("Invalid ConfirmationURL", StringComparison.OrdinalIgnoreCase))
        {
            message += " — Safaricom requires public HTTPS URLs (localhost is rejected).";
        }

        return new ExternalGatewayException(message, statusCode, errorCode);
    }

    private static (string? ErrorCode, string ErrorMessage) ParseDarajaError(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return (null, "Empty response from Safaricom Daraja.");
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var code = GetJsonString(root, "errorCode") ?? GetJsonString(root, "ResponseCode");
            var msg = GetJsonString(root, "errorMessage")
                ?? GetJsonString(root, "ResponseDescription")
                ?? GetJsonString(root, "ResultDesc")
                ?? body;
            return (code, msg);
        }
        catch
        {
            return (null, body);
        }
    }

    private static string? GetJsonString(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var prop))
            return null;
        return prop.ValueKind switch
        {
            JsonValueKind.String => prop.GetString(),
            JsonValueKind.Number => prop.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }
}
