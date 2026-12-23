using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MajiLedger.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPublicOnboardingModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OnboardingSubmissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicantRole = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PhoneNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                    LandlordName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LandlordPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    PhoneVerified = table.Column<bool>(type: "bit", nullable: false),
                    OtpChallengeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PropertyName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Latitude = table.Column<double>(type: "float", nullable: true),
                    Longitude = table.Column<double>(type: "float", nullable: true),
                    GoogleMapsUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UnitCount = table.Column<int>(type: "int", nullable: false),
                    BuildingType = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    CurrentWaterBilling = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    WaterSource = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    NeedsCsv = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    BestTimeToReach = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ConsentAccepted = table.Column<bool>(type: "bit", nullable: false),
                    CreatedUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedOwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedPropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SalesNotificationStatus = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OnboardingSubmissions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PhoneOtpChallenges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PhoneNormalized = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CodeHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Purpose = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    VerifiedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConsumedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhoneOtpChallenges", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingSubmissions_CreatedAt",
                table: "OnboardingSubmissions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingSubmissions_Email",
                table: "OnboardingSubmissions",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "IX_PhoneOtpChallenges_Phone_CreatedAt",
                table: "PhoneOtpChallenges",
                columns: new[] { "PhoneNormalized", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OnboardingSubmissions");

            migrationBuilder.DropTable(
                name: "PhoneOtpChallenges");
        }
    }
}
