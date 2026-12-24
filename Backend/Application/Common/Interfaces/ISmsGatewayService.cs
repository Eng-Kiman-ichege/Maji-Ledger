namespace MajiLedger.Application.Common.Interfaces;

/// <summary>
/// Contract for sending SMS notifications (e.g. Africa's Talking SMS Gateway).
/// </summary>
public interface ISmsGatewayService
{
    Task<string> SendSmsAsync(string recipientPhone, string message, CancellationToken cancellationToken = default);
}

public record SmsSendDetailResult(
    bool Success,
    string Provider,
    string Environment,
    string RecipientPhone,
    string? MessageId,
    string Status,
    string? Cost,
    string? ErrorMessage,
    string? SenderId = null);

public interface ISmsGatewayAdminService
{
    Task<SmsSendDetailResult> SendSmsDetailedAsync(string recipientPhone, string message, CancellationToken ct = default);
}
