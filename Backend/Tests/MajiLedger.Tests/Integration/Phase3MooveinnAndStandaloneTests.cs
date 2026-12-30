using FluentAssertions;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.Mooveinn;
using MajiLedger.Application.Features.Tenancies;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using MajiLedger.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class Phase3MooveinnAndStandaloneTests
{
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
    public async Task MajiLedger_Vacancy_CaretakerSuggestion_Enquiry_And_TenantPlaced_AutoClose_WorkEndToEnd()
    {
        await using var db = CreateDb();
        var ownerPerson = Person.Create("+254741111222", "Mooveinn Owner", phoneConfirmed: true);
        db.Persons.Add(ownerPerson);
        var account = Account.Create("Mooveinn Portfolio", ownerPerson.Id);
        db.Accounts.Add(account);

        var prop = Property.Create(
            "Mooveinn Heights",
            PropertyType.Residential,
            "Waiyaki Way",
            "Nairobi",
            "Westlands",
            propertyCode: "MNH",
            accountId: account.Id,
            verificationLevel: 3);
        db.Properties.Add(prop);

        var verState = PropertyVerificationState.CreateDefault(prop.Id, account.Id, "test");
        verState.RecordDatedVacancyPhoto(14, "test");
        db.PropertyVerificationStates.Add(verState);

        var bldg = Building.Create(prop.Id, "Block A", 3, createdBy: "test");
        db.Buildings.Add(bldg);
        var aptA4 = Apartment.Create(bldg.Id, "A4", "2nd", "Vacant 2BR", "test", prop.Id, null, 28000m, 28000m);
        var aptB1 = Apartment.Create(bldg.Id, "B1", "1st", "Caretaker Vacant", "test", prop.Id, null, 18000m, 18000m);
        db.Apartments.AddRange(aptA4, aptB1);

        var caretakerUserId = Guid.NewGuid();
        var caretakerPerson = Person.Create("+254741222333", "Peter Caretaker", phoneConfirmed: true);
        db.Persons.Add(caretakerPerson);
        db.PropertyRoles.Add(PropertyRole.CreateActive(
            account.Id, prop.Id, caretakerPerson.Id, caretakerUserId,
            PropertyRoleType.Caretaker, "Caretaker", "Caretaker", "{}"));

        var incomingTenant = Tenant.Create("Mary", "Wambui", "+254742999888", email: "mary@maji.test");
        db.Tenants.Add(incomingTenant);
        await db.SaveChangesAsync();

        var ownerCtx = new StubCurrentUser(Guid.NewGuid(), "Owner", [prop.Id]);
        var caretakerCtx = new StubCurrentUser(caretakerUserId, "Staff", [prop.Id]);

        // 1. Landlord publishes vacant Unit A4 directly -> Active with Level 3 Verified Gold badge
        var syncedListing = await new PublishMajiLedgerVacancyListingHandler(db, ownerCtx).Handle(
            new PublishMajiLedgerVacancyListingCommand(prop.Id, aptA4.Id, Bedrooms: 2, PhotoDataUrls: ["data:image/png;base64,AAA"]),
            CancellationToken.None);
        syncedListing.Status.Should().Be(MooveinnListingStatus.Active);
        syncedListing.VerificationLevel.Should().Be(3);
        syncedListing.VerificationBadge.Should().Contain("Gold");

        // 2. Caretaker suggests Unit B1 -> PendingReview until Landlord approves!
        var suggestion = await new PublishMajiLedgerVacancyListingHandler(db, caretakerCtx).Handle(
            new PublishMajiLedgerVacancyListingCommand(prop.Id, aptB1.Id, Bedrooms: 1),
            CancellationToken.None);
        suggestion.Source.Should().Be(MooveinnListingSource.CaretakerSuggested);
        suggestion.Status.Should().Be(MooveinnListingStatus.PendingReview);

        // Caretaker cannot self-approve own suggestion
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            new ApproveCaretakerMooveinnSuggestionHandler(db, caretakerCtx).Handle(
                new ApproveCaretakerMooveinnSuggestionCommand(suggestion.Id, true), CancellationToken.None));

        var approvedSuggestion = await new ApproveCaretakerMooveinnSuggestionHandler(db, ownerCtx).Handle(
            new ApproveCaretakerMooveinnSuggestionCommand(suggestion.Id, true), CancellationToken.None);
        approvedSuggestion.Status.Should().Be(MooveinnListingStatus.Active);

        // 3. House-hunter submits public enquiry -> shows in MajiLedger Enquiries inbox
        var enquiry = await new SubmitMooveinnEnquiryHandler(db).Handle(
            new SubmitMooveinnEnquiryCommand(syncedListing.Id, "John Kariuki", "0719888777", DateTime.UtcNow.AddDays(5), "Viewing tomorrow?"),
            CancellationToken.None);
        enquiry.ProspectPhoneE164.Should().Be("+254719888777");

        var overview = await new GetMooveinnDashboardOverviewHandler(db, ownerCtx).Handle(
            new GetMooveinnDashboardOverviewQuery(prop.Id), CancellationToken.None);
        overview.Enquiries.Should().ContainSingle(e => e.Id == enquiry.Id);

        // 4. Tenant is placed into Unit A4 -> Mooveinn listing auto-closes cleanly!
        await new CreateTenancyHandler(db, ownerCtx).Handle(new CreateTenancyCommand(
            aptA4.Id, incomingTenant.Id, 28000m, 28000m, DateTime.UtcNow.Date,
            CreatedBy: "test"), CancellationToken.None);

        var reloaded = await db.MooveinnListings.AsNoTracking().FirstAsync(l => l.Id == syncedListing.Id);
        reloaded.Status.Should().Be(MooveinnListingStatus.ClosedTenantPlaced);
    }

    [Fact]
    public async Task Standalone_SeparateLogin_PhoneLink_FirstReview_Expiry_Report_And_Invite_WorkEndToEnd()
    {
        await using var db = CreateDb();
        var config = new ConfigurationBuilder().Build();
        var idVerifier = new KenyaIdentityVerificationService(config, NullLogger<KenyaIdentityVerificationService>.Instance);
        var hasher = new PasswordHasher();

        var sharedPhone = "+254791555444";
        var person = Person.Create(sharedPhone, "Jane Wanjiku", phoneConfirmed: true);
        db.Persons.Add(person);
        var account = Account.Create("Wanjiku Homes", person.Id);
        db.Accounts.Add(account);
        var linkedProp = Property.Create("Ruaka Heights", PropertyType.Residential, "Limuru Rd", "Kiambu", "Ruaka", accountId: account.Id);
        db.Properties.Add(linkedProp);
        await db.SaveChangesAsync();

        // 1. Standalone Mooveinn registration uses separate password & automatically links MajiLedger Person/Account by phone
        var reg = await new RegisterStandaloneListerHandler(db, hasher).Handle(
            new RegisterStandaloneListerCommand("0791555444", "Jane Wanjiku", "SeparateMvPass!23", "jane@mv.test"),
            CancellationToken.None);
        reg.Profile.PhoneE164.Should().Be(sharedPhone);
        reg.Profile.LinkedPersonId.Should().Be(person.Id);
        reg.Profile.LinkedAccountId.Should().Be(account.Id);
        reg.Profile.HasLinkedMajiLedgerRecord.Should().BeTrue();

        // Cannot publish before ID & pin check
        await Assert.ThrowsAsync<ValidationException>(() =>
            new PublishStandaloneListingHandler(db).Handle(new PublishStandaloneListingCommand(
                reg.StandaloneToken, "Unverified Studio", null, "Kiambu", "Ruaka", "Center", "S1", 0, 12000m, 12000m),
                CancellationToken.None));

        // 2. Verify National ID + Pin check
        var verifiedProfile = await new VerifyStandaloneIdAndPinHandler(db, idVerifier).Handle(
            new VerifyStandaloneIdAndPinCommand(reg.StandaloneToken, "NationalId", "29445566", "Jane Wanjiku", -1.21, 36.79),
            CancellationToken.None);
        verifiedProfile.IdCheckPassed.Should().BeTrue();

        // 3. First standalone listing -> enters PendingReview (First-Listing Review)
        var firstListing = await new PublishStandaloneListingHandler(db).Handle(new PublishStandaloneListingCommand(
            reg.StandaloneToken, "Ruaka 1BR Flat", "Next to tarmac", "Kiambu", "Ruaka", "Quickmart", "B2", 1, 16500m, 16500m),
            CancellationToken.None);
        firstListing.Status.Should().Be(MooveinnListingStatus.PendingReview);

        // Compliance approves first listing -> Active for 30 days & marks FirstListingApproved
        var adminCtx = new StubCurrentUser(Guid.NewGuid(), "Admin", [linkedProp.Id]);
        var moderated = await new ModerateStandaloneListingHandler(db, adminCtx).Handle(
            new ModerateStandaloneListingCommand(firstListing.Id, true, "Pin and ID confirmed"),
            CancellationToken.None);
        moderated.Status.Should().Be(MooveinnListingStatus.Active);
        moderated.ExpiresAtUtc.Should().BeAfter(DateTime.UtcNow.AddDays(28));

        // Second listing from same lister goes Active immediately without waiting for first-listing review
        var secondListing = await new PublishStandaloneListingHandler(db).Handle(new PublishStandaloneListingCommand(
            reg.StandaloneToken, "Ruaka 2BR Flat", "Spacious", "Kiambu", "Ruaka", "Bypass", "C4", 2, 24000m, 24000m),
            CancellationToken.None);
        secondListing.Status.Should().Be(MooveinnListingStatus.Active);

        // 4. "Report this listing" x3 auto-suspends listing & opens FraudFlagRecord
        for (var i = 1; i <= 3; i++)
        {
            await new ReportMooveinnListingHandler(db).Handle(
                new ReportMooveinnListingCommand(firstListing.Id, "Unit already taken", $"+25472000010{i}"),
                CancellationToken.None);
        }
        var reportedEntity = await db.MooveinnListings.AsNoTracking().FirstAsync(l => l.Id == firstListing.Id);
        reportedEntity.Status.Should().Be(MooveinnListingStatus.Suspended);
        reportedEntity.ReportCount.Should().Be(3);

        var openFraudFlag = await db.FraudFlagRecords.AsNoTracking()
            .FirstOrDefaultAsync(f => f.RuleCode == "MOOVEINN_LISTING_REPORTED");
        openFraudFlag.Should().NotBeNull();

        // 5. Public search sweeps expired listings cleanly (set secondListing ExpiresAtUtc in the past via direct property update)
        var trackedSecond = await db.MooveinnListings.FirstAsync(l => l.Id == secondListing.Id);
        db.Entry(trackedSecond).Property(x => x.ExpiresAtUtc).CurrentValue = DateTime.UtcNow.AddDays(-1);
        await db.SaveChangesAsync();

        var searchResults = await new SearchPublicMooveinnListingsHandler(db).Handle(
            new SearchPublicMooveinnListingsQuery(Search: "Ruaka 2BR Flat"), CancellationToken.None);
        searchResults.Should().BeEmpty();

        var expiredState = await db.MooveinnListings.AsNoTracking().FirstAsync(l => l.Id == secondListing.Id);
        expiredState.Status.Should().Be(MooveinnListingStatus.Expired);

        // 6. Invite standalone lister to MajiLedger Free
        var invited = await new InviteStandaloneListerToMajiLedgerHandler(db, adminCtx).Handle(
            new InviteStandaloneListerToMajiLedgerCommand(reg.Profile.Id, "https://majiledger.spacekc.com"),
            CancellationToken.None);
        invited.InvitedToMajiLedgerAtUtc.Should().NotBeNull();
    }
}
