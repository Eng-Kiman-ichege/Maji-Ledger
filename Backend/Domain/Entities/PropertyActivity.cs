using MajiLedger.Domain.Common;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Chronological property activity feed entry (onboarding, unit changes, team invites, tenant actions, meter readings, flags).
/// </summary>
public class PropertyActivity : BaseEntity
{
    public Guid PropertyId { get; private set; }
    public Guid? AccountId { get; private set; }
    public string EventType { get; private set; } = default!;
    public string Title { get; private set; } = default!;
    public string? Details { get; private set; }
    public string PerformedBy { get; private set; } = default!;
    public DateTime OccurredAtUtc { get; private set; }

    public Property Property { get; private set; } = default!;

    private PropertyActivity() { }

    public static PropertyActivity Log(
        Guid propertyId,
        Guid? accountId,
        string eventType,
        string title,
        string performedBy,
        string? details = null)
    {
        return new PropertyActivity
        {
            PropertyId = propertyId,
            AccountId = accountId,
            EventType = eventType.Trim(),
            Title = title.Trim(),
            Details = string.IsNullOrWhiteSpace(details) ? null : details.Trim(),
            PerformedBy = string.IsNullOrWhiteSpace(performedBy) ? "System" : performedBy.Trim(),
            OccurredAtUtc = DateTime.UtcNow
        };
    }
}
