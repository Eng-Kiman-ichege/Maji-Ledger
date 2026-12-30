using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Tracks an end-to-end field-agent site meter installation workflow:
/// GPS pin confirmation, geotagged site photos, unit check, digital meter agreement,
/// proof-of-right document, per-unit meter scan or bulk meter scan, and Level 2 + Meter Plan activation.
/// </summary>
public class FieldInstallJob : AuditableEntity
{
    public Guid PropertyId { get; private set; }
    public Guid? SalesLeadId { get; private set; }
    public Guid? AccountId { get; private set; }

    public Guid AssignedAgentUserId { get; private set; }
    public string AssignedAgentName { get; private set; } = default!;
    public DateTime? ScheduledVisitUtc { get; private set; }

    public InstallJobStatus Status { get; private set; } = InstallJobStatus.Scheduled;

    // 1. GPS Pin confirmation
    public bool PinConfirmed { get; private set; }
    public double? ConfirmedLatitude { get; private set; }
    public double? ConfirmedLongitude { get; private set; }
    public DateTime? PinConfirmedAtUtc { get; private set; }

    // 2. Unit reconciliation check
    public bool UnitCheckCompleted { get; private set; }
    public int VerifiedUnitCount { get; private set; }

    // 3. Digital meter agreement (commission terms + landlord/manager acceptance)
    public bool DigitalAgreementSigned { get; private set; }
    public WaterCommissionModel AgreementCommissionModel { get; private set; } = WaterCommissionModel.Percentage;
    public decimal AgreementCommissionRateValue { get; private set; } = 10m;
    public string? AgreementSignerName { get; private set; }
    public string? AgreementReference { get; private set; }
    public DateTime? AgreementSignedAtUtc { get; private set; }

    // 4. Proof-of-right upload reference (also stored in encrypted vault)
    public bool ProofOfRightUploaded { get; private set; }
    public Guid? ProofVaultDocumentId { get; private set; }
    public string? ProofDocumentTitle { get; private set; }

    // 5. Geotagged site photos JSON array
    public string GeotaggedPhotosJson { get; private set; } = "[]";

    // 6. Meter scan completion stats
    public int MetersInstalledCount { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public string? CompletionNotes { get; private set; }

    public Property Property { get; private set; } = default!;

    private FieldInstallJob() { }

    public static FieldInstallJob Create(
        Guid propertyId,
        Guid? salesLeadId,
        Guid? accountId,
        Guid assignedAgentUserId,
        string assignedAgentName,
        DateTime? scheduledVisitUtc,
        string createdBy)
    {
        return new FieldInstallJob
        {
            PropertyId = propertyId,
            SalesLeadId = salesLeadId,
            AccountId = accountId,
            AssignedAgentUserId = assignedAgentUserId,
            AssignedAgentName = assignedAgentName.Trim(),
            ScheduledVisitUtc = scheduledVisitUtc?.ToUniversalTime(),
            Status = InstallJobStatus.Scheduled,
            CreatedBy = createdBy
        };
    }

    public void ConfirmPin(double latitude, double longitude, string actor)
    {
        ConfirmedLatitude = latitude;
        ConfirmedLongitude = longitude;
        PinConfirmed = true;
        PinConfirmedAtUtc = DateTime.UtcNow;
        if (Status == InstallJobStatus.Scheduled)
            Status = InstallJobStatus.PinConfirmed;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void UpdateGeotaggedPhotos(string photosJson, string actor)
    {
        GeotaggedPhotosJson = string.IsNullOrWhiteSpace(photosJson) ? "[]" : photosJson;
        if (Status == InstallJobStatus.Scheduled || Status == InstallJobStatus.PinConfirmed)
            Status = InstallJobStatus.InProgress;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void ConfirmUnitCheck(int unitCount, string actor)
    {
        UnitCheckCompleted = true;
        VerifiedUnitCount = Math.Max(1, unitCount);
        if (Status == InstallJobStatus.Scheduled || Status == InstallJobStatus.PinConfirmed)
            Status = InstallJobStatus.InProgress;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void SignDigitalAgreement(
        WaterCommissionModel model,
        decimal rateValue,
        string signerName,
        string agreementRef,
        string actor)
    {
        AgreementCommissionModel = model;
        AgreementCommissionRateValue = rateValue;
        AgreementSignerName = signerName.Trim();
        AgreementReference = string.IsNullOrWhiteSpace(agreementRef) ? $"AGR-{Guid.NewGuid():N}"[..12].ToUpperInvariant() : agreementRef.Trim();
        AgreementSignedAtUtc = DateTime.UtcNow;
        DigitalAgreementSigned = true;
        Status = InstallJobStatus.InProgress;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void AttachProofOfRight(Guid vaultDocId, string title, string actor)
    {
        ProofOfRightUploaded = true;
        ProofVaultDocumentId = vaultDocId;
        ProofDocumentTitle = title;
        Status = InstallJobStatus.InProgress;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void RecordMetersInstalled(int additionalCount, string actor)
    {
        MetersInstalledCount += Math.Max(0, additionalCount);
        Status = InstallJobStatus.InProgress;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void CompleteAndGoLive(string? notes, string actor)
    {
        Status = InstallJobStatus.CompletedLive;
        CompletedAtUtc = DateTime.UtcNow;
        CompletionNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        UpdatedBy = actor;
        MarkUpdated();
    }
}
