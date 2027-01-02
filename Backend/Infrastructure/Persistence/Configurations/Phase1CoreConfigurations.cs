using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MajiLedger.Infrastructure.Persistence.Configurations;

public class PersonConfiguration : IEntityTypeConfiguration<Person>
{
    public void Configure(EntityTypeBuilder<Person> b)
    {
        b.ToTable("Persons");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.PhoneNumber).HasMaxLength(24).IsRequired();
        b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Email).HasMaxLength(320);
        b.Property(x => x.NationalId).HasMaxLength(30);
        b.Property(x => x.GoogleSubjectId).HasMaxLength(200);
        b.Property(x => x.AppleSubjectId).HasMaxLength(200);
        b.Property(x => x.ConsentPolicyVersion).HasMaxLength(60);
        b.Property(x => x.ConsentWording).HasMaxLength(1000);
        b.Property(x => x.CreatedBy).HasMaxLength(200);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.PhoneNumber).IsUnique().HasDatabaseName("UIX_Persons_PhoneNumber");
        b.HasIndex(x => x.Email).HasDatabaseName("IX_Persons_Email");
    }
}

public class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> b)
    {
        b.ToTable("Accounts");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.AccountCode).HasMaxLength(30).IsRequired();
        b.Property(x => x.PlanType).HasConversion<string>().HasMaxLength(40).IsRequired();
        b.Property(x => x.UnitLimit).HasDefaultValue(Account.DefaultFreeUnitLimit);
        b.Property(x => x.ActiveSenderId).HasMaxLength(20).IsRequired().HasDefaultValue(Account.DefaultSharedSenderId);
        b.Property(x => x.IsActive).HasDefaultValue(true);
        b.Property(x => x.SuspensionReason).HasMaxLength(500);
        b.Property(x => x.ManagerPayoutMethod).HasMaxLength(24).IsRequired().HasDefaultValue("Bank");
        b.Property(x => x.ManagerPayoutBankName).HasMaxLength(120);
        b.Property(x => x.ManagerPayoutAccountNumber).HasMaxLength(80);
        b.Property(x => x.ManagerPayoutAccountReference).HasMaxLength(80);
        b.Property(x => x.ManagerPayoutAccountName).HasMaxLength(200);
        b.Property(x => x.ManagerPayoutSchedule).HasConversion<string>().HasMaxLength(24).IsRequired().HasDefaultValue(PayoutFrequency.Monthly);
        b.Property(x => x.ManagerPayoutDayOfMonth).HasDefaultValue(5);
        b.Property(x => x.CreatedBy).HasMaxLength(200);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.AccountCode).IsUnique().HasDatabaseName("UIX_Accounts_AccountCode");
        b.HasIndex(x => x.PrimaryPersonId).HasDatabaseName("IX_Accounts_PrimaryPersonId");

        b.HasOne(x => x.PrimaryPerson)
         .WithMany()
         .HasForeignKey(x => x.PrimaryPersonId)
         .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.PrimaryOwner)
         .WithMany()
         .HasForeignKey(x => x.PrimaryOwnerId)
         .OnDelete(DeleteBehavior.SetNull)
         .IsRequired(false);
    }
}

public class PropertyRoleConfiguration : IEntityTypeConfiguration<PropertyRole>
{
    public void Configure(EntityTypeBuilder<PropertyRole> b)
    {
        b.ToTable("PropertyRoles");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.RoleType).HasConversion<string>().HasMaxLength(40).IsRequired();
        b.Property(x => x.RoleName).HasMaxLength(100).IsRequired();
        b.Property(x => x.TemplateKey).HasMaxLength(60);
        b.Property(x => x.PermissionMatrixJson).HasMaxLength(4000).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.InviteToken).HasMaxLength(100);
        b.Property(x => x.CreatedBy).HasMaxLength(200);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.PropertyId, x.PersonId }).HasDatabaseName("IX_PropertyRoles_Property_Person");
        b.HasIndex(x => x.InviteToken).HasDatabaseName("IX_PropertyRoles_InviteToken");

        b.HasOne(x => x.Account)
         .WithMany(a => a.PropertyRoles)
         .HasForeignKey(x => x.AccountId)
         .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Property)
         .WithMany(p => p.PropertyRoles)
         .HasForeignKey(x => x.PropertyId)
         .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Person)
         .WithMany(p => p.PropertyRoles)
         .HasForeignKey(x => x.PersonId)
         .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.ApplicationUser)
         .WithMany()
         .HasForeignKey(x => x.ApplicationUserId)
         .OnDelete(DeleteBehavior.SetNull)
         .IsRequired(false);
    }
}

public class CaretakerReferralConfiguration : IEntityTypeConfiguration<CaretakerReferral>
{
    public void Configure(EntityTypeBuilder<CaretakerReferral> b)
    {
        b.ToTable("CaretakerReferrals");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.LandlordName).HasMaxLength(200).IsRequired();
        b.Property(x => x.LandlordPhoneE164).HasMaxLength(24).IsRequired();
        b.Property(x => x.InviteToken).HasMaxLength(100).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
        b.Property(x => x.RewardAmountKes).HasColumnType("decimal(18,2)").HasDefaultValue(0m);
        b.Property(x => x.CreatedBy).HasMaxLength(200);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.InviteToken).IsUnique().HasDatabaseName("UIX_CaretakerReferrals_InviteToken");
        b.HasIndex(x => x.PropertyId).HasDatabaseName("IX_CaretakerReferrals_PropertyId");
    }
}

public class PropertyActivityConfiguration : IEntityTypeConfiguration<PropertyActivity>
{
    public void Configure(EntityTypeBuilder<PropertyActivity> b)
    {
        b.ToTable("PropertyActivities");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.EventType).HasMaxLength(80).IsRequired();
        b.Property(x => x.Title).HasMaxLength(250).IsRequired();
        b.Property(x => x.Details).HasMaxLength(1500);
        b.Property(x => x.PerformedBy).HasMaxLength(200).IsRequired();
        b.Property(x => x.OccurredAtUtc).IsRequired();
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.PropertyId, x.OccurredAtUtc }).HasDatabaseName("IX_PropertyActivities_Property_OccurredAt");

        b.HasOne(x => x.Property)
         .WithMany()
         .HasForeignKey(x => x.PropertyId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}

public class SalesLeadConfiguration : IEntityTypeConfiguration<SalesLead>
{
    public void Configure(EntityTypeBuilder<SalesLead> b)
    {
        b.ToTable("SalesLeads");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.LeadCode).HasMaxLength(30).IsRequired();
        b.Property(x => x.PropertyName).HasMaxLength(200).IsRequired();
        b.Property(x => x.ContactName).HasMaxLength(200).IsRequired();
        b.Property(x => x.ContactPhoneE164).HasMaxLength(24).IsRequired();
        b.Property(x => x.ContactEmail).HasMaxLength(320);
        b.Property(x => x.County).HasMaxLength(100);
        b.Property(x => x.SubCounty).HasMaxLength(100);
        b.Property(x => x.Area).HasMaxLength(150);
        b.Property(x => x.Source).HasConversion<string>().HasMaxLength(40).IsRequired();
        b.Property(x => x.Stage).HasConversion<string>().HasMaxLength(40).IsRequired();
        b.Property(x => x.LostReason).HasMaxLength(500);
        b.Property(x => x.LoiDocumentName).HasMaxLength(250);
        b.Property(x => x.AgreementDocumentName).HasMaxLength(250);
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property(x => x.CreatedBy).HasMaxLength(200);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.LeadCode).IsUnique().HasDatabaseName("UIX_SalesLeads_LeadCode");
        b.HasIndex(x => new { x.Stage, x.FirstContactDueUtc }).HasDatabaseName("IX_SalesLeads_Stage_Sla");
        b.HasIndex(x => x.AssignedAgentUserId).HasDatabaseName("IX_SalesLeads_AssignedAgent");

        b.HasOne(x => x.AssignedAgent)
         .WithMany()
         .HasForeignKey(x => x.AssignedAgentUserId)
         .OnDelete(DeleteBehavior.SetNull)
         .IsRequired(false);

        b.HasOne(x => x.Property)
         .WithMany()
         .HasForeignKey(x => x.PropertyId)
         .OnDelete(DeleteBehavior.SetNull)
         .IsRequired(false);
    }
}

public class TenantSelfRegistrationRequestConfiguration : IEntityTypeConfiguration<TenantSelfRegistrationRequest>
{
    public void Configure(EntityTypeBuilder<TenantSelfRegistrationRequest> b)
    {
        b.ToTable("TenantSelfRegistrationRequests");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.InviteToken).HasMaxLength(60).IsRequired();
        b.Property(x => x.TargetPhoneE164).HasMaxLength(24).IsRequired();
        b.Property(x => x.SubmittedFullName).HasMaxLength(200);
        b.Property(x => x.SubmittedEmail).HasMaxLength(320);
        b.Property(x => x.SubmittedNationalId).HasMaxLength(40);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
        b.Property(x => x.ReviewedBy).HasMaxLength(200);
        b.Property(x => x.RejectionReason).HasMaxLength(500);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.InviteToken).IsUnique().HasDatabaseName("UIX_TenantSelfReg_InviteToken");
        b.HasIndex(x => new { x.PropertyId, x.Status }).HasDatabaseName("IX_TenantSelfReg_Property_Status");

        b.HasOne(x => x.Property)
         .WithMany()
         .HasForeignKey(x => x.PropertyId)
         .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.SuggestedApartment)
         .WithMany()
         .HasForeignKey(x => x.SuggestedApartmentId)
         .OnDelete(DeleteBehavior.SetNull)
         .IsRequired(false);
    }
}

public class CustomRoleDefinitionConfiguration : IEntityTypeConfiguration<CustomRoleDefinition>
{
    public void Configure(EntityTypeBuilder<CustomRoleDefinition> b)
    {
        b.ToTable("CustomRoleDefinitions");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Description).HasMaxLength(400);
        b.Property(x => x.PermissionMatrixJson).HasMaxLength(4000).IsRequired();
        b.Property(x => x.IsActive).HasDefaultValue(true);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.AccountId, x.Name }).IsUnique().HasDatabaseName("UIX_CustomRoleDefs_Account_Name");

        b.HasOne(x => x.Account)
         .WithMany()
         .HasForeignKey(x => x.AccountId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ApprovalRequestConfiguration : IEntityTypeConfiguration<ApprovalRequest>
{
    public void Configure(EntityTypeBuilder<ApprovalRequest> b)
    {
        b.ToTable("ApprovalRequests");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.RightsArea).HasMaxLength(60).IsRequired();
        b.Property(x => x.ActionType).HasMaxLength(60).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.SummaryText).HasMaxLength(1000);
        b.Property(x => x.PayloadJson).HasMaxLength(4000);
        b.Property(x => x.RequestedByName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.ReviewedByName).HasMaxLength(200);
        b.Property(x => x.ReviewNotes).HasMaxLength(500);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.PropertyId, x.Status }).HasDatabaseName("IX_ApprovalRequests_Property_Status");

        b.HasOne(x => x.Property)
         .WithMany()
         .HasForeignKey(x => x.PropertyId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}

public class SmsWalletConfiguration : IEntityTypeConfiguration<SmsWallet>
{
    public void Configure(EntityTypeBuilder<SmsWallet> b)
    {
        b.ToTable("SmsWallets");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.BalanceKes).HasColumnType("decimal(18,2)").HasDefaultValue(0m);
        b.Property(x => x.UnitCostKes).HasColumnType("decimal(18,2)").HasDefaultValue(SmsWallet.DefaultSmsUnitPriceKes);
        b.Property(x => x.LowBalanceThresholdKes).HasColumnType("decimal(18,2)").HasDefaultValue(SmsWallet.DefaultLowBalanceThresholdKes);
        b.Property(x => x.TotalTopUpsKes).HasColumnType("decimal(18,2)").HasDefaultValue(0m);
        b.Property(x => x.TotalMessagesSent).HasDefaultValue(0);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.AccountId).IsUnique().HasDatabaseName("UIX_SmsWallets_AccountId");

        b.HasOne(x => x.Account)
         .WithMany()
         .HasForeignKey(x => x.AccountId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}

public class SmsWalletTransactionConfiguration : IEntityTypeConfiguration<SmsWalletTransaction>
{
    public void Configure(EntityTypeBuilder<SmsWalletTransaction> b)
    {
        b.ToTable("SmsWalletTransactions");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.AmountKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.BalanceAfterKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.Reference).HasMaxLength(100).IsRequired();
        b.Property(x => x.Description).HasMaxLength(400).IsRequired();
        b.Property(x => x.Category).HasMaxLength(60).IsRequired();
        b.Property(x => x.ExternalCheckoutId).HasMaxLength(120);
        b.Property(x => x.Status).HasMaxLength(30).IsRequired();
        b.Property(x => x.PerformedBy).HasMaxLength(200).IsRequired();
        b.Property(x => x.OccurredAtUtc).IsRequired();
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.AccountId, x.OccurredAtUtc }).HasDatabaseName("IX_SmsWalletTx_Account_Occurred");
        b.HasIndex(x => x.ExternalCheckoutId).HasDatabaseName("IX_SmsWalletTx_CheckoutId");

        b.HasOne(x => x.Wallet)
         .WithMany(w => w.Transactions)
         .HasForeignKey(x => x.WalletId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ManualMeterReadingConfiguration : IEntityTypeConfiguration<ManualMeterReading>
{
    public void Configure(EntityTypeBuilder<ManualMeterReading> b)
    {
        b.ToTable("ManualMeterReadings");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.PreviousReading).HasColumnType("decimal(18,3)");
        b.Property(x => x.CurrentReading).HasColumnType("decimal(18,3)");
        b.Property(x => x.ConsumptionCubicMeters).HasColumnType("decimal(18,3)");
        b.Property(x => x.RatePerCubicMeterKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.CalculatedCostKes).HasColumnType("decimal(18,2)");
        b.Property(x => x.EntryMethod).HasMaxLength(40).IsRequired();
        b.Property(x => x.RecordedByName).HasMaxLength(200).IsRequired();
        b.Property(x => x.RecordedByUserId).HasMaxLength(100);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.PropertyId, x.ReadingTakenAtUtc }).HasDatabaseName("IX_ManualMeterReadings_Prop_TakenAt");
        b.HasIndex(x => new { x.ApartmentId, x.ReadingTakenAtUtc }).HasDatabaseName("IX_ManualMeterReadings_Unit_TakenAt");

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
         .OnDelete(DeleteBehavior.SetNull)
         .IsRequired(false);
    }
}
