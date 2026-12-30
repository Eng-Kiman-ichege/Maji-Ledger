using MajiLedger.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Common.Interfaces;

/// <summary>
/// Defines the EF Core DbContext surface exposed to the Application layer.
/// Application never references EF Core SQL Server provider directly — only this abstraction.
/// </summary>
public interface IApplicationDbContext
{
    // ── Authorization & Accounts (Phase 1 Core) ───────────────────────────────
    DbSet<Person> Persons { get; }
    DbSet<Account> Accounts { get; }
    DbSet<ApplicationUser> ApplicationUsers { get; }
    DbSet<PropertyAccess> PropertyAccesses { get; }
    DbSet<PropertyRole> PropertyRoles { get; }
    DbSet<CaretakerReferral> CaretakerReferrals { get; }
    DbSet<PropertyActivity> PropertyActivities { get; }
    DbSet<SalesLead> SalesLeads { get; }
    DbSet<TenantSelfRegistrationRequest> TenantSelfRegistrationRequests { get; }
    DbSet<CustomRoleDefinition> CustomRoleDefinitions { get; }
    DbSet<ApprovalRequest> ApprovalRequests { get; }
    DbSet<SmsWallet> SmsWallets { get; }
    DbSet<SmsWalletTransaction> SmsWalletTransactions { get; }
    DbSet<ManualMeterReading> ManualMeterReadings { get; }

    // ── Phase 2: Money, Communication & Tenancy ──────────────────────────────
    DbSet<PropertyPaymentSetting> PropertyPaymentSettings { get; }
    DbSet<WaterCommissionEntry> WaterCommissionEntries { get; }
    DbSet<MpesaStatementImportItem> MpesaStatementImportItems { get; }
    DbSet<SenderIdApplication> SenderIdApplications { get; }
    DbSet<MoveOutNotice> MoveOutNotices { get; }
    DbSet<ManagementContract> ManagementContracts { get; }
    DbSet<OwnerRemittanceStatement> OwnerRemittanceStatements { get; }
    DbSet<PropertyExpense> PropertyExpenses { get; }
    DbSet<PayoutBatch> PayoutBatches { get; }
    DbSet<PayoutItem> PayoutItems { get; }
    DbSet<TenancyLeaseDocument> TenancyLeaseDocuments { get; }
    DbSet<UserSecuritySetting> UserSecuritySettings { get; }
    DbSet<UserSessionRecord> UserSessionRecords { get; }
    DbSet<SecurityAlertEvent> SecurityAlertEvents { get; }
    DbSet<UnitInspectionPhoto> UnitInspectionPhotos { get; }

    // ── Phase 3: Field Install, Meter Stock, Verification & Mooveinn ─────────
    DbSet<MeterStockItem> MeterStockItems { get; }
    DbSet<FieldInstallJob> FieldInstallJobs { get; }
    DbSet<EncryptedVerificationDocument> EncryptedVerificationDocuments { get; }
    DbSet<PropertyVerificationState> PropertyVerificationStates { get; }
    DbSet<FraudFlagRecord> FraudFlagRecords { get; }
    DbSet<MooveinnListerProfile> MooveinnListerProfiles { get; }
    DbSet<MooveinnListing> MooveinnListings { get; }
    DbSet<MooveinnEnquiry> MooveinnEnquiries { get; }

    // ── Property Domain ───────────────────────────────────────────────────────
    DbSet<Owner> Owners { get; }
    DbSet<Property> Properties { get; }
    DbSet<PropertyOwnership> PropertyOwnerships { get; }
    DbSet<Building> Buildings { get; }
    DbSet<UnitType> UnitTypes { get; }
    DbSet<Apartment> Apartments { get; }
    DbSet<Tenant> Tenants { get; }
    DbSet<Tenancy> Tenancies { get; }
    DbSet<TenancyTenant> TenancyTenants { get; }

    // ── Meter Domain ──────────────────────────────────────────────────────────
    DbSet<Meter> Meters { get; }
    DbSet<MeterAssignment> MeterAssignments { get; }
    DbSet<SharedMeterBillingPoint> SharedMeterBillingPoints { get; }
    DbSet<MeterReading> MeterReadings { get; }
    DbSet<WaterReading> WaterReadings { get; }
    DbSet<WaterTransaction> WaterTransactions { get; }

    // ── Tariff Domain ─────────────────────────────────────────────────────────
    DbSet<WaterTariff> WaterTariffs { get; }
    DbSet<TariffTier> TariffTiers { get; }

    // ── QR & Payment Config ───────────────────────────────────────────────────
    DbSet<PaymentProviderConfig> PaymentProviderConfigs { get; }
    DbSet<QrCodeRegistration> QrCodeRegistrations { get; }
    DbSet<QrCodeAuditLog> QrCodeAuditLogs { get; }

    // ── Rent Ledger Domain ────────────────────────────────────────────────────
    DbSet<RentCharge> RentCharges { get; }
    DbSet<RentPayment> RentPayments { get; }
    DbSet<PaymentAllocation> PaymentAllocations { get; }
    DbSet<TenantCredit> TenantCredits { get; }

    // ── Transaction Domain ────────────────────────────────────────────────────
    DbSet<PaymentAttempt> PaymentAttempts { get; }
    DbSet<Payment> Payments { get; }
    DbSet<WaterPurchase> WaterPurchases { get; }
    DbSet<WaterToken> WaterTokens { get; }
    DbSet<StsTokenLog> StsTokenLogs { get; }
    DbSet<TokenGenerationAttempt> TokenGenerationAttempts { get; }
    DbSet<SmsDeliveryRecord> SmsDeliveryRecords { get; }
    DbSet<TransactionAuditLog> TransactionAuditLogs { get; }

    // ── Landlord Portal ───────────────────────────────────────────────────────
    DbSet<MaintenanceRequest> MaintenanceRequests { get; }
    DbSet<AppNotification> AppNotifications { get; }

    // ── Financial Reconciliation & Platform Operations ─────────────────────────
    DbSet<ReconciliationSession> ReconciliationSessions { get; }
    DbSet<ReconciliationDiscrepancy> ReconciliationDiscrepancies { get; }
    DbSet<SystemSetting> SystemSettings { get; }

    // ── Public Onboarding & OTP ──────────────────────────────────────────────
    DbSet<PhoneOtpChallenge> PhoneOtpChallenges { get; }
    DbSet<OnboardingSubmission> OnboardingSubmissions { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
