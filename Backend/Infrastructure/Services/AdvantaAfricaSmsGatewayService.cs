using System.Text;
using System.Text.Json;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MajiLedger.Infrastructure.Services;

/// <summary>
/// Live HTTP adapter for Advanta Africa Ltd Bulk SMS API (<c>quicksms.advantasms.com/api/services/sendsms/</c>).
/// Formats mobile numbers as <c>2547XXXXXXXX</c> and dispatches prepaid water token SMS notifications.
/// </summary>
public class AdvantaAfricaSmsGatewayService : ISmsGatewayService, ISmsGatewayAdminService
{
    private readonly HttpClient _httpClient;
    private readonly SmsGatewayOptions _options;
    private readonly ILogger<AdvantaAfricaSmsGatewayService> _logger;

    public AdvantaAfricaSmsGatewayService(
        HttpClient httpClient,
        IOptions<SmsGatewayOptions> options,
        ILogger<AdvantaAfricaSmsGatewayService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
        _httpClient.Timeout = TimeSpan.FromSeconds(Math.Max(5, _options.TimeoutSeconds));
    }

    public async Task<string> SendSmsAsync(
        string recipientPhone,
        string message,
        CancellationToken cancellationToken = default)
    {
        var result = await SendSmsDetailedAsync(recipientPhone, message, cancellationToken);
        if (!result.Success)
            throw new ExternalGatewayException(result.ErrorMessage ?? "Advanta Africa SMS dispatch failed.");

        return result.MessageId ?? $"ADV-{Guid.NewGuid():N}"[..16];
    }

    public async Task<SmsSendDetailResult> SendSmsDetailedAsync(
        string recipientPhone,
        string message,
        CancellationToken ct = default)
    {
        var (partnerId, apiKey, senderId) = EnsureConfigured();

        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("SMS message body is required.", nameof(message));

        var mobile = NormalizeAdvantaMobile(recipientPhone);
        var endpoint = _options.ResolveEndpointUrl();

        var payload = new
        {
            apikey = apiKey,
            partnerID = partnerId,
            message = message.Trim(),
            shortcode = senderId,
            mobile
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, endpoint);
        req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var resp = await _httpClient.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);

        if (!resp.IsSuccessStatusCode)
        {
            _logger.LogError("Advanta Africa SMS HTTP {Status}: {Body}", (int)resp.StatusCode, body);
            return new SmsSendDetailResult(
                Success: false,
                Provider: "AdvantaAfrica",
                Environment: _options.Environment,
                RecipientPhone: mobile,
                MessageId: null,
                Status: $"HTTP {(int)resp.StatusCode}",
                Cost: null,
                ErrorMessage: $"Advanta Africa HTTP {(int)resp.StatusCode}: {body}");
        }

        return ParseAdvantaResponse(body, mobile);
    }

    private SmsSendDetailResult ParseAdvantaResponse(string body, string mobile)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            JsonElement item = root;
            if (root.TryGetProperty("responses", out var responses) &&
                responses.ValueKind == JsonValueKind.Array &&
                responses.GetArrayLength() > 0)
            {
                item = responses[0];
            }

            // Advanta's API documentation/live gateway can emit either "response-code" or "respose-code"
            var code = TryReadInt(item, "response-code")
                ?? TryReadInt(item, "respose-code")
                ?? TryReadInt(root, "response-code")
                ?? TryReadInt(root, "respose-code");

            var desc = TryReadString(item, "response-description")
                ?? TryReadString(root, "response-description")
                ?? TryReadString(root, "message")
                ?? (code == 200 ? "Success" : "Unknown response");

            var messageId = TryReadString(item, "messageid");
            var ok = code == 200;

            _logger.LogInformation(
                "Advanta SMS dispatch to {Phone} -> Code={Code} ({Desc}), MessageId={MessageId}",
                mobile, code, desc, messageId);

            return new SmsSendDetailResult(
                Success: ok,
                Provider: "AdvantaAfrica",
                Environment: _options.Environment,
                RecipientPhone: mobile,
                MessageId: messageId,
                Status: code.HasValue ? $"{desc} ({code})" : desc,
                Cost: null,
                ErrorMessage: ok ? null : $"Advanta Africa rejected SMS ({code?.ToString() ?? "Error"}): {desc}");
        }
        catch (JsonException)
        {
            return new SmsSendDetailResult(
                Success: false,
                Provider: "AdvantaAfrica",
                Environment: _options.Environment,
                RecipientPhone: mobile,
                MessageId: null,
                Status: "ParseError",
                Cost: null,
                ErrorMessage: $"Non-JSON response from Advanta Africa: {body}");
        }
    }

    public static string NormalizeAdvantaMobile(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            throw new ArgumentException("Recipient phone number is required.", nameof(phone));

        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if ((digits.StartsWith("254") && digits.Length == 12) ||
            (digits.StartsWith("0") && digits.Length == 10) ||
            ((digits.StartsWith("7") || digits.StartsWith("1")) && digits.Length == 9))
        {
            return DarajaPaymentGatewayService.NormalizeKenyanMsisdn(phone);
        }

        if (digits.Length >= 10)
            return digits;

        throw new ArgumentException(
            $"Invalid mobile phone number '{phone}'. Use 07XXXXXXXX, 01XXXXXXXX, or 2547XXXXXXXX.",
            nameof(phone));
    }

    private (string PartnerId, string ApiKey, string SenderId) EnsureConfigured()
    {
        var partnerId = !string.IsNullOrWhiteSpace(_options.PartnerId)
            ? _options.PartnerId.Trim()
            : (!string.IsNullOrWhiteSpace(_options.Username) && _options.Username.All(char.IsDigit)
                ? _options.Username.Trim()
                : string.Empty);

        if (string.IsNullOrWhiteSpace(partnerId))
            throw new ExternalGatewayException("SmsGateway:PartnerId is required for Advanta Africa (e.g. 18082 from your Advanta dashboard).");
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new ExternalGatewayException("SmsGateway:ApiKey must be set to your Advanta Africa API key in User Secrets.");
        if (string.IsNullOrWhiteSpace(_options.SenderId))
            throw new ExternalGatewayException("SmsGateway:SenderId must be set to your approved Advanta Sender ID / Shortcode (check Sender IDs in your Advanta dashboard, e.g. AdvantaSMS or SpaceKC).");

        return (partnerId, _options.ApiKey.Trim(), _options.SenderId.Trim());
    }

    private static int? TryReadInt(JsonElement el, string name)
    {
        if (el.ValueKind != JsonValueKind.Object || !el.TryGetProperty(name, out var prop))
            return null;
        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out var val))
            return val;
        if (prop.ValueKind == JsonValueKind.String && int.TryParse(prop.GetString(), out var parsed))
            return parsed;
        return null;
    }

    private static string? TryReadString(JsonElement el, string name)
    {
        if (el.ValueKind != JsonValueKind.Object || !el.TryGetProperty(name, out var prop))
            return null;
        return prop.ValueKind switch
        {
            JsonValueKind.String => prop.GetString(),
            JsonValueKind.Number => prop.GetRawText(),
            _ => null
        };
    }
}
