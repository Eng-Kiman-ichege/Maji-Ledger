using MajiLedger.Domain.Common;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Tracks Option 1 M-Pesa statement rows or incoming payment notifications uploaded for a landlord's own PayBill/Till.
/// </summary>
public class MpesaStatementImportItem : BaseEntity
{
    public Guid PropertyId { get; private set; }
    public string ProviderReceipt { get; private set; } = default!;
    public DateTime PaidAtUtc { get; private set; }
    public decimal AmountKes { get; private set; }
    public string? AccountReference { get; private set; }
    public string? PayerPhone { get; private set; }
    public string? PayerName { get; private set; }
    public string MatchStatus { get; private set; } = "Unmatched"; // Matched | Unmatched | Duplicate
    public Guid? MatchedApartmentId { get; private set; }
    public string? MatchedUnitLabel { get; private set; }
    public Guid? MatchedTenancyId { get; private set; }
    public Guid? MatchedRentPaymentId { get; private set; }
    public string UploadedBy { get; private set; } = default!;

    public Property Property { get; private set; } = default!;

    private MpesaStatementImportItem() { }

    public static MpesaStatementImportItem Create(
        Guid propertyId,
        string providerReceipt,
        DateTime paidAtUtc,
        decimal amountKes,
        string? accountReference,
        string? payerPhone,
        string? payerName,
        string uploadedBy)
    {
        return new MpesaStatementImportItem
        {
            PropertyId = propertyId,
            ProviderReceipt = providerReceipt.Trim().ToUpperInvariant(),
            PaidAtUtc = paidAtUtc,
            AmountKes = amountKes,
            AccountReference = string.IsNullOrWhiteSpace(accountReference) ? null : accountReference.Trim(),
            PayerPhone = string.IsNullOrWhiteSpace(payerPhone) ? null : payerPhone.Trim(),
            PayerName = string.IsNullOrWhiteSpace(payerName) ? null : payerName.Trim(),
            UploadedBy = uploadedBy,
            MatchStatus = "Unmatched"
        };
    }

    public void MarkMatched(Guid apartmentId, string unitLabel, Guid tenancyId, Guid rentPaymentId)
    {
        MatchStatus = "Matched";
        MatchedApartmentId = apartmentId;
        MatchedUnitLabel = unitLabel;
        MatchedTenancyId = tenancyId;
        MatchedRentPaymentId = rentPaymentId;
        MarkUpdated();
    }

    public void MarkDuplicate()
    {
        MatchStatus = "Duplicate";
        MarkUpdated();
    }
}
