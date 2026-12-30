using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Pay-as-you-go SMS credit wallet scoped to an <see cref="Account"/>.
/// Tracks KES balance, cost per SMS, low-balance alerts, and all top-up/message debits.
/// </summary>
public class SmsWallet : AuditableEntity
{
    public const decimal DefaultSmsUnitPriceKes = 1.50m;
    public const decimal DefaultLowBalanceThresholdKes = 100m;

    public Guid AccountId { get; private set; }
    public decimal BalanceKes { get; private set; }
    public decimal UnitCostKes { get; private set; } = DefaultSmsUnitPriceKes;
    public decimal LowBalanceThresholdKes { get; private set; } = DefaultLowBalanceThresholdKes;
    public decimal TotalTopUpsKes { get; private set; }
    public int TotalMessagesSent { get; private set; }
    public DateTime? LastTopUpAtUtc { get; private set; }

    public int MessagesRemaining => UnitCostKes > 0m
        ? Math.Max(0, (int)Math.Floor(BalanceKes / UnitCostKes))
        : 0;

    public bool IsLowBalance => BalanceKes <= LowBalanceThresholdKes;

    public Account Account { get; private set; } = default!;
    public ICollection<SmsWalletTransaction> Transactions { get; private set; } = [];

    private SmsWallet() { }

    public static SmsWallet Create(
        Guid accountId,
        decimal unitCostKes = DefaultSmsUnitPriceKes,
        decimal lowBalanceThresholdKes = DefaultLowBalanceThresholdKes,
        decimal initialBalanceKes = 0m,
        string? createdBy = null)
    {
        return new SmsWallet
        {
            AccountId = accountId,
            BalanceKes = Math.Max(0m, initialBalanceKes),
            UnitCostKes = unitCostKes > 0m ? unitCostKes : DefaultSmsUnitPriceKes,
            LowBalanceThresholdKes = Math.Max(0m, lowBalanceThresholdKes),
            TotalTopUpsKes = Math.Max(0m, initialBalanceKes),
            TotalMessagesSent = 0,
            CreatedBy = createdBy
        };
    }

    public SmsWalletTransaction CreditTopUp(decimal amountKes, string reference, string performedBy, string? externalCheckoutId = null)
    {
        if (amountKes <= 0m)
            throw new ArgumentException("Top-up amount must be greater than zero.", nameof(amountKes));

        BalanceKes += amountKes;
        TotalTopUpsKes += amountKes;
        LastTopUpAtUtc = DateTime.UtcNow;
        UpdatedBy = performedBy;
        MarkUpdated();

        return SmsWalletTransaction.CreateCompleted(
            Id, AccountId, SmsWalletTransactionType.TopUp, amountKes, BalanceKes, 0,
            reference, "M-Pesa SMS Wallet Top-Up", "TopUp", performedBy, externalCheckoutId);
    }

    public SmsWalletTransaction DebitMessages(int messageCount, string category, string reference, string description, string performedBy)
    {
        if (messageCount <= 0)
            throw new ArgumentException("Message count must be positive.", nameof(messageCount));

        var totalCost = Math.Round(messageCount * UnitCostKes, 2, MidpointRounding.AwayFromZero);
        if (BalanceKes < totalCost)
            throw new InvalidOperationException($"Insufficient SMS wallet balance: need KES {totalCost:N2} ({messageCount} SMS), available KES {BalanceKes:N2} ({MessagesRemaining} SMS).");

        BalanceKes -= totalCost;
        TotalMessagesSent += messageCount;
        UpdatedBy = performedBy;
        MarkUpdated();

        return SmsWalletTransaction.CreateCompleted(
            Id, AccountId, SmsWalletTransactionType.MessageDebit, totalCost, BalanceKes, messageCount,
            reference, description, category, performedBy, null);
    }

    public void UpdatePricingAndThreshold(decimal unitCostKes, decimal lowBalanceThresholdKes, string updatedBy)
    {
        if (unitCostKes > 0m) UnitCostKes = unitCostKes;
        LowBalanceThresholdKes = Math.Max(0m, lowBalanceThresholdKes);
        UpdatedBy = updatedBy;
        MarkUpdated();
    }
}

public class SmsWalletTransaction : BaseEntity
{
    public Guid WalletId { get; private set; }
    public Guid AccountId { get; private set; }
    public SmsWalletTransactionType Type { get; private set; }
    public decimal AmountKes { get; private set; }
    public decimal BalanceAfterKes { get; private set; }
    public int MessageCount { get; private set; }
    public string Reference { get; private set; } = default!;
    public string Description { get; private set; } = default!;
    public string Category { get; private set; } = default!;
    public string? ExternalCheckoutId { get; private set; }
    public string Status { get; private set; } = "Completed"; // Pending | Completed | Failed
    public string PerformedBy { get; private set; } = default!;
    public DateTime OccurredAtUtc { get; private set; }

    public SmsWallet Wallet { get; private set; } = default!;

    private SmsWalletTransaction() { }

    public static SmsWalletTransaction CreateCompleted(
        Guid walletId,
        Guid accountId,
        SmsWalletTransactionType type,
        decimal amountKes,
        decimal balanceAfterKes,
        int messageCount,
        string reference,
        string description,
        string category,
        string performedBy,
        string? externalCheckoutId)
    {
        return new SmsWalletTransaction
        {
            WalletId = walletId,
            AccountId = accountId,
            Type = type,
            AmountKes = amountKes,
            BalanceAfterKes = balanceAfterKes,
            MessageCount = messageCount,
            Reference = reference,
            Description = description,
            Category = category,
            ExternalCheckoutId = externalCheckoutId,
            Status = "Completed",
            PerformedBy = performedBy,
            OccurredAtUtc = DateTime.UtcNow
        };
    }

    public static SmsWalletTransaction CreatePendingTopUp(
        Guid walletId,
        Guid accountId,
        decimal amountKes,
        decimal currentBalanceKes,
        string reference,
        string externalCheckoutId,
        string performedBy)
    {
        return new SmsWalletTransaction
        {
            WalletId = walletId,
            AccountId = accountId,
            Type = SmsWalletTransactionType.TopUp,
            AmountKes = amountKes,
            BalanceAfterKes = currentBalanceKes,
            MessageCount = 0,
            Reference = reference,
            Description = "Pending M-Pesa STK Push SMS Top-Up",
            Category = "TopUp",
            ExternalCheckoutId = externalCheckoutId,
            Status = "Pending",
            PerformedBy = performedBy,
            OccurredAtUtc = DateTime.UtcNow
        };
    }

    public void MarkTopUpCompleted(decimal newBalanceKes, string receiptRef)
    {
        Status = "Completed";
        BalanceAfterKes = newBalanceKes;
        if (!string.IsNullOrWhiteSpace(receiptRef))
            Reference = receiptRef.Trim();
        Description = "M-Pesa SMS Wallet Top-Up";
        MarkUpdated();
    }

    public void MarkTopUpFailed(string reason)
    {
        Status = "Failed";
        Description = reason;
        MarkUpdated();
    }
}
