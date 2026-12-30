using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Property operating expense (repairs, caretaker petty cash, utilities). Caretaker submissions
/// and expenses exceeding the management contract limit require owner/manager approval before
/// deducting against the owner's monthly remittance statement.
/// </summary>
public class PropertyExpense : AuditableEntity
{
    public Guid PropertyId { get; private set; }
    public Guid? ApartmentId { get; private set; }
    public Guid? MaintenanceRequestId { get; private set; }
    public string Category { get; private set; } = "Repairs";
    public string Description { get; private set; } = default!;
    public decimal AmountKes { get; private set; }
    public DateTime ExpenseDateUtc { get; private set; }
    public string? ReceiptFileName { get; private set; }
    public string? ReceiptDataUrl { get; private set; }

    public string SubmittedByUserId { get; private set; } = default!;
    public string SubmittedByName { get; private set; } = default!;
    public string SubmittedByRole { get; private set; } = default!;
    public PropertyExpenseStatus Status { get; private set; }
    public string? ApprovedBy { get; private set; }
    public DateTime? ApprovedAtUtc { get; private set; }
    public string? RejectionReason { get; private set; }
    public Guid? RemittanceStatementId { get; private set; }

    public Property Property { get; private set; } = default!;
    public Apartment? Apartment { get; private set; }

    private PropertyExpense() { }

    public static PropertyExpense Create(
        Guid propertyId,
        Guid? apartmentId,
        Guid? maintenanceRequestId,
        string category,
        string description,
        decimal amountKes,
        DateTime expenseDateUtc,
        string? receiptFileName,
        string? receiptDataUrl,
        string submittedByUserId,
        string submittedByName,
        string submittedByRole,
        bool requiresApproval)
    {
        if (amountKes <= 0m)
            throw new ArgumentException("Expense amount must be strictly positive.", nameof(amountKes));
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Expense description is required.", nameof(description));

        var initialStatus = requiresApproval ? PropertyExpenseStatus.PendingApproval : PropertyExpenseStatus.Approved;

        return new PropertyExpense
        {
            PropertyId = propertyId,
            ApartmentId = apartmentId,
            MaintenanceRequestId = maintenanceRequestId,
            Category = string.IsNullOrWhiteSpace(category) ? "Repairs" : category.Trim(),
            Description = description.Trim(),
            AmountKes = Math.Round(amountKes, 2),
            ExpenseDateUtc = expenseDateUtc.ToUniversalTime(),
            ReceiptFileName = string.IsNullOrWhiteSpace(receiptFileName) ? null : receiptFileName.Trim(),
            ReceiptDataUrl = receiptDataUrl,
            SubmittedByUserId = submittedByUserId,
            SubmittedByName = submittedByName,
            SubmittedByRole = submittedByRole,
            Status = initialStatus,
            ApprovedBy = requiresApproval ? null : submittedByName,
            ApprovedAtUtc = requiresApproval ? null : DateTime.UtcNow,
            CreatedBy = submittedByName
        };
    }

    public void Approve(string approver)
    {
        Status = PropertyExpenseStatus.Approved;
        ApprovedBy = approver;
        ApprovedAtUtc = DateTime.UtcNow;
        RejectionReason = null;
        UpdatedBy = approver;
        MarkUpdated();
    }

    public void Reject(string reason, string reviewer)
    {
        Status = PropertyExpenseStatus.Rejected;
        RejectionReason = string.IsNullOrWhiteSpace(reason) ? "Rejected during owner expense review." : reason.Trim();
        ApprovedBy = reviewer;
        ApprovedAtUtc = DateTime.UtcNow;
        UpdatedBy = reviewer;
        MarkUpdated();
    }

    public void MarkDeductedInStatement(Guid statementId, string actor)
    {
        Status = PropertyExpenseStatus.DeductedInStatement;
        RemittanceStatementId = statementId;
        UpdatedBy = actor;
        MarkUpdated();
    }
}
