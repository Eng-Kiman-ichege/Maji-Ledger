using FluentAssertions;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.Communication;
using MajiLedger.Application.Features.Tenancies;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class Phase2MoveOutFlowTests
{
    private sealed class CapturingSms : ISmsGatewayService
    {
        public List<(string Phone, string Message)> Sent { get; } = [];
        public Task<string> SendSmsAsync(string recipientPhone, string message, CancellationToken cancellationToken = default)
        {
            Sent.Add((recipientPhone, message));
            return Task.FromResult($"SMS-{Sent.Count}");
        }
    }

    private sealed class StubCurrentUser(Guid userId, string role, List<Guid> propIds, Guid? tenantId = null) : ICurrentUserService
    {
        public string? UserId => userId.ToString();
        public string? Email => $"{role.ToLowerInvariant()}@test.com";
        public string? Role => role;
        public bool IsAuthenticated => true;
        public Guid? OwnerId => null;
        public Guid? TenantId => tenantId;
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
    public async Task FiveChannelMoveOut_ConvergesOnOneNotice_ChecksPeriod_ComparesPhotos_DisputesAndRefundsMpesaWithLargeAlert()
    {
        await using var db = CreateDb();
        var sms = new CapturingSms();

        var ownerPerson = Person.Create("+254710333111", "Owner", "mvown@test.com", phoneConfirmed: true);
        db.Persons.Add(ownerPerson);
        var acct = Account.Create("Westlands Holdings", ownerPerson.Id);
        db.Accounts.Add(acct);
        var prop = Property.Create("Westlands Edge", PropertyType.Residential, propertyCode: "WST", accountId: acct.Id);
        db.Properties.Add(prop);
        var bld = Building.Create(prop.Id, "Main");
        db.Buildings.Add(bld);
        var unit = Apartment.Create(bld.Id, "E5", propertyId: prop.Id, monthlyRent: 60000m);
        unit.MarkOccupied("sys");
        db.Apartments.Add(unit);
        var tenant = Tenant.Create("Mercy", "Chebet", "+254722888999");
        db.Tenants.Add(tenant);
        var tenancy = Tenancy.Create(unit.Id, tenant.Id, 60000m, 80000m, new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        db.Tenancies.Add(tenancy);
        await db.SaveChangesAsync();

        var ownerCtx = new StubCurrentUser(Guid.NewGuid(), "Owner", [prop.Id]);
        var tenantCtx = new StubCurrentUser(Guid.NewGuid(), "Tenant", [], tenantId: tenant.Id);

        // 1. Upload Move-In baseline photo
        await new UploadInspectionPhotoHandler(db, ownerCtx).Handle(
            new UploadInspectionPhotoCommand(tenancy.Id, "MoveIn", "Kitchen Sink", "data:image/png;base64,iVBOR", "Good", 0m, "Baseline"),
            CancellationToken.None);

        // 2. Submit notices via MULTIPLE channels (SMS EXIT, WhatsApp, CaretakerLogged, LandlordLogged, TenantApp) -> ONE canonical MoveOutNotice!
        var exitSms = await new ProcessInboundExitSmsHandler(db, sms)
            .Handle(new ProcessInboundExitSmsCommand("0722888999", "EXIT"), CancellationToken.None);
        exitSms.MatchedActiveTenancy.Should().BeTrue();

        var targetDateMet = DateTime.UtcNow.Date.AddDays(32);
        await new ReceiveWhatsAppMoveOutHandler(db)
            .Handle(new ReceiveWhatsAppMoveOutCommand("254722888999", "Confirming move out", targetDateMet), CancellationToken.None);
        await new SubmitMoveOutNoticeHandler(db, ownerCtx)
            .Handle(new SubmitMoveOutNoticeCommand(tenancy.Id, MoveOutNoticeSource.CaretakerLogged, targetDateMet), CancellationToken.None);
        await new SubmitMoveOutNoticeHandler(db, ownerCtx)
            .Handle(new SubmitMoveOutNoticeCommand(tenancy.Id, MoveOutNoticeSource.LandlordLogged, targetDateMet), CancellationToken.None);
        var finalNotice = await new SubmitMoveOutNoticeHandler(db, tenantCtx)
            .Handle(new SubmitMoveOutNoticeCommand(null, MoveOutNoticeSource.TenantApp, targetDateMet), CancellationToken.None);

        db.MoveOutNotices.Count(n => n.TenancyId == tenancy.Id).Should().Be(1);
        finalNotice.NoticePeriodMet.Should().BeTrue();
        finalNotice.SourcesSeen.Should().Contain(["SmsExit", "WhatsApp", "CaretakerLogged", "LandlordLogged", "TenantApp"]);
        (await db.Tenancies.FirstAsync(t => t.Id == tenancy.Id)).Status.Should().Be(TenancyStatus.NoticeGiven);

        // 3. Upload Move-Out damage photo (KES 5,000 sink repair) + verify side-by-side comparison pair
        await new UploadInspectionPhotoHandler(db, ownerCtx).Handle(
            new UploadInspectionPhotoCommand(tenancy.Id, "MoveOut", "Kitchen Sink", "data:image/png;base64,iVBOR2", "Damaged", 5000m, "Cracked tap"),
            CancellationToken.None);

        // 4. Propose settlement (80,000 deposit - 5,000 repair - auto pro-rated rent)
        var proposed = await new ProposeDepositSettlementHandler(db, ownerCtx, sms)
            .Handle(new ProposeDepositSettlementCommand(finalNotice.Id, AutoIncludeProratedRent: false), CancellationToken.None);

        proposed.InspectionDeductionsKes.Should().Be(5000m);
        proposed.RefundAmountKes.Should().Be(75000m);
        proposed.PhotoComparisons.Should().ContainSingle(p => p.RoomOrArea == "Kitchen Sink" && p.MoveInPhoto != null && p.MoveOutPhoto != null);

        // 5. Tenant disputes -> blocks M-Pesa refund dispatch!
        var disputed = await new RespondToDepositSettlementHandler(db, tenantCtx)
            .Handle(new RespondToDepositSettlementCommand(proposed.Id, false, "Tap was already loose"), CancellationToken.None);
        disputed.DepositDecisionStatus.Should().Be(DepositDecisionStatus.Disputed);

        var blockedRefund = () => new CompleteDepositRefundAndSettleHandler(db, ownerCtx, sms)
            .Handle(new CompleteDepositRefundAndSettleCommand(disputed.Id, "+254722888999"), CancellationToken.None);
        await blockedRefund.Should().ThrowAsync<ConflictException>();

        // 6. Re-propose adjusted KES 2,000 deduction -> KES 78,000 refund (>= 50k Large Refund Alert!) -> Tenant Accepts -> Refund completes!
        await new UploadInspectionPhotoHandler(db, ownerCtx).Handle(
            new UploadInspectionPhotoCommand(tenancy.Id, "MoveOut", "Walls", "data:image/png;base64,iVBOR3", "WearAndTear", 0m),
            CancellationToken.None);
        var adjusted = await new ProposeDepositSettlementHandler(db, ownerCtx, sms)
            .Handle(new ProposeDepositSettlementCommand(finalNotice.Id, AutoIncludeProratedRent: false), CancellationToken.None);
        await new RespondToDepositSettlementHandler(db, tenantCtx)
            .Handle(new RespondToDepositSettlementCommand(adjusted.Id, true), CancellationToken.None);

        var settled = await new CompleteDepositRefundAndSettleHandler(db, ownerCtx, sms)
            .Handle(new CompleteDepositRefundAndSettleCommand(adjusted.Id, "+254722888999", "MPESA_REFUND_E5"), CancellationToken.None);

        settled.Status.Should().Be(MoveOutNoticeStatus.Settled);
        settled.RefundMpesaReceipt.Should().Be("MPESA_REFUND_E5");
        (await db.Tenancies.FirstAsync(t => t.Id == tenancy.Id)).Status.Should().Be(TenancyStatus.Terminated);
        (await db.Apartments.FirstAsync(a => a.Id == unit.Id)).IsOccupied.Should().BeFalse();
        db.SecurityAlertEvents.Count(a => a.AlertType == "LargeRefund").Should().Be(1);
    }
}
