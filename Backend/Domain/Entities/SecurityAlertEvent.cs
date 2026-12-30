using MajiLedger.Domain.Common;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// High-visibility security audit/alert event: new-device sign-in, large deposit refund,
/// 48-hour payout lock activation, or remote device sign-out.
/// </summary>
public class SecurityAlertEvent : AuditableEntity
{
    public Guid? UserId { get; private set; }
    public Guid? PropertyId { get; private set; }
    public string AlertType { get; private set; } = default!; // NewDeviceLogin | LargeRefund | PayoutHoldTriggered | DeviceSignedOut
    public string Severity { get; private set; } = "Warning"; // Info | Warning | High
    public string Title { get; private set; } = default!;
    public string Message { get; private set; } = default!;
    public string? MetadataJson { get; private set; }
    public bool SmsDispatched { get; private set; }
    public bool IsAcknowledged { get; private set; }
    public DateTime? AcknowledgedAtUtc { get; private set; }

    private SecurityAlertEvent() { }

    public static SecurityAlertEvent Create(
        Guid? userId,
        Guid? propertyId,
        string alertType,
        string severity,
        string title,
        string message,
        bool smsDispatched,
        string? metadataJson = null,
        string actor = "System")
    {
        return new SecurityAlertEvent
        {
            UserId = userId,
            PropertyId = propertyId,
            AlertType = alertType,
            Severity = severity,
            Title = title,
            Message = message,
            SmsDispatched = smsDispatched,
            MetadataJson = metadataJson,
            IsAcknowledged = false,
            CreatedBy = actor
        };
    }

    public void Acknowledge(string actor)
    {
        IsAcknowledged = true;
        AcknowledgedAtUtc = DateTime.UtcNow;
        UpdatedBy = actor;
        MarkUpdated();
    }
}
