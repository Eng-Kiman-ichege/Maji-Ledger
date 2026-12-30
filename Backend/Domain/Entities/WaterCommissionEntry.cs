using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Immutable commission split recorded for every confirmed prepaid water top-up routed through SpaceKC PayBill.
/// </summary>
public class WaterCommissionEntry : BaseEntity
{
    public Guid PropertyId { get; private set; }
    public Guid? AccountId { get; private set; }
    public Guid WaterPurchaseId { get; private set; }
    public Guid? WaterTransactionId { get; private set; }
    public Guid? UnitId { get; private set; }
    public string UnitNumber { get; private set; } = default!;
    public string ProviderRef { get; private set; } = default!;
    public decimal GrossAmountKes { get; private set; }
    public WaterCommissionModel CommissionModel { get; private set; }
    public decimal CommissionRateValue { get; private set; }
    public decimal SpaceKcCommissionKes { get; private set; }
    public decimal LandlordNetShareKes { get; private set; }
    public string? MeterAgreementReference { get; private set; }
    public string SettlementStatus { get; private set; } = "Unremitted"; // Unremitted | IncludedInPayout | Remitted
    public Guid? PayoutItemId { get; private set; }
    public DateTime OccurredAtUtc { get; private set; }

    public Property Property { get; private set; } = default!;

    private WaterCommissionEntry() { }

    public static WaterCommissionEntry CalculateAndCreate(
        Guid propertyId,
        Guid? accountId,
        Guid waterPurchaseId,
        Guid? waterTransactionId,
        Guid? unitId,
        string unitNumber,
        string providerRef,
        decimal grossAmountKes,
        WaterCommissionModel model,
        decimal rateValue,
        string? meterAgreementReference,
        DateTime occurredAtUtc)
    {
        var cut = model == WaterCommissionModel.Percentage
            ? Math.Round(grossAmountKes * (rateValue / 100m), 2, MidpointRounding.AwayFromZero)
            : Math.Min(grossAmountKes, Math.Round(rateValue, 2, MidpointRounding.AwayFromZero));

        var net = Math.Max(0m, grossAmountKes - cut);

        return new WaterCommissionEntry
        {
            PropertyId = propertyId,
            AccountId = accountId,
            WaterPurchaseId = waterPurchaseId,
            WaterTransactionId = waterTransactionId,
            UnitId = unitId,
            UnitNumber = string.IsNullOrWhiteSpace(unitNumber) ? "-" : unitNumber.Trim(),
            ProviderRef = providerRef,
            GrossAmountKes = grossAmountKes,
            CommissionModel = model,
            CommissionRateValue = rateValue,
            SpaceKcCommissionKes = cut,
            LandlordNetShareKes = net,
            MeterAgreementReference = meterAgreementReference,
            SettlementStatus = "Unremitted",
            OccurredAtUtc = occurredAtUtc
        };
    }

    public void MarkIncludedInPayout(Guid payoutItemId)
    {
        PayoutItemId = payoutItemId;
        SettlementStatus = "IncludedInPayout";
        MarkUpdated();
    }

    public void MarkRemitted()
    {
        SettlementStatus = "Remitted";
        MarkUpdated();
    }
}
