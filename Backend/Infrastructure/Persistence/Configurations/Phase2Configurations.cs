using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MajiLedger.Infrastructure.Persistence.Configurations;

public class PropertyPaymentSettingConfiguration : IEntityTypeConfiguration<PropertyPaymentSetting>
{
    public void Configure(EntityTypeBuilder<PropertyPaymentSetting> b)
    {
        b.ToTable("PropertyPaymentSettings");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.RentCollectionOption).HasConversion<string>().HasMaxLength(40).IsRequired();
        b.Property(x => x.OwnShortCode).HasMaxLength(30);
        b.Property(x => x.OwnAccountReferencePrefix).HasMaxLength(30);
        b.Property(x => x.SpaceKcPaybillNumber).HasMaxLength(30).IsRequired();
        b.Property(x => x.PayoutSchedule).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.PayoutDestinationType).HasMaxLength(20).IsRequired();
        b.Property(x => x.PayoutDestinationAccount).HasMaxLength(60);
        b.Property(x => x.PayoutDestinationName).HasMaxLength(150);
        b.Property(x => x.WaterCommissionModel).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.WaterCommissionRateValue).HasColumnType("decimal(18,2)").HasDefaultValue(10m);
        b.Property(x => x.MeterAgreementReference).HasMaxLength(80);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.PropertyId).IsUnique().HasDatabaseName("UIX_PropertyPaymentSettings_PropertyId");

        b.HasOne(x => x.Property)
         .WithMany()
         .HasForeignKey(x => x.PropertyId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}

public class WaterCommissionEntryConfiguration : IEntityTypeConfiguration<WaterCommissionEntry>
{
    public void Configure(EntityTypeBuilder<WaterCommissionEntry> b)
    {
        b.ToTable("WaterCommissionEntries");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.UnitNumber).HasMaxLength(50).IsRequired();
        b.Property(x => x.ProviderRef).HasMaxLength(100).IsRequired();
        b.Property(x => x.GrossAmountKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.CommissionModel).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.CommissionRateValue).HasColumnType("decimal(18,2)");
        b.Property(x => x.SpaceKcCommissionKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.LandlordNetShareKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.MeterAgreementReference).HasMaxLength(80);
        b.Property(x => x.SettlementStatus).HasMaxLength(30).IsRequired();
        b.Property(x => x.OccurredAtUtc).IsRequired();
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.WaterPurchaseId).IsUnique().HasDatabaseName("UIX_WaterCommission_WaterPurchaseId");
        b.HasIndex(x => new { x.PropertyId, x.OccurredAtUtc }).HasDatabaseName("IX_WaterCommission_Prop_Occurred");

        b.HasOne(x => x.Property)
         .WithMany()
         .HasForeignKey(x => x.PropertyId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}

public class MpesaStatementImportItemConfiguration : IEntityTypeConfiguration<MpesaStatementImportItem>
{
    public void Configure(EntityTypeBuilder<MpesaStatementImportItem> b)
    {
        b.ToTable("MpesaStatementImportItems");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.ProviderReceipt).HasMaxLength(80).IsRequired();
        b.Property(x => x.AmountKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.AccountReference).HasMaxLength(100);
        b.Property(x => x.PayerPhone).HasMaxLength(30);
        b.Property(x => x.PayerName).HasMaxLength(200);
        b.Property(x => x.MatchStatus).HasMaxLength(30).IsRequired();
        b.Property(x => x.MatchedUnitLabel).HasMaxLength(50);
        b.Property(x => x.UploadedBy).HasMaxLength(200).IsRequired();
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.PropertyId, x.ProviderReceipt }).HasDatabaseName("IX_MpesaStmt_Prop_Receipt");

        b.HasOne(x => x.Property)
         .WithMany()
         .HasForeignKey(x => x.PropertyId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}

public class SenderIdApplicationConfiguration : IEntityTypeConfiguration<SenderIdApplication>
{
    public void Configure(EntityTypeBuilder<SenderIdApplication> b)
    {
        b.ToTable("SenderIdApplications");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.RequestedSenderId).HasMaxLength(20).IsRequired();
        b.Property(x => x.OrganizationName).HasMaxLength(200).IsRequired();
        b.Property(x => x.PurposeSummary).HasMaxLength(500);
        b.Property(x => x.CertificateFileName).HasMaxLength(255).IsRequired();
        b.Property(x => x.CertificateContentType).HasMaxLength(120).IsRequired();
        b.Property(x => x.CertificateDataUrlOrBase64).IsRequired();
        b.Property(x => x.RegistrationFeeKes).HasColumnType("decimal(18,2)").HasDefaultValue(5000m);
        b.Property(x => x.FeeCheckoutRequestId).HasMaxLength(120);
        b.Property(x => x.FeeMpesaReceipt).HasMaxLength(100);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.RejectionReason).HasMaxLength(500);
        b.Property(x => x.ReviewedBy).HasMaxLength(200);
        b.Property(x => x.CreatedBy).HasMaxLength(200);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.AccountId, x.Status }).HasDatabaseName("IX_SenderIdApp_Account_Status");

        b.HasOne(x => x.Account)
         .WithMany()
         .HasForeignKey(x => x.AccountId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}

public class MoveOutNoticeConfiguration : IEntityTypeConfiguration<MoveOutNotice>
{
    public void Configure(EntityTypeBuilder<MoveOutNotice> b)
    {
        b.ToTable("MoveOutNotices");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.PrimarySource).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.SourcesHistory).HasMaxLength(250).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.DepositDecisionStatus).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.DepositHeldKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.RentArrearsAndProratedKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.WaterArrearsAndFinalKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.InspectionDeductionsKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.ShortNoticePenaltyKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.RefundAmountKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.DisputeReason).HasMaxLength(500);
        b.Property(x => x.RefundMpesaPhone).HasMaxLength(30);
        b.Property(x => x.RefundMpesaReceipt).HasMaxLength(80);
        b.Property(x => x.SettledBy).HasMaxLength(200);
        b.Property(x => x.LoggedBy).HasMaxLength(200).IsRequired();
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.TenancyId).IsUnique().HasDatabaseName("UIX_MoveOutNotices_TenancyId");
        b.HasIndex(x => new { x.PropertyId, x.Status }).HasDatabaseName("IX_MoveOutNotices_Prop_Status");

        b.HasOne(x => x.Tenancy)
         .WithMany()
         .HasForeignKey(x => x.TenancyId)
         .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Property)
         .WithMany()
         .HasForeignKey(x => x.PropertyId)
         .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Apartment)
         .WithMany()
         .HasForeignKey(x => x.ApartmentId)
         .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Tenant)
         .WithMany()
         .HasForeignKey(x => x.TenantId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ManagementContractConfiguration : IEntityTypeConfiguration<ManagementContract>
{
    public void Configure(EntityTypeBuilder<ManagementContract> b)
    {
        b.ToTable("ManagementContracts");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.ContractType).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.CommissionModel).HasConversion<string>().HasMaxLength(24).IsRequired().HasDefaultValue(ManagementCommissionType.Percentage);
        b.Property(x => x.CommissionPercent).HasColumnType("decimal(18,2)");
        b.Property(x => x.FixedCommissionAmountKes).HasColumnType("decimal(18,2)").HasDefaultValue(0m);
        b.Property(x => x.ExpenseApprovalLimitKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.ContractFileName).HasMaxLength(255);
        b.Property(x => x.CreatedBy).HasMaxLength(200);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.PropertyId).IsUnique().HasDatabaseName("UIX_ManagementContracts_PropertyId");

        b.HasOne(x => x.Property)
         .WithMany()
         .HasForeignKey(x => x.PropertyId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}

public class OwnerRemittanceStatementConfiguration : IEntityTypeConfiguration<OwnerRemittanceStatement>
{
    public void Configure(EntityTypeBuilder<OwnerRemittanceStatement> b)
    {
        b.ToTable("OwnerRemittanceStatements");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.StatementReference).HasMaxLength(60).IsRequired();
        b.Property(x => x.BillingPeriod).HasMaxLength(20).IsRequired();
        b.Property(x => x.GrossRentCollectedKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.GrossWaterCollectedKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.SpaceKcWaterCommissionKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.LandlordWaterNetShareKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.ManagementCommissionPercent).HasColumnType("decimal(18,2)");
        b.Property(x => x.ManagementCommissionKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.ApprovedExpensesKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.NetRemittanceDueKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.Status).HasMaxLength(30).IsRequired();
        b.Property(x => x.PaymentReference).HasMaxLength(100);
        b.Property(x => x.PaymentNotes).HasMaxLength(500);
        b.Property(x => x.PaidBy).HasMaxLength(200);
        b.Property(x => x.GeneratedBy).HasMaxLength(200).IsRequired();
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.PropertyId, x.BillingPeriod }).IsUnique().HasDatabaseName("UIX_Remittance_Prop_Period");

        b.HasOne(x => x.Property)
         .WithMany()
         .HasForeignKey(x => x.PropertyId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}

public class PropertyExpenseConfiguration : IEntityTypeConfiguration<PropertyExpense>
{
    public void Configure(EntityTypeBuilder<PropertyExpense> b)
    {
        b.ToTable("PropertyExpenses");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.Category).HasMaxLength(80).IsRequired();
        b.Property(x => x.Description).HasMaxLength(500).IsRequired();
        b.Property(x => x.AmountKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.ReceiptFileName).HasMaxLength(255);
        b.Property(x => x.SubmittedByUserId).HasMaxLength(100).IsRequired();
        b.Property(x => x.SubmittedByName).HasMaxLength(200).IsRequired();
        b.Property(x => x.SubmittedByRole).HasMaxLength(60).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
        b.Property(x => x.ApprovedBy).HasMaxLength(200);
        b.Property(x => x.RejectionReason).HasMaxLength(500);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.PropertyId, x.Status }).HasDatabaseName("IX_PropertyExpenses_Prop_Status");

        b.HasOne(x => x.Property)
         .WithMany()
         .HasForeignKey(x => x.PropertyId)
         .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Apartment)
         .WithMany()
         .HasForeignKey(x => x.ApartmentId)
         .OnDelete(DeleteBehavior.SetNull);
    }
}

public class PayoutBatchConfiguration : IEntityTypeConfiguration<PayoutBatch>
{
    public void Configure(EntityTypeBuilder<PayoutBatch> b)
    {
        b.ToTable("PayoutBatches");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.BatchReference).HasMaxLength(60).IsRequired();
        b.Property(x => x.PayoutKind).HasMaxLength(40).IsRequired();
        b.Property(x => x.TotalNetAmountKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.Status).HasMaxLength(30).IsRequired();
        b.Property(x => x.ExecutedBy).HasMaxLength(200).IsRequired();
        b.Property(x => x.CreatedAt).IsRequired();
        b.HasIndex(x => x.BatchReference).IsUnique().HasDatabaseName("UIX_PayoutBatches_Ref");
    }
}

public class PayoutItemConfiguration : IEntityTypeConfiguration<PayoutItem>
{
    public void Configure(EntityTypeBuilder<PayoutItem> b)
    {
        b.ToTable("PayoutItems");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.ItemType).HasMaxLength(40).IsRequired();
        b.Property(x => x.RecipientName).HasMaxLength(200).IsRequired();
        b.Property(x => x.DestinationType).HasMaxLength(30).IsRequired();
        b.Property(x => x.DestinationAccount).HasMaxLength(80).IsRequired();
        b.Property(x => x.GrossAmountKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.FeesAndDeductionsKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.NetPayoutKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.Description).HasMaxLength(400).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.ProviderRef).HasMaxLength(100);
        b.Property(x => x.HoldOrFailureReason).HasMaxLength(400);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.PropertyId, x.Status }).HasDatabaseName("IX_PayoutItems_Prop_Status");

        b.HasOne(x => x.PayoutBatch)
         .WithMany(p => p.Items)
         .HasForeignKey(x => x.PayoutBatchId)
         .OnDelete(DeleteBehavior.Cascade);
    }
}

public class TenancyLeaseDocumentConfiguration : IEntityTypeConfiguration<TenancyLeaseDocument>
{
    public void Configure(EntityTypeBuilder<TenancyLeaseDocument> b)
    {
        b.ToTable("TenancyLeaseDocuments");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.DocumentCategory).HasMaxLength(40).IsRequired();
        b.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
        b.Property(x => x.FileDataUrl).IsRequired();
        b.Property(x => x.UploadedBy).HasMaxLength(200).IsRequired();
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.TenancyId).HasDatabaseName("IX_TenancyLeaseDocs_TenancyId");

        b.HasOne(x => x.Tenancy)
         .WithMany()
         .HasForeignKey(x => x.TenancyId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}

public class UserSecuritySettingConfiguration : IEntityTypeConfiguration<UserSecuritySetting>
{
    public void Configure(EntityTypeBuilder<UserSecuritySetting> b)
    {
        b.ToTable("UserSecuritySettings");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.Method).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.PinHash).HasMaxLength(300);
        b.Property(x => x.TotpSecretBase32).HasMaxLength(120);
        b.Property(x => x.PendingTotpSecretBase32).HasMaxLength(120);
        b.Property(x => x.LargeRefundAlertThresholdKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.UserId).IsUnique().HasDatabaseName("UIX_UserSecuritySettings_UserId");

        b.HasOne(x => x.User)
         .WithMany()
         .HasForeignKey(x => x.UserId)
         .OnDelete(DeleteBehavior.Cascade);
    }
}

public class UserSessionRecordConfiguration : IEntityTypeConfiguration<UserSessionRecord>
{
    public void Configure(EntityTypeBuilder<UserSessionRecord> b)
    {
        b.ToTable("UserSessionRecords");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.TokenJti).HasMaxLength(80).IsRequired();
        b.Property(x => x.DeviceFingerprint).HasMaxLength(200).IsRequired();
        b.Property(x => x.IpAddress).HasMaxLength(64).IsRequired();
        b.Property(x => x.RevokedReason).HasMaxLength(200);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.TokenJti).IsUnique().HasDatabaseName("UIX_UserSessionRecords_Jti");
        b.HasIndex(x => new { x.UserId, x.IsRevoked }).HasDatabaseName("IX_UserSessions_User_Revoked");

        b.HasOne(x => x.User)
         .WithMany()
         .HasForeignKey(x => x.UserId)
         .OnDelete(DeleteBehavior.Cascade);
    }
}

public class SecurityAlertEventConfiguration : IEntityTypeConfiguration<SecurityAlertEvent>
{
    public void Configure(EntityTypeBuilder<SecurityAlertEvent> b)
    {
        b.ToTable("SecurityAlertEvents");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.AlertType).HasMaxLength(50).IsRequired();
        b.Property(x => x.Severity).HasMaxLength(20).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Message).HasMaxLength(1000).IsRequired();
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.UserId, x.CreatedAt }).HasDatabaseName("IX_SecurityAlerts_User_Created");
    }
}

public class UnitInspectionPhotoConfiguration : IEntityTypeConfiguration<UnitInspectionPhoto>
{
    public void Configure(EntityTypeBuilder<UnitInspectionPhoto> b)
    {
        b.ToTable("UnitInspectionPhotos");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.Stage).HasMaxLength(20).IsRequired();
        b.Property(x => x.RoomOrArea).HasMaxLength(120).IsRequired();
        b.Property(x => x.PhotoDataUrl).IsRequired();
        b.Property(x => x.ConditionRating).HasMaxLength(30).IsRequired();
        b.Property(x => x.EstimatedRepairCostKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.Caption).HasMaxLength(300);
        b.Property(x => x.CapturedBy).HasMaxLength(200).IsRequired();
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.TenancyId, x.Stage }).HasDatabaseName("IX_UnitInspectionPhotos_Tenancy_Stage");

        b.HasOne(x => x.Tenancy)
         .WithMany()
         .HasForeignKey(x => x.TenancyId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}
