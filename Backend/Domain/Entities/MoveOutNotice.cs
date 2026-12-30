using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Canonical move-out notice for a tenancy. Five intake channels (Tenant App, SMS EXIT, WhatsApp,
/// Landlord Logged, Caretaker Logged) converge onto one record per active tenancy, tracking
/// notice-period compliance, inspection, itemized deposit deductions, tenant accept/dispute, and M-Pesa refund.
/// </summary>
public class MoveOutNotice : AuditableEntity
{
    public const int DefaultRequiredNoticeDays = 30;

    public Guid TenancyId { get; private set; }
    public Guid PropertyId { get; private set; }
    public Guid ApartmentId { get; private set; }
    public Guid TenantId { get; private set; }

    public MoveOutNoticeSource PrimarySource { get; private set; }
    public string SourcesHistory { get; private set; } = default!; // comma-separated channels observed

    public DateTime NoticeGivenAtUtc { get; private set; }
    public DateTime RequestedMoveOutDateUtc { get; private set; }
    public int RequiredNoticeDays { get; private set; } = DefaultRequiredNoticeDays;
    public bool NoticePeriodMet { get; private set; }
    public decimal ShortNoticePenaltyKes { get; private set; }

    public MoveOutNoticeStatus Status { get; private set; } = MoveOutNoticeStatus.NoticeGiven;
    public string? Notes { get; private set; }

    // Financial settlement & deposit refund breakdown
    public decimal DepositHeldKes { get; private set; }
    public decimal RentArrearsAndProratedKes { get; private set; }
    public decimal WaterArrearsAndFinalKes { get; private set; }
    public decimal InspectionDeductionsKes { get; private set; }
    public string? DeductionBreakdownJson { get; private set; }
    public decimal RefundAmountKes { get; private set; }

    public DepositDecisionStatus DepositDecisionStatus { get; private set; } = DepositDecisionStatus.Pending;
    public DateTime? SettlementProposedAtUtc { get; private set; }
    public DateTime? TenantDecisionAtUtc { get; private set; }
    public string? DisputeReason { get; private set; }

    public string? RefundMpesaPhone { get; private set; }
    public string? RefundMpesaReceipt { get; private set; }
    public DateTime? RefundDispatchedAtUtc { get; private set; }
    public string? SettledBy { get; private set; }
    public string LoggedBy { get; private set; } = default!;

    public Tenancy Tenancy { get; private set; } = default!;
    public Property Property { get; private set; } = default!;
    public Apartment Apartment { get; private set; } = default!;
    public Tenant Tenant { get; private set; } = default!;

    private MoveOutNotice() { }

    public static MoveOutNotice Create(
        Guid tenancyId,
        Guid propertyId,
        Guid apartmentId,
        Guid tenantId,
        decimal depositHeldKes,
        MoveOutNoticeSource source,
        DateTime noticeGivenAtUtc,
        DateTime? requestedMoveOutDateUtc,
        int requiredNoticeDays,
        string? notes,
        string loggedBy)
    {
        var reqDays = Math.Max(0, requiredNoticeDays);
        var moveOutDate = requestedMoveOutDateUtc?.ToUniversalTime()
            ?? noticeGivenAtUtc.AddDays(Math.Max(30, reqDays));
        var noticeDaysProvided = (moveOutDate.Date - noticeGivenAtUtc.Date).TotalDays;
        var periodMet = noticeDaysProvided >= reqDays;

        return new MoveOutNotice
        {
            TenancyId = tenancyId,
            PropertyId = propertyId,
            ApartmentId = apartmentId,
            TenantId = tenantId,
            DepositHeldKes = Math.Max(0m, depositHeldKes),
            PrimarySource = source,
            SourcesHistory = source.ToString(),
            NoticeGivenAtUtc = noticeGivenAtUtc,
            RequestedMoveOutDateUtc = moveOutDate,
            RequiredNoticeDays = reqDays,
            NoticePeriodMet = periodMet,
            ShortNoticePenaltyKes = 0m,
            Status = MoveOutNoticeStatus.NoticeGiven,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            LoggedBy = loggedBy,
            CreatedBy = loggedBy
        };
    }

    public void AppendSource(MoveOutNoticeSource source, DateTime? requestedMoveOutDateUtc, string? extraNote, string actor)
    {
        var existing = SourcesHistory
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        existing.Add(source.ToString());
        SourcesHistory = string.Join(",", existing);

        if (requestedMoveOutDateUtc.HasValue)
        {
            RequestedMoveOutDateUtc = requestedMoveOutDateUtc.Value.ToUniversalTime();
            NoticePeriodMet = (RequestedMoveOutDateUtc.Date - NoticeGivenAtUtc.Date).TotalDays >= RequiredNoticeDays;
        }

        if (!string.IsNullOrWhiteSpace(extraNote))
            Notes = string.IsNullOrWhiteSpace(Notes) ? extraNote.Trim() : $"{Notes} | {extraNote.Trim()}";

        UpdatedBy = actor;
        MarkUpdated();
    }

    public void ScheduleInspection(string actor)
    {
        if (Status == MoveOutNoticeStatus.NoticeGiven)
            Status = MoveOutNoticeStatus.InspectionScheduled;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void ProposeSettlement(
        decimal rentArrearsAndProratedKes,
        decimal waterArrearsAndFinalKes,
        decimal inspectionDeductionsKes,
        decimal shortNoticePenaltyKes,
        string? breakdownJson,
        string actor)
    {
        RentArrearsAndProratedKes = Math.Max(0m, rentArrearsAndProratedKes);
        WaterArrearsAndFinalKes = Math.Max(0m, waterArrearsAndFinalKes);
        InspectionDeductionsKes = Math.Max(0m, inspectionDeductionsKes);
        ShortNoticePenaltyKes = Math.Max(0m, shortNoticePenaltyKes);
        DeductionBreakdownJson = breakdownJson;

        var totalDeductions = RentArrearsAndProratedKes + WaterArrearsAndFinalKes + InspectionDeductionsKes + ShortNoticePenaltyKes;
        RefundAmountKes = Math.Max(0m, DepositHeldKes - totalDeductions);
        DepositDecisionStatus = DepositDecisionStatus.Pending;
        SettlementProposedAtUtc = DateTime.UtcNow;
        Status = MoveOutNoticeStatus.SettlementProposed;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void AcceptSettlement(string actor)
    {
        DepositDecisionStatus = DepositDecisionStatus.Accepted;
        TenantDecisionAtUtc = DateTime.UtcNow;
        DisputeReason = null;
        if (Status == MoveOutNoticeStatus.Disputed)
            Status = MoveOutNoticeStatus.SettlementProposed;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void DisputeSettlement(string reason, string actor)
    {
        DepositDecisionStatus = DepositDecisionStatus.Disputed;
        TenantDecisionAtUtc = DateTime.UtcNow;
        DisputeReason = string.IsNullOrWhiteSpace(reason) ? "Tenant disputed deductions." : reason.Trim();
        Status = MoveOutNoticeStatus.Disputed;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void CompleteRefundAndSettle(string mpesaPhone, string mpesaReceipt, string settledBy)
    {
        RefundMpesaPhone = mpesaPhone;
        RefundMpesaReceipt = mpesaReceipt;
        RefundDispatchedAtUtc = DateTime.UtcNow;
        SettledBy = settledBy;
        Status = MoveOutNoticeStatus.Settled;
        UpdatedBy = settledBy;
        MarkUpdated();
    }
}
