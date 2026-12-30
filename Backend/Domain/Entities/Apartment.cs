using MajiLedger.Domain.Common;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// An apartment or house unit within a building.
/// Soft-deleted — tenancy and meter histories must remain traceable.
/// Extended for Property Management: UnitTypeId, MonthlyRent, IsOccupied, PropertyId (denormalised).
/// </summary>
public class Apartment : AuditableEntity
{
    public Guid BuildingId { get; private set; }
    public Guid? PropertyId { get; private set; }   // Denormalised from Building.PropertyId for fast queries
    public Guid? UnitTypeId { get; private set; }   // FK to UnitType
    public string UnitNumber { get; private set; } = default!;
    public string? Floor { get; private set; }
    public string? Description { get; private set; }
    public decimal MonthlyRent { get; private set; }
    public decimal DepositAmount { get; private set; }
    public decimal OpeningArrears { get; private set; }
    public string? UnitCategory { get; private set; }
    public string? AssignedMeterNumberPreview { get; private set; }
    public bool IsOccupied { get; private set; }
    public bool IsArchived { get; private set; }
    public DateTime? ArchivedAtUtc { get; private set; }
    public string? ArchivedBy { get; private set; }

    // Navigation
    public Building Building { get; private set; } = default!;
    public Property? Property { get; private set; }
    public UnitType? UnitType { get; private set; }
    public ICollection<Tenancy> Tenancies { get; private set; } = [];
    public ICollection<MeterAssignment> MeterAssignments { get; private set; } = [];
    public ICollection<SharedMeterBillingPoint> SharedBillingPoints { get; private set; } = [];

    private Apartment() { }

    public static Apartment Create(
        Guid buildingId,
        string unitNumber,
        string? floor = null,
        string? description = null,
        string? createdBy = null,
        Guid? propertyId = null,
        Guid? unitTypeId = null,
        decimal monthlyRent = 0,
        decimal depositAmount = 0,
        decimal openingArrears = 0,
        string? unitCategory = null)
    {
        return new Apartment
        {
            BuildingId = buildingId,
            PropertyId = propertyId,
            UnitTypeId = unitTypeId,
            UnitNumber = unitNumber,
            Floor = floor,
            Description = description,
            MonthlyRent = monthlyRent,
            DepositAmount = depositAmount,
            OpeningArrears = openingArrears,
            UnitCategory = string.IsNullOrWhiteSpace(unitCategory) ? null : unitCategory.Trim(),
            IsOccupied = false,
            IsArchived = false,
            CreatedBy = createdBy
        };
    }

    public void SetRent(decimal monthlyRent, string updatedBy)
    {
        MonthlyRent = monthlyRent;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void SetDepositAndArrears(decimal depositAmount, decimal openingArrears, string? unitCategory, string updatedBy)
    {
        DepositAmount = depositAmount;
        OpeningArrears = openingArrears;
        if (!string.IsNullOrWhiteSpace(unitCategory))
            UnitCategory = unitCategory.Trim();
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void SetAssignedMeterPreview(string? meterNumber, string updatedBy)
    {
        AssignedMeterNumberPreview = string.IsNullOrWhiteSpace(meterNumber) ? null : meterNumber.Trim();
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void Archive(string updatedBy)
    {
        IsArchived = true;
        ArchivedAtUtc = DateTime.UtcNow;
        ArchivedBy = updatedBy;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void Unarchive(string updatedBy)
    {
        IsArchived = false;
        ArchivedAtUtc = null;
        ArchivedBy = null;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void SetUnitType(Guid unitTypeId, string updatedBy)
    {
        UnitTypeId = unitTypeId;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void MarkOccupied(string updatedBy)
    {
        IsOccupied = true;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void MarkVacant(string updatedBy)
    {
        IsOccupied = false;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void Update(
        string unitNumber,
        string? floor,
        string? description,
        Guid? unitTypeId,
        decimal monthlyRent,
        string updatedBy)
    {
        UnitNumber = unitNumber;
        Floor = floor;
        Description = description;
        UnitTypeId = unitTypeId;
        MonthlyRent = monthlyRent;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }
}
