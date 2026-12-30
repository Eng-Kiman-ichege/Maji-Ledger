using MajiLedger.Domain.Common;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Signed tenancy lease PDF/image or addendum uploaded onto a tenancy record.
/// </summary>
public class TenancyLeaseDocument : AuditableEntity
{
    public Guid TenancyId { get; private set; }
    public Guid PropertyId { get; private set; }
    public string Title { get; private set; } = default!;
    public string DocumentCategory { get; private set; } = "SignedLease"; // SignedLease | Addendum | IdDocument
    public string FileName { get; private set; } = default!;
    public string ContentType { get; private set; } = "application/pdf";
    public long FileSizeBytes { get; private set; }
    public string FileDataUrl { get; private set; } = default!;
    public DateTime? SignedByTenantAtUtc { get; private set; }
    public string UploadedBy { get; private set; } = default!;

    public Tenancy Tenancy { get; private set; } = default!;

    private TenancyLeaseDocument() { }

    public static TenancyLeaseDocument Create(
        Guid tenancyId,
        Guid propertyId,
        string title,
        string documentCategory,
        string fileName,
        string contentType,
        long fileSizeBytes,
        string fileDataUrl,
        DateTime? signedAtUtc,
        string uploadedBy)
    {
        if (string.IsNullOrWhiteSpace(fileDataUrl))
            throw new ArgumentException("Lease file data cannot be empty.", nameof(fileDataUrl));

        return new TenancyLeaseDocument
        {
            TenancyId = tenancyId,
            PropertyId = propertyId,
            Title = string.IsNullOrWhiteSpace(title) ? fileName.Trim() : title.Trim(),
            DocumentCategory = string.IsNullOrWhiteSpace(documentCategory) ? "SignedLease" : documentCategory.Trim(),
            FileName = string.IsNullOrWhiteSpace(fileName) ? "lease.pdf" : fileName.Trim(),
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/pdf" : contentType.Trim(),
            FileSizeBytes = fileSizeBytes,
            FileDataUrl = fileDataUrl,
            SignedByTenantAtUtc = signedAtUtc,
            UploadedBy = uploadedBy,
            CreatedBy = uploadedBy
        };
    }
}
