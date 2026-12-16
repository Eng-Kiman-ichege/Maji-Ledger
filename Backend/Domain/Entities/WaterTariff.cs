using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// A water tariff schedule — can be global (PropertyId/ApartmentId null), property-specific,
/// or apartment/unit-specific. Lookup priority: meter override → apartment tariff → property tariff → global default.
/// </summary>
public class WaterTariff : AuditableEntity
{
    public Guid? PropertyId { get; private set; }
    public Guid? ApartmentId { get; private set; }
    public string Name { get; private set; } = default!;
    public string? Description { get; private set; }
    public BillingCycle BillingCycle { get; private set; }
    public decimal BaseCharge { get; private set; }
    public decimal UnitRate { get; private set; }
    public bool IsTiered { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime EffectiveFrom { get; private set; }
    public DateTime? EffectiveTo { get; private set; }

    // Navigation
    public Property? Property { get; private set; }
    public Apartment? Apartment { get; private set; }
    public ICollection<TariffTier> Tiers { get; private set; } = [];
    public ICollection<Meter> Meters { get; private set; } = [];
    public ICollection<WaterPurchase> WaterPurchases { get; private set; } = [];

    private WaterTariff() { }

    public static WaterTariff CreateFlat(
        string name,
        decimal unitRate,
        decimal baseCharge = 0,
        BillingCycle billingCycle = BillingCycle.PerUnit,
        Guid? propertyId = null,
        DateTime? effectiveFrom = null,
        string? createdBy = null,
        Guid? apartmentId = null,
        string? description = null)
    {
        return new WaterTariff
        {
            PropertyId = propertyId,
            ApartmentId = apartmentId,
            Name = name,
            Description = description,
            BillingCycle = billingCycle,
            BaseCharge = baseCharge,
            UnitRate = unitRate,
            IsTiered = false,
            EffectiveFrom = effectiveFrom ?? DateTime.UtcNow,
            CreatedBy = createdBy
        };
    }

    public static WaterTariff CreateTiered(
        string name,
        decimal baseCharge = 0,
        BillingCycle billingCycle = BillingCycle.PerUnit,
        Guid? propertyId = null,
        DateTime? effectiveFrom = null,
        string? createdBy = null,
        Guid? apartmentId = null,
        string? description = null)
    {
        return new WaterTariff
        {
            PropertyId = propertyId,
            ApartmentId = apartmentId,
            Name = name,
            Description = description,
            BillingCycle = billingCycle,
            BaseCharge = baseCharge,
            UnitRate = 0,
            IsTiered = true,
            EffectiveFrom = effectiveFrom ?? DateTime.UtcNow,
            CreatedBy = createdBy
        };
    }

    public void UpdateDetails(
        string name,
        string? description,
        decimal unitRate,
        decimal baseCharge,
        bool isTiered,
        BillingCycle billingCycle,
        Guid? propertyId,
        Guid? apartmentId,
        string? updatedBy)
    {
        Name = name;
        Description = description;
        BaseCharge = baseCharge;
        UnitRate = isTiered ? 0 : unitRate;
        IsTiered = isTiered;
        BillingCycle = billingCycle;
        PropertyId = propertyId;
        ApartmentId = apartmentId;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void Expire(string updatedBy)
    {
        IsActive = false;
        EffectiveTo = DateTime.UtcNow;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }
}
