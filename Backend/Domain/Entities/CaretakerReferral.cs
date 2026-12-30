using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Tracks a building registered by a caretaker pending the property owner's SMS acceptance & handover,
/// plus the thank-you referral reward owed to the caretaker once accepted.
/// </summary>
public class CaretakerReferral : AuditableEntity
{
    public Guid SubmissionId { get; private set; }
    public Guid PropertyId { get; private set; }
    public Guid AccountId { get; private set; }
    public Guid CaretakerPersonId { get; private set; }
    public Guid CaretakerUserId { get; private set; }
    public string LandlordName { get; private set; } = default!;
    public string LandlordPhoneE164 { get; private set; } = default!;
    public string InviteToken { get; private set; } = default!;
    public bool InviteSmsSent { get; private set; }
    public CaretakerReferralStatus Status { get; private set; } = CaretakerReferralStatus.PendingOwnerAcceptance;
    public decimal RewardAmountKes { get; private set; }
    public Guid? AcceptedByOwnerId { get; private set; }
    public Guid? AcceptedByPersonId { get; private set; }
    public DateTime? AcceptedAtUtc { get; private set; }

    private CaretakerReferral() { }

    public static CaretakerReferral Create(
        Guid submissionId,
        Guid propertyId,
        Guid accountId,
        Guid caretakerPersonId,
        Guid caretakerUserId,
        string landlordName,
        string landlordPhoneE164,
        string inviteToken,
        bool inviteSmsSent,
        decimal rewardAmountKes,
        string? createdBy = null)
    {
        return new CaretakerReferral
        {
            SubmissionId = submissionId,
            PropertyId = propertyId,
            AccountId = accountId,
            CaretakerPersonId = caretakerPersonId,
            CaretakerUserId = caretakerUserId,
            LandlordName = landlordName.Trim(),
            LandlordPhoneE164 = landlordPhoneE164.Trim(),
            InviteToken = inviteToken,
            InviteSmsSent = inviteSmsSent,
            Status = CaretakerReferralStatus.PendingOwnerAcceptance,
            RewardAmountKes = rewardAmountKes,
            CreatedBy = createdBy
        };
    }

    public void MarkOwnerAccepted(Guid ownerId, Guid ownerPersonId, string updatedBy)
    {
        AcceptedByOwnerId = ownerId;
        AcceptedByPersonId = ownerPersonId;
        AcceptedAtUtc = DateTime.UtcNow;
        Status = RewardAmountKes > 0m ? CaretakerReferralStatus.RewardDue : CaretakerReferralStatus.OwnerAccepted;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void MarkRewardPaid(string updatedBy)
    {
        Status = CaretakerReferralStatus.RewardPaid;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }
}
