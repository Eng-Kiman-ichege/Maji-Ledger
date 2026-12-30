using FluentAssertions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.Communication;
using MajiLedger.Application.Features.Payments;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class Phase2BillingAndSenderIdTests
{
    private sealed class CapturingSenderAwareSms : ISmsGatewayService
    {
        public List<(string Phone, string Message, string? SenderId)> Dispatched { get; } = [];

        public Task<string> SendSmsAsync(string recipientPhone, string message, CancellationToken cancellationToken = default)
        {
            Dispatched.Add((recipientPhone, message, null));
            return Task.FromResult($"SMS-{Dispatched.Count}");
        }

        public Task<string> SendSmsWithSenderAsync(string recipientPhone, string message, string? senderIdOverride, CancellationToken cancellationToken = default)
        {
            Dispatched.Add((recipientPhone, message, senderIdOverride));
            return Task.FromResult($"SMS-{Dispatched.Count}");
        }
    }

    private sealed class StubPay : IPaymentGatewayService
    {
        public Task<string> InitiatePushAsync(PaymentChannel channel, string customerPhone, decimal amount, string accountReference, CancellationToken cancellationToken = default)
            => Task.FromResult("ws_CO_SENDER_123");
    }

    private sealed class StubCurrentUser(Guid userId, string role, List<Guid> propIds) : ICurrentUserService
    {
        public string? UserId => userId.ToString();
        public string? Email => $"{role.ToLowerInvariant()}@test.com";
        public string? Role => role;
        public bool IsAuthenticated => true;
        public Guid? OwnerId => null;
        public Guid? TenantId => null;
        public IReadOnlyList<Guid> AuthorizedPropertyIds => propIds;
        public IReadOnlyList<string> Permissions => [];
        public IReadOnlyList<string> Modules => [];
        public bool IsInRole(string r) => string.Equals(r, role, StringComparison.OrdinalIgnoreCase);
        public bool HasPropertyAccess(Guid propertyId) => propIds.Contains(propertyId);
        public bool HasPermission(string permission) => true;
        public bool HasModuleAccess(string module) => true;
    }

    private static MajiLedgerDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<MajiLedgerDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task SenderIdLifecycle_DefaultsToSpaceKc_RequiresFeeAndApproval_ThenAutoSwitchesAccountSender()
    {
        await using var db = CreateDb();
        var sms = new CapturingSenderAwareSms();
        var pay = new StubPay();

        var ownerPerson = Person.Create("+254710111222", "Dawn Landlord", "dawn@test.com", phoneConfirmed: true);
        db.Persons.Add(ownerPerson);
        var account = Account.Create("Dawn Properties", ownerPerson.Id);
        db.Accounts.Add(account);
        var wallet = SmsWallet.Create(account.Id, 1.00m, 50m, 100m, "sys");
        db.SmsWallets.Add(wallet);

        var prop = Property.Create("Dawn Heights", PropertyType.Residential, propertyCode: "DWN", accountId: account.Id);
        db.Properties.Add(prop);
        var bld = Building.Create(prop.Id, "Block 1");
        db.Buildings.Add(bld);
        var unit = Apartment.Create(bld.Id, "1A", propertyId: prop.Id, monthlyRent: 20000m);
        db.Apartments.Add(unit);
        var tenant = Tenant.Create("Grace", "Mutua", "+254722888111");
        db.Tenants.Add(tenant);
        db.Tenancies.Add(Tenancy.Create(unit.Id, tenant.Id, 20000m, 20000m, DateTime.UtcNow.AddDays(-20)));
        await db.SaveChangesAsync();

        var ownerUser = new StubCurrentUser(Guid.NewGuid(), "Owner", [prop.Id]);
        var overviewBefore = await new GetSenderIdOverviewHandler(db, ownerUser)
            .Handle(new GetSenderIdOverviewQuery(account.Id), CancellationToken.None);

        overviewBefore!.ActiveSenderId.Should().Be("SpaceKc");
        overviewBefore.UsingDefaultSpaceKcSenderId.Should().BeTrue();

        // Send invoice BEFORE configuring payment settings -> expects "Payment details coming soon." & "SpaceKc" Sender ID
        var sendHandler = new SendMonthlyRentInvoicesHandler(db, ownerUser, sms);
        var firstDispatch = await sendHandler.Handle(new SendMonthlyRentInvoicesCommand(prop.Id, "2027-02", "Sms"), CancellationToken.None);
        firstDispatch.ActiveSenderId.Should().Be("SpaceKc");
        sms.Dispatched.Should().ContainSingle(d =>
            d.SenderId == "SpaceKc" &&
            d.Message.Contains("Payment details coming soon.") &&
            d.Message.Contains("Moving out? Reply EXIT."));

        // Submit custom Sender ID application with certificate + M-Pesa fee payment + Admin approval
        var app = await new SubmitSenderIdApplicationHandler(db, ownerUser).Handle(
            new SubmitSenderIdApplicationCommand("DAWNPROP", "Dawn Properties Ltd", "cert.pdf", "application/pdf", "data:application/pdf;base64,JVBERi0xLjQ=", AccountId: account.Id),
            CancellationToken.None);
        app.Status.Should().Be(SenderIdApplicationStatus.PendingFee);

        var afterStk = await new InitiateSenderIdFeeStkHandler(db, ownerUser, pay)
            .Handle(new InitiateSenderIdFeeStkCommand(app.Id, "254710111222"), CancellationToken.None);
        afterStk.FeeCheckoutRequestId.Should().Be("ws_CO_SENDER_123");

        var paid = await new ConfirmSenderIdFeePaymentHandler(db, ownerUser)
            .Handle(new ConfirmSenderIdFeePaymentCommand(app.Id, "MPESA_SID_99"), CancellationToken.None);
        paid.Status.Should().Be(SenderIdApplicationStatus.UnderReview);

        var adminUser = new StubCurrentUser(Guid.NewGuid(), "Admin", [prop.Id]);
        var approved = await new ReviewSenderIdApplicationHandler(db, adminUser)
            .Handle(new ReviewSenderIdApplicationCommand(app.Id, SenderIdApplicationStatus.Approved), CancellationToken.None);
        approved.Status.Should().Be(SenderIdApplicationStatus.Approved);

        var reloadedAccount = await db.Accounts.FirstAsync(a => a.Id == account.Id);
        reloadedAccount.ActiveSenderId.Should().Be("DAWNPROP");

        // Now bulk notice automatically uses "DAWNPROP" Sender ID and appends EXIT prompt
        var bulk = await new SendPropertyBulkSmsHandler(db, ownerUser, sms)
            .Handle(new SendPropertyBulkSmsCommand(prop.Id, null, "Hello {name}, water tank cleaning tomorrow for {unit}."), CancellationToken.None);

        bulk.ActiveSenderId.Should().Be("DAWNPROP");
        sms.Dispatched.Last().SenderId.Should().Be("DAWNPROP");
        sms.Dispatched.Last().Message.Should().Contain("Hello Grace, water tank cleaning tomorrow for 1A.").And.Contain("Moving out? Reply EXIT.");
    }

    [Fact]
    public async Task ProratedFinalInvoice_ArrearsReminders_AndInboundSmsExit_OpensNoticeAndMarksNoticeGiven()
    {
        await using var db = CreateDb();
        var sms = new CapturingSenderAwareSms();

        var ownerPerson = Person.Create("+254710555666", "Owner", "o2@test.com", phoneConfirmed: true);
        db.Persons.Add(ownerPerson);
        var account = Account.Create("Alpha Estates", ownerPerson.Id);
        db.Accounts.Add(account);
        db.SmsWallets.Add(SmsWallet.Create(account.Id, 1m, 20m, 100m, "sys"));

        var prop = Property.Create("Alpha Villa", PropertyType.Residential, propertyCode: "ALV", accountId: account.Id);
        db.Properties.Add(prop);
        var bld = Building.Create(prop.Id, "Main");
        db.Buildings.Add(bld);
        var unit = Apartment.Create(bld.Id, "C3", propertyId: prop.Id, monthlyRent: 30000m);
        db.Apartments.Add(unit);
        var tenant = Tenant.Create("Daniel", "Otieno", "+254720999777");
        db.Tenants.Add(tenant);
        var tenancy = Tenancy.Create(unit.Id, tenant.Id, 30000m, 30000m, new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        db.Tenancies.Add(tenancy);

        // Add overdue charge for arrears reminder
        var overdueCharge = RentCharge.Create(
            "CHG-OVR-1", tenancy.Id, tenant.Id, prop.Id, unit.Id, "2027-02",
            DateTime.UtcNow.AddDays(-20), DateTime.UtcNow.AddDays(-5), 30000m, "Overdue Feb Rent", "sys");
        db.RentCharges.Add(overdueCharge);
        await db.SaveChangesAsync();

        var mgr = new StubCurrentUser(Guid.NewGuid(), "Admin", [prop.Id]);

        // 1. Arrears reminder includes EXIT instruction
        var arr = await new SendArrearsRemindersHandler(db, mgr, sms)
            .Handle(new SendArrearsRemindersCommand(prop.Id, 1, "Sms"), CancellationToken.None);
        arr.RecipientCount.Should().Be(1);
        sms.Dispatched.First().Message.Should().Contain("overdue").And.Contain("Moving out? Reply EXIT.");

        // 2. Inbound SMS "EXIT" from tenant opens canonical MoveOutNotice & marks Tenancy NoticeGiven
        var exitResult = await new ProcessInboundExitSmsHandler(db, sms)
            .Handle(new ProcessInboundExitSmsCommand("0720999777", "exit please", new DateTime(2027, 3, 1, 8, 0, 0, DateTimeKind.Utc)), CancellationToken.None);

        exitResult.MatchedExitKeyword.Should().BeTrue();
        exitResult.MatchedActiveTenancy.Should().BeTrue();
        exitResult.UnitNumber.Should().Be("C3");
        exitResult.MoveOutNoticeId.Should().NotBeNull();

        var notice = await db.MoveOutNotices.FirstAsync(n => n.Id == exitResult.MoveOutNoticeId!.Value);
        notice.PrimarySource.Should().Be(MoveOutNoticeSource.SmsExit);
        notice.NoticePeriodMet.Should().BeTrue();

        var updatedTenancy = await db.Tenancies.FirstAsync(t => t.Id == tenancy.Id);
        updatedTenancy.Status.Should().Be(TenancyStatus.NoticeGiven);

        // 3. Create pro-rated final invoice for 15 days of a 30-day April month = KES 15,000
        var finalInv = await new CreateProratedFinalInvoiceHandler(db, mgr, sms)
            .Handle(new CreateProratedFinalInvoiceCommand(tenancy.Id, new DateTime(2027, 4, 15, 0, 0, 0, DateTimeKind.Utc), SendSms: true), CancellationToken.None);

        finalInv.OccupiedDaysInMonth.Should().Be(15);
        finalInv.TotalDaysInMonth.Should().Be(30);
        finalInv.ProratedRentAmountKes.Should().Be(15000m);
        finalInv.SmsDispatched.Should().BeTrue();
    }
}
