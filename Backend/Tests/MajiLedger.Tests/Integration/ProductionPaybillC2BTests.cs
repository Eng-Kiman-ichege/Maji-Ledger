using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.Payments;
using MajiLedger.Application.Services;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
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
}
