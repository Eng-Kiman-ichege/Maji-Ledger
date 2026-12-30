using System.Security.Cryptography;
using System.Text;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.Verification;

// ── AES-256-GCM Encrypted Vault Helper ────────────────────────────────────────

public static class VaultCryptoHelper
{
    public static byte[] ResolveAesKey(string? explicitSecret = null)
    {
        var raw = explicitSecret
                  ?? Environment.GetEnvironmentVariable("DOCUMENT_VAULT_KEY")
                  ?? Environment.GetEnvironmentVariable("DocumentVault__EncryptionKey")
                  ?? "MajiLedger_Default_DPA_256Bit_Encrypted_Vault_Key_2027!";
        return SHA256.HashData(Encoding.UTF8.GetBytes(raw));
    }

    public static (string CiphertextB64, string NonceB64, string TagB64) Encrypt(string plaintext, string? explicitSecret = null)
    {
        var key = ResolveAesKey(explicitSecret);
        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var ciphertext = new byte[plainBytes.Length];
        var tag = new byte[16];

        using var aes = new AesGcm(key, 16);
        aes.Encrypt(nonce, plainBytes, ciphertext, tag);

        return (Convert.ToBase64String(ciphertext), Convert.ToBase64String(nonce), Convert.ToBase64String(tag));
    }

    public static string Decrypt(string ciphertextB64, string nonceB64, string tagB64, string? explicitSecret = null)
    {
        var key = ResolveAesKey(explicitSecret);
        var ciphertext = Convert.FromBase64String(ciphertextB64);
        var nonce = Convert.FromBase64String(nonceB64);
        var tag = Convert.FromBase64String(tagB64);
        var plainBytes = new byte[ciphertext.Length];

        using var aes = new AesGcm(key, 16);
        aes.Decrypt(nonce, ciphertext, tag, plainBytes);
        return Encoding.UTF8.GetString(plainBytes);
    }

    public static string Sha256Hex(string raw) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes((raw ?? string.Empty).Trim().ToUpperInvariant())));
}

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record VaultDocumentSummaryDto(
    Guid Id,
    Guid PropertyId,
    VerificationDocType DocumentType,
    string Title,
    string FileName,
    string ContentType,
    bool IsEncrypted,
    int RetentionDays,
    DateTime RetainUntilUtc,
    DateTime? PurgedAtUtc,
    int AccessCount,
    string? LastAccessedBy,
    DateTime? LastAccessedAtUtc,
    string UploadedBy,
    DateTime CreatedAt);

public record FraudFlagDto(
    Guid Id,
    Guid? AccountId,
    Guid? PropertyId,
    string RuleCode,
    FraudFlagSeverity Severity,
    FraudFlagStatus Status,
    string Description,
    bool AccountPausedForReview,
    string? ReviewedBy,
    DateTime? ReviewedAtUtc,
    string? ReviewNotes,
    DateTime CreatedAt);

public record PropertyVerificationStateDto(
    Guid PropertyId,
    string PropertyName,
    int VerificationLevel,
    bool AccountSuspendedForReview,
    string? SuspensionReason,
    bool IdCheckPassed,
    string? IdDocumentType,
    string? IdNumberMasked,
    string? VerifiedLegalName,
    string? IdProviderName,
    string? IdProviderReference,
    DateTime? IdCheckedAtUtc,
    bool ProofOfRightSubmitted,
    bool ProofOfRightApproved,
    string? ProofApprovedBy,
    bool PayoutNameMatched,
    string? PayoutAccountNameSnapshot,
    int PayoutNameMatchScorePercent,
    int VacancyPhotoWindowDays,
    DateTime? LatestVacancyPhotoAtUtc,
    int VacancyPhotoCount,
    bool VacancyPhotosFresh);

public record VerificationOverviewDto(
    PropertyVerificationStateDto? ActiveProperty,
    List<PropertyBriefOptionDto> Properties,
    List<VaultDocumentSummaryDto> VaultDocuments,
    List<FraudFlagDto> FraudFlags,
    bool CanModerateCompliance);

public record DecryptedDocumentDto(
    Guid DocumentId,
    string Title,
    string FileName,
    string ContentType,
    string PlaintextDataUrl);

// ── Queries & Commands ────────────────────────────────────────────────────────

public record GetVerificationOverviewQuery(Guid? PropertyId = null) : IRequest<VerificationOverviewDto>;

public record RunPropertyIdCheckCommand(
    Guid PropertyId,
    string IdType,
    string IdNumber,
    string DeclaredFullName) : IRequest<PropertyVerificationStateDto>;

public record UploadEncryptedVerificationDocCommand(
    Guid PropertyId,
    VerificationDocType DocumentType,
    string Title,
    string FileName,
    string ContentType,
    string PlaintextDataUrl,
    int? RetentionDaysOverride = null) : IRequest<VaultDocumentSummaryDto>;

public record ReviewVerificationProofCommand(
    Guid PropertyId,
    bool Approve,
    string? Notes = null) : IRequest<PropertyVerificationStateDto>;

public record DecryptVerificationDocumentQuery(Guid DocumentId) : IRequest<DecryptedDocumentDto>;

public record PurgeExpiredVaultDocumentsCommand : IRequest<int>;

public record EvaluatePropertyFraudRulesCommand(Guid PropertyId) : IRequest<List<FraudFlagDto>>;

public record ResolveFraudFlagCommand(
    Guid FlagId,
    FraudFlagStatus Decision,
    string? Notes = null) : IRequest<FraudFlagDto>;

// ── Fraud & Level Recalculation Engine ────────────────────────────────────────

public static class VerificationAndFraudEngine
{
    public static async Task<PropertyVerificationState> EnsureStateAsync(
        IApplicationDbContext db,
        Property prop,
        string actor,
        CancellationToken ct)
    {
        var state = await db.PropertyVerificationStates.FirstOrDefaultAsync(s => s.PropertyId == prop.Id, ct);
        if (state != null) return state;
        state = PropertyVerificationState.CreateDefault(prop.Id, prop.AccountId, actor);
        db.PropertyVerificationStates.Add(state);
        await db.SaveChangesAsync(ct);
        return state;
    }

    public static async Task<int> SyncVerificationLevelAsync(
        IApplicationDbContext db,
        Property prop,
        PropertyVerificationState state,
        string actor,
        CancellationToken ct)
    {
        var winSetting = await db.SystemSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "VacancyPhotoWindowDays", ct);
        var windowDays = winSetting != null && int.TryParse(winSetting.Value, out var w) && w > 0
            ? w : PropertyVerificationState.DefaultVacancyPhotoWindowDays;

        var paySetting = await db.PropertyPaymentSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.PropertyId == prop.Id, ct);
        if (paySetting != null && !string.IsNullOrWhiteSpace(paySetting.PayoutDestinationName))
            state.EvaluatePayoutNameMatch(paySetting.PayoutDestinationName, actor);

        var hasMetersLive = await db.FieldInstallJobs.AsNoTracking()
                                .AnyAsync(j => j.PropertyId == prop.Id && j.Status == InstallJobStatus.CompletedLive, ct)
                            || (prop.AccountId.HasValue && await db.Accounts.AsNoTracking()
                                .AnyAsync(a => a.Id == prop.AccountId.Value && a.PlanType == AccountPlanType.MajiLedgerMeters, ct));

        var level = state.RecalculateLevel(hasMetersLive, DateTime.UtcNow, windowDays);
        prop.SetVerificationLevel(level, actor);
        await db.SaveChangesAsync(ct);
        return level;
    }

    public static async Task<List<FraudFlagRecord>> EvaluateRulesAsync(
        IApplicationDbContext db,
        Property prop,
        PropertyVerificationState state,
        ISmsGatewayService? smsGateway,
        string actor,
        CancellationToken ct)
    {
        var raised = new List<FraudFlagRecord>();

        async Task RaiseIfNotOpenAsync(string ruleCode, FraudFlagSeverity severity, string desc, bool pauseAccount, string? evidence = null)
        {
            var exists = await db.FraudFlagRecords.AnyAsync(
                f => f.PropertyId == prop.Id && f.RuleCode == ruleCode && f.Status == FraudFlagStatus.OpenUnderReview, ct);
            if (exists) return;

            var flag = FraudFlagRecord.Raise(prop.AccountId, prop.Id, ruleCode, severity, desc, pauseAccount, evidence, actor);
            db.FraudFlagRecords.Add(flag);
            raised.Add(flag);

            if (pauseAccount && prop.AccountId.HasValue)
            {
                var acct = await db.Accounts.FirstOrDefaultAsync(a => a.Id == prop.AccountId.Value, ct);
                acct?.PauseForFraudReview($"{ruleCode}: {desc}", actor);

                db.SecurityAlertEvents.Add(SecurityAlertEvent.Create(
                    null, prop.Id, "FraudAccountPaused", "High",
                    $"Account Paused for Compliance Review ({prop.Name})",
                    desc, false, evidence, actor));
            }
        }

        // Rule 1: Duplicate Property Name + Nearby Pin across another Account
        var otherProps = await db.Properties.AsNoTracking()
            .Where(p => p.Id != prop.Id && p.IsActive && p.AccountId != prop.AccountId)
            .ToListAsync(ct);
        foreach (var other in otherProps)
        {
            var sameName = string.Equals(other.Name.Trim(), prop.Name.Trim(), StringComparison.OrdinalIgnoreCase);
            var closePin = other.Latitude.HasValue && other.Longitude.HasValue &&
                           prop.Latitude.HasValue && prop.Longitude.HasValue &&
                           Math.Abs(other.Latitude.Value - prop.Latitude.Value) <= 0.0015 &&
                           Math.Abs(other.Longitude.Value - prop.Longitude.Value) <= 0.0015;

            if (sameName && closePin)
            {
                await RaiseIfNotOpenAsync(
                    "DUPLICATE_PIN_AND_NAME",
                    FraudFlagSeverity.High,
                    $"Duplicate property name '{prop.Name}' and GPS pin matches another account's property '{other.Name}'.",
                    pauseAccount: true,
                    $"{{\"duplicatePropertyId\":\"{other.Id}\"}}");
                break;
            }
        }

        // Rule 2: Shared Verified ID Number Hash across different Accounts
        if (!string.IsNullOrWhiteSpace(state.IdNumberSha256))
        {
            var duplicateIdAccount = await db.PropertyVerificationStates.AsNoTracking()
                .AnyAsync(v => v.PropertyId != prop.Id
                               && v.AccountId != prop.AccountId
                               && v.IdNumberSha256 == state.IdNumberSha256
                               && v.IdCheckPassed, ct);
            if (duplicateIdAccount)
            {
                await RaiseIfNotOpenAsync(
                    "SHARED_ID_ACROSS_ACCOUNTS",
                    FraudFlagSeverity.High,
                    $"Verified National ID/Passport {state.IdNumberMasked} is already linked to another separate account.",
                    pauseAccount: true);
            }
        }

        // Rule 3: Payout Name Mismatch on Level 2+ or configured payout account
        var paySetting = await db.PropertyPaymentSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.PropertyId == prop.Id, ct);
        if (state.IdCheckPassed && paySetting != null && !string.IsNullOrWhiteSpace(paySetting.PayoutDestinationName))
        {
            state.EvaluatePayoutNameMatch(paySetting.PayoutDestinationName, actor);
            if (!state.PayoutNameMatched)
            {
                await RaiseIfNotOpenAsync(
                    "PAYOUT_NAME_MISMATCH",
                    FraudFlagSeverity.High,
                    $"Payout recipient name '{paySetting.PayoutDestinationName}' does not match verified owner ID name '{state.VerifiedLegalName}'.",
                    pauseAccount: true);
            }
        }

        // Rule 4: Same Payout Destination Account across unrelated Accounts
        if (paySetting != null && !string.IsNullOrWhiteSpace(paySetting.PayoutDestinationAccount))
        {
            var dest = paySetting.PayoutDestinationAccount.Trim();
            var sharedDest = await db.PropertyPaymentSettings.AsNoTracking()
                .Include(p => p.Property)
                .AnyAsync(p => p.PropertyId != prop.Id
                               && p.Property.AccountId != prop.AccountId
                               && p.PayoutDestinationAccount == dest, ct);
            if (sharedDest)
            {
                await RaiseIfNotOpenAsync(
                    "SHARED_PAYOUT_DEST_ACROSS_ACCOUNTS",
                    FraudFlagSeverity.Critical,
                    $"Payout destination '{dest}' is reused on a separate unrelated account.",
                    pauseAccount: true);
            }
        }

        if (raised.Count > 0)
        {
            await db.SaveChangesAsync(ct);
            if (smsGateway != null && prop.AccountId.HasValue)
            {
                var phone = await db.Accounts.AsNoTracking()
                    .Include(a => a.PrimaryPerson)
                    .Where(a => a.Id == prop.AccountId.Value)
                    .Select(a => a.PrimaryPerson.PhoneNumber)
                    .FirstOrDefaultAsync(ct);
                if (!string.IsNullOrWhiteSpace(phone))
                {
                    try
                    {
                        await smsGateway.SendSmsAsync(
                            PhoneNormalizer.NormalizeDigits(phone),
                            $"MajiLedger Security: Verification review paused account for {prop.Name} ({raised[0].RuleCode}). Contact hello@spacekc.com if unexpected.",
                            ct);
                    }
                    catch { }
                }
            }
        }

        return raised;
    }

    internal static PropertyVerificationStateDto ToDto(Property p, PropertyVerificationState s, Account? acct)
    {
        var fresh = s.VacancyPhotoCount > 0 &&
                    s.LatestVacancyPhotoAtUtc.HasValue &&
                    DateTime.UtcNow - s.LatestVacancyPhotoAtUtc.Value <= TimeSpan.FromDays(s.VacancyPhotoWindowDays);

        return new PropertyVerificationStateDto(
            p.Id, p.Name, s.VerificationLevel, acct?.IsSuspendedForReview ?? false, acct?.SuspensionReason,
            s.IdCheckPassed, s.IdDocumentType, s.IdNumberMasked, s.VerifiedLegalName,
            s.IdProviderName, s.IdProviderReference, s.IdCheckedAtUtc,
            s.ProofOfRightSubmitted, s.ProofOfRightApproved, s.ProofApprovedBy,
            s.PayoutNameMatched, s.PayoutAccountNameSnapshot, s.PayoutNameMatchScorePercent,
            s.VacancyPhotoWindowDays, s.LatestVacancyPhotoAtUtc, s.VacancyPhotoCount, fresh);
    }
}

// ── Handlers ──────────────────────────────────────────────────────────────────

public class GetVerificationOverviewHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetVerificationOverviewQuery, VerificationOverviewDto>
{
    public async Task<VerificationOverviewDto> Handle(GetVerificationOverviewQuery request, CancellationToken ct)
    {
        var canModerate = currentUser.IsInRole("Admin") || currentUser.IsInRole("SalesLead");
        var accessible = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
        if (canModerate && accessible.Count == 0)
            accessible = await db.Properties.AsNoTracking().Where(p => p.IsActive).Select(p => p.Id).Take(50).ToListAsync(ct);

        var props = await db.Properties.AsNoTracking()
            .Where(p => accessible.Contains(p.Id) && p.IsActive)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new PropertyBriefOptionDto(p.Id, p.Name, p.SetupStatus, p.VerificationLevel))
            .ToListAsync(ct);

        PropertyVerificationStateDto? activeDto = null;
        var selectedPropId = request.PropertyId.HasValue && accessible.Contains(request.PropertyId.Value)
            ? request.PropertyId.Value
            : props.FirstOrDefault()?.Id;

        if (selectedPropId.HasValue)
        {
            var prop = await db.Properties.FirstAsync(p => p.Id == selectedPropId.Value, ct);
            var state = await VerificationAndFraudEngine.EnsureStateAsync(db, prop, currentUser.Email ?? "User", ct);
            await VerificationAndFraudEngine.SyncVerificationLevelAsync(db, prop, state, currentUser.Email ?? "User", ct);
            var acct = prop.AccountId.HasValue
                ? await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == prop.AccountId.Value, ct)
                : null;
            activeDto = VerificationAndFraudEngine.ToDto(prop, state, acct);
        }

        var vaultDocs = await db.EncryptedVerificationDocuments.AsNoTracking()
            .Where(d => !d.IsDeleted && d.PropertyId.HasValue && accessible.Contains(d.PropertyId.Value))
            .OrderByDescending(d => d.CreatedAt)
            .Take(50)
            .Select(d => new VaultDocumentSummaryDto(
                d.Id, d.PropertyId!.Value, d.DocumentType, d.Title, d.FileName, d.ContentType,
                d.IsEncrypted, d.RetentionDays, d.RetainUntilUtc, d.PurgedAtUtc,
                d.AccessCount, d.LastAccessedBy, d.LastAccessedAtUtc, d.UploadedBy, d.CreatedAt))
            .ToListAsync(ct);

        var flagQuery = db.FraudFlagRecords.AsNoTracking().AsQueryable();
        if (!canModerate)
            flagQuery = flagQuery.Where(f => f.PropertyId.HasValue && accessible.Contains(f.PropertyId.Value));

        var flags = await flagQuery
            .OrderByDescending(f => f.CreatedAt)
            .Take(50)
            .Select(f => new FraudFlagDto(
                f.Id, f.AccountId, f.PropertyId, f.RuleCode, f.Severity, f.Status,
                f.Description, f.AccountPausedForReview, f.ReviewedBy, f.ReviewedAtUtc,
                f.ReviewNotes, f.CreatedAt))
            .ToListAsync(ct);

        return new VerificationOverviewDto(activeDto, props, vaultDocs, flags, canModerate);
    }
}

public class RunPropertyIdCheckHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IIdentityVerificationProvider idVerifier,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<RunPropertyIdCheckCommand, PropertyVerificationStateDto>
{
    public async Task<PropertyVerificationStateDto> Handle(RunPropertyIdCheckCommand request, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var actor = currentUser.Email ?? currentUser.UserId ?? "Owner";
        var state = await VerificationAndFraudEngine.EnsureStateAsync(db, prop, actor, ct);

        var res = await idVerifier.VerifyIdentityAsync(request.IdType, request.IdNumber, request.DeclaredFullName, ct);
        var sha = VaultCryptoHelper.Sha256Hex(request.IdNumber);
        state.RecordIdVerification(request.IdType, res.MaskedIdNumber, sha, res.MatchedLegalName, res.ProviderName, res.ProviderReference, res.Verified, actor);
        await db.SaveChangesAsync(ct);

        await VerificationAndFraudEngine.EvaluateRulesAsync(db, prop, state, smsGateway, actor, ct);
        await VerificationAndFraudEngine.SyncVerificationLevelAsync(db, prop, state, actor, ct);

        var acct = prop.AccountId.HasValue
            ? await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == prop.AccountId.Value, ct)
            : null;
        return VerificationAndFraudEngine.ToDto(prop, state, acct);
    }
}

public class UploadEncryptedVerificationDocHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<UploadEncryptedVerificationDocCommand, VaultDocumentSummaryDto>
{
    public async Task<VaultDocumentSummaryDto> Handle(UploadEncryptedVerificationDocCommand request, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var acctId = prop.AccountId ?? (await SetupAccessHelper.EnsureAccountForPropertyAsync(db, prop, currentUser, ct))?.Id ?? Guid.Empty;
        var actor = currentUser.Email ?? currentUser.UserId ?? "Owner";

        var retSetting = await db.SystemSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "DocumentVaultRetentionDays", ct);
        var retentionDays = request.RetentionDaysOverride
            ?? (retSetting != null && int.TryParse(retSetting.Value, out var r) && r >= 30 ? r : 2555);

        var (cipher, nonce, tag) = VaultCryptoHelper.Encrypt(request.PlaintextDataUrl);
        var vaultDoc = EncryptedVerificationDocument.Create(
            acctId, prop.Id, null, request.DocumentType, request.Title, request.FileName,
            request.ContentType, cipher, nonce, tag, retentionDays, actor);
        db.EncryptedVerificationDocuments.Add(vaultDoc);

        var state = await VerificationAndFraudEngine.EnsureStateAsync(db, prop, actor, ct);
        if (request.DocumentType is VerificationDocType.TitleDeed or VerificationDocType.ManagementMandate or VerificationDocType.CertificateOfIncorporation or VerificationDocType.UtilityBill or VerificationDocType.MeterAgreement)
        {
            var autoApprove = currentUser.IsInRole("Admin") || currentUser.IsInRole("SalesLead");
            state.AttachProofDocument(vaultDoc.Id, autoApprove, actor);
        }
        else if (request.DocumentType == VerificationDocType.VacancyPhoto)
        {
            var winSetting = await db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == "VacancyPhotoWindowDays", ct);
            var winDays = winSetting != null && int.TryParse(winSetting.Value, out var w) && w > 0 ? w : PropertyVerificationState.DefaultVacancyPhotoWindowDays;
            state.RecordDatedVacancyPhoto(winDays, actor);
        }

        await db.SaveChangesAsync(ct);
        await VerificationAndFraudEngine.EvaluateRulesAsync(db, prop, state, smsGateway, actor, ct);
        await VerificationAndFraudEngine.SyncVerificationLevelAsync(db, prop, state, actor, ct);

        return new VaultDocumentSummaryDto(
            vaultDoc.Id, prop.Id, vaultDoc.DocumentType, vaultDoc.Title, vaultDoc.FileName,
            vaultDoc.ContentType, vaultDoc.IsEncrypted, vaultDoc.RetentionDays, vaultDoc.RetainUntilUtc,
            vaultDoc.PurgedAtUtc, vaultDoc.AccessCount, vaultDoc.LastAccessedBy, vaultDoc.LastAccessedAtUtc,
            vaultDoc.UploadedBy, vaultDoc.CreatedAt);
    }
}

public class ReviewVerificationProofHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<ReviewVerificationProofCommand, PropertyVerificationStateDto>
{
    public async Task<PropertyVerificationStateDto> Handle(ReviewVerificationProofCommand request, CancellationToken ct)
    {
        if (!currentUser.IsInRole("Admin") && !currentUser.IsInRole("SalesLead"))
            throw new ForbiddenException("Only SpaceKC Compliance / Admin can approve ownership proof documents.");

        var prop = await db.Properties.FirstOrDefaultAsync(p => p.Id == request.PropertyId, ct)
            ?? throw new NotFoundException(nameof(Property), request.PropertyId);
        var actor = currentUser.Email ?? currentUser.UserId ?? "Compliance";
        var state = await VerificationAndFraudEngine.EnsureStateAsync(db, prop, actor, ct);

        state.ApproveProofOfRight(request.Approve, actor);
        await VerificationAndFraudEngine.EvaluateRulesAsync(db, prop, state, smsGateway, actor, ct);
        await VerificationAndFraudEngine.SyncVerificationLevelAsync(db, prop, state, actor, ct);

        var acct = prop.AccountId.HasValue
            ? await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == prop.AccountId.Value, ct)
            : null;
        return VerificationAndFraudEngine.ToDto(prop, state, acct);
    }
}

public class DecryptVerificationDocumentHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<DecryptVerificationDocumentQuery, DecryptedDocumentDto>
{
    public async Task<DecryptedDocumentDto> Handle(DecryptVerificationDocumentQuery request, CancellationToken ct)
    {
        // Limited access: strictly Admin, SalesLead, or the Property Owner (never Caretaker / Staff / Tenant / Accountant)
        var isAllowed = currentUser.IsInRole("Admin") || currentUser.IsInRole("SalesLead") || currentUser.IsInRole("Owner");
        if (!isAllowed)
            throw new ForbiddenException("Limited DPA Access: only Property Owners or SpaceKC Compliance can decrypt ID and ownership documents.");

        var doc = await db.EncryptedVerificationDocuments
            .FirstOrDefaultAsync(d => d.Id == request.DocumentId && !d.IsDeleted, ct)
            ?? throw new NotFoundException(nameof(EncryptedVerificationDocument), request.DocumentId);

        if (doc.PurgedAtUtc.HasValue)
            throw new ConflictException("Document payload was purged under the Data Protection Act retention schedule.");

        if (!currentUser.IsInRole("Admin") && !currentUser.IsInRole("SalesLead") &&
            doc.PropertyId.HasValue && !currentUser.HasPropertyAccess(doc.PropertyId.Value))
        {
            throw new ForbiddenException("You do not own the property associated with this verification document.");
        }

        var plaintext = VaultCryptoHelper.Decrypt(doc.CiphertextBase64, doc.NonceBase64, doc.AuthTagBase64);
        var actor = currentUser.Email ?? currentUser.UserId ?? "Compliance";
        doc.RecordAccess(actor);

        if (doc.PropertyId.HasValue)
        {
            db.PropertyActivities.Add(PropertyActivity.Log(
                doc.PropertyId.Value, doc.AccountId, "EncryptedDocumentAccessed",
                $"Decrypted {doc.DocumentType} '{doc.Title}'", actor));
        }

        await db.SaveChangesAsync(ct);
        return new DecryptedDocumentDto(doc.Id, doc.Title, doc.FileName, doc.ContentType, plaintext);
    }
}

public class PurgeExpiredVaultDocumentsHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<PurgeExpiredVaultDocumentsCommand, int>
{
    public async Task<int> Handle(PurgeExpiredVaultDocumentsCommand request, CancellationToken ct)
    {
        if (!currentUser.IsInRole("Admin") && !currentUser.IsInRole("SalesLead"))
            throw new ForbiddenException("Only Compliance / Admin can execute Data Protection Act retention purges.");

        var now = DateTime.UtcNow;
        var expired = await db.EncryptedVerificationDocuments
            .Where(d => !d.IsDeleted && d.PurgedAtUtc == null && d.RetainUntilUtc <= now)
            .ToListAsync(ct);

        var actor = currentUser.Email ?? "DpaRetentionJob";
        foreach (var d in expired)
            d.PurgeForRetention(actor);

        await db.SaveChangesAsync(ct);
        return expired.Count;
    }
}

public class EvaluatePropertyFraudRulesHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<EvaluatePropertyFraudRulesCommand, List<FraudFlagDto>>
{
    public async Task<List<FraudFlagDto>> Handle(EvaluatePropertyFraudRulesCommand request, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var actor = currentUser.Email ?? "FraudEngine";
        var state = await VerificationAndFraudEngine.EnsureStateAsync(db, prop, actor, ct);
        var raised = await VerificationAndFraudEngine.EvaluateRulesAsync(db, prop, state, smsGateway, actor, ct);

        return raised.Select(f => new FraudFlagDto(
            f.Id, f.AccountId, f.PropertyId, f.RuleCode, f.Severity, f.Status,
            f.Description, f.AccountPausedForReview, f.ReviewedBy, f.ReviewedAtUtc,
            f.ReviewNotes, f.CreatedAt)).ToList();
    }
}

public class ResolveFraudFlagHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<ResolveFraudFlagCommand, FraudFlagDto>
{
    public async Task<FraudFlagDto> Handle(ResolveFraudFlagCommand request, CancellationToken ct)
    {
        if (!currentUser.IsInRole("Admin") && !currentUser.IsInRole("SalesLead"))
            throw new ForbiddenException("Only SpaceKC Compliance / Admin can resolve fraud review flags.");

        var flag = await db.FraudFlagRecords.FirstOrDefaultAsync(f => f.Id == request.FlagId, ct)
            ?? throw new NotFoundException(nameof(FraudFlagRecord), request.FlagId);

        var actor = currentUser.Email ?? currentUser.UserId ?? "Compliance";
        flag.Resolve(request.Decision, request.Notes, actor);

        if (flag.AccountId.HasValue)
        {
            var remainingOpen = await db.FraudFlagRecords.AnyAsync(
                f => f.Id != flag.Id && f.AccountId == flag.AccountId && f.Status == FraudFlagStatus.OpenUnderReview, ct);
            var acct = await db.Accounts.FirstOrDefaultAsync(a => a.Id == flag.AccountId.Value, ct);
            if (acct != null)
            {
                if (request.Decision == FraudFlagStatus.Cleared && !remainingOpen)
                    acct.ClearFraudSuspension(actor);
                else if (request.Decision == FraudFlagStatus.ConfirmedBlocked)
                    acct.PauseForFraudReview($"Blocked by compliance: {request.Notes ?? flag.RuleCode}", actor);
            }
        }

        await db.SaveChangesAsync(ct);

        return new FraudFlagDto(
            flag.Id, flag.AccountId, flag.PropertyId, flag.RuleCode, flag.Severity, flag.Status,
            flag.Description, flag.AccountPausedForReview, flag.ReviewedBy, flag.ReviewedAtUtc,
            flag.ReviewNotes, flag.CreatedAt);
    }
}
