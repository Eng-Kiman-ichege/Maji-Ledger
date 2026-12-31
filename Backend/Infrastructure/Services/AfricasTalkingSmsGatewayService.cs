using System.Net.Http.Headers;
using System.Text.Json;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MajiLedger.Infrastructure.Services;

internal static class SmsSenderResolver
{
    public const string SystemSettingKey = "SmsGateway:SenderId";
    private static readonly object CacheLock = new();
    private static string? _cachedValue;
    private static DateTime _cacheExpiresAtUtc = DateTime.MinValue;

    public static async Task<string> ResolveAsync(
        IServiceScopeFactory? scopeFactory,
        string configuredSenderId,
        CancellationToken ct)
    {
        if (scopeFactory != null)
        {
            var now = DateTime.UtcNow;
            lock (CacheLock)
            {
                if (now < _cacheExpiresAtUtc)
                {
                    return !string.IsNullOrWhiteSpace(_cachedValue)
                        ? _cachedValue!
                        : (configuredSenderId?.Trim() ?? string.Empty);
                }
            }

            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetService<IApplicationDbContext>();
                if (db != null)
                {
                    var overrideValue = await db.SystemSettings
                        .AsNoTracking()
                        .Where(s => s.Key == SystemSettingKey)
                        .Select(s => s.Value)
                        .FirstOrDefaultAsync(ct);

                    var resolved = !string.IsNullOrWhiteSpace(overrideValue) ? overrideValue.Trim() : null;
                    lock (CacheLock)
                    {
                        _cachedValue = resolved;
                        _cacheExpiresAtUtc = DateTime.UtcNow.AddSeconds(15);
                    }

                    if (!string.IsNullOrWhiteSpace(resolved))
                        return resolved;
                }
            }
            catch
            {
                // Fall back to configuration if DB lookup is unavailable during tests or startup
            }
        }

        return configuredSenderId?.Trim() ?? string.Empty;
    }
}

public class SmsGatewayOptions
{
    public const string SectionName = "SmsGateway";

    public bool Enabled { get; set; }
    /// <summary>"AdvantaAfrica" or "AfricasTalking".</summary>
    public string Provider { get; set; } = "AfricasTalking";
    /// <summary>"Sandbox" or "Production".</summary>
    public string Environment { get; set; } = "Sandbox";
    /// <summary>Optional URL override; defaults to the configured provider endpoint.</summary>
    public string BaseUrl { get; set; } = string.Empty;
    /// <summary>Advanta Africa Partner ID (e.g. 18082).</summary>
    public string PartnerId { get; set; } = string.Empty;
    /// <summary>Africa's Talking username (e.g. "sandbox").</summary>
    public string Username { get; set; } = "sandbox";
    public string ApiKey { get; set; } = string.Empty;
    /// <summary>Approved Sender ID / Shortcode (e.g. "Maji Ledger").</summary>
    public string SenderId { get; set; } = string.Empty;
    /// <summary>Optional fallback approved Sender ID used only if the primary Sender ID is rejected by the gateway.</summary>
    public string FallbackSenderId { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 20;

    public string ResolveEndpointUrl()
    {
        if (!string.IsNullOrWhiteSpace(BaseUrl))
            return BaseUrl.Trim();

        if (Provider.Contains("Advanta", StringComparison.OrdinalIgnoreCase))
            return "https://quicksms.advantasms.com/api/services/sendsms/";

        return string.Equals(Environment, "Production", StringComparison.OrdinalIgnoreCase)
            ? "https://api.africastalking.com/version1/messaging"
            : "https://api.sandbox.africastalking.com/version1/messaging";
    }
}

/// <summary>
/// Live HTTP adapter for Africa's Talking REST SMS API (Sandbox &amp; Production).
/// Automatically formats Kenyan mobile numbers to E.164 (+254...) before dispatch.
/// </summary>
public class AfricasTalkingSmsGatewayService : ISmsGatewayService, ISmsGatewayAdminService
{
    private readonly HttpClient _httpClient;
    private readonly SmsGatewayOptions _options;
    private readonly ILogger<AfricasTalkingSmsGatewayService> _logger;
    private readonly IServiceScopeFactory? _scopeFactory;

    public AfricasTalkingSmsGatewayService(
        HttpClient httpClient,
        IOptions<SmsGatewayOptions> options,
        ILogger<AfricasTalkingSmsGatewayService> logger,
        IServiceScopeFactory? scopeFactory = null)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
        _scopeFactory = scopeFactory;
        _httpClient.Timeout = TimeSpan.FromSeconds(Math.Max(5, _options.TimeoutSeconds));
    }

    public Task<string> SendSmsAsync(
        string recipientPhone,
        string message,
        CancellationToken cancellationToken = default)
        => SendSmsWithSenderAsync(recipientPhone, message, null, cancellationToken);

    public async Task<string> SendSmsWithSenderAsync(
        string recipientPhone,
        string message,
        string? senderIdOverride,
        CancellationToken cancellationToken = default)
    {
        var result = await SendSmsDetailedWithSenderAsync(recipientPhone, message, senderIdOverride, cancellationToken);
        if (!result.Success)
            throw new ExternalGatewayException(result.ErrorMessage ?? "Africa's Talking SMS dispatch failed.");

        return result.MessageId ?? $"AT-{Guid.NewGuid():N}"[..16];
    }

    public Task<SmsSendDetailResult> SendSmsDetailedAsync(
        string recipientPhone,
        string message,
        CancellationToken ct = default)
        => SendSmsDetailedWithSenderAsync(recipientPhone, message, null, ct);

    private async Task<SmsSendDetailResult> SendSmsDetailedWithSenderAsync(
        string recipientPhone,
        string message,
        string? senderIdOverride,
        CancellationToken ct = default)
    {
        EnsureConfigured();

        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("SMS message body is required.", nameof(message));

        var normalizedPhone = NormalizeE164KenyanPhone(recipientPhone);
        var endpoint = _options.ResolveEndpointUrl();

        var formPairs = new List<KeyValuePair<string, string>>
        {
            new("username", _options.Username.Trim()),
            new("to", normalizedPhone),
            new("message", message.Trim())
        };

        var activeSenderId = !string.IsNullOrWhiteSpace(senderIdOverride)
            ? senderIdOverride.Trim()
            : await SmsSenderResolver.ResolveAsync(_scopeFactory, _options.SenderId, ct);
        if (!string.IsNullOrWhiteSpace(activeSenderId))
        {
            formPairs.Add(new("from", activeSenderId));
        }

        using var req = new HttpRequestMessage(HttpMethod.Post, endpoint);
        req.Headers.Add("apiKey", _options.ApiKey.Trim());
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        req.Content = new FormUrlEncodedContent(formPairs);

        using var resp = await _httpClient.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);

        if (!resp.IsSuccessStatusCode)
        {
            _logger.LogError("Africa's Talking SMS HTTP {Status}: {Body}", (int)resp.StatusCode, body);
            return new SmsSendDetailResult(
                Success: false,
                Provider: _options.Provider,
                Environment: _options.Environment,
                RecipientPhone: normalizedPhone,
                MessageId: null,
                Status: $"HTTP {(int)resp.StatusCode}",
                Cost: null,
                ErrorMessage: $"SMS Gateway HTTP {(int)resp.StatusCode}: {body}");
        }

        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.TryGetProperty("SMSMessageData", out var data) &&
                data.TryGetProperty("Recipients", out var recipients) &&
                recipients.ValueKind == JsonValueKind.Array &&
                recipients.GetArrayLength() > 0)
            {
                var first = recipients[0];
                var status = first.TryGetProperty("status", out var sProp) ? sProp.GetString() ?? "Unknown" : "Unknown";
                var statusCode = first.TryGetProperty("statusCode", out var scProp) && scProp.ValueKind == JsonValueKind.Number
                    ? scProp.GetInt32()
                    : 0;
                var messageId = first.TryGetProperty("messageId", out var mProp) ? mProp.GetString() : null;
                var cost = first.TryGetProperty("cost", out var cProp) ? cProp.GetString() : null;

                // Africa's Talking status codes: 100 = Processed, 101 = Sent, 102 = Queued
                var ok = statusCode is 100 or 101 or 102
                    || status.Equals("Success", StringComparison.OrdinalIgnoreCase)
                    || status.Equals("Sent", StringComparison.OrdinalIgnoreCase)
                    || status.Equals("Queued", StringComparison.OrdinalIgnoreCase);

                _logger.LogInformation("SMS dispatch to {Phone} -> {Status} ({Code}), MessageId={MessageId}, Cost={Cost}",
                    normalizedPhone, status, statusCode, messageId, cost);

                return new SmsSendDetailResult(
                    Success: ok,
                    Provider: _options.Provider,
                    Environment: _options.Environment,
                    RecipientPhone: normalizedPhone,
                    MessageId: messageId,
                    Status: $"{status} ({statusCode})",
                    Cost: cost,
                    ErrorMessage: ok ? null : $"Africa's Talking rejected SMS: {status} (code {statusCode})");
            }

            return new SmsSendDetailResult(
                Success: false,
                Provider: _options.Provider,
                Environment: _options.Environment,
                RecipientPhone: normalizedPhone,
                MessageId: null,
                Status: "InvalidResponse",
                Cost: null,
                ErrorMessage: $"Unexpected SMS Gateway response: {body}");
        }
        catch (JsonException)
        {
            return new SmsSendDetailResult(
                Success: false,
                Provider: _options.Provider,
                Environment: _options.Environment,
                RecipientPhone: normalizedPhone,
                MessageId: null,
                Status: "ParseError",
                Cost: null,
                ErrorMessage: $"Non-JSON SMS Gateway response: {body}");
        }
    }

    public static string NormalizeE164KenyanPhone(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            throw new ArgumentException("Recipient phone number is required.", nameof(phone));

        var trimmed = phone.Trim().Replace(" ", "").Replace("-", "");
        var digits = new string(trimmed.Where(char.IsDigit).ToArray());

        if (digits.StartsWith("254") && digits.Length == 12)
            return "+" + digits;

        if (digits.StartsWith("0") && digits.Length == 10)
            return "+254" + digits[1..];

        if ((digits.StartsWith("7") || digits.StartsWith("1")) && digits.Length == 9)
            return "+254" + digits;

        if (trimmed.StartsWith("+") && digits.Length >= 10)
            return "+" + digits;

        return trimmed.StartsWith("+") ? trimmed : "+" + digits;
    }

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(_options.Username))
            throw new ExternalGatewayException("SmsGateway:Username must be configured (use 'sandbox' for Africa's Talking Sandbox).");
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new ExternalGatewayException("SmsGateway:ApiKey must be configured in User Secrets or environment variables.");
    }
}
