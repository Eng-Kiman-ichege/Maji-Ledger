using MajiLedger.Domain.Common;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Monthly owner remittance statement combining rent collected, net water proceeds after SpaceKC cut,
/// approved property expenses, and management commission, plus mark-as-paid settlement tracking.
/// </summary>
public class OwnerRemittanceStatement : AuditableEntity
{
    public Guid PropertyId { get; private set; }
    public Guid? ContractId { get; private set; }
    public string StatementReference { get; private set; } = default!;
    public string BillingPeriod { get; private set; } = default!; // YYYY-MM

    public decimal GrossRentCollectedKes { get; private set; }
    public decimal GrossWaterCollectedKes { get; private set; }
    public decimal SpaceKcWaterCommissionKes { get; private set; }
    public decimal LandlordWaterNetShareKes { get; private set; }
    public decimal ManagementCommissionPercent { get; private set; }
    public decimal ManagementCommissionKes { get; private set; }
    public decimal ApprovedExpensesKes { get; private set; }
    public decimal NetRemittanceDueKes { get; private set; }

    public string Status { get; private set; } = "Finalized"; // Finalized | Paid
    public string? PaymentReference { get; private set; }
    public string? PaymentNotes { get; private set; }
    public DateTime? PaidAtUtc { get; private set; }
    public string? PaidBy { get; private set; }
    public string GeneratedBy { get; private set; } = default!;

    public Property Property { get; private set; } = default!;

    private OwnerRemittanceStatement() { }

    public static OwnerRemittanceStatement Create(
        Guid propertyId,
        Guid? contractId,
        string billingPeriod,
        decimal grossRentCollectedKes,
        decimal grossWaterCollectedKes,
        decimal spaceKcWaterCommissionKes,
        decimal landlordWaterNetShareKes,
        decimal managementCommissionPercent,
        decimal managementCommissionKes,
        decimal approvedExpensesKes,
        string generatedBy)
    {
        var netDue = Math.Round(grossRentCollectedKes + landlordWaterNetShareKes - managementCommissionKes - approvedExpensesKes, 2);
        return new OwnerRemittanceStatement
        {
            PropertyId = propertyId,
            ContractId = contractId,
            StatementReference = $"REM-{billingPeriod.Replace("-", "")}-{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
            BillingPeriod = billingPeriod.Trim(),
            GrossRentCollectedKes = grossRentCollectedKes,
            GrossWaterCollectedKes = grossWaterCollectedKes,
            SpaceKcWaterCommissionKes = spaceKcWaterCommissionKes,
            LandlordWaterNetShareKes = landlordWaterNetShareKes,
            ManagementCommissionPercent = managementCommissionPercent,
            ManagementCommissionKes = managementCommissionKes,
            ApprovedExpensesKes = approvedExpensesKes,
            NetRemittanceDueKes = netDue,
            Status = "Finalized",
            GeneratedBy = generatedBy,
            CreatedBy = generatedBy
        };
    }

    public void Recalculate(
        decimal grossRentCollectedKes,
        decimal grossWaterCollectedKes,
        decimal spaceKcWaterCommissionKes,
        decimal landlordWaterNetShareKes,
        decimal managementCommissionPercent,
        decimal managementCommissionKes,
        decimal approvedExpensesKes,
        string actor)
    {
        if (Status == "Paid")
            throw new InvalidOperationException("Cannot recalculate an already-paid remittance statement.");

        GrossRentCollectedKes = grossRentCollectedKes;
        GrossWaterCollectedKes = grossWaterCollectedKes;
        SpaceKcWaterCommissionKes = spaceKcWaterCommissionKes;
        LandlordWaterNetShareKes = landlordWaterNetShareKes;
        ManagementCommissionPercent = managementCommissionPercent;
        ManagementCommissionKes = managementCommissionKes;
        ApprovedExpensesKes = approvedExpensesKes;
        NetRemittanceDueKes = Math.Round(grossRentCollectedKes + landlordWaterNetShareKes - managementCommissionKes - approvedExpensesKes, 2);
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void MarkAsPaid(string reference, string? notes, string paidBy)
    {
        if (string.IsNullOrWhiteSpace(reference))
            throw new ArgumentException("Payment reference is required when marking statement as paid.", nameof(reference));
        Status = "Paid";
        PaymentReference = reference.Trim();
        PaymentNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        PaidAtUtc = DateTime.UtcNow;
        PaidBy = paidBy;
        UpdatedBy = paidBy;
        MarkUpdated();
    }
}
