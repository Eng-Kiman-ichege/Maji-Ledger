using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Records the management mandate between a landlord and managing agency/SpaceKC
/// (CollectionOnly vs FullControl), agreed commission percentage, remittance schedule day,
/// and the expense ceiling requiring owner approval.
/// </summary>
public class ManagementContract : AuditableEntity
{
    public Guid PropertyId { get; private set; }
    public Guid? AccountId { get; private set; }
    public ManagementContractType ContractType { get; private set; } = ManagementContractType.CollectionOnly;
    public ManagementCommissionType CommissionModel { get; private set; } = ManagementCommissionType.Percentage;
    public decimal CommissionPercent { get; private set; } = 10m;
    public decimal FixedCommissionAmountKes { get; private set; } = 0m;
    public int RemittanceDayOfMonth { get; private set; } = 5;
    public decimal ExpenseApprovalLimitKes { get; private set; } = 5000m;
    public string? ContractFileName { get; private set; }
    public string? ContractFileDataUrl { get; private set; }
    public string? Notes { get; private set; }
    public bool IsActive { get; private set; } = true;

    public Property Property { get; private set; } = default!;

    private ManagementContract() { }

    public static ManagementContract CreateOrDefault(
        Guid propertyId,
        Guid? accountId,
        ManagementContractType contractType,
        decimal commissionPercent,
        int remittanceDayOfMonth,
        decimal expenseApprovalLimitKes,
        string? notes,
        string actor,
        ManagementCommissionType commissionModel = ManagementCommissionType.Percentage,
        decimal fixedCommissionAmountKes = 0m)
    {
        return new ManagementContract
        {
            PropertyId = propertyId,
            AccountId = accountId,
            ContractType = contractType,
            CommissionModel = commissionModel,
            CommissionPercent = Math.Clamp(commissionPercent, 0m, 50m),
            FixedCommissionAmountKes = Math.Max(0m, Math.Round(fixedCommissionAmountKes, 2)),
            RemittanceDayOfMonth = Math.Clamp(remittanceDayOfMonth, 1, 28),
            ExpenseApprovalLimitKes = Math.Max(0m, expenseApprovalLimitKes),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            IsActive = true,
            CreatedBy = actor
        };
    }

    public void UpdateTerms(
        ManagementContractType contractType,
        decimal commissionPercent,
        int remittanceDayOfMonth,
        decimal expenseApprovalLimitKes,
        string? contractFileName,
        string? contractFileDataUrl,
        string? notes,
        string actor,
        ManagementCommissionType? commissionModel = null,
        decimal? fixedCommissionAmountKes = null)
    {
        ContractType = contractType;
        if (commissionModel.HasValue)
            CommissionModel = commissionModel.Value;
        CommissionPercent = Math.Clamp(commissionPercent, 0m, 50m);
        if (fixedCommissionAmountKes.HasValue)
            FixedCommissionAmountKes = Math.Max(0m, Math.Round(fixedCommissionAmountKes.Value, 2));
        RemittanceDayOfMonth = Math.Clamp(remittanceDayOfMonth, 1, 28);
        ExpenseApprovalLimitKes = Math.Max(0m, expenseApprovalLimitKes);
        if (!string.IsNullOrWhiteSpace(contractFileName))
            ContractFileName = contractFileName.Trim();
        if (!string.IsNullOrWhiteSpace(contractFileDataUrl))
            ContractFileDataUrl = contractFileDataUrl;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        UpdatedBy = actor;
        MarkUpdated();
    }

    public decimal CalculateManagementFee(decimal grossRentCollectedKes)
    {
        if (CommissionModel == ManagementCommissionType.FixedFee)
            return Math.Round(Math.Max(0m, FixedCommissionAmountKes), 2);

        return Math.Round(Math.Max(0m, grossRentCollectedKes) * CommissionPercent / 100m, 2);
    }
}
