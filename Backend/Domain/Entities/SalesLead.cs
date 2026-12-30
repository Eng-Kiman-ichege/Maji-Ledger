using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// SpaceKC prepaid meter sales lead record tracked from first contact (New) through Live installation or Lost.
/// Automatically generated when prepaid meters are selected during self-sign-up, and manually creatable by Sales.
/// </summary>
public class SalesLead : AuditableEntity
{
    public string LeadCode { get; private set; } = default!;
    public string PropertyName { get; private set; } = default!;
    public string ContactName { get; private set; } = default!;
    public string ContactPhoneE164 { get; private set; } = default!;
    public string? ContactEmail { get; private set; }
    public string? County { get; private set; }
    public string? SubCounty { get; private set; }
    public string? Area { get; private set; }
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }
    public int EstimatedUnits { get; private set; }
    public SalesLeadSource Source { get; private set; } = SalesLeadSource.Website;
    public SalesLeadStage Stage { get; private set; } = SalesLeadStage.New;
    public string? LostReason { get; private set; }
    public Guid? AssignedAgentUserId { get; private set; }
    public Guid? PropertyId { get; private set; }
    public Guid? AccountId { get; private set; }
    public Guid? OnboardingSubmissionId { get; private set; }
    public DateTime FirstContactDueUtc { get; private set; } // 48-working-hour SLA
    public DateTime? FirstContactedAtUtc { get; private set; }
    public DateTime? NextFollowUpUtc { get; private set; }
    public string? LoiDocumentName { get; private set; }
    public string? LoiDocumentDataUrl { get; private set; }
    public string? AgreementDocumentName { get; private set; }
    public string? AgreementDocumentDataUrl { get; private set; }
    public string? Notes { get; private set; }
    public bool IsCaretakerReferral { get; private set; }

    public ApplicationUser? AssignedAgent { get; private set; }
    public Property? Property { get; private set; }

    private SalesLead() { }

    public static SalesLead Create(
        string propertyName,
        string contactName,
        string contactPhoneE164,
        int estimatedUnits,
        SalesLeadSource source,
        DateTime firstContactDueUtc,
        string? contactEmail = null,
        string? county = null,
        string? subCounty = null,
        string? area = null,
        double? latitude = null,
        double? longitude = null,
        Guid? assignedAgentUserId = null,
        Guid? propertyId = null,
        Guid? accountId = null,
        Guid? onboardingSubmissionId = null,
        bool isCaretakerReferral = false,
        string? notes = null,
        string? createdBy = null)
    {
        return new SalesLead
        {
            LeadCode = $"LEAD-{Guid.NewGuid():N}"[..11].ToUpperInvariant(),
            PropertyName = propertyName.Trim(),
            ContactName = contactName.Trim(),
            ContactPhoneE164 = contactPhoneE164.Trim(),
            ContactEmail = string.IsNullOrWhiteSpace(contactEmail) ? null : contactEmail.Trim().ToLowerInvariant(),
            County = string.IsNullOrWhiteSpace(county) ? null : county.Trim(),
            SubCounty = string.IsNullOrWhiteSpace(subCounty) ? null : subCounty.Trim(),
            Area = string.IsNullOrWhiteSpace(area) ? null : area.Trim(),
            Latitude = latitude,
            Longitude = longitude,
            EstimatedUnits = Math.Max(1, estimatedUnits),
            Source = source,
            Stage = SalesLeadStage.New,
            FirstContactDueUtc = firstContactDueUtc,
            NextFollowUpUtc = firstContactDueUtc,
            AssignedAgentUserId = assignedAgentUserId,
            PropertyId = propertyId,
            AccountId = accountId,
            OnboardingSubmissionId = onboardingSubmissionId,
            IsCaretakerReferral = isCaretakerReferral,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            CreatedBy = createdBy
        };
    }

    public void MoveToStage(SalesLeadStage stage, string? lostReason, DateTime? nextFollowUpUtc, string? notes, string updatedBy)
    {
        Stage = stage;
        if (stage == SalesLeadStage.Contacted && FirstContactedAtUtc == null)
            FirstContactedAtUtc = DateTime.UtcNow;
        if (stage != SalesLeadStage.New && FirstContactedAtUtc == null)
            FirstContactedAtUtc = DateTime.UtcNow;
        if (stage == SalesLeadStage.Lost)
            LostReason = string.IsNullOrWhiteSpace(lostReason) ? "Unspecified" : lostReason.Trim();
        else
            LostReason = null;

        if (nextFollowUpUtc.HasValue)
            NextFollowUpUtc = nextFollowUpUtc.Value;
        if (!string.IsNullOrWhiteSpace(notes))
            Notes = notes.Trim();

        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void AssignAgent(Guid agentUserId, string updatedBy)
    {
        AssignedAgentUserId = agentUserId;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void AttachLoi(string fileName, string dataUrl, string updatedBy)
    {
        LoiDocumentName = fileName.Trim();
        LoiDocumentDataUrl = dataUrl;
        if (Stage < SalesLeadStage.LoiSigned && Stage != SalesLeadStage.Lost)
        {
            Stage = SalesLeadStage.LoiSigned;
            FirstContactedAtUtc ??= DateTime.UtcNow;
        }
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void AttachAgreement(string fileName, string dataUrl, string updatedBy)
    {
        AgreementDocumentName = fileName.Trim();
        AgreementDocumentDataUrl = dataUrl;
        if (Stage < SalesLeadStage.AgreementSigned && Stage != SalesLeadStage.Lost)
        {
            Stage = SalesLeadStage.AgreementSigned;
            FirstContactedAtUtc ??= DateTime.UtcNow;
        }
        UpdatedBy = updatedBy;
        MarkUpdated();
    }
}
