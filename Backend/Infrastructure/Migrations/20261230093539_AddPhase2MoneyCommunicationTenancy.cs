using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MajiLedger.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase2MoneyCommunicationTenancy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ActiveSenderId",
                table: "Accounts",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "SpaceKc");

            migrationBuilder.CreateTable(
                name: "ManagementContracts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ContractType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CommissionPercent = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    RemittanceDayOfMonth = table.Column<int>(type: "int", nullable: false),
                    ExpenseApprovalLimitKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ContractFileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    ContractFileDataUrl = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManagementContracts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ManagementContracts_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MoveOutNotices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenancyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PrimarySource = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SourcesHistory = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    NoticeGivenAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RequestedMoveOutDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RequiredNoticeDays = table.Column<int>(type: "int", nullable: false),
                    NoticePeriodMet = table.Column<bool>(type: "bit", nullable: false),
                    ShortNoticePenaltyKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DepositHeldKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    RentArrearsAndProratedKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    WaterArrearsAndFinalKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    InspectionDeductionsKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    DeductionBreakdownJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RefundAmountKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    DepositDecisionStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SettlementProposedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantDecisionAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DisputeReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RefundMpesaPhone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    RefundMpesaReceipt = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    RefundDispatchedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SettledBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LoggedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MoveOutNotices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MoveOutNotices_Apartments_ApartmentId",
                        column: x => x.ApartmentId,
                        principalTable: "Apartments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MoveOutNotices_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MoveOutNotices_Tenancies_TenancyId",
                        column: x => x.TenancyId,
                        principalTable: "Tenancies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MoveOutNotices_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MpesaStatementImportItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProviderReceipt = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    PaidAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AmountKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    AccountReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PayerPhone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    PayerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    MatchStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    MatchedApartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MatchedUnitLabel = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    MatchedTenancyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MatchedRentPaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UploadedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MpesaStatementImportItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MpesaStatementImportItems_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OwnerRemittanceStatements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContractId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StatementReference = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    BillingPeriod = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    GrossRentCollectedKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    GrossWaterCollectedKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    SpaceKcWaterCommissionKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    LandlordWaterNetShareKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ManagementCommissionPercent = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ManagementCommissionKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ApprovedExpensesKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    NetRemittanceDueKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PaymentReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PaymentNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PaidAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PaidBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    GeneratedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OwnerRemittanceStatements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OwnerRemittanceStatements_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PayoutBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    BatchReference = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    PayoutKind = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    TotalNetAmountKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ItemCount = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ExecutedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExecutedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayoutBatches", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PropertyExpenses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MaintenanceRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Category = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    AmountKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ExpenseDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReceiptFileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    ReceiptDataUrl = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SubmittedByUserId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SubmittedByName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SubmittedByRole = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RemittanceStatementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropertyExpenses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PropertyExpenses_Apartments_ApartmentId",
                        column: x => x.ApartmentId,
                        principalTable: "Apartments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PropertyExpenses_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PropertyPaymentSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RentCollectionOption = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    IsConfigured = table.Column<bool>(type: "bit", nullable: false),
                    OwnShortCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    OwnShortCodeIsTill = table.Column<bool>(type: "bit", nullable: false),
                    OwnAccountReferencePrefix = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    SpaceKcPaybillNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    UseUnitLabelAsDefaultAccountNumber = table.Column<bool>(type: "bit", nullable: false),
                    PayoutSchedule = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PayoutDayOfMonth = table.Column<int>(type: "int", nullable: false),
                    PayoutDestinationType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PayoutDestinationAccount = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    PayoutDestinationName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    PayoutDetailsLastChangedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PayoutHoldUntilUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    WaterCommissionModel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    WaterCommissionRateValue = table.Column<decimal>(type: "decimal(18,2)", nullable: false, defaultValue: 10m),
                    MeterAgreementReference = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropertyPaymentSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PropertyPaymentSettings_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SecurityAlertEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AlertType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Severity = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SmsDispatched = table.Column<bool>(type: "bit", nullable: false),
                    IsAcknowledged = table.Column<bool>(type: "bit", nullable: false),
                    AcknowledgedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecurityAlertEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SenderIdApplications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedSenderId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    OrganizationName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PurposeSummary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CertificateFileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    CertificateContentType = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    CertificateDataUrlOrBase64 = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RegistrationFeeKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false, defaultValue: 5000m),
                    FeeCheckoutRequestId = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    FeeMpesaReceipt = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FeePaidAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SubmittedToCarrierAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReviewedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SenderIdApplications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SenderIdApplications_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenancyLeaseDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenancyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DocumentCategory = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    FileDataUrl = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SignedByTenantAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_TenancyLeaseDocuments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenancyLeaseDocuments_Tenancies_TenancyId",
                        column: x => x.TenancyId,
                        principalTable: "Tenancies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UnitInspectionPhotos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenancyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MoveOutNoticeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Stage = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RoomOrArea = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    PhotoDataUrl = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConditionRating = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    EstimatedRepairCostKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Caption = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    CapturedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CapturedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitInspectionPhotos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UnitInspectionPhotos_Tenancies_TenancyId",
                        column: x => x.TenancyId,
                        principalTable: "Tenancies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserSecuritySettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Method = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PinHash = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    TotpSecretBase32 = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    PendingTotpSecretBase32 = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IdleTimeoutMinutes = table.Column<int>(type: "int", nullable: false),
                    StepUpValidityMinutes = table.Column<int>(type: "int", nullable: false),
                    LargeRefundAlertThresholdKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    LastStepUpVerifiedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSecuritySettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserSecuritySettings_ApplicationUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "ApplicationUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserSessionRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TokenJti = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    DeviceFingerprint = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IpAddress = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    IssuedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastSeenAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsRevoked = table.Column<bool>(type: "bit", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedReason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSessionRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserSessionRecords_ApplicationUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "ApplicationUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WaterCommissionEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WaterPurchaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WaterTransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UnitNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ProviderRef = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    GrossAmountKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CommissionModel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CommissionRateValue = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    SpaceKcCommissionKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    LandlordNetShareKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    MeterAgreementReference = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    SettlementStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PayoutItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WaterCommissionEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WaterCommissionEntries_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PayoutItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    PayoutBatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CaretakerReferralId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ItemType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    RecipientName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DestinationType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    DestinationAccount = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    GrossAmountKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    FeesAndDeductionsKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    NetPayoutKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ProviderRef = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    HoldOrFailureReason = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    ProcessedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayoutItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PayoutItems_PayoutBatches_PayoutBatchId",
                        column: x => x.PayoutBatchId,
                        principalTable: "PayoutBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "UIX_ManagementContracts_PropertyId",
                table: "ManagementContracts",
                column: "PropertyId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MoveOutNotices_ApartmentId",
                table: "MoveOutNotices",
                column: "ApartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_MoveOutNotices_Prop_Status",
                table: "MoveOutNotices",
                columns: new[] { "PropertyId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_MoveOutNotices_TenantId",
                table: "MoveOutNotices",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "UIX_MoveOutNotices_TenancyId",
                table: "MoveOutNotices",
                column: "TenancyId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MpesaStmt_Prop_Receipt",
                table: "MpesaStatementImportItems",
                columns: new[] { "PropertyId", "ProviderReceipt" });

            migrationBuilder.CreateIndex(
                name: "UIX_Remittance_Prop_Period",
                table: "OwnerRemittanceStatements",
                columns: new[] { "PropertyId", "BillingPeriod" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UIX_PayoutBatches_Ref",
                table: "PayoutBatches",
                column: "BatchReference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PayoutItems_PayoutBatchId",
                table: "PayoutItems",
                column: "PayoutBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_PayoutItems_Prop_Status",
                table: "PayoutItems",
                columns: new[] { "PropertyId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PropertyExpenses_ApartmentId",
                table: "PropertyExpenses",
                column: "ApartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_PropertyExpenses_Prop_Status",
                table: "PropertyExpenses",
                columns: new[] { "PropertyId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UIX_PropertyPaymentSettings_PropertyId",
                table: "PropertyPaymentSettings",
                column: "PropertyId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SecurityAlerts_User_Created",
                table: "SecurityAlertEvents",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SenderIdApp_Account_Status",
                table: "SenderIdApplications",
                columns: new[] { "AccountId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_TenancyLeaseDocs_TenancyId",
                table: "TenancyLeaseDocuments",
                column: "TenancyId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitInspectionPhotos_Tenancy_Stage",
                table: "UnitInspectionPhotos",
                columns: new[] { "TenancyId", "Stage" });

            migrationBuilder.CreateIndex(
                name: "UIX_UserSecuritySettings_UserId",
                table: "UserSecuritySettings",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserSessions_User_Revoked",
                table: "UserSessionRecords",
                columns: new[] { "UserId", "IsRevoked" });

            migrationBuilder.CreateIndex(
                name: "UIX_UserSessionRecords_Jti",
                table: "UserSessionRecords",
                column: "TokenJti",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WaterCommission_Prop_Occurred",
                table: "WaterCommissionEntries",
                columns: new[] { "PropertyId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UIX_WaterCommission_WaterPurchaseId",
                table: "WaterCommissionEntries",
                column: "WaterPurchaseId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ManagementContracts");

            migrationBuilder.DropTable(
                name: "MoveOutNotices");

            migrationBuilder.DropTable(
                name: "MpesaStatementImportItems");

            migrationBuilder.DropTable(
                name: "OwnerRemittanceStatements");

            migrationBuilder.DropTable(
                name: "PayoutItems");

            migrationBuilder.DropTable(
                name: "PropertyExpenses");

            migrationBuilder.DropTable(
                name: "PropertyPaymentSettings");

            migrationBuilder.DropTable(
                name: "SecurityAlertEvents");

            migrationBuilder.DropTable(
                name: "SenderIdApplications");

            migrationBuilder.DropTable(
                name: "TenancyLeaseDocuments");

            migrationBuilder.DropTable(
                name: "UnitInspectionPhotos");

            migrationBuilder.DropTable(
                name: "UserSecuritySettings");

            migrationBuilder.DropTable(
                name: "UserSessionRecords");

            migrationBuilder.DropTable(
                name: "WaterCommissionEntries");

            migrationBuilder.DropTable(
                name: "PayoutBatches");

            migrationBuilder.DropColumn(
                name: "ActiveSenderId",
                table: "Accounts");
        }
    }
}
