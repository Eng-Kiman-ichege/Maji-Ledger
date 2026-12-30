using MajiLedger.Domain.Common;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Manual (non-prepaid) water meter scan/reading entry linked directly to an apartment unit and its active tenant.
/// Stores meter photo proof, timestamp, previous/today readings, consumption, KES cost, invoice link, and SMS bill state.
/// </summary>
public class ManualMeterReading : AuditableEntity
{
    public Guid PropertyId { get; private set; }
    public Guid AccountId { get; private set; }
    public Guid ApartmentId { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid? TenancyId { get; private set; }
    public decimal PreviousReading { get; private set; }
    public decimal CurrentReading { get; private set; }
    public decimal ConsumptionCubicMeters { get; private set; }
    public decimal RatePerCubicMeterKes { get; private set; }
    public decimal CalculatedCostKes { get; private set; }
    public DateTime ReadingTakenAtUtc { get; private set; }
    public string EntryMethod { get; private set; } = "CameraScan"; // CameraScan | ManualTyped
    public string? PhotoDataUrl { get; private set; }
    public DateTime? PhotoCapturedAtUtc { get; private set; }
    public string? RecordedByUserId { get; private set; }
    public string RecordedByName { get; private set; } = default!;
    public Guid? LinkedRentChargeId { get; private set; }
    public bool SmsBillSent { get; private set; }
    public DateTime? SmsBillSentAtUtc { get; private set; }
    public string? Notes { get; private set; }

    public Property Property { get; private set; } = default!;
    public Apartment Apartment { get; private set; } = default!;
    public Tenant? Tenant { get; private set; }

    private ManualMeterReading() { }

    public static ManualMeterReading Create(
        Guid propertyId,
        Guid accountId,
        Guid apartmentId,
        Guid? tenantId,
        Guid? tenancyId,
        decimal previousReading,
        decimal currentReading,
        decimal ratePerCubicMeterKes,
        string entryMethod,
        string recordedByName,
        string? recordedByUserId = null,
        string? photoDataUrl = null,
        DateTime? photoCapturedAtUtc = null,
        string? notes = null)
    {
        if (currentReading < previousReading)
            throw new ArgumentException("Current meter reading cannot be lower than previous reading.");
        if (ratePerCubicMeterKes < 0m)
            throw new ArgumentException("Water rate per cubic metre cannot be negative.");

        var consumption = Math.Round(currentReading - previousReading, 3);
        var cost = Math.Round(consumption * ratePerCubicMeterKes, 2, MidpointRounding.AwayFromZero);
        var now = DateTime.UtcNow;

        return new ManualMeterReading
        {
            PropertyId = propertyId,
            AccountId = accountId,
            ApartmentId = apartmentId,
            TenantId = tenantId,
            TenancyId = tenancyId,
            PreviousReading = previousReading,
            CurrentReading = currentReading,
            ConsumptionCubicMeters = consumption,
            RatePerCubicMeterKes = ratePerCubicMeterKes,
            CalculatedCostKes = cost,
            ReadingTakenAtUtc = now,
            EntryMethod = string.IsNullOrWhiteSpace(entryMethod) ? "CameraScan" : entryMethod.Trim(),
            PhotoDataUrl = string.IsNullOrWhiteSpace(photoDataUrl) ? null : photoDataUrl,
            PhotoCapturedAtUtc = !string.IsNullOrWhiteSpace(photoDataUrl) ? (photoCapturedAtUtc ?? now) : null,
            RecordedByUserId = recordedByUserId,
            RecordedByName = recordedByName.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            CreatedBy = recordedByUserId ?? recordedByName
        };
    }

    public void LinkRentCharge(Guid rentChargeId)
    {
        LinkedRentChargeId = rentChargeId;
        MarkUpdated();
    }

    public void MarkSmsBillSent(DateTime utcNow)
    {
        SmsBillSent = true;
        SmsBillSentAtUtc = utcNow;
        MarkUpdated();
    }
}
