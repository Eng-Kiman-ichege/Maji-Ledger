using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MajiLedger.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase3InstallVerificationMooveinn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsSuspendedForReview",
                table: "Accounts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "SuspendedAtUtc",
                table: "Accounts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SuspensionReason",
                table: "Accounts",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EncryptedVerificationDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DocumentType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    CiphertextBase64 = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NonceBase64 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    AuthTagBase64 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    IsEncrypted = table.Column<bool>(type: "bit", nullable: false),
                    RetentionDays = table.Column<int>(type: "int", nullable: false),
                    RetainUntilUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PurgedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PurgedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LastAccessedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LastAccessedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AccessCount = table.Column<int>(type: "int", nullable: false),
                    UploadedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EncryptedVerificationDocuments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FieldInstallJobs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SalesLeadId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssignedAgentUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedAgentName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ScheduledVisitUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PinConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    ConfirmedLatitude = table.Column<double>(type: "float", nullable: true),
                    ConfirmedLongitude = table.Column<double>(type: "float", nullable: true),
                    PinConfirmedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UnitCheckCompleted = table.Column<bool>(type: "bit", nullable: false),
                    VerifiedUnitCount = table.Column<int>(type: "int", nullable: false),
                    DigitalAgreementSigned = table.Column<bool>(type: "bit", nullable: false),
                    AgreementCommissionModel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AgreementCommissionRateValue = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    AgreementSignerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    AgreementReference = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    AgreementSignedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ProofOfRightUploaded = table.Column<bool>(type: "bit", nullable: false),
                    ProofVaultDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProofDocumentTitle = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    GeotaggedPhotosJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    MetersInstalledCount = table.Column<int>(type: "int", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletionNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FieldInstallJobs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FieldInstallJobs_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FraudFlagRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RuleCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Severity = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: false),
                    EvidenceJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AccountPausedForReview = table.Column<bool>(type: "bit", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReviewNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FraudFlagRecords", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MeterStockItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    SerialNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    MeterNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Manufacturer = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Model = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    SupplierBatch = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    WarrantyMonths = table.Column<int>(type: "int", nullable: false),
                    PurchasedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    WarrantyExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AssignedInstallerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssignedInstallerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    AssignedInstallJobId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssignedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    InstalledPropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InstalledApartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LinkedMeterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InstalledAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FaultReason = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    FaultReportedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReplacedBySerialNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MeterStockItems", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MooveinnListerProfiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    PhoneE164 = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    PasswordHash = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    LinkedPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LinkedAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IdCheckPassed = table.Column<bool>(type: "bit", nullable: false),
                    IdDocumentType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    IdNumberMasked = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    IdNumberSha256 = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    VerifiedLegalName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IdProviderReference = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    PinLatitude = table.Column<double>(type: "float", nullable: true),
                    PinLongitude = table.Column<double>(type: "float", nullable: true),
                    PinConfirmedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FirstListingApproved = table.Column<bool>(type: "bit", nullable: false),
                    IsSuspendedForReview = table.Column<bool>(type: "bit", nullable: false),
                    SuspensionReason = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    ReportCount = table.Column<int>(type: "int", nullable: false),
                    InvitedToMajiLedgerAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    InvitedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LastLoginAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MooveinnListerProfiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PropertyVerificationStates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VerificationLevel = table.Column<int>(type: "int", nullable: false),
                    IdCheckPassed = table.Column<bool>(type: "bit", nullable: false),
                    IdDocumentType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    IdNumberMasked = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    IdNumberSha256 = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    VerifiedLegalName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IdProviderName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    IdProviderReference = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    IdCheckedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ProofOfRightSubmitted = table.Column<bool>(type: "bit", nullable: false),
                    ProofOfRightApproved = table.Column<bool>(type: "bit", nullable: false),
                    ProofVaultDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProofApprovedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ProofApprovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PayoutNameMatched = table.Column<bool>(type: "bit", nullable: false),
                    PayoutAccountNameSnapshot = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    PayoutNameMatchScorePercent = table.Column<int>(type: "int", nullable: false),
                    VacancyPhotoWindowDays = table.Column<int>(type: "int", nullable: false),
                    LatestVacancyPhotoAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VacancyPhotoCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropertyVerificationStates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PropertyVerificationStates_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MooveinnListings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    Source = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StandaloneListerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ContactPhoneE164 = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ContactName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    County = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Town = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    EstateOrArea = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    UnitNumberLabel = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    Bedrooms = table.Column<int>(type: "int", nullable: false),
                    MonthlyRentKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    DepositKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    WaterBillingSummary = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PinLatitude = table.Column<double>(type: "float", nullable: true),
                    PinLongitude = table.Column<double>(type: "float", nullable: true),
                    VerificationLevel = table.Column<int>(type: "int", nullable: false),
                    VerificationBadge = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    HasDatedVacancyPhotos = table.Column<bool>(type: "bit", nullable: false),
                    VacancyPhotoTakenAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PhotosJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SuggestedByName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SuggestedByPhoneE164 = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    ApprovedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PublishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ClosedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ClosedReason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ReportCount = table.Column<int>(type: "int", nullable: false),
                    ReportsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MooveinnListings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MooveinnListings_Apartments_ApartmentId",
                        column: x => x.ApartmentId,
                        principalTable: "Apartments",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MooveinnListings_MooveinnListerProfiles_StandaloneListerId",
                        column: x => x.StandaloneListerId,
                        principalTable: "MooveinnListerProfiles",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MooveinnListings_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MooveinnEnquiries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    ListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StandaloneListerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProspectName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ProspectPhoneE164 = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    PreferredMoveInDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Message = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    InternalNotes = table.Column<string>(type: "nvarchar(800)", maxLength: 800, nullable: true),
                    RespondedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RespondedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MooveinnEnquiries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MooveinnEnquiries_MooveinnListings_ListingId",
                        column: x => x.ListingId,
                        principalTable: "MooveinnListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EncVaultDocs_Account_Prop",
                table: "EncryptedVerificationDocuments",
                columns: new[] { "AccountId", "PropertyId" });

            migrationBuilder.CreateIndex(
                name: "IX_EncVaultDocs_RetainUntil",
                table: "EncryptedVerificationDocuments",
                column: "RetainUntilUtc");

            migrationBuilder.CreateIndex(
                name: "IX_FieldInstallJobs_Prop_Status",
                table: "FieldInstallJobs",
                columns: new[] { "PropertyId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_FraudFlags_Status_Account",
                table: "FraudFlagRecords",
                columns: new[] { "Status", "AccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_MeterStock_Status_Installer",
                table: "MeterStockItems",
                columns: new[] { "Status", "AssignedInstallerUserId" });

            migrationBuilder.CreateIndex(
                name: "UIX_MeterStock_SerialNumber",
                table: "MeterStockItems",
                column: "SerialNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MooveinnEnquiries_Listing_Status",
                table: "MooveinnEnquiries",
                columns: new[] { "ListingId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_MooveinnEnquiries_PropertyId",
                table: "MooveinnEnquiries",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_MooveinnListers_PersonId",
                table: "MooveinnListerProfiles",
                column: "LinkedPersonId");

            migrationBuilder.CreateIndex(
                name: "UIX_MooveinnListers_PhoneE164",
                table: "MooveinnListerProfiles",
                column: "PhoneE164",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MooveinnListings_ApartmentId",
                table: "MooveinnListings",
                column: "ApartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_MooveinnListings_Phone",
                table: "MooveinnListings",
                column: "ContactPhoneE164");

            migrationBuilder.CreateIndex(
                name: "IX_MooveinnListings_PropertyId",
                table: "MooveinnListings",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_MooveinnListings_StandaloneListerId",
                table: "MooveinnListings",
                column: "StandaloneListerId");

            migrationBuilder.CreateIndex(
                name: "IX_MooveinnListings_Status_County_Expiry",
                table: "MooveinnListings",
                columns: new[] { "Status", "County", "ExpiresAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PropVerification_IdHash",
                table: "PropertyVerificationStates",
                column: "IdNumberSha256");

            migrationBuilder.CreateIndex(
                name: "UIX_PropVerification_PropertyId",
                table: "PropertyVerificationStates",
                column: "PropertyId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EncryptedVerificationDocuments");

            migrationBuilder.DropTable(
                name: "FieldInstallJobs");

            migrationBuilder.DropTable(
                name: "FraudFlagRecords");

            migrationBuilder.DropTable(
                name: "MeterStockItems");

            migrationBuilder.DropTable(
                name: "MooveinnEnquiries");

            migrationBuilder.DropTable(
                name: "PropertyVerificationStates");

            migrationBuilder.DropTable(
                name: "MooveinnListings");

            migrationBuilder.DropTable(
                name: "MooveinnListerProfiles");

            migrationBuilder.DropColumn(
                name: "IsSuspendedForReview",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "SuspendedAtUtc",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "SuspensionReason",
                table: "Accounts");
        }
    }
}
