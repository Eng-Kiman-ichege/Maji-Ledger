using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Infrastructure.Persistence;

/// <summary>
/// Idempotently synchronizes existing PostgreSQL (Neon) databases with Phase 1 tables and columns,
/// because EF Core EnsureCreatedAsync skips creation when pre-existing tables already exist.
/// </summary>
public static class PostgresSchemaSynchronizer
{
    public static async Task EnsurePhase1SchemaAsync(MajiLedgerDbContext db, CancellationToken ct = default)
    {
        const string ddl = """
            -- 1. Create new Phase 1 tables first so foreign keys below succeed cleanly
            CREATE TABLE IF NOT EXISTS "Persons" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "PhoneNumber" character varying(24) NOT NULL,
                "FullName" character varying(200) NOT NULL,
                "Email" character varying(320) NULL,
                "NationalId" character varying(30) NULL,
                "PhoneConfirmed" boolean NOT NULL DEFAULT FALSE,
                "PhoneConfirmedAtUtc" timestamp without time zone NULL,
                "GoogleSubjectId" character varying(200) NULL,
                "AppleSubjectId" character varying(200) NULL,
                "ConsentAccepted" boolean NOT NULL DEFAULT FALSE,
                "ConsentAcceptedAtUtc" timestamp without time zone NULL,
                "ConsentPolicyVersion" character varying(60) NULL,
                "ConsentWording" character varying(1000) NULL,
                "IsActive" boolean NOT NULL DEFAULT TRUE,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_Persons_PhoneNumber" ON "Persons" ("PhoneNumber");
            CREATE INDEX IF NOT EXISTS "IX_Persons_Email" ON "Persons" ("Email");

            CREATE TABLE IF NOT EXISTS "Accounts" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "Name" character varying(200) NOT NULL,
                "AccountCode" character varying(30) NOT NULL,
                "PrimaryPersonId" uuid NOT NULL REFERENCES "Persons" ("Id") ON DELETE RESTRICT,
                "PrimaryOwnerId" uuid NULL REFERENCES "Owners" ("Id") ON DELETE SET NULL,
                "PlanType" character varying(40) NOT NULL,
                "UnitLimit" integer NOT NULL DEFAULT 100,
                "IsActive" boolean NOT NULL DEFAULT TRUE,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_Accounts_AccountCode" ON "Accounts" ("AccountCode");
            CREATE INDEX IF NOT EXISTS "IX_Accounts_PrimaryPersonId" ON "Accounts" ("PrimaryPersonId");

            -- 2. Extend existing core tables
            ALTER TABLE "ApplicationUsers"
                ADD COLUMN IF NOT EXISTS "PersonId" uuid NULL REFERENCES "Persons" ("Id") ON DELETE SET NULL,
                ADD COLUMN IF NOT EXISTS "GoogleSubjectId" character varying(200) NULL,
                ADD COLUMN IF NOT EXISTS "AppleSubjectId" character varying(200) NULL,
                ADD COLUMN IF NOT EXISTS "PhoneConfirmed" boolean NOT NULL DEFAULT FALSE,
                ADD COLUMN IF NOT EXISTS "PhoneConfirmedAtUtc" timestamp without time zone NULL;
            ALTER TABLE "ApplicationUsers" ALTER COLUMN "Role" TYPE character varying(40);
            CREATE INDEX IF NOT EXISTS "IX_ApplicationUsers_PersonId" ON "ApplicationUsers" ("PersonId");

            ALTER TABLE "Properties"
                ADD COLUMN IF NOT EXISTS "AccountId" uuid NULL REFERENCES "Accounts" ("Id") ON DELETE SET NULL,
                ADD COLUMN IF NOT EXISTS "VerificationLevel" integer NOT NULL DEFAULT 1,
                ADD COLUMN IF NOT EXISTS "SetupStatus" character varying(40) NOT NULL DEFAULT 'SettingUp',
                ADD COLUMN IF NOT EXISTS "Latitude" double precision NULL,
                ADD COLUMN IF NOT EXISTS "Longitude" double precision NULL,
                ADD COLUMN IF NOT EXISTS "IsDuplicateFlagged" boolean NOT NULL DEFAULT FALSE,
                ADD COLUMN IF NOT EXISTS "DuplicateFlagReason" character varying(500) NULL,
                ADD COLUMN IF NOT EXISTS "WaterSource" character varying(100) NULL,
                ADD COLUMN IF NOT EXISTS "CurrentWaterBilling" character varying(100) NULL,
                ADD COLUMN IF NOT EXISTS "ChecklistPropertyConfirmed" boolean NOT NULL DEFAULT FALSE,
                ADD COLUMN IF NOT EXISTS "ChecklistUnitsAdded" boolean NOT NULL DEFAULT FALSE,
                ADD COLUMN IF NOT EXISTS "ChecklistTeamInvited" boolean NOT NULL DEFAULT FALSE,
                ADD COLUMN IF NOT EXISTS "ChecklistTenantsAdded" boolean NOT NULL DEFAULT FALSE,
                ADD COLUMN IF NOT EXISTS "ChecklistFirstInvoicesSent" boolean NOT NULL DEFAULT FALSE;
            CREATE INDEX IF NOT EXISTS "IX_Properties_AccountId" ON "Properties" ("AccountId");

            ALTER TABLE "Apartments"
                ADD COLUMN IF NOT EXISTS "DepositAmount" numeric(18,2) NOT NULL DEFAULT 0,
                ADD COLUMN IF NOT EXISTS "OpeningArrears" numeric(18,2) NOT NULL DEFAULT 0,
                ADD COLUMN IF NOT EXISTS "UnitCategory" character varying(60) NULL,
                ADD COLUMN IF NOT EXISTS "AssignedMeterNumberPreview" character varying(50) NULL,
                ADD COLUMN IF NOT EXISTS "IsArchived" boolean NOT NULL DEFAULT FALSE,
                ADD COLUMN IF NOT EXISTS "ArchivedAtUtc" timestamp without time zone NULL,
                ADD COLUMN IF NOT EXISTS "ArchivedBy" character varying(200) NULL;
            ALTER TABLE "Apartments" ALTER COLUMN "UnitNumber" TYPE character varying(50);
            ALTER TABLE "Apartments" ALTER COLUMN "Floor" TYPE character varying(20);

            ALTER TABLE "OnboardingSubmissions"
                ADD COLUMN IF NOT EXISTS "ConsentAcceptedAtUtc" timestamp without time zone NULL,
                ADD COLUMN IF NOT EXISTS "ConsentPolicyVersion" character varying(60) NULL,
                ADD COLUMN IF NOT EXISTS "ConsentWording" character varying(1000) NULL,
                ADD COLUMN IF NOT EXISTS "CreatedAccountId" uuid NULL,
                ADD COLUMN IF NOT EXISTS "CreatedPersonId" uuid NULL,
                ADD COLUMN IF NOT EXISTS "CreatedSalesLeadId" uuid NULL,
                ADD COLUMN IF NOT EXISTS "IsDuplicatePropertyFlagged" boolean NOT NULL DEFAULT FALSE;

            -- 3. Remaining Phase 1 workflow tables
            CREATE TABLE IF NOT EXISTS "PropertyRoles" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "AccountId" uuid NOT NULL REFERENCES "Accounts" ("Id") ON DELETE RESTRICT,
                "PropertyId" uuid NOT NULL REFERENCES "Properties" ("Id") ON DELETE RESTRICT,
                "PersonId" uuid NOT NULL REFERENCES "Persons" ("Id") ON DELETE RESTRICT,
                "ApplicationUserId" uuid NULL REFERENCES "ApplicationUsers" ("Id") ON DELETE SET NULL,
                "RoleType" character varying(40) NOT NULL,
                "RoleName" character varying(100) NOT NULL,
                "TemplateKey" character varying(60) NULL,
                "PermissionMatrixJson" character varying(4000) NOT NULL,
                "Status" character varying(30) NOT NULL,
                "InviteToken" character varying(100) NULL,
                "AcceptedAtUtc" timestamp without time zone NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_PropertyRoles_Property_Person" ON "PropertyRoles" ("PropertyId", "PersonId");
            CREATE INDEX IF NOT EXISTS "IX_PropertyRoles_InviteToken" ON "PropertyRoles" ("InviteToken");

            CREATE TABLE IF NOT EXISTS "CaretakerReferrals" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "SubmissionId" uuid NOT NULL,
                "PropertyId" uuid NOT NULL,
                "AccountId" uuid NOT NULL,
                "CaretakerPersonId" uuid NOT NULL,
                "CaretakerUserId" uuid NOT NULL,
                "LandlordName" character varying(200) NOT NULL,
                "LandlordPhoneE164" character varying(24) NOT NULL,
                "InviteToken" character varying(100) NOT NULL,
                "InviteSmsSent" boolean NOT NULL DEFAULT FALSE,
                "Status" character varying(40) NOT NULL,
                "RewardAmountKes" numeric(18,2) NOT NULL DEFAULT 0,
                "AcceptedByOwnerId" uuid NULL,
                "AcceptedByPersonId" uuid NULL,
                "AcceptedAtUtc" timestamp without time zone NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_CaretakerReferrals_InviteToken" ON "CaretakerReferrals" ("InviteToken");
            CREATE INDEX IF NOT EXISTS "IX_CaretakerReferrals_PropertyId" ON "CaretakerReferrals" ("PropertyId");

            CREATE TABLE IF NOT EXISTS "PropertyActivities" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "PropertyId" uuid NOT NULL REFERENCES "Properties" ("Id") ON DELETE RESTRICT,
                "AccountId" uuid NULL,
                "EventType" character varying(80) NOT NULL,
                "Title" character varying(250) NOT NULL,
                "Details" character varying(1500) NULL,
                "PerformedBy" character varying(200) NOT NULL,
                "OccurredAtUtc" timestamp without time zone NOT NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_PropertyActivities_Property_OccurredAt" ON "PropertyActivities" ("PropertyId", "OccurredAtUtc");

            CREATE TABLE IF NOT EXISTS "SalesLeads" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "LeadCode" character varying(30) NOT NULL,
                "PropertyName" character varying(200) NOT NULL,
                "ContactName" character varying(200) NOT NULL,
                "ContactPhoneE164" character varying(24) NOT NULL,
                "ContactEmail" character varying(320) NULL,
                "County" character varying(100) NULL,
                "SubCounty" character varying(100) NULL,
                "Area" character varying(150) NULL,
                "Latitude" double precision NULL,
                "Longitude" double precision NULL,
                "EstimatedUnits" integer NOT NULL,
                "Source" character varying(40) NOT NULL,
                "Stage" character varying(40) NOT NULL,
                "LostReason" character varying(500) NULL,
                "AssignedAgentUserId" uuid NULL REFERENCES "ApplicationUsers" ("Id") ON DELETE SET NULL,
                "PropertyId" uuid NULL REFERENCES "Properties" ("Id") ON DELETE SET NULL,
                "AccountId" uuid NULL,
                "OnboardingSubmissionId" uuid NULL,
                "FirstContactDueUtc" timestamp without time zone NOT NULL,
                "FirstContactedAtUtc" timestamp without time zone NULL,
                "NextFollowUpUtc" timestamp without time zone NULL,
                "LoiDocumentName" character varying(250) NULL,
                "LoiDocumentDataUrl" text NULL,
                "AgreementDocumentName" character varying(250) NULL,
                "AgreementDocumentDataUrl" text NULL,
                "Notes" character varying(2000) NULL,
                "IsCaretakerReferral" boolean NOT NULL DEFAULT FALSE,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_SalesLeads_LeadCode" ON "SalesLeads" ("LeadCode");
            CREATE INDEX IF NOT EXISTS "IX_SalesLeads_Stage_Sla" ON "SalesLeads" ("Stage", "FirstContactDueUtc");
            CREATE INDEX IF NOT EXISTS "IX_SalesLeads_AssignedAgent" ON "SalesLeads" ("AssignedAgentUserId");

            CREATE TABLE IF NOT EXISTS "TenantSelfRegistrationRequests" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "PropertyId" uuid NOT NULL REFERENCES "Properties" ("Id") ON DELETE RESTRICT,
                "AccountId" uuid NOT NULL,
                "SuggestedApartmentId" uuid NULL REFERENCES "Apartments" ("Id") ON DELETE SET NULL,
                "InviteToken" character varying(60) NOT NULL,
                "TargetPhoneE164" character varying(24) NOT NULL,
                "SubmittedFullName" character varying(200) NULL,
                "SubmittedEmail" character varying(320) NULL,
                "SubmittedNationalId" character varying(40) NULL,
                "MoveInDate" timestamp without time zone NULL,
                "Notes" character varying(500) NULL,
                "Status" character varying(40) NOT NULL,
                "ApprovedTenantId" uuid NULL,
                "ApprovedTenancyId" uuid NULL,
                "ReviewedBy" character varying(200) NULL,
                "ReviewedAtUtc" timestamp without time zone NULL,
                "RejectionReason" character varying(500) NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_TenantSelfReg_InviteToken" ON "TenantSelfRegistrationRequests" ("InviteToken");
            CREATE INDEX IF NOT EXISTS "IX_TenantSelfReg_Property_Status" ON "TenantSelfRegistrationRequests" ("PropertyId", "Status");

            CREATE TABLE IF NOT EXISTS "CustomRoleDefinitions" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "AccountId" uuid NOT NULL REFERENCES "Accounts" ("Id") ON DELETE RESTRICT,
                "Name" character varying(100) NOT NULL,
                "Description" character varying(400) NULL,
                "PermissionMatrixJson" character varying(4000) NOT NULL,
                "IsActive" boolean NOT NULL DEFAULT TRUE,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_CustomRoleDefs_Account_Name" ON "CustomRoleDefinitions" ("AccountId", "Name");

            CREATE TABLE IF NOT EXISTS "ApprovalRequests" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "AccountId" uuid NOT NULL,
                "PropertyId" uuid NOT NULL REFERENCES "Properties" ("Id") ON DELETE RESTRICT,
                "RightsArea" character varying(60) NOT NULL,
                "ActionType" character varying(60) NOT NULL,
                "Title" character varying(200) NOT NULL,
                "SummaryText" character varying(1000) NULL,
                "PayloadJson" character varying(4000) NULL,
                "RequestedByPersonId" uuid NULL,
                "RequestedByUserId" uuid NULL,
                "RequestedByName" character varying(200) NOT NULL,
                "Status" character varying(30) NOT NULL,
                "ReviewedByUserId" uuid NULL,
                "ReviewedByName" character varying(200) NULL,
                "ReviewedAtUtc" timestamp without time zone NULL,
                "ReviewNotes" character varying(500) NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_ApprovalRequests_Property_Status" ON "ApprovalRequests" ("PropertyId", "Status");

            CREATE TABLE IF NOT EXISTS "SmsWallets" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "AccountId" uuid NOT NULL REFERENCES "Accounts" ("Id") ON DELETE RESTRICT,
                "BalanceKes" numeric(18,2) NOT NULL DEFAULT 0,
                "UnitCostKes" numeric(18,2) NOT NULL DEFAULT 1.50,
                "LowBalanceThresholdKes" numeric(18,2) NOT NULL DEFAULT 100.00,
                "TotalTopUpsKes" numeric(18,2) NOT NULL DEFAULT 0,
                "TotalMessagesSent" integer NOT NULL DEFAULT 0,
                "LastTopUpAtUtc" timestamp without time zone NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_SmsWallets_AccountId" ON "SmsWallets" ("AccountId");

            CREATE TABLE IF NOT EXISTS "SmsWalletTransactions" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "WalletId" uuid NOT NULL REFERENCES "SmsWallets" ("Id") ON DELETE RESTRICT,
                "AccountId" uuid NOT NULL,
                "Type" character varying(30) NOT NULL,
                "AmountKes" numeric(18,2) NOT NULL,
                "BalanceAfterKes" numeric(18,2) NOT NULL,
                "MessageCount" integer NOT NULL,
                "Reference" character varying(100) NOT NULL,
                "Description" character varying(400) NOT NULL,
                "Category" character varying(60) NOT NULL,
                "ExternalCheckoutId" character varying(120) NULL,
                "Status" character varying(30) NOT NULL,
                "PerformedBy" character varying(200) NOT NULL,
                "OccurredAtUtc" timestamp without time zone NOT NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_SmsWalletTx_Account_Occurred" ON "SmsWalletTransactions" ("AccountId", "OccurredAtUtc");
            CREATE INDEX IF NOT EXISTS "IX_SmsWalletTx_CheckoutId" ON "SmsWalletTransactions" ("ExternalCheckoutId");

            CREATE TABLE IF NOT EXISTS "ManualMeterReadings" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "PropertyId" uuid NOT NULL REFERENCES "Properties" ("Id") ON DELETE RESTRICT,
                "AccountId" uuid NOT NULL,
                "ApartmentId" uuid NOT NULL REFERENCES "Apartments" ("Id") ON DELETE RESTRICT,
                "TenantId" uuid NULL REFERENCES "Tenants" ("Id") ON DELETE SET NULL,
                "TenancyId" uuid NULL,
                "PreviousReading" numeric(18,3) NOT NULL,
                "CurrentReading" numeric(18,3) NOT NULL,
                "ConsumptionCubicMeters" numeric(18,3) NOT NULL,
                "RatePerCubicMeterKes" numeric(18,2) NOT NULL,
                "CalculatedCostKes" numeric(18,2) NOT NULL,
                "ReadingTakenAtUtc" timestamp without time zone NOT NULL,
                "EntryMethod" character varying(40) NOT NULL,
                "PhotoDataUrl" text NULL,
                "PhotoCapturedAtUtc" timestamp without time zone NULL,
                "RecordedByUserId" character varying(100) NULL,
                "RecordedByName" character varying(200) NOT NULL,
                "LinkedRentChargeId" uuid NULL,
                "SmsBillSent" boolean NOT NULL DEFAULT FALSE,
                "SmsBillSentAtUtc" timestamp without time zone NULL,
                "Notes" character varying(500) NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_ManualMeterReadings_Prop_TakenAt" ON "ManualMeterReadings" ("PropertyId", "ReadingTakenAtUtc");
            CREATE INDEX IF NOT EXISTS "IX_ManualMeterReadings_Unit_TakenAt" ON "ManualMeterReadings" ("ApartmentId", "ReadingTakenAtUtc");
            """;

        await db.Database.ExecuteSqlRawAsync(ddl, ct);
    }

    public static async Task EnsurePhase2SchemaAsync(MajiLedgerDbContext db, CancellationToken ct = default)
    {
        const string ddl = """
            -- Phase 2: Account Sender ID column & Phase 2 tables
            ALTER TABLE "Accounts" ADD COLUMN IF NOT EXISTS "ActiveSenderId" character varying(20) NOT NULL DEFAULT 'SpaceKc';

            CREATE TABLE IF NOT EXISTS "PropertyPaymentSettings" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "PropertyId" uuid NOT NULL REFERENCES "Properties" ("Id") ON DELETE RESTRICT,
                "AccountId" uuid NULL,
                "RentCollectionOption" character varying(40) NOT NULL,
                "IsConfigured" boolean NOT NULL DEFAULT FALSE,
                "OwnShortCode" character varying(30) NULL,
                "OwnShortCodeIsTill" boolean NOT NULL DEFAULT FALSE,
                "OwnAccountReferencePrefix" character varying(30) NULL,
                "SpaceKcPaybillNumber" character varying(30) NOT NULL DEFAULT '522533',
                "UseUnitLabelAsDefaultAccountNumber" boolean NOT NULL DEFAULT TRUE,
                "PayoutSchedule" character varying(20) NOT NULL,
                "PayoutDayOfMonth" integer NOT NULL DEFAULT 5,
                "PayoutDestinationType" character varying(20) NOT NULL,
                "PayoutDestinationAccount" character varying(60) NULL,
                "PayoutDestinationName" character varying(150) NULL,
                "PayoutDetailsLastChangedAtUtc" timestamp without time zone NULL,
                "PayoutHoldUntilUtc" timestamp without time zone NULL,
                "WaterCommissionModel" character varying(20) NOT NULL,
                "WaterCommissionRateValue" numeric(18,2) NOT NULL DEFAULT 10,
                "MeterAgreementReference" character varying(80) NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_PropertyPaymentSettings_PropertyId" ON "PropertyPaymentSettings" ("PropertyId");

            CREATE TABLE IF NOT EXISTS "WaterCommissionEntries" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "PropertyId" uuid NOT NULL REFERENCES "Properties" ("Id") ON DELETE RESTRICT,
                "AccountId" uuid NULL,
                "WaterPurchaseId" uuid NOT NULL,
                "WaterTransactionId" uuid NULL,
                "UnitId" uuid NULL,
                "UnitNumber" character varying(50) NOT NULL,
                "ProviderRef" character varying(100) NOT NULL,
                "GrossAmountKes" numeric(18,2) NOT NULL,
                "CommissionModel" character varying(20) NOT NULL,
                "CommissionRateValue" numeric(18,2) NOT NULL,
                "SpaceKcCommissionKes" numeric(18,2) NOT NULL,
                "LandlordNetShareKes" numeric(18,2) NOT NULL,
                "MeterAgreementReference" character varying(80) NULL,
                "SettlementStatus" character varying(30) NOT NULL,
                "PayoutItemId" uuid NULL,
                "OccurredAtUtc" timestamp without time zone NOT NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_WaterCommission_WaterPurchaseId" ON "WaterCommissionEntries" ("WaterPurchaseId");
            CREATE INDEX IF NOT EXISTS "IX_WaterCommission_Prop_Occurred" ON "WaterCommissionEntries" ("PropertyId", "OccurredAtUtc");

            CREATE TABLE IF NOT EXISTS "MpesaStatementImportItems" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "PropertyId" uuid NOT NULL REFERENCES "Properties" ("Id") ON DELETE RESTRICT,
                "ProviderReceipt" character varying(80) NOT NULL,
                "PaidAtUtc" timestamp without time zone NOT NULL,
                "AmountKes" numeric(18,2) NOT NULL,
                "AccountReference" character varying(100) NULL,
                "PayerPhone" character varying(30) NULL,
                "PayerName" character varying(200) NULL,
                "MatchStatus" character varying(30) NOT NULL,
                "MatchedApartmentId" uuid NULL,
                "MatchedUnitLabel" character varying(50) NULL,
                "MatchedTenancyId" uuid NULL,
                "MatchedRentPaymentId" uuid NULL,
                "UploadedBy" character varying(200) NOT NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_MpesaStmt_Prop_Receipt" ON "MpesaStatementImportItems" ("PropertyId", "ProviderReceipt");

            CREATE TABLE IF NOT EXISTS "SenderIdApplications" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "AccountId" uuid NOT NULL REFERENCES "Accounts" ("Id") ON DELETE RESTRICT,
                "RequestedSenderId" character varying(20) NOT NULL,
                "OrganizationName" character varying(200) NOT NULL,
                "PurposeSummary" character varying(500) NULL,
                "CertificateFileName" character varying(255) NOT NULL,
                "CertificateContentType" character varying(120) NOT NULL,
                "CertificateDataUrlOrBase64" text NOT NULL,
                "RegistrationFeeKes" numeric(18,2) NOT NULL DEFAULT 5000,
                "FeeCheckoutRequestId" character varying(120) NULL,
                "FeeMpesaReceipt" character varying(100) NULL,
                "FeePaidAtUtc" timestamp without time zone NULL,
                "Status" character varying(30) NOT NULL,
                "RejectionReason" character varying(500) NULL,
                "SubmittedToCarrierAtUtc" timestamp without time zone NULL,
                "ApprovedAtUtc" timestamp without time zone NULL,
                "ReviewedBy" character varying(200) NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_SenderIdApp_Account_Status" ON "SenderIdApplications" ("AccountId", "Status");

            CREATE TABLE IF NOT EXISTS "MoveOutNotices" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "TenancyId" uuid NOT NULL REFERENCES "Tenancies" ("Id") ON DELETE RESTRICT,
                "PropertyId" uuid NOT NULL REFERENCES "Properties" ("Id") ON DELETE RESTRICT,
                "ApartmentId" uuid NOT NULL REFERENCES "Apartments" ("Id") ON DELETE RESTRICT,
                "TenantId" uuid NOT NULL REFERENCES "Tenants" ("Id") ON DELETE RESTRICT,
                "PrimarySource" character varying(30) NOT NULL,
                "SourcesHistory" character varying(250) NOT NULL,
                "NoticeGivenAtUtc" timestamp without time zone NOT NULL,
                "RequestedMoveOutDateUtc" timestamp without time zone NOT NULL,
                "RequiredNoticeDays" integer NOT NULL,
                "NoticePeriodMet" boolean NOT NULL,
                "ShortNoticePenaltyKes" numeric(18,2) NOT NULL DEFAULT 0,
                "Status" character varying(30) NOT NULL,
                "Notes" text NULL,
                "DepositHeldKes" numeric(18,2) NOT NULL DEFAULT 0,
                "RentArrearsAndProratedKes" numeric(18,2) NOT NULL DEFAULT 0,
                "WaterArrearsAndFinalKes" numeric(18,2) NOT NULL DEFAULT 0,
                "InspectionDeductionsKes" numeric(18,2) NOT NULL DEFAULT 0,
                "DeductionBreakdownJson" text NULL,
                "RefundAmountKes" numeric(18,2) NOT NULL DEFAULT 0,
                "DepositDecisionStatus" character varying(30) NOT NULL,
                "SettlementProposedAtUtc" timestamp without time zone NULL,
                "TenantDecisionAtUtc" timestamp without time zone NULL,
                "DisputeReason" character varying(500) NULL,
                "RefundMpesaPhone" character varying(30) NULL,
                "RefundMpesaReceipt" character varying(80) NULL,
                "RefundDispatchedAtUtc" timestamp without time zone NULL,
                "SettledBy" character varying(200) NULL,
                "LoggedBy" character varying(200) NOT NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_MoveOutNotices_TenancyId" ON "MoveOutNotices" ("TenancyId");
            CREATE INDEX IF NOT EXISTS "IX_MoveOutNotices_Prop_Status" ON "MoveOutNotices" ("PropertyId", "Status");

            CREATE TABLE IF NOT EXISTS "ManagementContracts" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "PropertyId" uuid NOT NULL REFERENCES "Properties" ("Id") ON DELETE RESTRICT,
                "AccountId" uuid NULL,
                "ContractType" character varying(30) NOT NULL,
                "CommissionPercent" numeric(18,2) NOT NULL,
                "RemittanceDayOfMonth" integer NOT NULL,
                "ExpenseApprovalLimitKes" numeric(18,2) NOT NULL,
                "ContractFileName" character varying(255) NULL,
                "ContractFileDataUrl" text NULL,
                "Notes" text NULL,
                "IsActive" boolean NOT NULL DEFAULT TRUE,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_ManagementContracts_PropertyId" ON "ManagementContracts" ("PropertyId");

            CREATE TABLE IF NOT EXISTS "OwnerRemittanceStatements" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "PropertyId" uuid NOT NULL REFERENCES "Properties" ("Id") ON DELETE RESTRICT,
                "ContractId" uuid NULL,
                "StatementReference" character varying(60) NOT NULL,
                "BillingPeriod" character varying(20) NOT NULL,
                "GrossRentCollectedKes" numeric(18,2) NOT NULL,
                "GrossWaterCollectedKes" numeric(18,2) NOT NULL,
                "SpaceKcWaterCommissionKes" numeric(18,2) NOT NULL,
                "LandlordWaterNetShareKes" numeric(18,2) NOT NULL,
                "ManagementCommissionPercent" numeric(18,2) NOT NULL,
                "ManagementCommissionKes" numeric(18,2) NOT NULL,
                "ApprovedExpensesKes" numeric(18,2) NOT NULL,
                "NetRemittanceDueKes" numeric(18,2) NOT NULL,
                "Status" character varying(30) NOT NULL,
                "PaymentReference" character varying(100) NULL,
                "PaymentNotes" character varying(500) NULL,
                "PaidAtUtc" timestamp without time zone NULL,
                "PaidBy" character varying(200) NULL,
                "GeneratedBy" character varying(200) NOT NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_Remittance_Prop_Period" ON "OwnerRemittanceStatements" ("PropertyId", "BillingPeriod");

            CREATE TABLE IF NOT EXISTS "PropertyExpenses" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "PropertyId" uuid NOT NULL REFERENCES "Properties" ("Id") ON DELETE RESTRICT,
                "ApartmentId" uuid NULL REFERENCES "Apartments" ("Id") ON DELETE SET NULL,
                "MaintenanceRequestId" uuid NULL,
                "Category" character varying(80) NOT NULL,
                "Description" character varying(500) NOT NULL,
                "AmountKes" numeric(18,2) NOT NULL,
                "ExpenseDateUtc" timestamp without time zone NOT NULL,
                "ReceiptFileName" character varying(255) NULL,
                "ReceiptDataUrl" text NULL,
                "SubmittedByUserId" character varying(100) NOT NULL,
                "SubmittedByName" character varying(200) NOT NULL,
                "SubmittedByRole" character varying(60) NOT NULL,
                "Status" character varying(40) NOT NULL,
                "ApprovedBy" character varying(200) NULL,
                "ApprovedAtUtc" timestamp without time zone NULL,
                "RejectionReason" character varying(500) NULL,
                "RemittanceStatementId" uuid NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_PropertyExpenses_Prop_Status" ON "PropertyExpenses" ("PropertyId", "Status");

            CREATE TABLE IF NOT EXISTS "PayoutBatches" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "BatchReference" character varying(60) NOT NULL,
                "PayoutKind" character varying(40) NOT NULL,
                "TotalNetAmountKes" numeric(18,2) NOT NULL DEFAULT 0,
                "ItemCount" integer NOT NULL DEFAULT 0,
                "Status" character varying(30) NOT NULL,
                "ExecutedAtUtc" timestamp without time zone NOT NULL,
                "ExecutedBy" character varying(200) NOT NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_PayoutBatches_Ref" ON "PayoutBatches" ("BatchReference");

            CREATE TABLE IF NOT EXISTS "PayoutItems" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "PayoutBatchId" uuid NOT NULL REFERENCES "PayoutBatches" ("Id") ON DELETE CASCADE,
                "PropertyId" uuid NULL,
                "AccountId" uuid NULL,
                "CaretakerReferralId" uuid NULL,
                "ItemType" character varying(40) NOT NULL,
                "RecipientName" character varying(200) NOT NULL,
                "DestinationType" character varying(30) NOT NULL,
                "DestinationAccount" character varying(80) NOT NULL,
                "GrossAmountKes" numeric(18,2) NOT NULL,
                "FeesAndDeductionsKes" numeric(18,2) NOT NULL,
                "NetPayoutKes" numeric(18,2) NOT NULL,
                "Description" character varying(400) NOT NULL,
                "Status" character varying(30) NOT NULL,
                "ProviderRef" character varying(100) NULL,
                "HoldOrFailureReason" character varying(400) NULL,
                "ProcessedAtUtc" timestamp without time zone NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_PayoutItems_Prop_Status" ON "PayoutItems" ("PropertyId", "Status");

            CREATE TABLE IF NOT EXISTS "TenancyLeaseDocuments" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "TenancyId" uuid NOT NULL REFERENCES "Tenancies" ("Id") ON DELETE RESTRICT,
                "PropertyId" uuid NOT NULL,
                "Title" character varying(200) NOT NULL,
                "DocumentCategory" character varying(40) NOT NULL,
                "FileName" character varying(255) NOT NULL,
                "ContentType" character varying(120) NOT NULL,
                "FileSizeBytes" bigint NOT NULL,
                "FileDataUrl" text NOT NULL,
                "SignedByTenantAtUtc" timestamp without time zone NULL,
                "UploadedBy" character varying(200) NOT NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_TenancyLeaseDocs_TenancyId" ON "TenancyLeaseDocuments" ("TenancyId");

            CREATE TABLE IF NOT EXISTS "UserSecuritySettings" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "UserId" uuid NOT NULL REFERENCES "ApplicationUsers" ("Id") ON DELETE CASCADE,
                "Method" character varying(30) NOT NULL,
                "PinHash" character varying(300) NULL,
                "TotpSecretBase32" character varying(120) NULL,
                "PendingTotpSecretBase32" character varying(120) NULL,
                "IsEnabled" boolean NOT NULL DEFAULT FALSE,
                "IdleTimeoutMinutes" integer NOT NULL DEFAULT 15,
                "StepUpValidityMinutes" integer NOT NULL DEFAULT 10,
                "LargeRefundAlertThresholdKes" numeric(18,2) NOT NULL DEFAULT 50000,
                "LastStepUpVerifiedAtUtc" timestamp without time zone NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_UserSecuritySettings_UserId" ON "UserSecuritySettings" ("UserId");

            CREATE TABLE IF NOT EXISTS "UserSessionRecords" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "UserId" uuid NOT NULL REFERENCES "ApplicationUsers" ("Id") ON DELETE CASCADE,
                "TokenJti" character varying(80) NOT NULL,
                "DeviceFingerprint" character varying(200) NOT NULL,
                "IpAddress" character varying(64) NOT NULL,
                "IssuedAtUtc" timestamp without time zone NOT NULL,
                "LastSeenAtUtc" timestamp without time zone NOT NULL,
                "ExpiresAtUtc" timestamp without time zone NOT NULL,
                "IsRevoked" boolean NOT NULL DEFAULT FALSE,
                "RevokedAtUtc" timestamp without time zone NULL,
                "RevokedReason" character varying(200) NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_UserSessionRecords_Jti" ON "UserSessionRecords" ("TokenJti");
            CREATE INDEX IF NOT EXISTS "IX_UserSessions_User_Revoked" ON "UserSessionRecords" ("UserId", "IsRevoked");

            CREATE TABLE IF NOT EXISTS "SecurityAlertEvents" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "UserId" uuid NULL,
                "PropertyId" uuid NULL,
                "AlertType" character varying(50) NOT NULL,
                "Severity" character varying(20) NOT NULL,
                "Title" character varying(200) NOT NULL,
                "Message" character varying(1000) NOT NULL,
                "MetadataJson" text NULL,
                "SmsDispatched" boolean NOT NULL DEFAULT FALSE,
                "IsAcknowledged" boolean NOT NULL DEFAULT FALSE,
                "AcknowledgedAtUtc" timestamp without time zone NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_SecurityAlerts_User_Created" ON "SecurityAlertEvents" ("UserId", "CreatedAt");

            CREATE TABLE IF NOT EXISTS "UnitInspectionPhotos" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "TenancyId" uuid NOT NULL REFERENCES "Tenancies" ("Id") ON DELETE RESTRICT,
                "MoveOutNoticeId" uuid NULL,
                "PropertyId" uuid NOT NULL,
                "ApartmentId" uuid NOT NULL,
                "Stage" character varying(20) NOT NULL,
                "RoomOrArea" character varying(120) NOT NULL,
                "PhotoDataUrl" text NOT NULL,
                "ConditionRating" character varying(30) NOT NULL,
                "EstimatedRepairCostKes" numeric(18,2) NOT NULL DEFAULT 0,
                "Caption" character varying(300) NULL,
                "CapturedAtUtc" timestamp without time zone NOT NULL,
                "CapturedBy" character varying(200) NOT NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_UnitInspectionPhotos_Tenancy_Stage" ON "UnitInspectionPhotos" ("TenancyId", "Stage");
            """;

        await db.Database.ExecuteSqlRawAsync(ddl, ct);
    }

    public static async Task EnsurePhase3SchemaAsync(
        MajiLedgerDbContext db,
        CancellationToken ct = default)
    {
        if (!db.Database.IsNpgsql()) return;

        const string ddl = """
            ALTER TABLE "Accounts"
                ADD COLUMN IF NOT EXISTS "IsSuspendedForReview" boolean NOT NULL DEFAULT FALSE,
                ADD COLUMN IF NOT EXISTS "SuspensionReason" character varying(400) NULL,
                ADD COLUMN IF NOT EXISTS "SuspendedAtUtc" timestamp without time zone NULL;

            CREATE TABLE IF NOT EXISTS "MeterStockItems" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "SerialNumber" character varying(80) NOT NULL,
                "MeterNumber" character varying(80) NOT NULL,
                "Manufacturer" character varying(120) NULL,
                "Model" character varying(120) NULL,
                "SupplierBatch" character varying(80) NULL,
                "Status" character varying(30) NOT NULL,
                "WarrantyMonths" integer NOT NULL DEFAULT 24,
                "PurchasedAtUtc" timestamp without time zone NOT NULL,
                "WarrantyExpiresAtUtc" timestamp without time zone NULL,
                "AssignedInstallerUserId" uuid NULL,
                "AssignedInstallerName" character varying(200) NULL,
                "AssignedInstallJobId" uuid NULL,
                "AssignedAtUtc" timestamp without time zone NULL,
                "InstalledPropertyId" uuid NULL,
                "InstalledApartmentId" uuid NULL,
                "LinkedMeterId" uuid NULL,
                "InstalledAtUtc" timestamp without time zone NULL,
                "FaultReason" character varying(400) NULL,
                "FaultReportedAtUtc" timestamp without time zone NULL,
                "ReplacedBySerialNumber" character varying(80) NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_MeterStock_SerialNumber" ON "MeterStockItems" ("SerialNumber");
            CREATE INDEX IF NOT EXISTS "IX_MeterStock_Status_Installer" ON "MeterStockItems" ("Status", "AssignedInstallerUserId");

            CREATE TABLE IF NOT EXISTS "FieldInstallJobs" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "PropertyId" uuid NOT NULL REFERENCES "Properties" ("Id") ON DELETE RESTRICT,
                "SalesLeadId" uuid NULL,
                "AccountId" uuid NULL,
                "AssignedAgentUserId" uuid NOT NULL,
                "AssignedAgentName" character varying(200) NOT NULL,
                "ScheduledVisitUtc" timestamp without time zone NULL,
                "Status" character varying(30) NOT NULL,
                "PinConfirmed" boolean NOT NULL DEFAULT FALSE,
                "ConfirmedLatitude" double precision NULL,
                "ConfirmedLongitude" double precision NULL,
                "PinConfirmedAtUtc" timestamp without time zone NULL,
                "UnitCheckCompleted" boolean NOT NULL DEFAULT FALSE,
                "VerifiedUnitCount" integer NOT NULL DEFAULT 0,
                "DigitalAgreementSigned" boolean NOT NULL DEFAULT FALSE,
                "AgreementCommissionModel" character varying(20) NOT NULL,
                "AgreementCommissionRateValue" numeric(18,2) NOT NULL DEFAULT 10,
                "AgreementSignerName" character varying(200) NULL,
                "AgreementReference" character varying(80) NULL,
                "AgreementSignedAtUtc" timestamp without time zone NULL,
                "ProofOfRightUploaded" boolean NOT NULL DEFAULT FALSE,
                "ProofVaultDocumentId" uuid NULL,
                "ProofDocumentTitle" character varying(250) NULL,
                "GeotaggedPhotosJson" text NOT NULL,
                "MetersInstalledCount" integer NOT NULL DEFAULT 0,
                "CompletedAtUtc" timestamp without time zone NULL,
                "CompletionNotes" character varying(1000) NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_FieldInstallJobs_Prop_Status" ON "FieldInstallJobs" ("PropertyId", "Status");

            CREATE TABLE IF NOT EXISTS "EncryptedVerificationDocuments" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "AccountId" uuid NOT NULL,
                "PropertyId" uuid NULL,
                "PersonId" uuid NULL,
                "DocumentType" character varying(40) NOT NULL,
                "Title" character varying(200) NOT NULL,
                "FileName" character varying(255) NOT NULL,
                "ContentType" character varying(120) NOT NULL,
                "CiphertextBase64" text NOT NULL,
                "NonceBase64" character varying(64) NOT NULL,
                "AuthTagBase64" character varying(64) NOT NULL,
                "IsEncrypted" boolean NOT NULL DEFAULT TRUE,
                "RetentionDays" integer NOT NULL DEFAULT 2555,
                "RetainUntilUtc" timestamp without time zone NOT NULL,
                "PurgedAtUtc" timestamp without time zone NULL,
                "PurgedBy" character varying(200) NULL,
                "LastAccessedBy" character varying(200) NULL,
                "LastAccessedAtUtc" timestamp without time zone NULL,
                "AccessCount" integer NOT NULL DEFAULT 0,
                "UploadedBy" character varying(200) NOT NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_EncVaultDocs_Account_Prop" ON "EncryptedVerificationDocuments" ("AccountId", "PropertyId");
            CREATE INDEX IF NOT EXISTS "IX_EncVaultDocs_RetainUntil" ON "EncryptedVerificationDocuments" ("RetainUntilUtc");

            CREATE TABLE IF NOT EXISTS "PropertyVerificationStates" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "PropertyId" uuid NOT NULL REFERENCES "Properties" ("Id") ON DELETE RESTRICT,
                "AccountId" uuid NULL,
                "VerificationLevel" integer NOT NULL DEFAULT 1,
                "IdCheckPassed" boolean NOT NULL DEFAULT FALSE,
                "IdDocumentType" character varying(30) NULL,
                "IdNumberMasked" character varying(30) NULL,
                "IdNumberSha256" character varying(100) NULL,
                "VerifiedLegalName" character varying(200) NULL,
                "IdProviderName" character varying(80) NULL,
                "IdProviderReference" character varying(80) NULL,
                "IdCheckedAtUtc" timestamp without time zone NULL,
                "ProofOfRightSubmitted" boolean NOT NULL DEFAULT FALSE,
                "ProofOfRightApproved" boolean NOT NULL DEFAULT FALSE,
                "ProofVaultDocumentId" uuid NULL,
                "ProofApprovedBy" character varying(200) NULL,
                "ProofApprovedAtUtc" timestamp without time zone NULL,
                "PayoutNameMatched" boolean NOT NULL DEFAULT FALSE,
                "PayoutAccountNameSnapshot" character varying(200) NULL,
                "PayoutNameMatchScorePercent" integer NOT NULL DEFAULT 0,
                "VacancyPhotoWindowDays" integer NOT NULL DEFAULT 14,
                "LatestVacancyPhotoAtUtc" timestamp without time zone NULL,
                "VacancyPhotoCount" integer NOT NULL DEFAULT 0,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_PropVerification_PropertyId" ON "PropertyVerificationStates" ("PropertyId");
            CREATE INDEX IF NOT EXISTS "IX_PropVerification_IdHash" ON "PropertyVerificationStates" ("IdNumberSha256");

            CREATE TABLE IF NOT EXISTS "FraudFlagRecords" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "AccountId" uuid NULL,
                "PropertyId" uuid NULL,
                "RuleCode" character varying(80) NOT NULL,
                "Severity" character varying(20) NOT NULL,
                "Status" character varying(30) NOT NULL,
                "Description" character varying(600) NOT NULL,
                "EvidenceJson" text NULL,
                "AccountPausedForReview" boolean NOT NULL DEFAULT FALSE,
                "ReviewedBy" character varying(200) NULL,
                "ReviewedAtUtc" timestamp without time zone NULL,
                "ReviewNotes" character varying(500) NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_FraudFlags_Status_Account" ON "FraudFlagRecords" ("Status", "AccountId");

            CREATE TABLE IF NOT EXISTS "MooveinnListerProfiles" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "PhoneE164" character varying(32) NOT NULL,
                "FullName" character varying(200) NOT NULL,
                "Email" character varying(200) NULL,
                "PasswordHash" character varying(400) NOT NULL,
                "LinkedPersonId" uuid NULL,
                "LinkedAccountId" uuid NULL,
                "IdCheckPassed" boolean NOT NULL DEFAULT FALSE,
                "IdDocumentType" character varying(30) NULL,
                "IdNumberMasked" character varying(30) NULL,
                "IdNumberSha256" character varying(100) NULL,
                "VerifiedLegalName" character varying(200) NULL,
                "IdProviderReference" character varying(80) NULL,
                "PinLatitude" double precision NULL,
                "PinLongitude" double precision NULL,
                "PinConfirmedAtUtc" timestamp without time zone NULL,
                "FirstListingApproved" boolean NOT NULL DEFAULT FALSE,
                "IsSuspendedForReview" boolean NOT NULL DEFAULT FALSE,
                "SuspensionReason" character varying(400) NULL,
                "ReportCount" integer NOT NULL DEFAULT 0,
                "InvitedToMajiLedgerAtUtc" timestamp without time zone NULL,
                "InvitedBy" character varying(200) NULL,
                "LastLoginAtUtc" timestamp without time zone NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "UIX_MooveinnListers_PhoneE164" ON "MooveinnListerProfiles" ("PhoneE164");
            CREATE INDEX IF NOT EXISTS "IX_MooveinnListers_PersonId" ON "MooveinnListerProfiles" ("LinkedPersonId");

            CREATE TABLE IF NOT EXISTS "MooveinnListings" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "Source" character varying(30) NOT NULL,
                "Status" character varying(30) NOT NULL,
                "PropertyId" uuid NULL REFERENCES "Properties" ("Id") ON DELETE NO ACTION,
                "ApartmentId" uuid NULL REFERENCES "Apartments" ("Id") ON DELETE NO ACTION,
                "StandaloneListerId" uuid NULL REFERENCES "MooveinnListerProfiles" ("Id") ON DELETE NO ACTION,
                "ContactPhoneE164" character varying(32) NOT NULL,
                "ContactName" character varying(200) NOT NULL,
                "Title" character varying(250) NOT NULL,
                "Description" character varying(2000) NULL,
                "County" character varying(100) NOT NULL,
                "Town" character varying(120) NOT NULL,
                "EstateOrArea" character varying(180) NOT NULL,
                "UnitNumberLabel" character varying(60) NULL,
                "Bedrooms" integer NOT NULL DEFAULT 1,
                "MonthlyRentKes" numeric(18,2) NOT NULL DEFAULT 0,
                "DepositKes" numeric(18,2) NOT NULL DEFAULT 0,
                "WaterBillingSummary" character varying(200) NOT NULL,
                "PinLatitude" double precision NULL,
                "PinLongitude" double precision NULL,
                "VerificationLevel" integer NOT NULL DEFAULT 0,
                "VerificationBadge" character varying(120) NOT NULL,
                "HasDatedVacancyPhotos" boolean NOT NULL DEFAULT FALSE,
                "VacancyPhotoTakenAtUtc" timestamp without time zone NULL,
                "PhotosJson" text NOT NULL,
                "SuggestedByName" character varying(200) NULL,
                "SuggestedByPhoneE164" character varying(32) NULL,
                "ApprovedBy" character varying(200) NULL,
                "ApprovedAtUtc" timestamp without time zone NULL,
                "PublishedAtUtc" timestamp without time zone NULL,
                "ExpiresAtUtc" timestamp without time zone NULL,
                "ClosedAtUtc" timestamp without time zone NULL,
                "ClosedReason" character varying(300) NULL,
                "ReportCount" integer NOT NULL DEFAULT 0,
                "ReportsJson" text NOT NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_MooveinnListings_Status_County_Expiry" ON "MooveinnListings" ("Status", "County", "ExpiresAtUtc");
            CREATE INDEX IF NOT EXISTS "IX_MooveinnListings_ApartmentId" ON "MooveinnListings" ("ApartmentId");
            CREATE INDEX IF NOT EXISTS "IX_MooveinnListings_Phone" ON "MooveinnListings" ("ContactPhoneE164");

            CREATE TABLE IF NOT EXISTS "MooveinnEnquiries" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "ListingId" uuid NOT NULL REFERENCES "MooveinnListings" ("Id") ON DELETE CASCADE,
                "PropertyId" uuid NULL,
                "ApartmentId" uuid NULL,
                "StandaloneListerId" uuid NULL,
                "ProspectName" character varying(200) NOT NULL,
                "ProspectPhoneE164" character varying(32) NOT NULL,
                "PreferredMoveInDateUtc" timestamp without time zone NULL,
                "Message" character varying(1500) NOT NULL,
                "Status" character varying(30) NOT NULL,
                "InternalNotes" character varying(800) NULL,
                "RespondedAtUtc" timestamp without time zone NULL,
                "RespondedBy" character varying(200) NULL,
                "CreatedAt" timestamp without time zone NOT NULL,
                "UpdatedAt" timestamp without time zone NULL,
                "CreatedBy" character varying(200) NULL,
                "UpdatedBy" character varying(200) NULL,
                "IsDeleted" boolean NOT NULL DEFAULT FALSE,
                "DeletedAt" timestamp without time zone NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_MooveinnEnquiries_Listing_Status" ON "MooveinnEnquiries" ("ListingId", "Status");
            CREATE INDEX IF NOT EXISTS "IX_MooveinnEnquiries_PropertyId" ON "MooveinnEnquiries" ("PropertyId");

            -- Allow WaterTransactions for direct / unassigned meters and backfill any prior confirmed M-Pesa payments missing a ledger row
            ALTER TABLE "WaterTransactions"
                ALTER COLUMN "PropertyId" DROP NOT NULL,
                ALTER COLUMN "UnitId" DROP NOT NULL;

            INSERT INTO "WaterTransactions" (
                "Id",
                "TransactionReference",
                "PropertyId",
                "UnitId",
                "WaterMeterId",
                "TenantId",
                "Amount",
                "UnitsPurchased",
                "UnitPrice",
                "PaymentMethod",
                "ExternalTransactionReference",
                "PhoneNumber",
                "TransactionDate",
                "PaymentStatus",
                "TokenStatus",
                "TokenValue",
                "FailureReason",
                "Notes",
                "CreatedAt",
                "UpdatedAt"
            )
            SELECT
                md5('backfill-wtx-' || p."Id"::text)::uuid,
                'WTX-' || to_char(p."PaidAt", 'YYYYMM') || '-' || UPPER(SUBSTRING(REPLACE(p."Id"::text, '-', ''), 1, 8)),
                a."PropertyId",
                m."CurrentApartmentId",
                m."Id",
                (
                    SELECT tn."TenantId"
                    FROM "Tenancies" tn
                    WHERE tn."ApartmentId" = m."CurrentApartmentId"
                      AND tn."Status" = 'Active'
                    LIMIT 1
                ),
                p."AmountConfirmed",
                COALESCE(wp."UnitsCalculated", 0),
                CASE
                    WHEN COALESCE(wp."UnitsCalculated", 0) > 0 THEN ROUND(p."AmountConfirmed" / wp."UnitsCalculated", 2)
                    ELSE p."AmountConfirmed"
                END,
                CASE
                    WHEN pa."Channel" = 'AirtelPaybill' THEN 'AirtelMoney'
                    ELSE 'Mpesa'
                END,
                p."ProviderRef",
                pa."CustomerPhone",
                p."PaidAt",
                'Confirmed',
                CASE
                    WHEN wt."Id" IS NOT NULL AND wt."Status" = 'Delivered' THEN 'Delivered'
                    WHEN wt."Id" IS NOT NULL AND wt."Status" = 'Issued' THEN 'Generated'
                    WHEN wp."Status" = 'TokenFailed' THEN 'Failed'
                    ELSE 'Pending'
                END,
                wt."StsToken",
                NULL,
                'Backfilled from confirmed payment',
                p."PaidAt",
                NULL
            FROM "Payments" p
            INNER JOIN "PaymentAttempts" pa ON pa."Id" = p."PaymentAttemptId"
            INNER JOIN "Meters" m ON m."Id" = pa."MeterId"
            LEFT JOIN "WaterPurchases" wp ON wp."PaymentId" = p."Id"
            LEFT JOIN "WaterTokens" wt ON wt."WaterPurchaseId" = wp."Id"
            LEFT JOIN "Apartments" a ON a."Id" = m."CurrentApartmentId"
            WHERE NOT EXISTS (
                SELECT 1
                FROM "WaterTransactions" w
                WHERE w."ExternalTransactionReference" = p."ProviderRef"
            )
            ON CONFLICT DO NOTHING;

            -- Phase 4: Manager contract commission model, manager payout profile, and repair cost routing
            ALTER TABLE "ManagementContracts"
                ADD COLUMN IF NOT EXISTS "CommissionModel" character varying(24) NOT NULL DEFAULT 'Percentage',
                ADD COLUMN IF NOT EXISTS "FixedCommissionAmountKes" numeric(18,2) NOT NULL DEFAULT 0;

            ALTER TABLE "Accounts"
                ADD COLUMN IF NOT EXISTS "ManagerPayoutMethod" character varying(24) NOT NULL DEFAULT 'Bank',
                ADD COLUMN IF NOT EXISTS "ManagerPayoutBankName" character varying(120) NULL,
                ADD COLUMN IF NOT EXISTS "ManagerPayoutAccountNumber" character varying(80) NULL,
                ADD COLUMN IF NOT EXISTS "ManagerPayoutAccountReference" character varying(80) NULL,
                ADD COLUMN IF NOT EXISTS "ManagerPayoutAccountName" character varying(200) NULL,
                ADD COLUMN IF NOT EXISTS "ManagerPayoutSchedule" character varying(24) NOT NULL DEFAULT 'Monthly',
                ADD COLUMN IF NOT EXISTS "ManagerPayoutDayOfMonth" integer NOT NULL DEFAULT 5,
                ADD COLUMN IF NOT EXISTS "ManagerPayoutUpdatedAtUtc" timestamp without time zone NULL,
                ADD COLUMN IF NOT EXISTS "ManagerPayoutHoldUntilUtc" timestamp without time zone NULL;

            ALTER TABLE "MaintenanceRequests"
                ADD COLUMN IF NOT EXISTS "CostTreatment" character varying(30) NULL,
                ADD COLUMN IF NOT EXISTS "LinkedExpenseId" uuid NULL;
            """;

        await db.Database.ExecuteSqlRawAsync(ddl, ct);
    }
}
