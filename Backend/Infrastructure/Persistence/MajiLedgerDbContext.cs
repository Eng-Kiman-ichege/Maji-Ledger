using System.Text.RegularExpressions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Infrastructure.Persistence;

/// <summary>
/// EF Core DbContext for Maji Ledger. Implements IApplicationDbContext so the
/// Application layer never has a direct dependency on EF Core or SQL Server.
/// All entity type configurations are applied from the Configurations folder
/// via <see cref="ModelBuilder.ApplyConfigurationsFromAssembly"/>.
/// </summary>
public class MajiLedgerDbContext : DbContext, IApplicationDbContext
{
    public MajiLedgerDbContext(DbContextOptions<MajiLedgerDbContext> options) : base(options) { }

    // ── Authorization & Accounts (Phase 1 Core) ───────────────────────────────
    public DbSet<Person>                Persons                => Set<Person>();
    public DbSet<Account>               Accounts               => Set<Account>();
    public DbSet<ApplicationUser>       ApplicationUsers       => Set<ApplicationUser>();
    public DbSet<PropertyAccess>        PropertyAccesses       => Set<PropertyAccess>();
    public DbSet<PropertyRole>          PropertyRoles          => Set<PropertyRole>();
    public DbSet<CaretakerReferral>     CaretakerReferrals     => Set<CaretakerReferral>();
    public DbSet<PropertyActivity>      PropertyActivities     => Set<PropertyActivity>();
    public DbSet<SalesLead>             SalesLeads             => Set<SalesLead>();
    public DbSet<TenantSelfRegistrationRequest> TenantSelfRegistrationRequests => Set<TenantSelfRegistrationRequest>();
    public DbSet<CustomRoleDefinition>  CustomRoleDefinitions  => Set<CustomRoleDefinition>();
    public DbSet<ApprovalRequest>       ApprovalRequests       => Set<ApprovalRequest>();
    public DbSet<SmsWallet>             SmsWallets             => Set<SmsWallet>();
    public DbSet<SmsWalletTransaction>  SmsWalletTransactions  => Set<SmsWalletTransaction>();
    public DbSet<ManualMeterReading>    ManualMeterReadings    => Set<ManualMeterReading>();

    // ── Phase 2: Money, Communication & Tenancy ──────────────────────────────
    public DbSet<PropertyPaymentSetting>    PropertyPaymentSettings    => Set<PropertyPaymentSetting>();
    public DbSet<WaterCommissionEntry>      WaterCommissionEntries      => Set<WaterCommissionEntry>();
    public DbSet<MpesaStatementImportItem>  MpesaStatementImportItems  => Set<MpesaStatementImportItem>();
    public DbSet<SenderIdApplication>       SenderIdApplications       => Set<SenderIdApplication>();
    public DbSet<MoveOutNotice>             MoveOutNotices             => Set<MoveOutNotice>();
    public DbSet<ManagementContract>        ManagementContracts        => Set<ManagementContract>();
    public DbSet<OwnerRemittanceStatement>  OwnerRemittanceStatements  => Set<OwnerRemittanceStatement>();
    public DbSet<PropertyExpense>           PropertyExpenses           => Set<PropertyExpense>();
    public DbSet<PayoutBatch>               PayoutBatches              => Set<PayoutBatch>();
    public DbSet<PayoutItem>                PayoutItems                => Set<PayoutItem>();
    public DbSet<TenancyLeaseDocument>      TenancyLeaseDocuments      => Set<TenancyLeaseDocument>();
    public DbSet<UserSecuritySetting>       UserSecuritySettings       => Set<UserSecuritySetting>();
    public DbSet<UserSessionRecord>         UserSessionRecords         => Set<UserSessionRecord>();
    public DbSet<SecurityAlertEvent>        SecurityAlertEvents        => Set<SecurityAlertEvent>();
    public DbSet<UnitInspectionPhoto>       UnitInspectionPhotos       => Set<UnitInspectionPhoto>();

    // ── Phase 3: Field Install, Meter Stock, Verification & Mooveinn ─────────
    public DbSet<MeterStockItem>            MeterStockItems            => Set<MeterStockItem>();
    public DbSet<FieldInstallJob>           FieldInstallJobs           => Set<FieldInstallJob>();
    public DbSet<EncryptedVerificationDocument> EncryptedVerificationDocuments => Set<EncryptedVerificationDocument>();
    public DbSet<PropertyVerificationState> PropertyVerificationStates => Set<PropertyVerificationState>();
    public DbSet<FraudFlagRecord>           FraudFlagRecords           => Set<FraudFlagRecord>();
    public DbSet<MooveinnListerProfile>     MooveinnListerProfiles     => Set<MooveinnListerProfile>();
    public DbSet<MooveinnListing>           MooveinnListings           => Set<MooveinnListing>();
    public DbSet<MooveinnEnquiry>           MooveinnEnquiries          => Set<MooveinnEnquiry>();

    // ── Property Domain ───────────────────────────────────────────────────────
    public DbSet<Owner>                 Owners                 => Set<Owner>();
    public DbSet<Property>              Properties             => Set<Property>();
    public DbSet<PropertyOwnership>     PropertyOwnerships     => Set<PropertyOwnership>();
    public DbSet<Building>              Buildings              => Set<Building>();
    public DbSet<UnitType>              UnitTypes              => Set<UnitType>();
    public DbSet<Apartment>             Apartments             => Set<Apartment>();
    public DbSet<Tenant>                Tenants                => Set<Tenant>();
    public DbSet<Tenancy>               Tenancies              => Set<Tenancy>();
    public DbSet<TenancyTenant>         TenancyTenants         => Set<TenancyTenant>();

    // ── Meter Domain ──────────────────────────────────────────────────────────
    public DbSet<Meter>                 Meters                 => Set<Meter>();
    public DbSet<MeterAssignment>       MeterAssignments       => Set<MeterAssignment>();
    public DbSet<SharedMeterBillingPoint> SharedMeterBillingPoints => Set<SharedMeterBillingPoint>();
    public DbSet<MeterReading>          MeterReadings          => Set<MeterReading>();
    public DbSet<WaterReading>          WaterReadings          => Set<WaterReading>();
    public DbSet<WaterTransaction>      WaterTransactions      => Set<WaterTransaction>();

    // ── Tariff Domain ─────────────────────────────────────────────────────────
    public DbSet<WaterTariff>           WaterTariffs           => Set<WaterTariff>();
    public DbSet<TariffTier>            TariffTiers            => Set<TariffTier>();

    // ── QR & Payment Config ───────────────────────────────────────────────────
    public DbSet<PaymentProviderConfig> PaymentProviderConfigs => Set<PaymentProviderConfig>();
    public DbSet<QrCodeRegistration>    QrCodeRegistrations    => Set<QrCodeRegistration>();
    public DbSet<QrCodeAuditLog>        QrCodeAuditLogs        => Set<QrCodeAuditLog>();

    // ── Rent Ledger Domain ────────────────────────────────────────────────────
    public DbSet<RentCharge>            RentCharges            => Set<RentCharge>();
    public DbSet<RentPayment>           RentPayments           => Set<RentPayment>();
    public DbSet<PaymentAllocation>     PaymentAllocations     => Set<PaymentAllocation>();
    public DbSet<TenantCredit>          TenantCredits          => Set<TenantCredit>();

    // ── Transaction Domain ────────────────────────────────────────────────────
    public DbSet<PaymentAttempt>        PaymentAttempts        => Set<PaymentAttempt>();
    public DbSet<Payment>               Payments               => Set<Payment>();
    public DbSet<WaterPurchase>         WaterPurchases         => Set<WaterPurchase>();
    public DbSet<WaterToken>            WaterTokens            => Set<WaterToken>();
    public DbSet<StsTokenLog>           StsTokenLogs           => Set<StsTokenLog>();
    public DbSet<TokenGenerationAttempt> TokenGenerationAttempts => Set<TokenGenerationAttempt>();
    public DbSet<SmsDeliveryRecord>     SmsDeliveryRecords     => Set<SmsDeliveryRecord>();
    public DbSet<TransactionAuditLog>   TransactionAuditLogs   => Set<TransactionAuditLog>();

    // ── Landlord Portal ───────────────────────────────────────────────────────
    public DbSet<MaintenanceRequest>    MaintenanceRequests    => Set<MaintenanceRequest>();
    public DbSet<AppNotification>       AppNotifications       => Set<AppNotification>();

    // ── Financial Reconciliation & Platform Operations ─────────────────────────
    public DbSet<ReconciliationSession> ReconciliationSessions => Set<ReconciliationSession>();
    public DbSet<ReconciliationDiscrepancy> ReconciliationDiscrepancies => Set<ReconciliationDiscrepancy>();
    public DbSet<SystemSetting>         SystemSettings         => Set<SystemSetting>();

    // ── Public Onboarding & OTP ──────────────────────────────────────────────
    public DbSet<PhoneOtpChallenge>     PhoneOtpChallenges     => Set<PhoneOtpChallenge>();
    public DbSet<OnboardingSubmission>  OnboardingSubmissions  => Set<OnboardingSubmission>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // Apply all IEntityTypeConfiguration<T> implementations in this assembly.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MajiLedgerDbContext).Assembly);

        if (Database.IsNpgsql())
        {
            ApplyPostgresCompatibilityConventions(modelBuilder);
        }
    }

    private static void ApplyPostgresCompatibilityConventions(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var prop in entityType.GetProperties())
            {
                var sqlDefault = prop.GetDefaultValueSql();
                if (!string.IsNullOrWhiteSpace(sqlDefault) &&
                    (sqlDefault.Contains("NEWSEQUENTIALID", StringComparison.OrdinalIgnoreCase) ||
                     sqlDefault.Contains("NEWID", StringComparison.OrdinalIgnoreCase)))
                {
                    prop.SetDefaultValueSql("gen_random_uuid()");
                }
            }

            foreach (var index in entityType.GetIndexes())
            {
                var filter = index.GetFilter();
                if (string.IsNullOrWhiteSpace(filter))
                    continue;

                index.SetFilter(TranslateSqlServerExpressionToPostgres(filter));
            }

            foreach (var check in entityType.GetCheckConstraints().ToList())
            {
                if (string.IsNullOrWhiteSpace(check.Sql) || string.IsNullOrWhiteSpace(check.Name))
                    continue;

                var pgSql = TranslateSqlServerExpressionToPostgres(check.Sql);
                if (!string.Equals(pgSql, check.Sql, StringComparison.Ordinal))
                {
                    var name = check.Name;
                    entityType.RemoveCheckConstraint(name);
                    entityType.AddCheckConstraint(name, pgSql);
                }
            }
        }
    }

    private static string TranslateSqlServerExpressionToPostgres(string sql)
    {
        var pgSql = sql.Replace('[', '"').Replace(']', '"');
        pgSql = Regex.Replace(pgSql, @"\s*=\s*1\b", " = TRUE");
        pgSql = Regex.Replace(pgSql, @"\s*=\s*0\b", " = FALSE");
        return pgSql;
    }
}
