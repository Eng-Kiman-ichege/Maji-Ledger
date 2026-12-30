using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MajiLedger.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase1Foundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AccountId",
                table: "Properties",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ChecklistFirstInvoicesSent",
                table: "Properties",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ChecklistPropertyConfirmed",
                table: "Properties",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ChecklistTeamInvited",
                table: "Properties",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ChecklistTenantsAdded",
                table: "Properties",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ChecklistUnitsAdded",
                table: "Properties",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "CurrentWaterBilling",
                table: "Properties",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DuplicateFlagReason",
                table: "Properties",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDuplicateFlagged",
                table: "Properties",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "Properties",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "Properties",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SetupStatus",
                table: "Properties",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "SettingUp");

            migrationBuilder.AddColumn<int>(
                name: "VerificationLevel",
                table: "Properties",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "WaterSource",
                table: "Properties",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ConsentAcceptedAtUtc",
                table: "OnboardingSubmissions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConsentPolicyVersion",
                table: "OnboardingSubmissions",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConsentWording",
                table: "OnboardingSubmissions",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedAccountId",
                table: "OnboardingSubmissions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedPersonId",
                table: "OnboardingSubmissions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedSalesLeadId",
                table: "OnboardingSubmissions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDuplicatePropertyFlagged",
                table: "OnboardingSubmissions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<string>(
                name: "Role",
                table: "ApplicationUsers",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);

            migrationBuilder.AddColumn<string>(
                name: "AppleSubjectId",
                table: "ApplicationUsers",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GoogleSubjectId",
                table: "ApplicationUsers",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PersonId",
                table: "ApplicationUsers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PhoneConfirmed",
                table: "ApplicationUsers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "PhoneConfirmedAtUtc",
                table: "ApplicationUsers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "UnitNumber",
                table: "Apartments",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);

            migrationBuilder.AlterColumn<string>(
                name: "Floor",
                table: "Apartments",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(10)",
                oldMaxLength: 10,
                oldNullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ArchivedAtUtc",
                table: "Apartments",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArchivedBy",
                table: "Apartments",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AssignedMeterNumberPreview",
                table: "Apartments",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DepositAmount",
                table: "Apartments",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "Apartments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "OpeningArrears",
                table: "Apartments",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "UnitCategory",
                table: "Apartments",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ApprovalRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RightsArea = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ActionType = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SummaryText = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PayloadJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    RequestedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestedByName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ReviewedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedByName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_ApprovalRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApprovalRequests_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CaretakerReferrals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    SubmissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaretakerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaretakerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LandlordName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    LandlordPhoneE164 = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    InviteToken = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    InviteSmsSent = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    RewardAmountKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false, defaultValue: 0m),
                    AcceptedByOwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AcceptedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AcceptedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaretakerReferrals", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ManualMeterReadings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenancyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PreviousReading = table.Column<decimal>(type: "decimal(18,3)", nullable: false),
                    CurrentReading = table.Column<decimal>(type: "decimal(18,3)", nullable: false),
                    ConsumptionCubicMeters = table.Column<decimal>(type: "decimal(18,3)", nullable: false),
                    RatePerCubicMeterKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CalculatedCostKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ReadingTakenAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EntryMethod = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    PhotoDataUrl = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PhotoCapturedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RecordedByUserId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RecordedByName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    LinkedRentChargeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SmsBillSent = table.Column<bool>(type: "bit", nullable: false),
                    SmsBillSentAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManualMeterReadings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ManualMeterReadings_Apartments_ApartmentId",
                        column: x => x.ApartmentId,
                        principalTable: "Apartments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManualMeterReadings_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManualMeterReadings_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Persons",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    PhoneNumber = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: true),
                    NationalId = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    PhoneConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    PhoneConfirmedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    GoogleSubjectId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    AppleSubjectId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ConsentAccepted = table.Column<bool>(type: "bit", nullable: false),
                    ConsentAcceptedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConsentPolicyVersion = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    ConsentWording = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_Persons", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PropertyActivities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EventType = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: true),
                    PerformedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropertyActivities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PropertyActivities_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalesLeads",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    LeadCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PropertyName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContactName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContactPhoneE164 = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ContactEmail = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: true),
                    County = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SubCounty = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Area = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Latitude = table.Column<double>(type: "float", nullable: true),
                    Longitude = table.Column<double>(type: "float", nullable: true),
                    EstimatedUnits = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Stage = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    LostReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AssignedAgentUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OnboardingSubmissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FirstContactDueUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FirstContactedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NextFollowUpUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LoiDocumentName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    LoiDocumentDataUrl = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AgreementDocumentName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    AgreementDocumentDataUrl = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    IsCaretakerReferral = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesLeads", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesLeads_ApplicationUsers_AssignedAgentUserId",
                        column: x => x.AssignedAgentUserId,
                        principalTable: "ApplicationUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_SalesLeads_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "TenantSelfRegistrationRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SuggestedApartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InviteToken = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    TargetPhoneE164 = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    SubmittedFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SubmittedEmail = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: true),
                    SubmittedNationalId = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    MoveInDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ApprovedTenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedTenancyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantSelfRegistrationRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantSelfRegistrationRequests_Apartments_SuggestedApartmentId",
                        column: x => x.SuggestedApartmentId,
                        principalTable: "Apartments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TenantSelfRegistrationRequests_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Accounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AccountCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PrimaryPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PrimaryOwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PlanType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    UnitLimit = table.Column<int>(type: "int", nullable: false, defaultValue: 100),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Accounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Accounts_Owners_PrimaryOwnerId",
                        column: x => x.PrimaryOwnerId,
                        principalTable: "Owners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Accounts_Persons_PrimaryPersonId",
                        column: x => x.PrimaryPersonId,
                        principalTable: "Persons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomRoleDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    PermissionMatrixJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomRoleDefinitions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomRoleDefinitions_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PropertyRoles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicationUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RoleType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    RoleName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TemplateKey = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    PermissionMatrixJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    InviteToken = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AcceptedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropertyRoles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PropertyRoles_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropertyRoles_ApplicationUsers_ApplicationUserId",
                        column: x => x.ApplicationUserId,
                        principalTable: "ApplicationUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PropertyRoles_Persons_PersonId",
                        column: x => x.PersonId,
                        principalTable: "Persons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropertyRoles_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SmsWallets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BalanceKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false, defaultValue: 0m),
                    UnitCostKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false, defaultValue: 1.50m),
                    LowBalanceThresholdKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false, defaultValue: 100m),
                    TotalTopUpsKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false, defaultValue: 0m),
                    TotalMessagesSent = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    LastTopUpAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SmsWallets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SmsWallets_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SmsWalletTransactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    WalletId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AmountKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    BalanceAfterKes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    MessageCount = table.Column<int>(type: "int", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ExternalCheckoutId = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PerformedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SmsWalletTransactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SmsWalletTransactions_SmsWallets_WalletId",
                        column: x => x.WalletId,
                        principalTable: "SmsWallets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Properties_AccountId",
                table: "Properties",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationUsers_PersonId",
                table: "ApplicationUsers",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_PrimaryOwnerId",
                table: "Accounts",
                column: "PrimaryOwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_PrimaryPersonId",
                table: "Accounts",
                column: "PrimaryPersonId");

            migrationBuilder.CreateIndex(
                name: "UIX_Accounts_AccountCode",
                table: "Accounts",
                column: "AccountCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalRequests_Property_Status",
                table: "ApprovalRequests",
                columns: new[] { "PropertyId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CaretakerReferrals_PropertyId",
                table: "CaretakerReferrals",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "UIX_CaretakerReferrals_InviteToken",
                table: "CaretakerReferrals",
                column: "InviteToken",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UIX_CustomRoleDefs_Account_Name",
                table: "CustomRoleDefinitions",
                columns: new[] { "AccountId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ManualMeterReadings_Prop_TakenAt",
                table: "ManualMeterReadings",
                columns: new[] { "PropertyId", "ReadingTakenAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ManualMeterReadings_TenantId",
                table: "ManualMeterReadings",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ManualMeterReadings_Unit_TakenAt",
                table: "ManualMeterReadings",
                columns: new[] { "ApartmentId", "ReadingTakenAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Persons_Email",
                table: "Persons",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "UIX_Persons_PhoneNumber",
                table: "Persons",
                column: "PhoneNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PropertyActivities_Property_OccurredAt",
                table: "PropertyActivities",
                columns: new[] { "PropertyId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PropertyRoles_AccountId",
                table: "PropertyRoles",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PropertyRoles_ApplicationUserId",
                table: "PropertyRoles",
                column: "ApplicationUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PropertyRoles_InviteToken",
                table: "PropertyRoles",
                column: "InviteToken");

            migrationBuilder.CreateIndex(
                name: "IX_PropertyRoles_PersonId",
                table: "PropertyRoles",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_PropertyRoles_Property_Person",
                table: "PropertyRoles",
                columns: new[] { "PropertyId", "PersonId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesLeads_AssignedAgent",
                table: "SalesLeads",
                column: "AssignedAgentUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesLeads_PropertyId",
                table: "SalesLeads",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesLeads_Stage_Sla",
                table: "SalesLeads",
                columns: new[] { "Stage", "FirstContactDueUtc" });

            migrationBuilder.CreateIndex(
                name: "UIX_SalesLeads_LeadCode",
                table: "SalesLeads",
                column: "LeadCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UIX_SmsWallets_AccountId",
                table: "SmsWallets",
                column: "AccountId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SmsWalletTransactions_WalletId",
                table: "SmsWalletTransactions",
                column: "WalletId");

            migrationBuilder.CreateIndex(
                name: "IX_SmsWalletTx_Account_Occurred",
                table: "SmsWalletTransactions",
                columns: new[] { "AccountId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SmsWalletTx_CheckoutId",
                table: "SmsWalletTransactions",
                column: "ExternalCheckoutId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSelfReg_Property_Status",
                table: "TenantSelfRegistrationRequests",
                columns: new[] { "PropertyId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantSelfRegistrationRequests_SuggestedApartmentId",
                table: "TenantSelfRegistrationRequests",
                column: "SuggestedApartmentId");

            migrationBuilder.CreateIndex(
                name: "UIX_TenantSelfReg_InviteToken",
                table: "TenantSelfRegistrationRequests",
                column: "InviteToken",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ApplicationUsers_Persons_PersonId",
                table: "ApplicationUsers",
                column: "PersonId",
                principalTable: "Persons",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Properties_Accounts_AccountId",
                table: "Properties",
                column: "AccountId",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ApplicationUsers_Persons_PersonId",
                table: "ApplicationUsers");

            migrationBuilder.DropForeignKey(
                name: "FK_Properties_Accounts_AccountId",
                table: "Properties");

            migrationBuilder.DropTable(
                name: "ApprovalRequests");

            migrationBuilder.DropTable(
                name: "CaretakerReferrals");

            migrationBuilder.DropTable(
                name: "CustomRoleDefinitions");

            migrationBuilder.DropTable(
                name: "ManualMeterReadings");

            migrationBuilder.DropTable(
                name: "PropertyActivities");

            migrationBuilder.DropTable(
                name: "PropertyRoles");

            migrationBuilder.DropTable(
                name: "SalesLeads");

            migrationBuilder.DropTable(
                name: "SmsWalletTransactions");

            migrationBuilder.DropTable(
                name: "TenantSelfRegistrationRequests");

            migrationBuilder.DropTable(
                name: "SmsWallets");

            migrationBuilder.DropTable(
                name: "Accounts");

            migrationBuilder.DropTable(
                name: "Persons");

            migrationBuilder.DropIndex(
                name: "IX_Properties_AccountId",
                table: "Properties");

            migrationBuilder.DropIndex(
                name: "IX_ApplicationUsers_PersonId",
                table: "ApplicationUsers");

            migrationBuilder.DropColumn(
                name: "AccountId",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "ChecklistFirstInvoicesSent",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "ChecklistPropertyConfirmed",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "ChecklistTeamInvited",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "ChecklistTenantsAdded",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "ChecklistUnitsAdded",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "CurrentWaterBilling",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "DuplicateFlagReason",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "IsDuplicateFlagged",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "SetupStatus",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "VerificationLevel",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "WaterSource",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "ConsentAcceptedAtUtc",
                table: "OnboardingSubmissions");

            migrationBuilder.DropColumn(
                name: "ConsentPolicyVersion",
                table: "OnboardingSubmissions");

            migrationBuilder.DropColumn(
                name: "ConsentWording",
                table: "OnboardingSubmissions");

            migrationBuilder.DropColumn(
                name: "CreatedAccountId",
                table: "OnboardingSubmissions");

            migrationBuilder.DropColumn(
                name: "CreatedPersonId",
                table: "OnboardingSubmissions");

            migrationBuilder.DropColumn(
                name: "CreatedSalesLeadId",
                table: "OnboardingSubmissions");

            migrationBuilder.DropColumn(
                name: "IsDuplicatePropertyFlagged",
                table: "OnboardingSubmissions");

            migrationBuilder.DropColumn(
                name: "AppleSubjectId",
                table: "ApplicationUsers");

            migrationBuilder.DropColumn(
                name: "GoogleSubjectId",
                table: "ApplicationUsers");

            migrationBuilder.DropColumn(
                name: "PersonId",
                table: "ApplicationUsers");

            migrationBuilder.DropColumn(
                name: "PhoneConfirmed",
                table: "ApplicationUsers");

            migrationBuilder.DropColumn(
                name: "PhoneConfirmedAtUtc",
                table: "ApplicationUsers");

            migrationBuilder.DropColumn(
                name: "ArchivedAtUtc",
                table: "Apartments");

            migrationBuilder.DropColumn(
                name: "ArchivedBy",
                table: "Apartments");

            migrationBuilder.DropColumn(
                name: "AssignedMeterNumberPreview",
                table: "Apartments");

            migrationBuilder.DropColumn(
                name: "DepositAmount",
                table: "Apartments");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "Apartments");

            migrationBuilder.DropColumn(
                name: "OpeningArrears",
                table: "Apartments");

            migrationBuilder.DropColumn(
                name: "UnitCategory",
                table: "Apartments");

            migrationBuilder.AlterColumn<string>(
                name: "Role",
                table: "ApplicationUsers",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(40)",
                oldMaxLength: 40);

            migrationBuilder.AlterColumn<string>(
                name: "UnitNumber",
                table: "Apartments",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "Floor",
                table: "Apartments",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);
        }
    }
}
