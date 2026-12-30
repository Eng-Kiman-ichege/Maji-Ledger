using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// A property (estate or stand-alone plot) owned by one or more owners.
/// Soft-deleted — never hard-deleted so historical payment records remain valid.
/// </summary>
public class Property : AuditableEntity
{
    public string Name { get; private set; } = default!;
    public string? PropertyCode { get; private set; }   // Unique short code, e.g. "PROP-001"
    public string? Description { get; private set; }
    public PropertyType Type { get; private set; }
    public string? PhysicalAddress { get; private set; }
    public string? County { get; private set; }
    public string? Town { get; private set; }
    public string? PostalCode { get; private set; }
    public Guid? AccountId { get; private set; }
    public int VerificationLevel { get; private set; } = 1;
    public PropertySetupStatus SetupStatus { get; private set; } = PropertySetupStatus.SettingUp;
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }
    public bool IsDuplicateFlagged { get; private set; }
    public string? DuplicateFlagReason { get; private set; }
    public string? WaterSource { get; private set; }
    public string? CurrentWaterBilling { get; private set; }
    public bool ChecklistPropertyConfirmed { get; private set; }
    public bool ChecklistUnitsAdded { get; private set; }
    public bool ChecklistTeamInvited { get; private set; }
    public bool ChecklistTenantsAdded { get; private set; }
    public bool ChecklistFirstInvoicesSent { get; private set; }
    public bool IsActive { get; private set; } = true;

    // Navigation
    public Account? Account { get; private set; }
    public ICollection<Building> Buildings { get; private set; } = [];
    public ICollection<PropertyOwnership> Ownerships { get; private set; } = [];
    public ICollection<PropertyAccess> AccessGrants { get; private set; } = [];
    public ICollection<PropertyRole> PropertyRoles { get; private set; } = [];
    public ICollection<WaterTariff> Tariffs { get; private set; } = [];
    public ICollection<PaymentProviderConfig> PaymentProviderConfigs { get; private set; } = [];

    private Property() { }

    public static Property Create(
        string name,
        PropertyType type,
        string? physicalAddress = null,
        string? county = null,
        string? town = null,
        string? postalCode = null,
        string? description = null,
        string? propertyCode = null,
        string? createdBy = null,
        Guid? accountId = null,
        int verificationLevel = 1,
        PropertySetupStatus setupStatus = PropertySetupStatus.SettingUp,
        double? latitude = null,
        double? longitude = null,
        string? waterSource = null,
        string? currentWaterBilling = null)
    {
        return new Property
        {
            Name = name,
            Type = type,
            PhysicalAddress = physicalAddress,
            County = county,
            Town = town,
            PostalCode = postalCode,
            Description = description,
            PropertyCode = propertyCode,
            AccountId = accountId,
            VerificationLevel = verificationLevel,
            SetupStatus = setupStatus,
            Latitude = latitude,
            Longitude = longitude,
            WaterSource = waterSource,
            CurrentWaterBilling = currentWaterBilling,
            CreatedBy = createdBy
        };
    }

    public void Update(
        string name,
        PropertyType type,
        string? physicalAddress,
        string? county,
        string? town,
        string? postalCode,
        string? description,
        string updatedBy)
    {
        Name = name;
        Type = type;
        PhysicalAddress = physicalAddress;
        County = county;
        Town = town;
        PostalCode = postalCode;
        Description = description;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void Deactivate(string updatedBy)
    {
        IsActive = false;
        UpdatedBy = updatedBy;
        SoftDelete(updatedBy);
    }

    public void Activate(string updatedBy)
    {
        IsActive = true;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void SetPropertyCode(string code, string updatedBy)
    {
        PropertyCode = code;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void AttachAccount(Guid accountId, string updatedBy)
    {
        AccountId = accountId;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void SetSetupStatus(PropertySetupStatus status, string updatedBy)
    {
        SetupStatus = status;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void SetVerificationLevel(int level, string updatedBy)
    {
        VerificationLevel = Math.Clamp(level, 1, 3);
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void UpdateCoordinates(double latitude, double longitude, string updatedBy)
    {
        Latitude = latitude;
        Longitude = longitude;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void FlagDuplicate(string reason, string updatedBy)
    {
        IsDuplicateFlagged = true;
        DuplicateFlagReason = reason;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void MarkChecklistProgress(
        bool? propertyConfirmed = null,
        bool? unitsAdded = null,
        bool? teamInvited = null,
        bool? tenantsAdded = null,
        bool? firstInvoicesSent = null,
        string? updatedBy = null)
    {
        if (propertyConfirmed.HasValue) ChecklistPropertyConfirmed = propertyConfirmed.Value;
        if (unitsAdded.HasValue) ChecklistUnitsAdded = unitsAdded.Value;
        if (teamInvited.HasValue) ChecklistTeamInvited = teamInvited.Value;
        if (tenantsAdded.HasValue) ChecklistTenantsAdded = tenantsAdded.Value;
        if (firstInvoicesSent.HasValue) ChecklistFirstInvoicesSent = firstInvoicesSent.Value;
        if (!string.IsNullOrWhiteSpace(updatedBy)) UpdatedBy = updatedBy;
        MarkUpdated();
    }
}
