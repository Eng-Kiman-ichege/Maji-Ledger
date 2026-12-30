using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Per-user 2FA and money-role security policy (PIN or RFC 6238 Authenticator App,
/// idle timeout, step-up validity window, and large-refund alert threshold).
/// </summary>
public class UserSecuritySetting : AuditableEntity
{
    public Guid UserId { get; private set; }
    public SecondFactorMethod Method { get; private set; } = SecondFactorMethod.None;
    public string? PinHash { get; private set; }
    public string? TotpSecretBase32 { get; private set; }
    public string? PendingTotpSecretBase32 { get; private set; }
    public bool IsEnabled { get; private set; }

    public int IdleTimeoutMinutes { get; private set; } = 15;
    public int StepUpValidityMinutes { get; private set; } = 10;
    public decimal LargeRefundAlertThresholdKes { get; private set; } = 50000m;
    public DateTime? LastStepUpVerifiedAtUtc { get; private set; }

    public ApplicationUser User { get; private set; } = default!;

    private UserSecuritySetting() { }

    public static UserSecuritySetting CreateDefault(Guid userId, string actor)
    {
        return new UserSecuritySetting
        {
            UserId = userId,
            Method = SecondFactorMethod.None,
            IsEnabled = false,
            IdleTimeoutMinutes = 15,
            StepUpValidityMinutes = 10,
            LargeRefundAlertThresholdKes = 50000m,
            CreatedBy = actor
        };
    }

    public void EnablePin(string pinHash, string actor)
    {
        PinHash = pinHash;
        Method = SecondFactorMethod.Pin;
        IsEnabled = true;
        LastStepUpVerifiedAtUtc = DateTime.UtcNow;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void SetPendingTotpSecret(string base32Secret, string actor)
    {
        PendingTotpSecretBase32 = base32Secret;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void ConfirmTotpEnabled(string actor)
    {
        if (string.IsNullOrWhiteSpace(PendingTotpSecretBase32))
            throw new InvalidOperationException("No pending authenticator setup secret found.");
        TotpSecretBase32 = PendingTotpSecretBase32;
        PendingTotpSecretBase32 = null;
        Method = SecondFactorMethod.AuthenticatorTotp;
        IsEnabled = true;
        LastStepUpVerifiedAtUtc = DateTime.UtcNow;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void Disable(string actor)
    {
        Method = SecondFactorMethod.None;
        IsEnabled = false;
        PinHash = null;
        TotpSecretBase32 = null;
        PendingTotpSecretBase32 = null;
        LastStepUpVerifiedAtUtc = null;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void UpdatePolicies(int idleTimeoutMinutes, decimal largeRefundAlertThresholdKes, string actor)
    {
        IdleTimeoutMinutes = Math.Clamp(idleTimeoutMinutes, 5, 240);
        LargeRefundAlertThresholdKes = Math.Max(1000m, largeRefundAlertThresholdKes);
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void RecordStepUpSuccess(string actor)
    {
        LastStepUpVerifiedAtUtc = DateTime.UtcNow;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public bool HasValidRecentStepUp(DateTime nowUtc)
    {
        if (!IsEnabled) return true;
        return LastStepUpVerifiedAtUtc.HasValue &&
               nowUtc - LastStepUpVerifiedAtUtc.Value <= TimeSpan.FromMinutes(StepUpValidityMinutes);
    }
}
