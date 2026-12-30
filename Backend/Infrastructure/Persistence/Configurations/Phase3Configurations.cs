using MajiLedger.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MajiLedger.Infrastructure.Persistence.Configurations;

public class MeterStockItemConfiguration : IEntityTypeConfiguration<MeterStockItem>
{
    public void Configure(EntityTypeBuilder<MeterStockItem> b)
    {
        b.ToTable("MeterStockItems");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.SerialNumber).HasMaxLength(80).IsRequired();
        b.Property(x => x.MeterNumber).HasMaxLength(80).IsRequired();
        b.Property(x => x.Manufacturer).HasMaxLength(120);
        b.Property(x => x.Model).HasMaxLength(120);
        b.Property(x => x.SupplierBatch).HasMaxLength(80);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.AssignedInstallerName).HasMaxLength(200);
        b.Property(x => x.FaultReason).HasMaxLength(400);
        b.Property(x => x.ReplacedBySerialNumber).HasMaxLength(80);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.SerialNumber).IsUnique().HasDatabaseName("UIX_MeterStock_SerialNumber");
        b.HasIndex(x => new { x.Status, x.AssignedInstallerUserId }).HasDatabaseName("IX_MeterStock_Status_Installer");
    }
}

public class FieldInstallJobConfiguration : IEntityTypeConfiguration<FieldInstallJob>
{
    public void Configure(EntityTypeBuilder<FieldInstallJob> b)
    {
        b.ToTable("FieldInstallJobs");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.AssignedAgentName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.AgreementCommissionModel).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.AgreementCommissionRateValue).HasColumnType("decimal(18,2)");
        b.Property(x => x.AgreementSignerName).HasMaxLength(200);
        b.Property(x => x.AgreementReference).HasMaxLength(80);
        b.Property(x => x.ProofDocumentTitle).HasMaxLength(250);
        b.Property(x => x.GeotaggedPhotosJson).IsRequired();
        b.Property(x => x.CompletionNotes).HasMaxLength(1000);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.PropertyId, x.Status }).HasDatabaseName("IX_FieldInstallJobs_Prop_Status");

        b.HasOne(x => x.Property)
         .WithMany()
         .HasForeignKey(x => x.PropertyId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}

public class EncryptedVerificationDocumentConfiguration : IEntityTypeConfiguration<EncryptedVerificationDocument>
{
    public void Configure(EntityTypeBuilder<EncryptedVerificationDocument> b)
    {
        b.ToTable("EncryptedVerificationDocuments");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.DocumentType).HasConversion<string>().HasMaxLength(40).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
        b.Property(x => x.CiphertextBase64).IsRequired();
        b.Property(x => x.NonceBase64).HasMaxLength(64).IsRequired();
        b.Property(x => x.AuthTagBase64).HasMaxLength(64).IsRequired();
        b.Property(x => x.UploadedBy).HasMaxLength(200).IsRequired();
        b.Property(x => x.PurgedBy).HasMaxLength(200);
        b.Property(x => x.LastAccessedBy).HasMaxLength(200);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.AccountId, x.PropertyId }).HasDatabaseName("IX_EncVaultDocs_Account_Prop");
        b.HasIndex(x => x.RetainUntilUtc).HasDatabaseName("IX_EncVaultDocs_RetainUntil");
    }
}

public class PropertyVerificationStateConfiguration : IEntityTypeConfiguration<PropertyVerificationState>
{
    public void Configure(EntityTypeBuilder<PropertyVerificationState> b)
    {
        b.ToTable("PropertyVerificationStates");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.IdDocumentType).HasMaxLength(30);
        b.Property(x => x.IdNumberMasked).HasMaxLength(30);
        b.Property(x => x.IdNumberSha256).HasMaxLength(100);
        b.Property(x => x.VerifiedLegalName).HasMaxLength(200);
        b.Property(x => x.IdProviderName).HasMaxLength(80);
        b.Property(x => x.IdProviderReference).HasMaxLength(80);
        b.Property(x => x.ProofApprovedBy).HasMaxLength(200);
        b.Property(x => x.PayoutAccountNameSnapshot).HasMaxLength(200);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.PropertyId).IsUnique().HasDatabaseName("UIX_PropVerification_PropertyId");
        b.HasIndex(x => x.IdNumberSha256).HasDatabaseName("IX_PropVerification_IdHash");

        b.HasOne(x => x.Property)
         .WithMany()
         .HasForeignKey(x => x.PropertyId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}

public class FraudFlagRecordConfiguration : IEntityTypeConfiguration<FraudFlagRecord>
{
    public void Configure(EntityTypeBuilder<FraudFlagRecord> b)
    {
        b.ToTable("FraudFlagRecords");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.RuleCode).HasMaxLength(80).IsRequired();
        b.Property(x => x.Severity).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.Description).HasMaxLength(600).IsRequired();
        b.Property(x => x.ReviewedBy).HasMaxLength(200);
        b.Property(x => x.ReviewNotes).HasMaxLength(500);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.Status, x.AccountId }).HasDatabaseName("IX_FraudFlags_Status_Account");
    }
}

public class MooveinnListerProfileConfiguration : IEntityTypeConfiguration<MooveinnListerProfile>
{
    public void Configure(EntityTypeBuilder<MooveinnListerProfile> b)
    {
        b.ToTable("MooveinnListerProfiles");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.PhoneE164).HasMaxLength(32).IsRequired();
        b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Email).HasMaxLength(200);
        b.Property(x => x.PasswordHash).HasMaxLength(400).IsRequired();
        b.Property(x => x.IdDocumentType).HasMaxLength(30);
        b.Property(x => x.IdNumberMasked).HasMaxLength(30);
        b.Property(x => x.IdNumberSha256).HasMaxLength(100);
        b.Property(x => x.VerifiedLegalName).HasMaxLength(200);
        b.Property(x => x.IdProviderReference).HasMaxLength(80);
        b.Property(x => x.PinLatitude);
        b.Property(x => x.PinLongitude);
        b.Property(x => x.SuspensionReason).HasMaxLength(400);
        b.Property(x => x.InvitedBy).HasMaxLength(200);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.PhoneE164).IsUnique().HasDatabaseName("UIX_MooveinnListers_PhoneE164");
        b.HasIndex(x => x.LinkedPersonId).HasDatabaseName("IX_MooveinnListers_PersonId");
    }
}

public class MooveinnListingConfiguration : IEntityTypeConfiguration<MooveinnListing>
{
    public void Configure(EntityTypeBuilder<MooveinnListing> b)
    {
        b.ToTable("MooveinnListings");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.Source).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.ContactPhoneE164).HasMaxLength(32).IsRequired();
        b.Property(x => x.ContactName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Title).HasMaxLength(250).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.County).HasMaxLength(100).IsRequired();
        b.Property(x => x.Town).HasMaxLength(120).IsRequired();
        b.Property(x => x.EstateOrArea).HasMaxLength(180).IsRequired();
        b.Property(x => x.UnitNumberLabel).HasMaxLength(60);
        b.Property(x => x.MonthlyRentKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.DepositKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.WaterBillingSummary).HasMaxLength(200).IsRequired();
        b.Property(x => x.PinLatitude);
        b.Property(x => x.PinLongitude);
        b.Property(x => x.VerificationBadge).HasMaxLength(120).IsRequired();
        b.Property(x => x.PhotosJson).IsRequired();
        b.Property(x => x.SuggestedByName).HasMaxLength(200);
        b.Property(x => x.SuggestedByPhoneE164).HasMaxLength(32);
        b.Property(x => x.ApprovedBy).HasMaxLength(200);
        b.Property(x => x.ClosedReason).HasMaxLength(300);
        b.Property(x => x.ReportsJson).IsRequired();
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.Status, x.County, x.ExpiresAtUtc }).HasDatabaseName("IX_MooveinnListings_Status_County_Expiry");
        b.HasIndex(x => x.ApartmentId).HasDatabaseName("IX_MooveinnListings_ApartmentId");
        b.HasIndex(x => x.ContactPhoneE164).HasDatabaseName("IX_MooveinnListings_Phone");

        b.HasOne(x => x.Property).WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne(x => x.Apartment).WithMany().HasForeignKey(x => x.ApartmentId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne(x => x.StandaloneLister).WithMany().HasForeignKey(x => x.StandaloneListerId).OnDelete(DeleteBehavior.NoAction);
    }
}

public class MooveinnEnquiryConfiguration : IEntityTypeConfiguration<MooveinnEnquiry>
{
    public void Configure(EntityTypeBuilder<MooveinnEnquiry> b)
    {
        b.ToTable("MooveinnEnquiries");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.ProspectName).HasMaxLength(200).IsRequired();
        b.Property(x => x.ProspectPhoneE164).HasMaxLength(32).IsRequired();
        b.Property(x => x.Message).HasMaxLength(1500).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.InternalNotes).HasMaxLength(800);
        b.Property(x => x.RespondedBy).HasMaxLength(200);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.ListingId, x.Status }).HasDatabaseName("IX_MooveinnEnquiries_Listing_Status");
        b.HasIndex(x => x.PropertyId).HasDatabaseName("IX_MooveinnEnquiries_PropertyId");

        b.HasOne(x => x.Listing).WithMany().HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Cascade);
    }
}
