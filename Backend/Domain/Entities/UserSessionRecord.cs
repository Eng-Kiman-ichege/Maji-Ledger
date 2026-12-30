using MajiLedger.Domain.Common;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Tracks issued JWT sessions by JTI so users can inspect active devices, detect new-device
/// logins, enforce idle timeouts, and sign out individual or all other devices immediately.
/// </summary>
public class UserSessionRecord : AuditableEntity
{
    public Guid UserId { get; private set; }
    public string TokenJti { get; private set; } = default!;
    public string DeviceFingerprint { get; private set; } = "Unknown Device";
    public string IpAddress { get; private set; } = "Unknown IP";
    public DateTime IssuedAtUtc { get; private set; }
    public DateTime LastSeenAtUtc { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }
    public bool IsRevoked { get; private set; }
    public DateTime? RevokedAtUtc { get; private set; }
    public string? RevokedReason { get; private set; }

    public ApplicationUser User { get; private set; } = default!;

    private UserSessionRecord() { }

    public static UserSessionRecord Create(
        Guid userId,
        string tokenJti,
        string deviceFingerprint,
        string ipAddress,
        DateTime expiresAtUtc,
        string actor)
    {
        var now = DateTime.UtcNow;
        return new UserSessionRecord
        {
            UserId = userId,
            TokenJti = tokenJti,
            DeviceFingerprint = string.IsNullOrWhiteSpace(deviceFingerprint) ? "Browser Session" : deviceFingerprint.Trim()[..Math.Min(deviceFingerprint.Trim().Length, 200)],
            IpAddress = string.IsNullOrWhiteSpace(ipAddress) ? "0.0.0.0" : ipAddress.Trim()[..Math.Min(ipAddress.Trim().Length, 64)],
            IssuedAtUtc = now,
            LastSeenAtUtc = now,
            ExpiresAtUtc = expiresAtUtc,
            IsRevoked = false,
            CreatedBy = actor
        };
    }

    public void Touch(DateTime nowUtc)
    {
        LastSeenAtUtc = nowUtc;
        MarkUpdated();
    }

    public void Revoke(string reason, string actor)
    {
        if (IsRevoked) return;
        IsRevoked = true;
        RevokedAtUtc = DateTime.UtcNow;
        RevokedReason = reason;
        UpdatedBy = actor;
        MarkUpdated();
    }
}
