using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Tracks an account's application to register and switch onto its own branded alphanumeric SMS Sender ID
/// (uploading a Certificate of Incorporation or Trademark Registration and paying the carrier registration fee).
/// Default accounts use the shared SpaceKC Sender ID until an own application is approved.
/// </summary>
public class SenderIdApplication : AuditableEntity
{
    public Guid AccountId { get; private set; }
    public string RequestedSenderId { get; private set; } = default!;
    public string OrganizationName { get; private set; } = default!;
    public string? PurposeSummary { get; private set; }

    public string CertificateFileName { get; private set; } = default!;
    public string CertificateContentType { get; private set; } = "application/pdf";
    public string CertificateDataUrlOrBase64 { get; private set; } = default!;

    public decimal RegistrationFeeKes { get; private set; } = 5000m;
    public string? FeeCheckoutRequestId { get; private set; }
    public string? FeeMpesaReceipt { get; private set; }
    public DateTime? FeePaidAtUtc { get; private set; }

    public SenderIdApplicationStatus Status { get; private set; } = SenderIdApplicationStatus.PendingFee;
    public string? RejectionReason { get; private set; }
    public DateTime? SubmittedToCarrierAtUtc { get; private set; }
    public DateTime? ApprovedAtUtc { get; private set; }
    public string? ReviewedBy { get; private set; }

    public Account Account { get; private set; } = default!;

    private SenderIdApplication() { }

    public static SenderIdApplication Create(
        Guid accountId,
        string requestedSenderId,
        string organizationName,
        string certificateFileName,
        string certificateContentType,
        string certificateDataUrlOrBase64,
        decimal registrationFeeKes,
        string? purposeSummary,
        string createdBy)
    {
        var cleanSender = (requestedSenderId ?? string.Empty).Trim();
        if (cleanSender.Length is < 3 or > 11)
            throw new ArgumentException("Alphanumeric Sender ID must be between 3 and 11 characters.", nameof(requestedSenderId));
        if (string.IsNullOrWhiteSpace(organizationName))
            throw new ArgumentException("Organization or brand name is required.", nameof(organizationName));
        if (string.IsNullOrWhiteSpace(certificateDataUrlOrBase64))
            throw new ArgumentException("Certificate of Incorporation or Trademark Registration document is required.", nameof(certificateDataUrlOrBase64));

        return new SenderIdApplication
        {
            AccountId = accountId,
            RequestedSenderId = cleanSender,
            OrganizationName = organizationName.Trim(),
            PurposeSummary = string.IsNullOrWhiteSpace(purposeSummary) ? null : purposeSummary.Trim(),
            CertificateFileName = string.IsNullOrWhiteSpace(certificateFileName) ? "certificate.pdf" : certificateFileName.Trim(),
            CertificateContentType = string.IsNullOrWhiteSpace(certificateContentType) ? "application/pdf" : certificateContentType.Trim(),
            CertificateDataUrlOrBase64 = certificateDataUrlOrBase64,
            RegistrationFeeKes = registrationFeeKes > 0m ? registrationFeeKes : 5000m,
            Status = SenderIdApplicationStatus.PendingFee,
            CreatedBy = createdBy
        };
    }

    public void AttachFeeCheckout(string checkoutRequestId, string actor)
    {
        FeeCheckoutRequestId = checkoutRequestId;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void ConfirmFeePayment(string mpesaReceipt, string actor)
    {
        if (FeePaidAtUtc.HasValue) return;
        FeeMpesaReceipt = mpesaReceipt;
        FeePaidAtUtc = DateTime.UtcNow;
        if (Status == SenderIdApplicationStatus.PendingFee)
            Status = SenderIdApplicationStatus.UnderReview;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void MarkSubmittedToCarrier(string reviewer)
    {
        if (!FeePaidAtUtc.HasValue)
            throw new InvalidOperationException("Registration fee must be paid before submitting Sender ID to carrier.");
        Status = SenderIdApplicationStatus.SubmittedToCarrier;
        SubmittedToCarrierAtUtc = DateTime.UtcNow;
        ReviewedBy = reviewer;
        UpdatedBy = reviewer;
        MarkUpdated();
    }

    public void Approve(string reviewer)
    {
        if (!FeePaidAtUtc.HasValue)
            throw new InvalidOperationException("Registration fee must be paid before approving Sender ID.");
        Status = SenderIdApplicationStatus.Approved;
        ApprovedAtUtc = DateTime.UtcNow;
        ReviewedBy = reviewer;
        RejectionReason = null;
        UpdatedBy = reviewer;
        MarkUpdated();
    }

    public void Reject(string reason, string reviewer)
    {
        Status = SenderIdApplicationStatus.Rejected;
        RejectionReason = string.IsNullOrWhiteSpace(reason) ? "Documentation rejected by carrier." : reason.Trim();
        ReviewedBy = reviewer;
        UpdatedBy = reviewer;
        MarkUpdated();
    }
}
