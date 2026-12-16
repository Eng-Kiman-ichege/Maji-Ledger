using MajiLedger.Domain.Common;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Audit log & lookup history for every STS token generated directly or via vending/maintenance APIs.
/// Works for both apartment-assigned meters and standalone/unassigned meters.
/// </summary>
public class StsTokenLog : BaseEntity
{
    public Guid? MeterId { get; private set; }
    public string MeterNumber { get; private set; } = default!;
    public Guid? PropertyId { get; private set; }
    public string? PropertyName { get; private set; }
    public string? BuildingName { get; private set; }
    public Guid? ApartmentId { get; private set; }
    public string? UnitNumber { get; private set; }
    public Guid? WaterTransactionId { get; private set; }

    public string TokenValue { get; private set; } = default!;
    public string TokenKind { get; private set; } = "Recharge"; // Recharge, ClearCredit, ClearTamper, TestVend
    public string VendingMode { get; private set; } = "Placeholder"; // Live, Placeholder
    public decimal Amount { get; private set; }
    public decimal UnitsCalculated { get; private set; }
    public decimal? UnitRateApplied { get; private set; }
    public string? TariffLabel { get; private set; }
    public decimal? ServiceCharge { get; private set; }
    public string Reference { get; private set; } = default!;
    public string Status { get; private set; } = "Generated"; // Generated, Delivered, Failed
    public string? IssuedBy { get; private set; }
    public DateTime IssuedAt { get; private set; }

    // Navigation
    public Meter? Meter { get; private set; }

    private StsTokenLog() { }

    public static StsTokenLog Create(
        string meterNumber,
        string tokenValue,
        string tokenKind,
        string vendingMode,
        decimal amount,
        decimal unitsCalculated,
        string reference,
        Guid? meterId = null,
        Guid? propertyId = null,
        string? propertyName = null,
        string? buildingName = null,
        Guid? apartmentId = null,
        string? unitNumber = null,
        Guid? waterTransactionId = null,
        decimal? unitRateApplied = null,
        string? tariffLabel = null,
        decimal? serviceCharge = null,
        string status = "Generated",
        string? issuedBy = null,
        DateTime? issuedAt = null)
    {
        if (string.IsNullOrWhiteSpace(meterNumber))
            throw new ArgumentException("Meter number is required.", nameof(meterNumber));
        if (string.IsNullOrWhiteSpace(tokenValue))
            throw new ArgumentException("Token value is required.", nameof(tokenValue));

        return new StsTokenLog
        {
            MeterId = meterId,
            MeterNumber = meterNumber.Trim(),
            PropertyId = propertyId,
            PropertyName = propertyName,
            BuildingName = buildingName,
            ApartmentId = apartmentId,
            UnitNumber = unitNumber,
            WaterTransactionId = waterTransactionId,
            TokenValue = tokenValue.Trim(),
            TokenKind = tokenKind,
            VendingMode = vendingMode,
            Amount = amount,
            UnitsCalculated = unitsCalculated,
            UnitRateApplied = unitRateApplied,
            TariffLabel = tariffLabel,
            ServiceCharge = serviceCharge,
            Reference = reference,
            Status = status,
            IssuedBy = issuedBy,
            IssuedAt = issuedAt ?? DateTime.UtcNow
        };
    }
}
