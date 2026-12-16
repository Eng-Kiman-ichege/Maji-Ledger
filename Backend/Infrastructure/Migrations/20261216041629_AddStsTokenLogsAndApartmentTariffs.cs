using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MajiLedger.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStsTokenLogsAndApartmentTariffs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ApartmentId",
                table: "WaterTariffs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StsTokenLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    MeterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MeterNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PropertyName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    BuildingName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ApartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UnitNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    WaterTransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TokenValue = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TokenKind = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    VendingMode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    UnitsCalculated = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    UnitRateApplied = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    TariffLabel = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ServiceCharge = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    Reference = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    IssuedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IssuedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StsTokenLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StsTokenLogs_Meters_MeterId",
                        column: x => x.MeterId,
                        principalTable: "Meters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WaterTariffs_ApartmentId",
                table: "WaterTariffs",
                column: "ApartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_StsTokenLogs_IssuedAt",
                table: "StsTokenLogs",
                column: "IssuedAt");

            migrationBuilder.CreateIndex(
                name: "IX_StsTokenLogs_MeterId",
                table: "StsTokenLogs",
                column: "MeterId");

            migrationBuilder.CreateIndex(
                name: "IX_StsTokenLogs_MeterNumber",
                table: "StsTokenLogs",
                column: "MeterNumber");

            migrationBuilder.CreateIndex(
                name: "IX_StsTokenLogs_WaterTransactionId",
                table: "StsTokenLogs",
                column: "WaterTransactionId");

            migrationBuilder.AddForeignKey(
                name: "FK_WaterTariffs_Apartments_ApartmentId",
                table: "WaterTariffs",
                column: "ApartmentId",
                principalTable: "Apartments",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WaterTariffs_Apartments_ApartmentId",
                table: "WaterTariffs");

            migrationBuilder.DropTable(
                name: "StsTokenLogs");

            migrationBuilder.DropIndex(
                name: "IX_WaterTariffs_ApartmentId",
                table: "WaterTariffs");

            migrationBuilder.DropColumn(
                name: "ApartmentId",
                table: "WaterTariffs");
        }
    }
}
