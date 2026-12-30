using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Workspace / billing account (Free up to 100 units, or upgraded with MajiLedger meters).
/// Owns one or more properties, custom roles, and a single PAYG SMS wallet.
/// </summary>
public class Account : AuditableEntity
{
    public const int DefaultFreeUnitLimit = 100;
    public const string DefaultSharedSenderId = "SpaceKc";

    public string Name { get; private set; } = default!;
    public string AccountCode { get; private set; } = default!;
    public Guid PrimaryPersonId { get; private set; }
    public Guid? PrimaryOwnerId { get; private set; }
    public AccountPlanType PlanType { get; private set; } = AccountPlanType.Free;
    public int UnitLimit { get; private set; } = DefaultFreeUnitLimit;
    public string ActiveSenderId { get; private set; } = DefaultSharedSenderId;
    public bool IsActive { get; private set; } = true;
    public bool IsSuspendedForReview { get; private set; }
    public string? SuspensionReason { get; private set; }
    public DateTime? SuspendedAtUtc { get; private set; }

    // Navigation
    public Person PrimaryPerson { get; private set; } = default!;
    public Owner? PrimaryOwner { get; private set; }
    public ICollection<Property> Properties { get; private set; } = [];
    public ICollection<PropertyRole> PropertyRoles { get; private set; } = [];

    private Account() { }

    public static Account Create(
        string name,
        Guid primaryPersonId,
        Guid? primaryOwnerId = null,
        AccountPlanType planType = AccountPlanType.Free,
        int unitLimit = DefaultFreeUnitLimit,
        string? createdBy = null)
    {
        return new Account
        {
            Name = name.Trim(),
            AccountCode = $"ACC-{Guid.NewGuid():N}"[..10].ToUpperInvariant(),
            PrimaryPersonId = primaryPersonId,
            PrimaryOwnerId = primaryOwnerId,
            PlanType = planType,
            UnitLimit = planType == AccountPlanType.MajiLedgerMeters ? int.MaxValue : unitLimit,
            IsActive = true,
            CreatedBy = createdBy
        };
    }

    public void UpgradeToMajiLedgerMeters(string updatedBy)
    {
        PlanType = AccountPlanType.MajiLedgerMeters;
        UnitLimit = int.MaxValue;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void TransferOwnership(Guid newPrimaryPersonId, Guid? newPrimaryOwnerId, string newName, string updatedBy)
    {
        PrimaryPersonId = newPrimaryPersonId;
        PrimaryOwnerId = newPrimaryOwnerId;
        if (!string.IsNullOrWhiteSpace(newName))
            Name = newName.Trim();
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void SetApprovedSenderId(string senderId, string updatedBy)
    {
        if (string.IsNullOrWhiteSpace(senderId))
            throw new ArgumentException("Sender ID cannot be empty.", nameof(senderId));
        ActiveSenderId = senderId.Trim();
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void PauseForFraudReview(string reason, string updatedBy)
    {
        IsSuspendedForReview = true;
        SuspensionReason = string.IsNullOrWhiteSpace(reason) ? "Flagged for verification review." : reason.Trim();
        SuspendedAtUtc = DateTime.UtcNow;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void ClearFraudSuspension(string updatedBy)
    {
        IsSuspendedForReview = false;
        SuspensionReason = null;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }
}
