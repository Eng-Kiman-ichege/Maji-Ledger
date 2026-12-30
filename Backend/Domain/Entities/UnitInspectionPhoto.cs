using MajiLedger.Domain.Common;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Move-In and Move-Out inspection photographs captured per room/fixture on a tenancy
/// so landlords and tenants can compare condition side-by-side before settling deposits.
/// </summary>
public class UnitInspectionPhoto : AuditableEntity
{
    public Guid TenancyId { get; private set; }
    public Guid? MoveOutNoticeId { get; private set; }
    public Guid PropertyId { get; private set; }
    public Guid ApartmentId { get; private set; }

    public string Stage { get; private set; } = "MoveOut"; // MoveIn | MoveOut
    public string RoomOrArea { get; private set; } = "Living Room";
    public string PhotoDataUrl { get; private set; } = default!;
    public string ConditionRating { get; private set; } = "Good"; // Good | WearAndTear | Damaged
    public decimal EstimatedRepairCostKes { get; private set; }
    public string? Caption { get; private set; }
    public DateTime CapturedAtUtc { get; private set; }
    public string CapturedBy { get; private set; } = default!;

    public Tenancy Tenancy { get; private set; } = default!;

    private UnitInspectionPhoto() { }

    public static UnitInspectionPhoto Create(
        Guid tenancyId,
        Guid? moveOutNoticeId,
        Guid propertyId,
        Guid apartmentId,
        string stage,
        string roomOrArea,
        string photoDataUrl,
        string conditionRating,
        decimal estimatedRepairCostKes,
        string? caption,
        string capturedBy)
    {
        if (string.IsNullOrWhiteSpace(photoDataUrl))
            throw new ArgumentException("Inspection photo data is required.", nameof(photoDataUrl));

        var normalizedStage = string.Equals(stage, "MoveIn", StringComparison.OrdinalIgnoreCase) ? "MoveIn" : "MoveOut";

        return new UnitInspectionPhoto
        {
            TenancyId = tenancyId,
            MoveOutNoticeId = moveOutNoticeId,
            PropertyId = propertyId,
            ApartmentId = apartmentId,
            Stage = normalizedStage,
            RoomOrArea = string.IsNullOrWhiteSpace(roomOrArea) ? "General Area" : roomOrArea.Trim(),
            PhotoDataUrl = photoDataUrl,
            ConditionRating = string.IsNullOrWhiteSpace(conditionRating) ? "Good" : conditionRating.Trim(),
            EstimatedRepairCostKes = Math.Max(0m, Math.Round(estimatedRepairCostKes, 2)),
            Caption = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim(),
            CapturedAtUtc = DateTime.UtcNow,
            CapturedBy = capturedBy,
            CreatedBy = capturedBy
        };
    }

    public void AttachNotice(Guid noticeId)
    {
        MoveOutNoticeId = noticeId;
        MarkUpdated();
    }
}
