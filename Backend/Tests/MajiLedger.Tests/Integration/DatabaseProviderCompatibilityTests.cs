using FluentAssertions;
using MajiLedger.Infrastructure.DependencyInjection;
using MajiLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class DatabaseProviderCompatibilityTests
{
    [Theory]
    [InlineData("postgres://user:pass@ep-cool-sky-123.eu-central-1.aws.neon.tech/neondb?sslmode=require", null, true)]
    [InlineData("postgresql://user:pass@ep-cool-sky-123.eu-central-1.aws.neon.tech:5432/neondb?sslmode=require&channel_binding=require", null, true)]
    [InlineData("Host=localhost;Port=5432;Database=majiledger;Username=postgres;Password=secret", null, true)]
    [InlineData("Server=localhost,1433;Database=MajiLedgerDb;User Id=sa;Password=Secret;TrustServerCertificate=True;", null, false)]
    [InlineData("Server=tcp:majiledger.database.windows.net,1433;Initial Catalog=MajiLedgerDb;User ID=admin;Password=Secret;Encrypt=True;", "SqlServer", false)]
    public void IsPostgresConfiguration_ShouldDetectProviderCorrectly(
        string connectionString,
        string? explicitProvider,
        bool expectedIsPostgres)
    {
        InfrastructureServiceExtensions.IsPostgresConfiguration(connectionString, explicitProvider)
            .Should().Be(expectedIsPostgres);
    }

    [Fact]
    public void NormalizePostgresConnectionString_ShouldConvertNeonUriToNpgsqlConnectionString()
    {
        var neonUri = "postgresql://maji_user:my%21pass@ep-aged-fog.eu-central-1.aws.neon.tech/neondb?sslmode=require&channel_binding=require";

        var normalized = InfrastructureServiceExtensions.NormalizePostgresConnectionString(neonUri);

        normalized.Should().Contain("Host=ep-aged-fog.eu-central-1.aws.neon.tech");
        normalized.Should().Contain("Database=neondb");
        normalized.Should().Contain("Username=maji_user");
        normalized.Should().Contain("Password=my!pass");
        normalized.Should().Contain("SSL Mode=Require");
    }

    [Fact]
    public void MajiLedgerDbContext_ShouldGenerateValidPostgreSqlCreateScript()
    {
        var options = new DbContextOptionsBuilder<MajiLedgerDbContext>()
            .UseNpgsql("Host=localhost;Database=majiledger_test;Username=postgres;Password=test")
            .Options;

        using var db = new MajiLedgerDbContext(options);
        var ddl = db.Database.GenerateCreateScript();

        ddl.Should().Contain("\"ApplicationUsers\"");
        ddl.Should().Contain("\"Properties\"");
        ddl.Should().Contain("\"Meters\"");
        ddl.Should().Contain("\"WaterTransactions\"");
        ddl.Should().Contain("\"SmsDeliveryRecords\"");
        ddl.Should().Contain("\"Persons\"");
        ddl.Should().Contain("\"Accounts\"");
        ddl.Should().Contain("\"PropertyRoles\"");
        ddl.Should().Contain("\"CaretakerReferrals\"");
        ddl.Should().Contain("\"PropertyActivities\"");
        ddl.Should().Contain("\"SalesLeads\"");
        ddl.Should().Contain("\"TenantSelfRegistrationRequests\"");
        ddl.Should().Contain("\"CustomRoleDefinitions\"");
        ddl.Should().Contain("\"ApprovalRequests\"");
        ddl.Should().Contain("\"SmsWallets\"");
        ddl.Should().Contain("\"SmsWalletTransactions\"");
        ddl.Should().Contain("\"ManualMeterReadings\"");
        ddl.Should().Contain("\"PropertyPaymentSettings\"");
        ddl.Should().Contain("\"WaterCommissionEntries\"");
        ddl.Should().Contain("\"MpesaStatementImportItems\"");
        ddl.Should().Contain("\"SenderIdApplications\"");
        ddl.Should().Contain("\"MoveOutNotices\"");
        ddl.Should().Contain("\"ManagementContracts\"");
        ddl.Should().Contain("\"OwnerRemittanceStatements\"");
        ddl.Should().Contain("\"PropertyExpenses\"");
        ddl.Should().Contain("\"PayoutBatches\"");
        ddl.Should().Contain("\"PayoutItems\"");
        ddl.Should().Contain("\"TenancyLeaseDocuments\"");
        ddl.Should().Contain("\"UserSecuritySettings\"");
        ddl.Should().Contain("\"UserSessionRecords\"");
        ddl.Should().Contain("\"SecurityAlertEvents\"");
        ddl.Should().Contain("\"UnitInspectionPhotos\"");
        ddl.Should().Contain("\"IsSuspendedForReview\"");
        ddl.Should().Contain("\"MeterStockItems\"");
        ddl.Should().Contain("\"FieldInstallJobs\"");
        ddl.Should().Contain("\"EncryptedVerificationDocuments\"");
        ddl.Should().Contain("\"PropertyVerificationStates\"");
        ddl.Should().Contain("\"FraudFlagRecords\"");
        ddl.Should().Contain("\"MooveinnListerProfiles\"");
        ddl.Should().Contain("\"MooveinnListings\"");
        ddl.Should().Contain("\"MooveinnEnquiries\"");
        ddl.Should().Contain("\"ActiveSenderId\"");
        ddl.Should().Contain("numeric(18,2)");
        ddl.Should().NotContainEquivalentOf("NEWSEQUENTIALID");
        ddl.Should().NotContain("\"[");
        ddl.Should().NotContain("([");
        ddl.Should().NotContain("= 1");
        ddl.Should().Contain("CHECK (\"EntityType\" <> '')");
        ddl.Should().Contain("WHERE \"IsActive\" = TRUE");
        ddl.Should().Contain("WHERE \"RevokedAt\" IS NULL");
    }
}
