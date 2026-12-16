using System.Globalization;
using System.Text.Json;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MajiLedger.Infrastructure.Services;

public class StsVendingOptions
{
    public const string SectionName = "StsVending";

    public bool Enabled { get; set; }
    /// <summary>Official API base URL, e.g. http://120.26.4.119:9094 (or :9091 for test preview).</summary>
    public string BaseUrl { get; set; } = "http://120.26.4.119:9094";
    public string UserId { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    /// <summary>1 = Electric, 2 = Water (default 2).</summary>
    public int MeterType { get; set; } = 2;
    /// <summary>0 = vend by currency amount, 1 = vend by water quantity m³ (default 1).</summary>
    public int VendingType { get; set; } = 1;
    public string DefaultUseTypeId { get; set; } = "RES01";
    public int TimeoutSeconds { get; set; } = 30;
}

public record StsUseTypeDto(
    string Id,
    string Name,
    int MeterType,
    decimal Price,
    decimal Vat);

public record StsMeterContractDto(
    string? MeterCode,
    string? Address,
    string? CustomerName,
    string? RawJson);

/// <summary>
/// Live HTTP client for the official STS Selling Water System API (port 9094 / 9091).
/// Consumes /api/Power/* and /api/UseType/* endpoints directly without browser session/CAPTCHA.
/// </summary>
public class HttpStsTokenService : IStsTokenService, IStsManagementService
{
    private readonly HttpClient _httpClient;
    private readonly StsVendingOptions _options;
    private readonly ILogger<HttpStsTokenService> _logger;

    public HttpStsTokenService(
        HttpClient httpClient,
        IOptions<StsVendingOptions> options,
        ILogger<HttpStsTokenService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        if (_httpClient.BaseAddress is null && !string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            _httpClient.BaseAddress = new Uri(_options.BaseUrl.TrimEnd('/') + "/");
            _httpClient.Timeout = TimeSpan.FromSeconds(Math.Max(5, _options.TimeoutSeconds));
        }
    }

    /// <summary>
    /// Calls GET /api/Power/GetVendingToken to generate a 20-digit STS recharge token.
    /// </summary>
    public async Task<string> GenerateTokenAsync(string meterNumber, decimal units, CancellationToken cancellationToken = default)
    {
        var result = await VendDetailedAsync(meterNumber, units, _options.VendingType, cancellationToken);
        return result.Token;
    }

    /// <summary>
    /// Calls GET /api/Power/GetVendingToken with explicit VendingType (0 = amount, 1 = quantity m³).
    /// </summary>
    public async Task<StsVendDetailResult> VendDetailedAsync(
        string meterNumber,
        decimal amountOrQuantity,
        int vendingType,
        CancellationToken ct = default)
    {
        EnsureConfigured();

        if (amountOrQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(amountOrQuantity), "Vended amount or quantity must be greater than zero.");

        var qty = Math.Round(amountOrQuantity, 3).ToString("0.###", CultureInfo.InvariantCulture);
        var url =
            $"api/Power/GetVendingToken" +
            $"?UserId={Uri.EscapeDataString(_options.UserId)}" +
            $"&Password={Uri.EscapeDataString(_options.Password)}" +
            $"&MeterType={_options.MeterType}" +
            $"&MeterCode={Uri.EscapeDataString(meterNumber)}" +
            $"&AmountOrQuantity={Uri.EscapeDataString(qty)}" +
            $"&VendingType={vendingType}";

        var body = await SendGetAsync(url, $"GetVendingToken({meterNumber})", ct);
        var token = ExtractToken(body);
        if (string.IsNullOrWhiteSpace(token))
        {
            _logger.LogError("STS GetVendingToken did not return a token for meter {MeterNumber}.", meterNumber);
            throw new InvalidOperationException("STS API response did not contain a valid token.");
        }

        string? tariff = null;
        decimal? serviceCharge = null;
        decimal? vendingAmount = null;
        decimal? vendingQuantity = null;
        string meterCode = meterNumber;

        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.TryGetProperty("Data", out var data) && data.ValueKind == JsonValueKind.Object)
        {
            if (data.TryGetProperty("MeterCode", out var mc) && mc.ValueKind == JsonValueKind.String)
                meterCode = mc.GetString() ?? meterNumber;
            if (data.TryGetProperty("Tariff", out var tf) && tf.ValueKind == JsonValueKind.String)
                tariff = tf.GetString();
            if (data.TryGetProperty("ServiceCharge", out var sc) && sc.TryGetDecimal(out var scVal))
                serviceCharge = scVal;
            if (data.TryGetProperty("VendingAmount", out var va) && va.TryGetDecimal(out var vaVal))
                vendingAmount = vaVal;
            if (data.TryGetProperty("VendingQuantity", out var vq) && vq.TryGetDecimal(out var vqVal))
                vendingQuantity = vqVal;
        }

        return new StsVendDetailResult(
            FormatStsToken(token),
            meterCode,
            tariff,
            serviceCharge,
            vendingAmount,
            vendingQuantity,
            "Live");
    }

    /// <summary>
    /// Calls GET /api/Power/GetClearCreditToken to generate a clear-credit maintenance token.
    /// </summary>
    public async Task<string> GetClearCreditTokenAsync(string meterNumber, CancellationToken ct = default)
    {
        EnsureConfigured();
        var url =
            $"api/Power/GetClearCreditToken" +
            $"?UserId={Uri.EscapeDataString(_options.UserId)}" +
            $"&Password={Uri.EscapeDataString(_options.Password)}" +
            $"&MeterCode={Uri.EscapeDataString(meterNumber)}" +
            $"&MeterType={_options.MeterType}";

        var body = await SendGetAsync(url, $"GetClearCreditToken({meterNumber})", ct);
        return FormatStsToken(ExtractToken(body) ?? throw new InvalidOperationException("Clear credit token missing in response."));
    }

    /// <summary>
    /// Calls GET /api/Power/GetClearTamperSignToken to generate a clear-tamper maintenance token.
    /// </summary>
    public async Task<string> GetClearTamperTokenAsync(string meterNumber, CancellationToken ct = default)
    {
        EnsureConfigured();
        var url =
            $"api/Power/GetClearTamperSignToken" +
            $"?UserId={Uri.EscapeDataString(_options.UserId)}" +
            $"&Password={Uri.EscapeDataString(_options.Password)}" +
            $"&MeterCode={Uri.EscapeDataString(meterNumber)}" +
            $"&MeterType={_options.MeterType}";

        var body = await SendGetAsync(url, $"GetClearTamperSignToken({meterNumber})", ct);
        return FormatStsToken(ExtractToken(body) ?? throw new InvalidOperationException("Clear tamper token missing in response."));
    }

    /// <summary>
    /// Calls GET /api/Power/GetContractInfo to retrieve meter contract details.
    /// </summary>
    public async Task<string> GetContractInfoRawAsync(string meterNumber, CancellationToken ct = default)
    {
        EnsureConfigured();
        var url =
            $"api/Power/GetContractInfo" +
            $"?UserId={Uri.EscapeDataString(_options.UserId)}" +
            $"&Password={Uri.EscapeDataString(_options.Password)}" +
            $"&MeterType={_options.MeterType}" +
            $"&MeterCode={Uri.EscapeDataString(meterNumber)}";

        return await SendGetAsync(url, $"GetContractInfo({meterNumber})", ct);
    }

    /// <summary>
    /// Calls POST /api/Power/MeterRegister (multipart/form-data) to register a meter in the STS platform.
    /// </summary>
    public async Task<string> RegisterMeterAsync(
        string meterNumber,
        string customerName,
        string? address = null,
        string? useTypeId = null,
        CancellationToken ct = default)
    {
        EnsureConfigured();

        using var form = new MultipartFormDataContent
        {
            { new StringContent(_options.UserId), "UserId" },
            { new StringContent(_options.Password), "Password" },
            { new StringContent(string.IsNullOrWhiteSpace(useTypeId) ? _options.DefaultUseTypeId : useTypeId), "UseTypeId" },
            { new StringContent(meterNumber), "MeterCode" },
            { new StringContent(_options.MeterType.ToString(CultureInfo.InvariantCulture)), "MeterType" },
            { new StringContent(customerName), "CustomerName" },
            { new StringContent(address ?? string.Empty), "Address" }
        };

        using var response = await _httpClient.PostAsync("api/Power/MeterRegister", form, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        ValidateApiResponse(body, response.IsSuccessStatusCode, (int)response.StatusCode, $"MeterRegister({meterNumber})");
        return body;
    }

    /// <summary>
    /// Calls GET /api/UseType/UseTypeList to read tariff/use-type definitions from the STS platform.
    /// </summary>
    public async Task<string> GetUseTypesRawAsync(CancellationToken ct = default)
    {
        EnsureConfigured();
        var url =
            $"api/UseType/UseTypeList" +
            $"?userid={Uri.EscapeDataString(_options.UserId)}" +
            $"&password={Uri.EscapeDataString(_options.Password)}";

        return await SendGetAsync(url, "UseTypeList", ct);
    }

    public async Task<string> AddUseTypeAsync(
        string useTypeId,
        string useTypeName,
        decimal price,
        decimal vat,
        CancellationToken ct = default)
    {
        EnsureConfigured();

        using var form = new MultipartFormDataContent
        {
            { new StringContent(_options.UserId), "UserId" },
            { new StringContent(_options.Password), "Password" },
            { new StringContent(useTypeId), "UseTypeId" },
            { new StringContent(useTypeName), "UseTypeName" },
            { new StringContent(_options.MeterType.ToString(CultureInfo.InvariantCulture)), "MeterType" },
            { new StringContent(price.ToString("0.###", CultureInfo.InvariantCulture)), "Price" },
            { new StringContent(vat.ToString("0.###", CultureInfo.InvariantCulture)), "Vat" }
        };

        using var response = await _httpClient.PostAsync("api/UseType/AddUseType", form, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        ValidateApiResponse(body, response.IsSuccessStatusCode, (int)response.StatusCode, $"AddUseType({useTypeId})");
        return body;
    }

    public async Task<string> UpdateUseTypeAsync(
        string useTypeId,
        decimal price,
        decimal vat,
        CancellationToken ct = default)
    {
        EnsureConfigured();

        using var form = new MultipartFormDataContent
        {
            { new StringContent(_options.UserId), "UserId" },
            { new StringContent(_options.Password), "Password" },
            { new StringContent(useTypeId), "UseTypeId" },
            { new StringContent(price.ToString("0.###", CultureInfo.InvariantCulture)), "Price" },
            { new StringContent(vat.ToString("0.###", CultureInfo.InvariantCulture)), "Vat" }
        };

        using var response = await _httpClient.PostAsync("api/UseType/UpdateUseType", form, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        ValidateApiResponse(body, response.IsSuccessStatusCode, (int)response.StatusCode, $"UpdateUseType({useTypeId})");
        return body;
    }

    public async Task<string> DeleteUseTypeAsync(string useTypeId, CancellationToken ct = default)
    {
        EnsureConfigured();

        using var form = new MultipartFormDataContent
        {
            { new StringContent(_options.UserId), "UserId" },
            { new StringContent(_options.Password), "Password" },
            { new StringContent(useTypeId), "UseTypeId" }
        };

        using var response = await _httpClient.PostAsync("api/UseType/DeleteUseType", form, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        ValidateApiResponse(body, response.IsSuccessStatusCode, (int)response.StatusCode, $"DeleteUseType({useTypeId})");
        return body;
    }

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(_options.BaseUrl))
            throw new ExternalGatewayException("StsVending:BaseUrl is not configured.");
        if (string.IsNullOrWhiteSpace(_options.UserId) || string.IsNullOrWhiteSpace(_options.Password))
            throw new ExternalGatewayException("StsVending:UserId and StsVending:Password must be configured via User Secrets or environment variables.");
    }

    private async Task<string> SendGetAsync(string relativeUrl, string operation, CancellationToken ct)
    {
        using var response = await _httpClient.GetAsync(relativeUrl, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        ValidateApiResponse(body, response.IsSuccessStatusCode, (int)response.StatusCode, operation);
        return body;
    }

    private void ValidateApiResponse(string body, bool isHttpSuccess, int statusCode, string operation)
    {
        if (!isHttpSuccess)
        {
            _logger.LogError("STS API {Operation} failed with HTTP {StatusCode}.", operation, statusCode);
            throw new ExternalGatewayException($"STS API {operation} failed with HTTP {statusCode}.", statusCode);
        }

        if (string.IsNullOrWhiteSpace(body)) return;

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        if (root.TryGetProperty("Code", out var codeEl) && codeEl.ValueKind == JsonValueKind.Number)
        {
            var code = codeEl.GetInt32();
            if (code != 200)
            {
                var message = root.TryGetProperty("Message", out var msgEl) ? msgEl.GetString() : "Unknown STS error";
                _logger.LogError("STS API {Operation} returned Code {Code}: {Message}", operation, code, message);
                throw new ExternalGatewayException($"STS API {operation} returned Code {code}: {message}", code);
            }
        }
    }

    private static string? ExtractToken(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        if (root.TryGetProperty("Data", out var data))
        {
            if (data.ValueKind == JsonValueKind.String)
                return data.GetString();

            if (data.ValueKind == JsonValueKind.Object &&
                data.TryGetProperty("Token", out var tokenEl) &&
                tokenEl.ValueKind == JsonValueKind.String)
            {
                return tokenEl.GetString();
            }
        }

        if (root.TryGetProperty("data", out var dataLower))
        {
            if (dataLower.ValueKind == JsonValueKind.String)
                return dataLower.GetString();

            if (dataLower.ValueKind == JsonValueKind.Object &&
                dataLower.TryGetProperty("token", out var tokenLower) &&
                tokenLower.ValueKind == JsonValueKind.String)
            {
                return tokenLower.GetString();
            }
        }

        return null;
    }

    private static string FormatStsToken(string raw)
    {
        var digits = new string(raw.Where(char.IsDigit).ToArray());
        if (digits.Length == 20)
        {
            return $"{digits[..4]}-{digits[4..8]}-{digits[8..12]}-{digits[12..16]}-{digits[16..20]}";
        }
        return raw.Trim();
    }
}
