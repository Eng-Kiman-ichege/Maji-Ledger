using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Standalone Mooveinn landlord/agent login profile, strictly separated from MajiLedger portal auth,
/// while automatically linking to MajiLedger Person & Account records by E.164 phone number (+2547...).
/// </summary>
public class MooveinnListerProfile : AuditableEntity
{
    public string PhoneE164 { get; private set; } = default!;
    public string FullName { get; private set; } = default!;
    public string? Email { get; private set; }
    public string PasswordHash { get; private set; } = default!;

    // Optional link to MajiLedger canonical identity (matched by PhoneE164, separate logins preserved)
    public Guid? LinkedPersonId { get; private set; }
    public Guid? LinkedAccountId { get; private set; }

    // ID & GPS Pin verification required for standalone publishing
    public bool IdCheckPassed { get; private set; }
    public string? IdDocumentType { get; private set; }
    public string? IdNumberMasked { get; private set; }
    public string? IdNumberSha256 { get; private set; }
    public string? VerifiedLegalName { get; private set; }
    public string? IdProviderReference { get; private set; }

    public double? PinLatitude { get; private set; }
    public double? PinLongitude { get; private set; }
    public DateTime? PinConfirmedAtUtc { get; private set; }

    // Trust, review & moderation state
    public bool FirstListingApproved { get; private set; }
    public bool IsSuspendedForReview { get; private set; }
    public string? SuspensionReason { get; private set; }
    public int ReportCount { get; private set; }

    // MajiLedger invitation tracking
    public DateTime? InvitedToMajiLedgerAtUtc { get; private set; }
    public string? InvitedBy { get; private set; }
    public DateTime? LastLoginAtUtc { get; private set; }

    private MooveinnListerProfile() { }

    public static MooveinnListerProfile Create(
        string phoneE164,
        string fullName,
        string passwordHash,
        string? email = null,
        Guid? linkedPersonId = null,
        Guid? linkedAccountId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(phoneE164);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        return new MooveinnListerProfile
        {
            PhoneE164 = phoneE164.Trim(),
            FullName = fullName.Trim(),
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant(),
            PasswordHash = passwordHash,
            LinkedPersonId = linkedPersonId,
            LinkedAccountId = linkedAccountId,
            CreatedBy = phoneE164.Trim()
        };
    }

    public void LinkMajiLedgerRecords(Guid? personId, Guid? accountId, string actor)
    {
        if (personId.HasValue) LinkedPersonId = personId;
        if (accountId.HasValue) LinkedAccountId = accountId;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void RecordIdAndPinVerification(
        string idType,
        string idMasked,
        string idSha256,
        string legalName,
        string providerRef,
        bool idPassed,
        decimal? latitude,
        decimal? longitude,
        string actor)
    {
        IdDocumentType = idType;
        IdNumberMasked = idMasked;
        IdNumberSha256 = idSha256;
        VerifiedLegalName = legalName;
        IdProviderReference = providerRef;
        IdCheckPassed = idPassed;
        if (latitude.HasValue && longitude.HasValue)
        {
            PinLatitude = (double)latitude.Value;
            PinLongitude = (double)longitude.Value;
            PinConfirmedAtUtc = DateTime.UtcNow;
        }
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void MarkFirstListingApproved(string reviewer)
    {
        FirstListingApproved = true;
        IsSuspendedForReview = false;
        SuspensionReason = null;
        UpdatedBy = reviewer;
        MarkUpdated();
    }

    public void IncrementReports(string reason, string actor, int autoSuspendThreshold = 5)
    {
        ReportCount++;
        if (ReportCount >= autoSuspendThreshold)
        {
            IsSuspendedForReview = true;
            SuspensionReason = $"Standalone lister paused after {ReportCount} listing reports: {reason}";
        }
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void MarkInvitedToMajiLedger(string actor)
    {
        InvitedToMajiLedgerAtUtc = DateTime.UtcNow;
        InvitedBy = actor;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void RecordLogin()
    {
        LastLoginAtUtc = DateTime.UtcNow;
    }

    public void SetSuspension(bool suspended, string? reason, string actor)
    {
        IsSuspendedForReview = suspended;
        SuspensionReason = suspended ? reason : null;
        UpdatedBy = actor;
        MarkUpdated();
    }
}

/// <summary>
/// Unified Mooveinn vacancy listing record serving MajiLedger synced units, caretaker suggestions,
/// and standalone lister postings from one shared database table.
/// </summary>
public class MooveinnListing : AuditableEntity
{
    public const int DefaultExpiryDays = 30;

    public MooveinnListingSource Source { get; private set; }
    public MooveinnListingStatus Status { get; private set; }

    public Guid? PropertyId { get; private set; }
    public Guid? ApartmentId { get; private set; }
    public Guid? StandaloneListerId { get; private set; }

    // Canonical phone linking MajiLedger and Mooveinn records
    public string ContactPhoneE164 { get; private set; } = default!;
    public string ContactName { get; private set; } = default!;

    public string Title { get; private set; } = default!;
    public string? Description { get; private set; }
    public string County { get; private set; } = default!;
    public string Town { get; private set; } = default!;
    public string EstateOrArea { get; private set; } = default!;
    public string? UnitNumberLabel { get; private set; }
    public int Bedrooms { get; private set; } = 1;
    public decimal MonthlyRentKes { get; private set; }
    public decimal DepositKes { get; private set; }
    public string WaterBillingSummary { get; private set; } = "Sub-metered water";

    public double? PinLatitude { get; private set; }
    public double? PinLongitude { get; private set; }

    // Verification & Badges (synced from PropertyVerificationState or standalone ID+Pin check)
    public int VerificationLevel { get; private set; }
    public string VerificationBadge { get; private set; } = "Unverified";
    public bool HasDatedVacancyPhotos { get; private set; }
    public DateTime? VacancyPhotoTakenAtUtc { get; private set; }
    public string PhotosJson { get; private set; } = "[]";

    // Caretaker suggestion + Moderation + Auto-Expiry + Reports
    public string? SuggestedByName { get; private set; }
    public string? SuggestedByPhoneE164 { get; private set; }
    public string? ApprovedBy { get; private set; }
    public DateTime? ApprovedAtUtc { get; private set; }
    public DateTime? PublishedAtUtc { get; private set; }
    public DateTime? ExpiresAtUtc { get; private set; }
    public DateTime? ClosedAtUtc { get; private set; }
    public string? ClosedReason { get; private set; }
    public int ReportCount { get; private set; }
    public string ReportsJson { get; private set; } = "[]";

    public Property? Property { get; private set; }
    public Apartment? Apartment { get; private set; }
    public MooveinnListerProfile? StandaloneLister { get; private set; }

    private MooveinnListing() { }

    public static MooveinnListing CreateMajiLedgerOrCaretaker(
        MooveinnListingSource source,
        Guid propertyId,
        Guid apartmentId,
        string contactPhoneE164,
        string contactName,
        string title,
        string? description,
        string county,
        string town,
        string estateOrArea,
        string unitNumberLabel,
        int bedrooms,
        decimal monthlyRentKes,
        decimal depositKes,
        string waterBillingSummary,
        double? pinLatitude,
        double? pinLongitude,
        int verificationLevel,
        string verificationBadge,
        bool hasDatedVacancyPhotos,
        DateTime? vacancyPhotoTakenAtUtc,
        string photosJson,
        bool isCaretakerSuggestion,
        string? suggestedByName,
        string? suggestedByPhoneE164,
        int expiryDays,
        string actor)
    {
        var now = DateTime.UtcNow;
        return new MooveinnListing
        {
            Source = source,
            Status = isCaretakerSuggestion ? MooveinnListingStatus.PendingReview : MooveinnListingStatus.Active,
            PropertyId = propertyId,
            ApartmentId = apartmentId,
            ContactPhoneE164 = contactPhoneE164.Trim(),
            ContactName = contactName.Trim(),
            Title = title.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            County = string.IsNullOrWhiteSpace(county) ? "Nairobi" : county.Trim(),
            Town = string.IsNullOrWhiteSpace(town) ? estateOrArea.Trim() : town.Trim(),
            EstateOrArea = estateOrArea.Trim(),
            UnitNumberLabel = unitNumberLabel.Trim(),
            Bedrooms = Math.Max(0, bedrooms),
            MonthlyRentKes = Math.Max(0, monthlyRentKes),
            DepositKes = Math.Max(0, depositKes),
            WaterBillingSummary = string.IsNullOrWhiteSpace(waterBillingSummary) ? "Prepaid water meter" : waterBillingSummary.Trim(),
            PinLatitude = pinLatitude,
            PinLongitude = pinLongitude,
            VerificationLevel = verificationLevel,
            VerificationBadge = verificationBadge,
            HasDatedVacancyPhotos = hasDatedVacancyPhotos,
            VacancyPhotoTakenAtUtc = vacancyPhotoTakenAtUtc,
            PhotosJson = string.IsNullOrWhiteSpace(photosJson) ? "[]" : photosJson,
            SuggestedByName = suggestedByName,
            SuggestedByPhoneE164 = suggestedByPhoneE164,
            ApprovedBy = isCaretakerSuggestion ? null : actor,
            ApprovedAtUtc = isCaretakerSuggestion ? null : now,
            PublishedAtUtc = isCaretakerSuggestion ? null : now,
            ExpiresAtUtc = isCaretakerSuggestion ? null : now.AddDays(Math.Max(1, expiryDays)),
            CreatedBy = actor
        };
    }

    public static MooveinnListing CreateStandalone(
        Guid standaloneListerId,
        Guid? linkedPropertyId,
        string contactPhoneE164,
        string contactName,
        string title,
        string? description,
        string county,
        string town,
        string estateOrArea,
        string? unitNumberLabel,
        int bedrooms,
        decimal monthlyRentKes,
        decimal depositKes,
        string waterBillingSummary,
        double pinLatitude,
        double pinLongitude,
        int verificationLevel,
        string verificationBadge,
        bool hasDatedVacancyPhotos,
        DateTime? vacancyPhotoTakenAtUtc,
        string photosJson,
        bool requiresFirstListingReview,
        int expiryDays,
        string actor)
    {
        var now = DateTime.UtcNow;
        return new MooveinnListing
        {
            Source = MooveinnListingSource.StandaloneLister,
            Status = requiresFirstListingReview ? MooveinnListingStatus.PendingReview : MooveinnListingStatus.Active,
            StandaloneListerId = standaloneListerId,
            PropertyId = linkedPropertyId,
            ContactPhoneE164 = contactPhoneE164.Trim(),
            ContactName = contactName.Trim(),
            Title = title.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            County = string.IsNullOrWhiteSpace(county) ? "Nairobi" : county.Trim(),
            Town = string.IsNullOrWhiteSpace(town) ? estateOrArea.Trim() : town.Trim(),
            EstateOrArea = estateOrArea.Trim(),
            UnitNumberLabel = string.IsNullOrWhiteSpace(unitNumberLabel) ? null : unitNumberLabel.Trim(),
            Bedrooms = Math.Max(0, bedrooms),
            MonthlyRentKes = Math.Max(0, monthlyRentKes),
            DepositKes = Math.Max(0, depositKes),
            WaterBillingSummary = string.IsNullOrWhiteSpace(waterBillingSummary) ? "Direct billing" : waterBillingSummary.Trim(),
            PinLatitude = pinLatitude,
            PinLongitude = pinLongitude,
            VerificationLevel = verificationLevel,
            VerificationBadge = verificationBadge,
            HasDatedVacancyPhotos = hasDatedVacancyPhotos,
            VacancyPhotoTakenAtUtc = vacancyPhotoTakenAtUtc,
            PhotosJson = string.IsNullOrWhiteSpace(photosJson) ? "[]" : photosJson,
            ApprovedBy = requiresFirstListingReview ? null : actor,
            ApprovedAtUtc = requiresFirstListingReview ? null : now,
            PublishedAtUtc = requiresFirstListingReview ? null : now,
            ExpiresAtUtc = requiresFirstListingReview ? null : now.AddDays(Math.Max(1, expiryDays)),
            CreatedBy = actor
        };
    }

    public void ApproveAndActivate(int expiryDays, string reviewer)
    {
        var now = DateTime.UtcNow;
        Status = MooveinnListingStatus.Active;
        ApprovedBy = reviewer;
        ApprovedAtUtc = now;
        PublishedAtUtc ??= now;
        ExpiresAtUtc = now.AddDays(Math.Max(1, expiryDays));
        ClosedAtUtc = null;
        ClosedReason = null;
        UpdatedBy = reviewer;
        MarkUpdated();
    }

    public void RefreshVerificationBadge(int level, string badge, bool hasDatedPhotos, DateTime? photoTakenAtUtc, string actor)
    {
        VerificationLevel = level;
        VerificationBadge = badge;
        HasDatedVacancyPhotos = hasDatedPhotos;
        if (photoTakenAtUtc.HasValue) VacancyPhotoTakenAtUtc = photoTakenAtUtc;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void LinkProperty(Guid propertyId, string actor)
    {
        PropertyId ??= propertyId;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void Renew(int expiryDays, string actor)
    {
        var now = DateTime.UtcNow;
        Status = MooveinnListingStatus.Active;
        ExpiresAtUtc = now.AddDays(Math.Max(1, expiryDays));
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void MarkExpired(string actor)
    {
        if (Status == MooveinnListingStatus.Active)
        {
            Status = MooveinnListingStatus.Expired;
            ClosedAtUtc = DateTime.UtcNow;
            ClosedReason = "Listing expired automatically after configured window.";
            UpdatedBy = actor;
            MarkUpdated();
        }
    }

    public void CloseTenantPlaced(string actor, string? reason = null)
    {
        Status = MooveinnListingStatus.ClosedTenantPlaced;
        ClosedAtUtc = DateTime.UtcNow;
        ClosedReason = string.IsNullOrWhiteSpace(reason) ? "Auto-closed: tenant added to unit." : reason;
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void RecordReport(string updatedReportsJson, string actor, int autoSuspendThreshold = 3)
    {
        ReportCount++;
        ReportsJson = updatedReportsJson;
        if (ReportCount >= autoSuspendThreshold)
        {
            Status = MooveinnListingStatus.Suspended;
            ClosedAtUtc = DateTime.UtcNow;
            ClosedReason = $"Auto-suspended after {ReportCount} house-hunter reports.";
        }
        UpdatedBy = actor;
        MarkUpdated();
    }

    public void Suspend(string reason, string actor)
    {
        Status = MooveinnListingStatus.Suspended;
        ClosedAtUtc = DateTime.UtcNow;
        ClosedReason = reason;
        UpdatedBy = actor;
        MarkUpdated();
    }
}

/// <summary>
/// House-hunter enquiry submitted from Mooveinn that flows directly into the MajiLedger dashboard inbox.
/// </summary>
public class MooveinnEnquiry : AuditableEntity
{
    public Guid ListingId { get; private set; }
    public Guid? PropertyId { get; private set; }
    public Guid? ApartmentId { get; private set; }
    public Guid? StandaloneListerId { get; private set; }

    public string ProspectName { get; private set; } = default!;
    public string ProspectPhoneE164 { get; private set; } = default!;
    public DateTime? PreferredMoveInDateUtc { get; private set; }
    public string Message { get; private set; } = default!;
    public MooveinnEnquiryStatus Status { get; private set; } = MooveinnEnquiryStatus.New;
    public string? InternalNotes { get; private set; }
    public DateTime? RespondedAtUtc { get; private set; }
    public string? RespondedBy { get; private set; }

    public MooveinnListing Listing { get; private set; } = default!;

    private MooveinnEnquiry() { }

    public static MooveinnEnquiry Create(
        Guid listingId,
        Guid? propertyId,
        Guid? apartmentId,
        Guid? standaloneListerId,
        string prospectName,
        string prospectPhoneE164,
        DateTime? preferredMoveInDateUtc,
        string message)
    {
        return new MooveinnEnquiry
        {
            ListingId = listingId,
            PropertyId = propertyId,
            ApartmentId = apartmentId,
            StandaloneListerId = standaloneListerId,
            ProspectName = prospectName.Trim(),
            ProspectPhoneE164 = prospectPhoneE164.Trim(),
            PreferredMoveInDateUtc = preferredMoveInDateUtc,
            Message = string.IsNullOrWhiteSpace(message) ? "Interested in viewing this unit." : message.Trim(),
            Status = MooveinnEnquiryStatus.New,
            CreatedBy = prospectPhoneE164.Trim()
        };
    }

    public void UpdateStatus(MooveinnEnquiryStatus status, string? notes, string actor)
    {
        Status = status;
        if (!string.IsNullOrWhiteSpace(notes)) InternalNotes = notes.Trim();
        RespondedAtUtc = DateTime.UtcNow;
        RespondedBy = actor;
        UpdatedBy = actor;
        MarkUpdated();
    }
}
