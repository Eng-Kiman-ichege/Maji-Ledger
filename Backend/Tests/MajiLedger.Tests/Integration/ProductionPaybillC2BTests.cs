using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.AdminControl;
using MajiLedger.Application.Features.FinancialReconciliation;
using MajiLedger.Application.Features.LandlordPortal;
using MajiLedger.Application.Features.Payments;
using MajiLedger.Application.Features.TenantPortal;
using MajiLedger.Application.Features.WaterLedger;
using MajiLedger.Application.Services;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using MajiLedger.WebAPI.Controllers;
using MajiLedger.WebAPI.Services;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class ProductionPaybillC2BTests
{
    private sealed class CapturingSmsService : ISmsGatewayService
    {
        public string? LastPhone { get; private set; }
        public string? LastMessage { get; private set; }

        public Task<string> SendSmsAsync(string recipientPhone, string message, CancellationToken cancellationToken = default)
        {
            LastPhone = recipientPhone;
            LastMessage = message;
            return Task.FromResult("ADV-TEST-1234");
        }
    }

    private sealed class FixedStsService : IStsTokenService
    {
        public Task<string> GenerateTokenAsync(string meterNumber, decimal units, CancellationToken cancellationToken = default)
            => Task.FromResult("5505 2769 4389 2727 1433");
    }

    private static MajiLedgerDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<MajiLedgerDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task C2B_Paybill_7104785_HashedMsisdn_ShouldResolveRealPhone_GenerateToken_AndDispatchSms()
    {
        await using var db = CreateDb();
        var sms = new CapturingSmsService();
        var sts = new FixedStsService();
        var fulfillment = new PaymentFulfillmentService(db, new TariffCalculatorService(), sts, sms);

        // Configure global SpaceKcPaybillShortCode = 7104785 (mirrors StartupSync)
        db.SystemSettings.Add(SystemSetting.Create("SpaceKcPaybillShortCode", "7104785", SettingCategory.Financial, "Live PayBill", false, "test"));
        db.PaymentProviderConfigs.Add(PaymentProviderConfig.Create(
            PaymentProviderType.MpesaPaybill, "7104785", "SpaceKC M-Pesa PayBill 7104785", EnvironmentType.Production, null, "test"));

        var tenant = Tenant.Create("Evan", "Kim", "+254712345678", email: "evan@spacekc.com");
        db.Tenants.Add(tenant);

        var meter = Meter.Create("0152110203170", MeterType.Prepaid, createdBy: "test");
        db.Meters.Add(meter);
        await db.SaveChangesAsync();

        // Simulate Safaricom C2B v2 Production SHA-256 hashed MSISDN
        var hashedMsisdn = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("254712345678"))).ToLowerInvariant();
        var resolvedPhone = await C2BPhoneResolver.ResolveRecipientPhoneAsync(db, hashedMsisdn, "0152110203170");
        resolvedPhone.Should().Be("254712345678");

        var res = await new ProcessC2BPaybillPaymentHandler(db, fulfillment, sms).Handle(
            new ProcessC2BPaybillPaymentCommand(
                "7104785",
                "0152110203170",
                "U99PRODTEST1",
                100m,
                resolvedPhone,
                DateTime.UtcNow,
                "EVAN KIM",
                PaymentChannel.MpesaPaybill),
            CancellationToken.None);

        res.MatchedKind.Should().Be("Water");
        res.Reference.Should().Be("0152110203170");
        res.WaterToken.Should().Be("5505 2769 4389 2727 1433");
        sms.LastPhone.Should().Be("254712345678");
        sms.LastMessage.Should().Contain("5505 2769 4389 2727 1433");
        sms.LastMessage.Should().Contain("0152110203170");
    }

    [Fact]
    public async Task C2B_Paybill_UnregisteredPayer_HashFallback_ShouldUseActiveUnitTenantPhone()
    {
        await using var db = CreateDb();
        var prop = Property.Create("Ruaka Greens", PropertyType.Residential, "Limuru Rd", "Kiambu", "Ruaka");
        db.Properties.Add(prop);
        var bldg = Building.Create(prop.Id, "Block A");
        db.Buildings.Add(bldg);
        var apt = Apartment.Create(bldg.Id, "A1", "1st", null, "test", prop.Id);
        db.Apartments.Add(apt);
        var tenant = Tenant.Create("Jane", "Wanjiku", "0722888999");
        db.Tenants.Add(tenant);
        var meter = Meter.Create("0152110203999", MeterType.Prepaid, currentApartmentId: apt.Id, createdBy: "test");
        db.Meters.Add(meter);
        var tenancy = Tenancy.Create(apt.Id, tenant.Id, 15000m, 15000m, DateTime.UtcNow.Date, "TEN-P2");
        db.Tenancies.Add(tenancy);
        await db.SaveChangesAsync();

        var strangerHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("254799000111"))).ToLowerInvariant();
        var resolved = await C2BPhoneResolver.ResolveRecipientPhoneAsync(db, strangerHash, "H2O-0152110203999");
        resolved.Should().Be("254722888999");
    }

    private sealed class TestUser(string role, Guid? ownerId = null, Guid? tenantId = null, params Guid[] propIds)
        : ICurrentUserService
    {
        public string? UserId => Guid.NewGuid().ToString();
        public string? Email => $"{role.ToLowerInvariant()}@test.local";
        public string? Role => role;
        public bool IsAuthenticated => true;
        public Guid? OwnerId => ownerId;
        public Guid? TenantId => tenantId;
        public IReadOnlyList<Guid> AuthorizedPropertyIds => propIds;
        public IReadOnlyList<string> Permissions => Array.Empty<string>();
        public IReadOnlyList<string> Modules => new[] { "PropertyManagement", "WaterLedger" };
        public bool IsInRole(string r) => string.Equals(role, r, StringComparison.OrdinalIgnoreCase);
        public bool HasPermission(string permission) => true;
        public bool HasModuleAccess(string module) => true;
        public bool HasPropertyAccess(Guid propertyId) => IsInRole("Admin") || propIds.Contains(propertyId);
    }

    [Fact]
    public async Task C2B_Paybill_UnassignedMeter_ShouldCreateConfirmedWaterTransaction_AndUpdateAllDashboards()
    {
        await using var db = CreateDb();
        var sms = new CapturingSmsService();
        var sts = new FixedStsService();
        var fulfillment = new PaymentFulfillmentService(db, new TariffCalculatorService(), sts, sms);

        db.SystemSettings.Add(SystemSetting.Create("SpaceKcPaybillShortCode", "7104785", SettingCategory.Financial, "Live PayBill", false, "test"));
        db.PaymentProviderConfigs.Add(PaymentProviderConfig.Create(
            PaymentProviderType.MpesaPaybill, "7104785", "SpaceKC M-Pesa PayBill 7104785", EnvironmentType.Production, null, "test"));

        var tenant = Tenant.Create("Evan", "Kim", "+254712345678", email: "evan@spacekc.com");
        db.Tenants.Add(tenant);

        var meter = Meter.Create("0152110203170", MeterType.Prepaid, createdBy: "test");
        db.Meters.Add(meter);
        await db.SaveChangesAsync();

        var paidAt = DateTime.UtcNow;
        var res = await new ProcessC2BPaybillPaymentHandler(db, fulfillment, sms).Handle(
            new ProcessC2BPaybillPaymentCommand(
                "7104785",
                "0152110203170",
                "U99UNASSIGNED1",
                100m,
                "254712345678",
                paidAt,
                "EVAN KIM",
                PaymentChannel.MpesaPaybill),
            CancellationToken.None);

        res.WaterToken.Should().Be("5505 2769 4389 2727 1433");

        var wtx = await db.WaterTransactions.SingleAsync();
        wtx.PropertyId.Should().BeNull();
        wtx.UnitId.Should().BeNull();
        wtx.TenantId.Should().Be(tenant.Id);
        wtx.WaterMeterId.Should().Be(meter.Id);
        wtx.ExternalTransactionReference.Should().Be("U99UNASSIGNED1");
        wtx.Amount.Should().Be(100m);
        wtx.UnitsPurchased.Should().Be(1.0m);
        wtx.PaymentStatus.Should().Be(WaterTransactionPaymentStatus.Confirmed);
        wtx.TokenStatus.Should().Be(WaterTransactionTokenStatus.Delivered);
        wtx.TokenValue.Should().Be("5505 2769 4389 2727 1433");

        var admin = new TestUser("Admin");

        var waterTxs = await new GetWaterTransactionsQueryHandler(db, admin)
            .Handle(new GetWaterTransactionsQuery(), CancellationToken.None);
        waterTxs.Should().ContainSingle(x =>
            x.ExternalTransactionReference == "U99UNASSIGNED1" &&
            x.PropertyName == "Direct / Unassigned" &&
            x.UnitNumber == "Unassigned" &&
            x.Amount == 100m);

        var waterDash = await new GetWaterDashboardQueryHandler(db, admin)
            .Handle(new GetWaterDashboardQuery(), CancellationToken.None);
        waterDash.TotalRevenue.Should().Be(100m);
        waterDash.TotalUnitsSold.Should().Be(1.0m);
        waterDash.RecentPurchases.Should().ContainSingle(x => x.ExternalTransactionReference == "U99UNASSIGNED1");
        waterDash.PropertyBreakdowns.Should().ContainSingle(p => p.PropertyName == "Direct / Unassigned Meters" && p.Revenue == 100m);

        var waterRecon = await new GetWaterReconciliationSummaryQueryHandler(db, admin)
            .Handle(new GetWaterReconciliationSummaryQuery(), CancellationToken.None);
        waterRecon.TotalWaterRevenue.Should().Be(100m);
        waterRecon.ConfirmedCount.Should().Be(1);
        waterRecon.MpesaTotal.Should().Be(100m);

        var execDash = await new GetAdminExecutiveDashboardHandler(db)
            .Handle(new GetAdminExecutiveDashboardQuery(), CancellationToken.None);
        execDash.TotalWaterRevenue.Should().Be(100m);
        execDash.TotalWaterUnitsPurchased.Should().Be(1.0m);

        var finReport = await new GetConsolidatedFinancialReportHandler(db)
            .Handle(new GetConsolidatedFinancialReportQuery(paidAt.AddMinutes(-5), paidAt.AddMinutes(5)), CancellationToken.None);
        finReport.TotalWaterRevenue.Should().Be(100m);
        finReport.TotalUnitsVended.Should().Be(1.0m);

        var tenantDash = await new GetTenantPortalDashboardHandler(db, new TestUser("Tenant", tenantId: tenant.Id))
            .Handle(new GetTenantPortalDashboardQuery(), CancellationToken.None);
        tenantDash.RecentWaterPurchases.Should().ContainSingle(p => p.Amount == 100m && p.TokenValue == "5505 2769 4389 2727 1433");
    }

    [Fact]
    public async Task C2B_Paybill_AssignedMeter_ShouldSyncWaterTransactionCommissionAndPortals()
    {
        await using var db = CreateDb();
        var sms = new CapturingSmsService();
        var sts = new FixedStsService();
        var fulfillment = new PaymentFulfillmentService(db, new TariffCalculatorService(), sts, sms);

        db.SystemSettings.Add(SystemSetting.Create("SpaceKcPaybillShortCode", "7104785", SettingCategory.Financial, "Live PayBill", false, "test"));
        db.PaymentProviderConfigs.Add(PaymentProviderConfig.Create(
            PaymentProviderType.MpesaPaybill, "7104785", "SpaceKC M-Pesa PayBill 7104785", EnvironmentType.Production, null, "test"));

        var owner = Owner.Create("Grace Owner", "0700111222", "grace@spacekc.com");
        db.Owners.Add(owner);
        var prop = Property.Create("Kilimani Suites", PropertyType.Residential, "Ngong Rd", "Nairobi", "Kilimani");
        db.Properties.Add(prop);
        db.PropertyOwnerships.Add(PropertyOwnership.Create(owner.Id, prop.Id, OwnershipRole.PrimaryOwner, "test"));
        var bldg = Building.Create(prop.Id, "Tower A");
        db.Buildings.Add(bldg);
        var apt = Apartment.Create(bldg.Id, "2B", "2nd", null, "test", prop.Id);
        db.Apartments.Add(apt);
        var tenant = Tenant.Create("Brian", "Otieno", "+254722333444");
        db.Tenants.Add(tenant);
        var meter = Meter.Create("0152110205399", MeterType.Prepaid, currentApartmentId: apt.Id, createdBy: "test");
        db.Meters.Add(meter);
        db.MeterAssignments.Add(MeterAssignment.Create(meter.Id, apt.Id, "test"));
        db.Tenancies.Add(Tenancy.Create(apt.Id, tenant.Id, 20000m, 20000m, DateTime.UtcNow.Date, "TEN-2B"));
        await db.SaveChangesAsync();

        var paidAt = DateTime.UtcNow;
        await new ProcessC2BPaybillPaymentHandler(db, fulfillment, sms).Handle(
            new ProcessC2BPaybillPaymentCommand(
                "7104785",
                "0152110205399",
                "U99ASSIGNED2",
                250m,
                "254722333444",
                paidAt,
                "BRIAN OTIENO",
                PaymentChannel.MpesaPaybill),
            CancellationToken.None);

        var wtx = await db.WaterTransactions.SingleAsync();
        wtx.PropertyId.Should().Be(prop.Id);
        wtx.UnitId.Should().Be(apt.Id);
        wtx.TenantId.Should().Be(tenant.Id);
        wtx.Amount.Should().Be(250m);
        wtx.PaymentStatus.Should().Be(WaterTransactionPaymentStatus.Confirmed);
        wtx.TokenStatus.Should().Be(WaterTransactionTokenStatus.Delivered);

        var commission = await db.WaterCommissionEntries.SingleAsync();
        commission.PropertyId.Should().Be(prop.Id);
        commission.GrossAmountKes.Should().Be(250m);
        commission.WaterTransactionId.Should().Be(wtx.Id);

        var ownerUser = new TestUser("Owner", ownerId: owner.Id, propIds: prop.Id);
        var landlordDash = await new GetLandlordPortalDashboardHandler(db, ownerUser)
            .Handle(new GetLandlordPortalDashboardQuery(), CancellationToken.None);
        landlordDash.WaterStats.WaterRevenue.Should().Be(250m);
        landlordDash.WaterStats.UnitsPurchased.Should().Be(2.5m);

        var tenantDash = await new GetTenantPortalDashboardHandler(db, new TestUser("Tenant", tenantId: tenant.Id))
            .Handle(new GetTenantPortalDashboardQuery(), CancellationToken.None);
        tenantDash.RecentWaterPurchases.Should().ContainSingle(p => p.Amount == 250m);
    }

    private sealed class CapturingWebhookQueue : IPaymentWebhookQueue
    {
        public List<QueuedC2BWebhook> Items { get; } = [];
        public ValueTask EnqueueC2BAsync(QueuedC2BWebhook webhook)
        {
            Items.Add(webhook);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class ThrowingSender : ISender
    {
        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Controller should not block synchronously on C2B confirmation when queue is registered.");
        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest
            => throw new InvalidOperationException("Controller should not block synchronously on C2B confirmation when queue is registered.");
        public Task<object?> Send(object request, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Controller should not block synchronously on C2B confirmation when queue is registered.");
        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
    }

    [Fact]
    public async Task PaymentsController_DarajaC2BConfirmation_ShouldEnqueueAndAckImmediately()
    {
        await using var db = CreateDb();
        var queue = new CapturingWebhookQueue();
        var controller = new PaymentsController(
            new ThrowingSender(),
            db,
            NullLogger<PaymentsController>.Instance,
            darajaManagement: null,
            webhookQueue: queue);

        var payload = JsonSerializer.Deserialize<JsonElement>("""
        {
          "TransID": "UL99FAST1",
          "BusinessShortCode": "7104785",
          "BillRefNumber": "0152110203170",
          "TransAmount": "150.00",
          "TransTime": "20261231130000",
          "MSISDN": "254721792633",
          "FirstName": "EVAN"
        }
        """);

        var result = await controller.DarajaC2BConfirmation(payload, CancellationToken.None) as OkObjectResult;
        result.Should().NotBeNull();
        // Verify PascalCase ResultCode/ResultDesc is preserved even under ASP.NET Core Web camelCase defaults
        var webOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        JsonSerializer.Serialize(result!.Value, webOptions).Should().Be("""{"ResultCode":0,"ResultDesc":"Accepted"}""");

        queue.Items.Should().ContainSingle();
        queue.Items[0].TransId.Should().Be("UL99FAST1");
        queue.Items[0].ShortCode.Should().Be("7104785");
        queue.Items[0].BillRefNumber.Should().Be("0152110203170");
        queue.Items[0].Amount.Should().Be(150m);
        queue.Items[0].RawMsisdn.Should().Be("254721792633");
    }

    [Fact]
    public void PaymentAttempt_Confirm_ShouldClearPreviousPendingOrFailureReason()
    {
        var attempt = PaymentAttempt.Initiate(
            Guid.NewGuid(), Guid.NewGuid(), PaymentChannel.ScanToPay, "254721792633", 20m);
        attempt.Fail("The transaction is still under processing");
        attempt.FailureReason.Should().Be("The transaction is still under processing");

        attempt.Confirm();
        attempt.Status.Should().Be(PaymentAttemptStatus.Confirmed);
        attempt.FailureReason.Should().BeNull();
    }
}
