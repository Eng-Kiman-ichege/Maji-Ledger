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

    // Property Manager "How You Get Paid" (for Full Control / Option 2 payouts)
    public string ManagerPayoutMethod { get; private set; } = "Bank"; // Bank | PayBill | Mpesa
    public string? ManagerPayoutBankName { get; private set; }
    public string? ManagerPayoutAccountNumber { get; private set; }
    public string? ManagerPayoutAccountReference { get; private set; }
    public string? ManagerPayoutAccountName { get; private set; }
    public PayoutFrequency ManagerPayoutSchedule { get; private set; } = PayoutFrequency.Monthly;
    public int ManagerPayoutDayOfMonth { get; private set; } = 5;
    public DateTime? ManagerPayoutUpdatedAtUtc { get; private set; }
    public DateTime? ManagerPayoutHoldUntilUtc { get; private set; }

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

    public bool IsManagerPayoutHeld(DateTime utcNow) =>
        ManagerPayoutHoldUntilUtc.HasValue && utcNow < ManagerPayoutHoldUntilUtc.Value;

    public void UpdateManagerPayoutProfile(
        string method,
        string? bankName,
        string? accountNumber,
        string? accountReference,
        string? accountName,
        PayoutFrequency schedule,
        int dayOfMonth,
        bool enforce48HourHoldOnChange,
        string updatedBy)
    {
        var prevNumber = (ManagerPayoutAccountNumber ?? string.Empty).Trim();
        var nextNumber = (accountNumber ?? string.Empty).Trim();
        var changedExisting = !string.IsNullOrWhiteSpace(prevNumber) &&
                              !string.Equals(prevNumber, nextNumber, StringComparison.OrdinalIgnoreCase);

        ManagerPayoutMethod = string.IsNullOrWhiteSpace(method) ? "Bank" : method.Trim();
        ManagerPayoutBankName = string.IsNullOrWhiteSpace(bankName) ? null : bankName.Trim();
        ManagerPayoutAccountNumber = string.IsNullOrWhiteSpace(nextNumber) ? null : nextNumber;
        ManagerPayoutAccountReference = string.IsNullOrWhiteSpace(accountReference) ? null : accountReference.Trim();
        ManagerPayoutAccountName = string.IsNullOrWhiteSpace(accountName) ? null : accountName.Trim();
        ManagerPayoutSchedule = schedule;
        ManagerPayoutDayOfMonth = Math.Clamp(dayOfMonth, 1, 28);
        ManagerPayoutUpdatedAtUtc = DateTime.UtcNow;

        if (changedExisting && enforce48HourHoldOnChange)
        {
            ManagerPayoutHoldUntilUtc = ManagerPayoutUpdatedAtUtc.Value.AddHours(48);
        }

        UpdatedBy = updatedBy;
        MarkUpdated();
    }
}
