using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Represents an action submitted by a team member with Manage rights that awaits an Approver's sign-off.
/// </summary>
public class ApprovalRequest : AuditableEntity
{
    public Guid AccountId { get; private set; }
    public Guid PropertyId { get; private set; }
    public string RightsArea { get; private set; } = default!;
    public string ActionType { get; private set; } = default!;
    public string Title { get; private set; } = default!;
    public string? SummaryText { get; private set; }
    public string? PayloadJson { get; private set; }
    public Guid? RequestedByPersonId { get; private set; }
    public Guid? RequestedByUserId { get; private set; }
    public string RequestedByName { get; private set; } = default!;
    public ApprovalRequestStatus Status { get; private set; } = ApprovalRequestStatus.Pending;
    public Guid? ReviewedByUserId { get; private set; }
    public string? ReviewedByName { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public string? ReviewNotes { get; private set; }

    public Property Property { get; private set; } = default!;

    private ApprovalRequest() { }

    public static ApprovalRequest Create(
        Guid accountId,
        Guid propertyId,
        string rightsArea,
        string actionType,
        string title,
        string requestedByName,
        Guid? requestedByUserId = null,
        Guid? requestedByPersonId = null,
        string? summaryText = null,
        string? payloadJson = null,
        string? createdBy = null)
    {
        return new ApprovalRequest
        {
            AccountId = accountId,
            PropertyId = propertyId,
            RightsArea = rightsArea.Trim(),
            ActionType = actionType.Trim(),
            Title = title.Trim(),
            SummaryText = string.IsNullOrWhiteSpace(summaryText) ? null : summaryText.Trim(),
            PayloadJson = payloadJson,
            RequestedByPersonId = requestedByPersonId,
            RequestedByUserId = requestedByUserId,
            RequestedByName = requestedByName.Trim(),
            Status = ApprovalRequestStatus.Pending,
            CreatedBy = createdBy
        };
    }

    public void Approve(Guid? reviewerUserId, string reviewerName, string? notes = null)
    {
        Status = ApprovalRequestStatus.Approved;
        ReviewedByUserId = reviewerUserId;
        ReviewedByName = reviewerName.Trim();
        ReviewedAtUtc = DateTime.UtcNow;
        ReviewNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        UpdatedBy = reviewerName.Trim();
        MarkUpdated();
    }

    public void Reject(Guid? reviewerUserId, string reviewerName, string? notes = null)
    {
        Status = ApprovalRequestStatus.Rejected;
        ReviewedByUserId = reviewerUserId;
        ReviewedByName = reviewerName.Trim();
        ReviewedAtUtc = DateTime.UtcNow;
        ReviewNotes = string.IsNullOrWhiteSpace(notes) ? "Declined" : notes.Trim();
        UpdatedBy = reviewerName.Trim();
        MarkUpdated();
    }
}
