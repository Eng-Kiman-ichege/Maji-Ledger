using MajiLedger.Domain.Enums;

namespace MajiLedger.Application.Common.Interfaces;

/// <summary>
/// Contract for initiating payments through mobile money providers (e.g. M-Pesa Daraja STK Push).
/// </summary>
public interface IPaymentGatewayService
{
    Task<string> InitiatePushAsync(
        PaymentChannel channel,
        string customerPhone,
        decimal amount,
        string accountReference,
        CancellationToken cancellationToken = default);
}

public record DarajaOAuthTestResult(
    bool Success,
    string Environment,
    string BaseUrl,
    string ShortCode,
    DateTimeOffset? ExpiresAtUtc,
    string Message);

public record DarajaStkPushResult(
    string MerchantRequestId,
    string CheckoutRequestId,
    string ResponseCode,
    string ResponseDescription,
    string CustomerMessage);

public record DarajaStkQueryResult(
    bool IsCompleted,
    bool Succeeded,
    string CheckoutRequestId,
    string? ResultCode,
    string? ResultDescription,
    string? RawJson);

public record DarajaRegisterC2BResult(
    bool Success,
    string ResponseCode,
    string ResponseDescription,
    string ShortCode,
    string ValidationUrl,
    string ConfirmationUrl);

/// <summary>
/// Live M-Pesa Daraja gateway operations beyond simple STK initiation:
/// OAuth connectivity tests, STK status queries, and C2B URL registration.
/// </summary>
public interface IDarajaManagementService
{
    string ConfiguredEnvironment => "Sandbox";
    string ConfiguredShortCode => string.Empty;
    Task WarmUpAsync(CancellationToken ct = default) => Task.CompletedTask;
    Task<DarajaOAuthTestResult> TestConnectionAsync(CancellationToken ct = default);
    Task<DarajaStkPushResult> InitiateStkPushDetailedAsync(string customerPhone, decimal amount, string accountReference, string? transactionDesc = null, CancellationToken ct = default);
    Task<DarajaStkQueryResult> QueryStkPushStatusAsync(string checkoutRequestId, CancellationToken ct = default);
    Task<DarajaRegisterC2BResult> RegisterC2BUrlsAsync(string? validationUrl = null, string? confirmationUrl = null, string? responseType = null, CancellationToken ct = default);
}
