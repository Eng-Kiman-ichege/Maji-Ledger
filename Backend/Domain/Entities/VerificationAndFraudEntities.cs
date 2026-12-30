using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Encrypted verification &amp; ownership document vault governed by Data Protection Act
/// limited-access logging and retention expiry deletion dates.
/// </summary>
public class EncryptedVerificationDocument : AuditableEntity
{
    public Guid AccountId { get; private set; }
    public Guid? PropertyId { get; private set; }
    public Guid? PersonId { get; private set; }

    public VerificationDocType DocumentType { get; private set; }
    public string Title { get; private set; } = default!;
    public string FileName { get; private set; } = default!;
    public string ContentType { get; private set; } = default!;

    // AES-256-GCM encrypted payload (never stored in plaintext)
    public string CiphertextBase64 { get; private set; } = default!;
    public string NonceBase64 { get; private set; } = default!;
    public string AuthTagBase64 { get; private set; } = default!;
    public bool IsEncrypted { get; private set; } = true;

    public int RetentionDays { get; private set; } = 2555;
    public DateTime RetainUntilUtc { get; private set; }
    public DateTime? PurgedAtUtc { get; private set; }
    public string? PurgedBy { get; private set; }

    public string? LastAccessedBy { get; private set; }
    public DateTime? LastAccessedAtUtc { get; private set; }
    public int AccessCount { get; private set; }
    public string UploadedBy { get; private set; } = default!;

    private EncryptedVerificationDocument() { }

    public static EncryptedVerificationDocument Create(
        Guid accountId,
        Guid? propertyId,
        Guid? personId,
        VerificationDocType documentType,
        string title,
        string fileName,
        string contentType,
        string ciphertextBase64,
        string nonceBase64,
        string authTagBase64,
        int retentionDays,
        string uploadedBy)
    {
        var retainDays = Math.Max(30, retentionDays);
        return new EncryptedVerificationDocument
        {
            AccountId = accountId,
            PropertyId = propertyId,
            PersonId = personId,
            DocumentType = documentType,
            Title = title.Trim(),
            FileName = fileName.Trim(),
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType.Trim(),
            CiphertextBase64 = ciphertextBase64,
            NonceBase64 = nonceBase64,
            AuthTagBase64 = authTagBase64,
            IsEncrypted = true,
            RetentionDays = retainDays,
            RetainUntilUtc = DateTime.UtcNow.AddDays(retainDays),
            UploadedBy = uploadedBy,
            CreatedBy = uploadedBy
        };
    }

    public void RecordAccess(string actor)
    {
        LastAccessedBy = actor;
        LastAccessedAtUtc = DateTime.UtcNow;
        AccessCount++;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void PurgeForRetention(string actor)
    {
        CiphertextBase64 = "[PURGED_DPA_RETENTION]";
        NonceBase64 = string.Empty;
        AuthTagBase64 = string.Empty;
        PurgedAtUtc = DateTime.UtcNow;
        PurgedBy = actor;
        SoftDelete(actor);
    }
}

/// <summary>
/// Tracks property Verification Levels 1-3:
/// Level 1 (self-sign-up phone confirmed), Level 2 (ID check + proof of right + payout name match OR meter install),
/// Level 3 (Level 2 + dated vacancy photos within configured window).
/// </summary>
public class PropertyVerificationState : AuditableEntity
{
    public const int DefaultVacancyPhotoWindowDays = 14;

    public Guid PropertyId { get; private set; }
    public Guid? AccountId { get; private set; }

    public int VerificationLevel { get; private set; } = 1;

    // 1. Provider ID Check
    public bool IdCheckPassed { get; private set; }
    public string? IdDocumentType { get; private set; }
    public string? IdNumberMasked { get; private set; }
    public string? IdNumberSha256 { get; private set; }
    public string? VerifiedLegalName { get; private set; }
    public string? IdProviderName { get; private set; }
    public string? IdProviderReference { get; private set; }
    public DateTime? IdCheckedAtUtc { get; private set; }

    // 2. Proof of Right to Manage / Ownership
    public bool ProofOfRightSubmitted { get; private set; }
    public bool ProofOfRightApproved { get; private set; }
    public Guid? ProofVaultDocumentId { get; private set; }
    public string? ProofApprovedBy { get; private set; }
    public DateTime? ProofApprovedAtUtc { get; private set; }

    // 3. Payout Name Match against Verified Owner Name
    public bool PayoutNameMatched { get; private set; }
    public string? PayoutAccountNameSnapshot { get; private set; }
    public int PayoutNameMatchScorePercent { get; private set; }

    // 4. Dated Vacancy Photos Window
    public int VacancyPhotoWindowDays { get; private set; } = DefaultVacancyPhotoWindowDays;
    public DateTime? LatestVacancyPhotoAtUtc { get; private set; }
    public int VacancyPhotoCount { get; private set; }

    public Property Property { get; private set; } = default!;

    private PropertyVerificationState() { }

    public static PropertyVerificationState CreateDefault(Guid propertyId, Guid? accountId, string actor)
    {
        return new PropertyVerificationState
        {
            PropertyId = propertyId,
            AccountId = accountId,
            VerificationLevel = 1,
            VacancyPhotoWindowDays = DefaultVacancyPhotoWindowDays,
            CreatedBy = actor
        };
    }

    public void RecordIdVerification(
        string idType,
        string maskedId,
        string idSha256,
        string legalName,
        string providerName,
        string providerRef,
        bool passed,
        string actor)
    {
        IdDocumentType = idType;
        IdNumberMasked = maskedId;
        IdNumberSha256 = idSha256;
        VerifiedLegalName = legalName;
        IdProviderName = providerName;
        IdProviderReference = providerRef;
        IdCheckPassed = passed;
        IdCheckedAtUtc = DateTime.UtcNow;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void AttachProofDocument(Guid vaultDocId, bool autoApprove, string actor)
    {
        ProofOfRightSubmitted = true;
        ProofVaultDocumentId = vaultDocId;
        if (autoApprove)
        {
            ProofOfRightApproved = true;
            ProofApprovedBy = actor;
            ProofApprovedAtUtc = DateTime.UtcNow;
        }
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void ApproveProofOfRight(bool approve, string reviewer)
    {
        ProofOfRightApproved = approve;
        ProofApprovedBy = reviewer;
        ProofApprovedAtUtc = DateTime.UtcNow;
        UpdatedBy = reviewer;
        MarkUpdated();
    }

    public void EvaluatePayoutNameMatch(string? payoutName, string actor)
    {
        PayoutAccountNameSnapshot = string.IsNullOrWhiteSpace(payoutName) ? null : payoutName.Trim();
        if (string.IsNullOrWhiteSpace(VerifiedLegalName) || string.IsNullOrWhiteSpace(payoutName))
        {
            PayoutNameMatched = false;
            PayoutNameMatchScorePercent = 0;
        }
        else
        {
            var idTokens = VerifiedLegalName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(t => t.ToLowerInvariant()).ToHashSet();
            var payTokens = payoutName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(t => t.ToLowerInvariant()).ToHashSet();

            var common = idTokens.Intersect(payTokens).Count();
            var minCount = Math.Max(1, Math.Min(idTokens.Count, payTokens.Count));
            var score = (int)Math.Round(common * 100.0 / minCount);
            PayoutNameMatchScorePercent = Math.Min(100, score);
            PayoutNameMatched = common >= 1 && score >= 50;
        }

        UpdatedBy = actor;
        MarkUpdated();
    }

    public void RecordDatedVacancyPhoto(int windowDays, string actor)
    {
        VacancyPhotoWindowDays = Math.Max(1, windowDays);
        LatestVacancyPhotoAtUtc = DateTime.UtcNow;
        VacancyPhotoCount++;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public int RecalculateLevel(bool metersInstalledLive, DateTime nowUtc, int? windowDaysOverride = null)
    {
        if (windowDaysOverride.HasValue)
            VacancyPhotoWindowDays = Math.Max(1, windowDaysOverride.Value);

        var level2ByKyc = IdCheckPassed && ProofOfRightApproved && PayoutNameMatched;
        var isLevel2 = metersInstalledLive || level2ByKyc;

        var hasFreshVacancyPhoto = VacancyPhotoCount > 0 &&
                                   LatestVacancyPhotoAtUtc.HasValue &&
                                   nowUtc - LatestVacancyPhotoAtUtc.Value <= TimeSpan.FromDays(VacancyPhotoWindowDays);

        VerificationLevel = isLevel2 ? (hasFreshVacancyPhoto ? 3 : 2) : 1;
        return VerificationLevel;
    }
}

/// <summary>
/// Red-flag compliance / fraud rule finding that pauses an account for review until cleared or blocked.
/// </summary>
public class FraudFlagRecord : AuditableEntity
{
    public Guid? AccountId { get; private set; }
    public Guid? PropertyId { get; private set; }
    public string RuleCode { get; private set; } = default!;
    public FraudFlagSeverity Severity { get; private set; } = FraudFlagSeverity.Medium;
    public FraudFlagStatus Status { get; private set; } = FraudFlagStatus.OpenUnderReview;
    public string Description { get; private set; } = default!;
    public string? EvidenceJson { get; private set; }
    public bool AccountPausedForReview { get; private set; }
    public string? ReviewedBy { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public string? ReviewNotes { get; private set; }

    private FraudFlagRecord() { }

    public static FraudFlagRecord Raise(
        Guid? accountId,
        Guid? propertyId,
        string ruleCode,
        FraudFlagSeverity severity,
        string description,
        bool pauseAccount,
        string? evidenceJson = null,
        string actor = "FraudEngine")
    {
        return new FraudFlagRecord
        {
            AccountId = accountId,
            PropertyId = propertyId,
            RuleCode = ruleCode.Trim().ToUpperInvariant(),
            Severity = severity,
            Status = FraudFlagStatus.OpenUnderReview,
            Description = description.Trim(),
            EvidenceJson = evidenceJson,
            AccountPausedForReview = pauseAccount,
            CreatedBy = actor
        };
    }

    public void Resolve(FraudFlagStatus decision, string? notes, string reviewer)
    {
        Status = decision;
        ReviewNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        ReviewedBy = reviewer;
        ReviewedAtUtc = DateTime.UtcNow;
        UpdatedBy = reviewer;
        MarkUpdated();
    }
}
