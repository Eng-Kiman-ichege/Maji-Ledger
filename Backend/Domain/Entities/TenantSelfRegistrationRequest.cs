using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Tracks an SMS tenant self-registration link and subsequent landlord/manager approval workflow.
/// </summary>
public class TenantSelfRegistrationRequest : AuditableEntity
{
    public Guid PropertyId { get; private set; }
    public Guid AccountId { get; private set; }
    public Guid? SuggestedApartmentId { get; private set; }
    public string InviteToken { get; private set; } = default!;
    public string TargetPhoneE164 { get; private set; } = default!;
    public string? SubmittedFullName { get; private set; }
    public string? SubmittedEmail { get; private set; }
    public string? SubmittedNationalId { get; private set; }
    public DateTime? MoveInDate { get; private set; }
    public string? Notes { get; private set; }
    public TenantSelfRegistrationStatus Status { get; private set; } = TenantSelfRegistrationStatus.LinkIssued;
    public Guid? ApprovedTenantId { get; private set; }
    public Guid? ApprovedTenancyId { get; private set; }
    public string? ReviewedBy { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public string? RejectionReason { get; private set; }

    public Property Property { get; private set; } = default!;
    public Apartment? SuggestedApartment { get; private set; }

    private TenantSelfRegistrationRequest() { }

    public static TenantSelfRegistrationRequest IssueInvite(
        Guid propertyId,
        Guid accountId,
        string targetPhoneE164,
        Guid? suggestedApartmentId = null,
        string? createdBy = null)
    {
        return new TenantSelfRegistrationRequest
        {
            PropertyId = propertyId,
            AccountId = accountId,
            SuggestedApartmentId = suggestedApartmentId,
            InviteToken = Guid.NewGuid().ToString("N")[..14].ToUpperInvariant(),
            TargetPhoneE164 = targetPhoneE164.Trim(),
            Status = TenantSelfRegistrationStatus.LinkIssued,
            CreatedBy = createdBy
        };
    }

    public void SubmitDetails(
        string fullName,
        string phoneE164,
        Guid? apartmentId,
        string? email,
        string? nationalId,
        DateTime? moveInDate,
        string? notes)
    {
        SubmittedFullName = fullName.Trim();
        TargetPhoneE164 = phoneE164.Trim();
        SuggestedApartmentId = apartmentId;
        SubmittedEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        SubmittedNationalId = string.IsNullOrWhiteSpace(nationalId) ? null : nationalId.Trim();
        MoveInDate = moveInDate;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        Status = TenantSelfRegistrationStatus.PendingApproval;
        MarkUpdated();
    }

    public void Approve(Guid tenantId, Guid? tenancyId, string reviewedBy)
    {
        Status = TenantSelfRegistrationStatus.Approved;
        ApprovedTenantId = tenantId;
        ApprovedTenancyId = tenancyId;
        ReviewedBy = reviewedBy;
        ReviewedAtUtc = DateTime.UtcNow;
        UpdatedBy = reviewedBy;
        MarkUpdated();
    }

    public void Reject(string reason, string reviewedBy)
    {
        Status = TenantSelfRegistrationStatus.Rejected;
        RejectionReason = string.IsNullOrWhiteSpace(reason) ? "Declined by manager" : reason.Trim();
        ReviewedBy = reviewedBy;
        ReviewedAtUtc = DateTime.UtcNow;
        UpdatedBy = reviewedBy;
        MarkUpdated();
    }
}
