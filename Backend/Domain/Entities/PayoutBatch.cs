using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Represents a scheduled payout run settling Option 2 SpaceKC PayBill collections (less agreed fees),
/// landlord net water proceeds, or Caretaker referral rewards after owner acceptance.
/// </summary>
public class PayoutBatch : AuditableEntity
{
    public string BatchReference { get; private set; } = default!;
    public string PayoutKind { get; private set; } = "Option2Remittance"; // Option2Remittance | WaterNet | CaretakerReward | Mixed
    public decimal TotalNetAmountKes { get; private set; }
    public int ItemCount { get; private set; }
    public string Status { get; private set; } = "Completed";
    public DateTime ExecutedAtUtc { get; private set; }
    public string ExecutedBy { get; private set; } = default!;

    public ICollection<PayoutItem> Items { get; private set; } = [];

    private PayoutBatch() { }

    public static PayoutBatch Create(string kind, string executedBy)
    {
        return new PayoutBatch
        {
            BatchReference = $"PYB-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..18].ToUpperInvariant(),
            PayoutKind = kind,
            ExecutedAtUtc = DateTime.UtcNow,
            ExecutedBy = executedBy,
            CreatedBy = executedBy
        };
    }

    public void FinalizeTotals(decimal totalNet, int count)
    {
        TotalNetAmountKes = totalNet;
        ItemCount = count;
        MarkUpdated();
    }
}

public class PayoutItem : AuditableEntity
{
    public Guid PayoutBatchId { get; private set; }
    public Guid? PropertyId { get; private set; }
    public Guid? AccountId { get; private set; }
    public Guid? CaretakerReferralId { get; private set; }

    public string ItemType { get; private set; } = default!; // Option2RentAndWater | CaretakerReward
    public string RecipientName { get; private set; } = default!;
    public string DestinationType { get; private set; } = "MpesaPhone";
    public string DestinationAccount { get; private set; } = default!;

    public decimal GrossAmountKes { get; private set; }
    public decimal FeesAndDeductionsKes { get; private set; }
    public decimal NetPayoutKes { get; private set; }
    public string Description { get; private set; } = default!;

    public PayoutStatus Status { get; private set; } = PayoutStatus.Paid;
    public string? ProviderRef { get; private set; }
    public string? HoldOrFailureReason { get; private set; }
    public DateTime? ProcessedAtUtc { get; private set; }

    public PayoutBatch PayoutBatch { get; private set; } = default!;

    private PayoutItem() { }

    public static PayoutItem Create(
        Guid batchId,
        Guid? propertyId,
        Guid? accountId,
        Guid? caretakerReferralId,
        string itemType,
        string recipientName,
        string destinationType,
        string destinationAccount,
        decimal grossAmountKes,
        decimal feesAndDeductionsKes,
        decimal netPayoutKes,
        string description,
        PayoutStatus initialStatus,
        string? providerRef,
        string? holdReason,
        string actor)
    {
        return new PayoutItem
        {
            PayoutBatchId = batchId,
            PropertyId = propertyId,
            AccountId = accountId,
            CaretakerReferralId = caretakerReferralId,
            ItemType = itemType,
            RecipientName = recipientName,
            DestinationType = destinationType,
            DestinationAccount = destinationAccount,
            GrossAmountKes = grossAmountKes,
            FeesAndDeductionsKes = feesAndDeductionsKes,
            NetPayoutKes = netPayoutKes,
            Description = description,
            Status = initialStatus,
            ProviderRef = providerRef,
            HoldOrFailureReason = holdReason,
            ProcessedAtUtc = initialStatus == PayoutStatus.Paid ? DateTime.UtcNow : null,
            CreatedBy = actor
        };
    }
}
