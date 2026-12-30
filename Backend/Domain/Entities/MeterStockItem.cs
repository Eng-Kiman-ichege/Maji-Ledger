using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Physical STS prepaid water meter inventory tracked by serial number through
/// store receipt, field-installer assignment, on-site unit installation, warranty, fault & replacement.
/// </summary>
public class MeterStockItem : AuditableEntity
{
    public string SerialNumber { get; private set; } = default!;
    public string MeterNumber { get; private set; } = default!;
    public string? Manufacturer { get; private set; }
    public string? Model { get; private set; }
    public string? SupplierBatch { get; private set; }

    public MeterStockStatus Status { get; private set; } = MeterStockStatus.InStore;
    public int WarrantyMonths { get; private set; } = 24;
    public DateTime PurchasedAtUtc { get; private set; }
    public DateTime? WarrantyExpiresAtUtc { get; private set; }

    public Guid? AssignedInstallerUserId { get; private set; }
    public string? AssignedInstallerName { get; private set; }
    public Guid? AssignedInstallJobId { get; private set; }
    public DateTime? AssignedAtUtc { get; private set; }

    public Guid? InstalledPropertyId { get; private set; }
    public Guid? InstalledApartmentId { get; private set; }
    public Guid? LinkedMeterId { get; private set; }
    public DateTime? InstalledAtUtc { get; private set; }

    public string? FaultReason { get; private set; }
    public DateTime? FaultReportedAtUtc { get; private set; }
    public string? ReplacedBySerialNumber { get; private set; }

    private MeterStockItem() { }

    public static MeterStockItem ReceiveIntoStore(
        string serialNumber,
        string meterNumber,
        string? manufacturer = null,
        string? model = null,
        string? supplierBatch = null,
        int warrantyMonths = 24,
        DateTime? purchasedAtUtc = null,
        string createdBy = "Inventory")
    {
        if (string.IsNullOrWhiteSpace(serialNumber))
            throw new ArgumentException("Serial number is required.", nameof(serialNumber));
        var cleanSerial = serialNumber.Trim().ToUpperInvariant();
        var cleanMeter = string.IsNullOrWhiteSpace(meterNumber) ? cleanSerial : meterNumber.Trim();

        return new MeterStockItem
        {
            SerialNumber = cleanSerial,
            MeterNumber = cleanMeter,
            Manufacturer = string.IsNullOrWhiteSpace(manufacturer) ? null : manufacturer.Trim(),
            Model = string.IsNullOrWhiteSpace(model) ? null : model.Trim(),
            SupplierBatch = string.IsNullOrWhiteSpace(supplierBatch) ? null : supplierBatch.Trim(),
            Status = MeterStockStatus.InStore,
            WarrantyMonths = Math.Clamp(warrantyMonths, 1, 120),
            PurchasedAtUtc = purchasedAtUtc?.ToUniversalTime() ?? DateTime.UtcNow,
            CreatedBy = createdBy
        };
    }

    public void AssignToInstaller(Guid installerUserId, string installerName, Guid? installJobId, string actor)
    {
        if (Status == MeterStockStatus.Installed)
            throw new InvalidOperationException($"Meter '{SerialNumber}' is already installed on a unit.");
        if (Status is MeterStockStatus.Faulty or MeterStockStatus.Replaced or MeterStockStatus.Retired)
            throw new InvalidOperationException($"Cannot assign meter '{SerialNumber}' with status '{Status}'.");

        AssignedInstallerUserId = installerUserId;
        AssignedInstallerName = installerName.Trim();
        AssignedInstallJobId = installJobId;
        AssignedAtUtc = DateTime.UtcNow;
        Status = MeterStockStatus.Assigned;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void MarkInstalled(Guid propertyId, Guid apartmentId, Guid linkedMeterId, string actor)
    {
        if (Status is MeterStockStatus.Faulty or MeterStockStatus.Replaced or MeterStockStatus.Retired)
            throw new InvalidOperationException($"Cannot install meter '{SerialNumber}' with status '{Status}'.");

        var now = DateTime.UtcNow;
        InstalledPropertyId = propertyId;
        InstalledApartmentId = apartmentId;
        LinkedMeterId = linkedMeterId;
        InstalledAtUtc = now;
        WarrantyExpiresAtUtc ??= now.AddMonths(WarrantyMonths);
        Status = MeterStockStatus.Installed;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void ReportFaultAndMarkReplaced(string faultReason, string? replacementSerialNumber, string actor)
    {
        FaultReason = string.IsNullOrWhiteSpace(faultReason) ? "Meter fault reported during field inspection." : faultReason.Trim();
        FaultReportedAtUtc = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(replacementSerialNumber))
        {
            ReplacedBySerialNumber = replacementSerialNumber.Trim().ToUpperInvariant();
            Status = MeterStockStatus.Replaced;
        }
        else
        {
            Status = MeterStockStatus.Faulty;
        }
        UpdatedBy = actor;
        MarkUpdated();
    }
}
