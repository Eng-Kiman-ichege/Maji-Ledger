using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Per-property rent collection setup (Option 1 Own PayBill/Till vs Option 2 SpaceKC PayBill),
/// water commission agreement settings, and scheduled payout destination protected by a 48-hour change hold.
/// </summary>
public class PropertyPaymentSetting : AuditableEntity
{
    public const string DefaultSpaceKcPaybill = "522533";

    public Guid PropertyId { get; private set; }
    public Guid? AccountId { get; private set; }

    public PaymentCollectionOption RentCollectionOption { get; private set; } = PaymentCollectionOption.Option2SpaceKcPaybill;
    public bool IsConfigured { get; private set; }

    // Option 1: Landlord's own PayBill or Buy Goods Till
    public string? OwnShortCode { get; private set; }
    public bool OwnShortCodeIsTill { get; private set; }
    public string? OwnAccountReferencePrefix { get; private set; }

    // Option 2: SpaceKC PayBill (unit label as default account number)
    public string SpaceKcPaybillNumber { get; private set; } = DefaultSpaceKcPaybill;
    public bool UseUnitLabelAsDefaultAccountNumber { get; private set; } = true;

    // Scheduled Payouts (Option 2 + water net shares)
    public PayoutFrequency PayoutSchedule { get; private set; } = PayoutFrequency.Monthly;
    public int PayoutDayOfMonth { get; private set; } = 5;
    public string PayoutDestinationType { get; private set; } = "Mpesa"; // Mpesa | Bank
    public string? PayoutDestinationAccount { get; private set; }
    public string? PayoutDestinationName { get; private set; }
    public DateTime? PayoutDetailsLastChangedAtUtc { get; private set; }
    public DateTime? PayoutHoldUntilUtc { get; private set; }

    // Water Commission Agreement (always routed through SpaceKC PayBill)
    public WaterCommissionModel WaterCommissionModel { get; private set; } = WaterCommissionModel.Percentage;
    public decimal WaterCommissionRateValue { get; private set; } = 10m; // 10% or fixed KES
    public string? MeterAgreementReference { get; private set; }

    public Property Property { get; private set; } = default!;

    private PropertyPaymentSetting() { }

    public static PropertyPaymentSetting CreateDefault(Guid propertyId, Guid? accountId, string? createdBy = null)
    {
        return new PropertyPaymentSetting
        {
            PropertyId = propertyId,
            AccountId = accountId,
            RentCollectionOption = PaymentCollectionOption.Option2SpaceKcPaybill,
            IsConfigured = false,
            SpaceKcPaybillNumber = DefaultSpaceKcPaybill,
            UseUnitLabelAsDefaultAccountNumber = true,
            WaterCommissionModel = WaterCommissionModel.Percentage,
            WaterCommissionRateValue = 10m,
            CreatedBy = createdBy
        };
    }

    public void UpdatePaymentSetup(
        PaymentCollectionOption option,
        string? ownShortCode,
        bool ownShortCodeIsTill,
        string? ownAccountReferencePrefix,
        string? spaceKcPaybillNumber,
        bool useUnitLabelAsDefaultAccountNumber,
        PayoutFrequency payoutSchedule,
        int payoutDayOfMonth,
        string payoutDestinationType,
        string? payoutDestinationAccount,
        string? payoutDestinationName,
        bool enforce48HourHoldOnChange,
        string updatedBy)
    {
        var prevDest = (PayoutDestinationAccount ?? string.Empty).Trim();
        var nextDest = (payoutDestinationAccount ?? string.Empty).Trim();
        var destChanged = !string.IsNullOrWhiteSpace(prevDest) && !string.Equals(prevDest, nextDest, StringComparison.OrdinalIgnoreCase);

        RentCollectionOption = option;
        IsConfigured = option == PaymentCollectionOption.Option2SpaceKcPaybill || !string.IsNullOrWhiteSpace(ownShortCode);
        OwnShortCode = string.IsNullOrWhiteSpace(ownShortCode) ? null : ownShortCode.Trim();
        OwnShortCodeIsTill = ownShortCodeIsTill;
        OwnAccountReferencePrefix = string.IsNullOrWhiteSpace(ownAccountReferencePrefix) ? null : ownAccountReferencePrefix.Trim();
        if (!string.IsNullOrWhiteSpace(spaceKcPaybillNumber))
            SpaceKcPaybillNumber = spaceKcPaybillNumber.Trim();
        UseUnitLabelAsDefaultAccountNumber = useUnitLabelAsDefaultAccountNumber;
        PayoutSchedule = payoutSchedule;
        PayoutDayOfMonth = Math.Clamp(payoutDayOfMonth, 1, 28);
        PayoutDestinationType = string.IsNullOrWhiteSpace(payoutDestinationType) ? "Mpesa" : payoutDestinationType.Trim();
        PayoutDestinationAccount = string.IsNullOrWhiteSpace(nextDest) ? null : nextDest;
        PayoutDestinationName = string.IsNullOrWhiteSpace(payoutDestinationName) ? null : payoutDestinationName.Trim();

        if (destChanged && enforce48HourHoldOnChange)
        {
            var now = DateTime.UtcNow;
            PayoutDetailsLastChangedAtUtc = now;
            PayoutHoldUntilUtc = now.AddHours(48);
        }

        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void UpdateWaterCommission(
        WaterCommissionModel model,
        decimal rateValue,
        string? agreementRef,
        string updatedBy)
    {
        if (rateValue < 0m)
            throw new ArgumentException("Commission rate cannot be negative.", nameof(rateValue));
        if (model == WaterCommissionModel.Percentage && rateValue > 100m)
            throw new ArgumentException("Percentage commission rate cannot exceed 100%.", nameof(rateValue));

        WaterCommissionModel = model;
        WaterCommissionRateValue = rateValue;
        MeterAgreementReference = string.IsNullOrWhiteSpace(agreementRef) ? null : agreementRef.Trim();
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void SyncSpaceKcPaybill(string shortCode, string updatedBy)
    {
        if (string.IsNullOrWhiteSpace(shortCode))
            return;

        SpaceKcPaybillNumber = shortCode.Trim();
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public bool IsPayoutHeld(DateTime utcNow) => PayoutHoldUntilUtc.HasValue && utcNow < PayoutHoldUntilUtc.Value;

    public string FormatPaymentInstructions(string unitLabel)
    {
        if (!IsConfigured)
            return "Payment details coming soon.";

        if (RentCollectionOption == PaymentCollectionOption.Option1OwnPaybillOrTill)
        {
            if (string.IsNullOrWhiteSpace(OwnShortCode))
                return "Payment details coming soon.";

            if (OwnShortCodeIsTill)
                return $"Pay via M-Pesa Buy Goods Till {OwnShortCode} (Reference: {unitLabel}).";

            var acct = string.IsNullOrWhiteSpace(OwnAccountReferencePrefix)
                ? unitLabel
                : $"{OwnAccountReferencePrefix}-{unitLabel}";
            return $"Pay via PayBill {OwnShortCode}, Account {acct}.";
        }

        var defaultAcct = UseUnitLabelAsDefaultAccountNumber ? unitLabel : $"UNIT-{unitLabel}";
        return $"Pay via SpaceKC PayBill {SpaceKcPaybillNumber}, Account {defaultAcct}.";
    }
}
