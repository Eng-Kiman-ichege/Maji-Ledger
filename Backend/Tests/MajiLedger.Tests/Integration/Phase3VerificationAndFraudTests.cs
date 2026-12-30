using FluentAssertions;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.Payments;
using MajiLedger.Application.Features.Verification;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using MajiLedger.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class Phase3VerificationAndFraudTests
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
    public async Task VerificationLevels1To3_EncryptedVaultWithDpaPurge_AndLimitedAccess_WorkEndToEnd()
    {
        await using var db = CreateDb();
        var config = new ConfigurationBuilder().Build();
        var idVerifier = new KenyaIdentityVerificationService(config, NullLogger<KenyaIdentityVerificationService>.Instance);

        var ownerPerson = Person.Create("+254710111999", "Grace Wanjiku", "grace@v.com", phoneConfirmed: true);
        db.Persons.Add(ownerPerson);
        var account = Account.Create("Grace Towers", ownerPerson.Id);
        db.Accounts.Add(account);
        var prop = Property.Create("Savannah Court", PropertyType.Residential, propertyCode: "SAV", accountId: account.Id);
        db.Properties.Add(prop);
        await db.SaveChangesAsync();

        var ownerCtx = new StubCurrentUser(Guid.NewGuid(), "Owner", [prop.Id]);
        var adminCtx = new StubCurrentUser(Guid.NewGuid(), "Admin", [prop.Id]);
        var caretakerCtx = new StubCurrentUser(Guid.NewGuid(), "Staff", [prop.Id]);

        // Set matching payout destination name ("Grace Wanjiku")
        await new SavePropertyPaymentSetupHandler(db, ownerCtx).Handle(new SavePropertyPaymentSetupCommand(
            prop.Id, PaymentCollectionOption.Option2SpaceKcPaybill, null, false, null, true,
            PayoutFrequency.Monthly, 5, "MpesaPhone", "+254710111999", "Grace Wanjiku"), CancellationToken.None);

        // 1. Run ID check via provider -> passes & matches payout name
        var afterId = await new RunPropertyIdCheckHandler(db, ownerCtx, idVerifier)
            .Handle(new RunPropertyIdCheckCommand(prop.Id, "NationalId", "28451234", "Grace Wanjiku"), CancellationToken.None);
        afterId.IdCheckPassed.Should().BeTrue();
        afterId.PayoutNameMatched.Should().BeTrue();
        afterId.VerificationLevel.Should().Be(1); // Needs Proof of Right for Level 2

        // 2. Upload Proof of Right encrypted (AES-256-GCM)
        var rawSecretDataUrl = "data:application/pdf;base64,JVBERi0xLjUtU0VDUkVULURFRUQt";
        var proofSummary = await new UploadEncryptedVerificationDocHandler(db, ownerCtx)
            .Handle(new UploadEncryptedVerificationDocCommand(prop.Id, VerificationDocType.TitleDeed, "LR 209/1234 Title Deed", "deed.pdf", "application/pdf", rawSecretDataUrl, RetentionDaysOverride: 30), CancellationToken.None);
        proofSummary.IsEncrypted.Should().BeTrue();

        var storedVault = await db.EncryptedVerificationDocuments.FirstAsync(d => d.Id == proofSummary.Id);
        storedVault.CiphertextBase64.Should().NotContain(rawSecretDataUrl);
        storedVault.NonceBase64.Should().NotBeNullOrWhiteSpace();
        storedVault.AuthTagBase64.Should().NotBeNullOrWhiteSpace();

        // Caretaker is blocked from decrypting restricted ID/Ownership documents!
        var caretakerDecrypt = () => new DecryptVerificationDocumentHandler(db, caretakerCtx)
            .Handle(new DecryptVerificationDocumentQuery(proofSummary.Id), CancellationToken.None);
        await caretakerDecrypt.Should().ThrowAsync<ForbiddenException>();

        // Owner CAN decrypt
        var decrypted = await new DecryptVerificationDocumentHandler(db, ownerCtx)
            .Handle(new DecryptVerificationDocumentQuery(proofSummary.Id), CancellationToken.None);
        decrypted.PlaintextDataUrl.Should().Be(rawSecretDataUrl);

        // Compliance approves proof -> promotes property to Level 2
        var level2 = await new ReviewVerificationProofHandler(db, adminCtx)
            .Handle(new ReviewVerificationProofCommand(prop.Id, true, "Deed authentic"), CancellationToken.None);
        level2.VerificationLevel.Should().Be(2);

        // 3. Upload Dated Vacancy Photo within window -> unlocks Level 3
        await new UploadEncryptedVerificationDocHandler(db, ownerCtx)
            .Handle(new UploadEncryptedVerificationDocCommand(prop.Id, VerificationDocType.VacancyPhoto, "Unit A1 Living Room", "a1.jpg", "image/jpeg", "data:image/jpeg;base64,/9j/4AAQ"), CancellationToken.None);

        var overviewL3 = await new GetVerificationOverviewHandler(db, ownerCtx)
            .Handle(new GetVerificationOverviewQuery(prop.Id), CancellationToken.None);
        overviewL3.ActiveProperty!.VerificationLevel.Should().Be(3);
        overviewL3.ActiveProperty.VacancyPhotosFresh.Should().BeTrue();

        // 4. DPA Retention Purge erases expired document ciphertexts cleanly
        storedVault.GetType().GetProperty("RetainUntilUtc")!.SetValue(storedVault, DateTime.UtcNow.AddDays(-1));
        await db.SaveChangesAsync();
        var purgedCount = await new PurgeExpiredVaultDocumentsHandler(db, adminCtx)
            .Handle(new PurgeExpiredVaultDocumentsCommand(), CancellationToken.None);
        purgedCount.Should().Be(1);
    }

    [Fact]
    public async Task RedFlagRules_PauseAccountOnDuplicatePinOrPayoutMismatch_AndRestoreWhenCleared()
    {
        await using var db = CreateDb();
        var config = new ConfigurationBuilder().Build();
        var idVerifier = new KenyaIdentityVerificationService(config, NullLogger<KenyaIdentityVerificationService>.Instance);

        var p1 = Person.Create("+254711000111", "Owner One", "one@f.com", phoneConfirmed: true);
        var p2 = Person.Create("+254711000222", "Owner Two", "two@f.com", phoneConfirmed: true);
        db.Persons.AddRange(p1, p2);
        var a1 = Account.Create("Acct 1", p1.Id);
        var a2 = Account.Create("Acct 2", p2.Id);
        db.Accounts.AddRange(a1, a2);

        var prop1 = Property.Create("Clone Apartments", PropertyType.Residential, propertyCode: "CLN1", accountId: a1.Id, latitude: -1.2921, longitude: 36.8219);
        var prop2 = Property.Create("Clone Apartments", PropertyType.Residential, propertyCode: "CLN2", accountId: a2.Id, latitude: -1.2922, longitude: 36.8220);
        db.Properties.AddRange(prop1, prop2);
        await db.SaveChangesAsync();

        var ctx2 = new StubCurrentUser(Guid.NewGuid(), "Owner", [prop2.Id]);
        var adminCtx = new StubCurrentUser(Guid.NewGuid(), "Admin", [prop1.Id, prop2.Id]);

        // Set payout name "Someone Totally Different" then verify ID as "Owner Two" -> triggers DUPLICATE_PIN_AND_NAME + PAYOUT_NAME_MISMATCH
        await new SavePropertyPaymentSetupHandler(db, ctx2).Handle(new SavePropertyPaymentSetupCommand(
            prop2.Id, PaymentCollectionOption.Option2SpaceKcPaybill, null, false, null, true,
            PayoutFrequency.Monthly, 5, "MpesaPhone", "+254799888777", "Unrelated Stranger"), CancellationToken.None);

        var state = await new RunPropertyIdCheckHandler(db, ctx2, idVerifier)
            .Handle(new RunPropertyIdCheckCommand(prop2.Id, "NationalId", "33445566", "Owner Two"), CancellationToken.None);

        state.AccountSuspendedForReview.Should().BeTrue();
        var openFlags = await db.FraudFlagRecords.Where(f => f.AccountId == a2.Id && f.Status == FraudFlagStatus.OpenUnderReview).ToListAsync();
        openFlags.Select(f => f.RuleCode).Should().Contain(["DUPLICATE_PIN_AND_NAME", "PAYOUT_NAME_MISMATCH"]);

        // Clearing all open flags restores account automatically
        foreach (var flag in openFlags)
            await new ResolveFraudFlagHandler(db, adminCtx).Handle(new ResolveFraudFlagCommand(flag.Id, FraudFlagStatus.Cleared, "Verified in person"), CancellationToken.None);

        var restoredAcct = await db.Accounts.FirstAsync(a => a.Id == a2.Id);
        restoredAcct.IsSuspendedForReview.Should().BeFalse();
    }
}
