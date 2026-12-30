using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Application.Features.Verification;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.Mooveinn;

// ── Shared Lifecycle & Verification Badge Helpers ─────────────────────────────

public static class MooveinnLifecycleHelper
{
    public static string ComputeBadge(int verificationLevel, bool hasDatedVacancyPhotos)
    {
        if (verificationLevel >= 3 && hasDatedVacancyPhotos)
            return "Mooveinn Verified Gold (L3 + Dated Photos)";
        if (verificationLevel >= 2)
            return "MajiLedger Verified Building (L2)";
        if (verificationLevel >= 1)
            return "ID & Pin Checked (L1)";
        return "Unverified";
    }

    public static async Task<int> ResolveExpiryDaysAsync(IApplicationDbContext db, CancellationToken ct)
    {
        var setting = await db.SystemSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "MooveinnStandaloneExpiryDays" || s.Key == "Mooveinn:StandaloneExpiryDays", ct);
        return setting != null && int.TryParse(setting.Value, out var days) && days > 0
            ? days
            : MooveinnListing.DefaultExpiryDays;
    }

    /// <summary>
    /// Automatically closes any active or pending Mooveinn vacancy listings for an apartment
    /// the moment a tenant is placed/renewed in that unit.
    /// </summary>
    public static async Task<int> AutoCloseForUnitAsync(
        IApplicationDbContext db,
        Guid apartmentId,
        string actor,
        CancellationToken ct = default)
    {
        var listings = await db.MooveinnListings
            .Where(l => l.ApartmentId == apartmentId
                        && (l.Status == MooveinnListingStatus.Active
                            || l.Status == MooveinnListingStatus.PendingReview
                            || l.Status == MooveinnListingStatus.Draft))
            .ToListAsync(ct);

        if (listings.Count == 0) return 0;

        foreach (var listing in listings)
            listing.CloseTenantPlaced(actor, "Auto-closed: tenant placed into unit on MajiLedger.");

        return listings.Count;
    }

    /// <summary>
    /// Sweeps active listings whose ExpiresAtUtc has passed and transitions them to Expired.
    /// </summary>
    public static async Task<int> ExpireOverdueListingsAsync(IApplicationDbContext db, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var expired = await db.MooveinnListings
            .Where(l => l.Status == MooveinnListingStatus.Active && l.ExpiresAtUtc != null && l.ExpiresAtUtc <= now)
            .ToListAsync(ct);

        if (expired.Count == 0) return 0;

        foreach (var l in expired)
            l.MarkExpired("system-expiry");

        await db.SaveChangesAsync(ct);
        return expired.Count;
    }

    public static bool HasFreshVacancyPhoto(PropertyVerificationState? vs) =>
        vs != null
        && vs.VacancyPhotoCount > 0
        && vs.LatestVacancyPhotoAtUtc.HasValue
        && DateTime.UtcNow - vs.LatestVacancyPhotoAtUtc.Value <= TimeSpan.FromDays(Math.Max(1, vs.VacancyPhotoWindowDays));

    public static async Task<(Guid? PersonId, Guid? AccountId)> ResolveMajiLedgerPhoneLinksAsync(
        IApplicationDbContext db,
        string phoneE164,
        CancellationToken ct)
    {
        var person = await db.Persons.AsNoTracking()
            .FirstOrDefaultAsync(p => p.PhoneNumber == phoneE164 && p.IsActive, ct);
        if (person == null) return (null, null);

        var accountId = await db.Accounts.AsNoTracking()
            .Where(a => a.PrimaryPersonId == person.Id)
            .Select(a => (Guid?)a.Id)
            .FirstOrDefaultAsync(ct);

        accountId ??= await db.PropertyRoles.AsNoTracking()
            .Where(r => r.PersonId == person.Id && r.Status == PropertyRoleStatus.Active)
            .Select(r => (Guid?)r.AccountId)
            .FirstOrDefaultAsync(ct);

        return (person.Id, accountId);
    }

    public static async Task<bool> IsCaretakerOnlyOnPropertyAsync(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        Guid propertyId,
        CancellationToken ct)
    {
        if (currentUser.IsInRole("Admin") || currentUser.IsInRole("PlatformAdmin")) return false;
        if (!Guid.TryParse(currentUser.UserId, out var userId)) return false;

        var roles = await db.PropertyRoles.AsNoTracking()
            .Where(r => r.PropertyId == propertyId && r.ApplicationUserId == userId && r.Status == PropertyRoleStatus.Active)
            .Select(r => r.RoleType)
            .ToListAsync(ct);

        if (roles.Count == 0) return false;
        return roles.All(r => r == PropertyRoleType.Caretaker);
    }
}

// ── Standalone HMAC Session Helper (Isolated from MajiLedger JWT) ─────────────

public static class MooveinnStandaloneTokenHelper
{
    private static byte[] ResolveSecret()
    {
        var raw = Environment.GetEnvironmentVariable("MOOVEINN_TOKEN_SECRET")
                  ?? Environment.GetEnvironmentVariable("Jwt__SecretKey")
                  ?? "Mooveinn_Standalone_Session_Hmac_Secret_2027_Key!";
        return SHA256.HashData(Encoding.UTF8.GetBytes(raw));
    }

    public static string IssueToken(Guid listerId, string phoneE164, TimeSpan? ttl = null)
    {
        var exp = DateTimeOffset.UtcNow.Add(ttl ?? TimeSpan.FromDays(7)).ToUnixTimeSeconds();
        var payload = $"{listerId:N}|{phoneE164}|{exp}";
        var payloadB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload));
        using var hmac = new HMACSHA256(ResolveSecret());
        var sig = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(payloadB64)));
        return $"MVN.{payloadB64}.{sig}";
    }

    public static (Guid ListerId, string PhoneE164) ValidateToken(string? rawToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
            throw new ForbiddenException("Standalone Mooveinn session token is required.");

        var parts = rawToken.Trim().Split('.', 3);
        if (parts.Length != 3 || parts[0] != "MVN")
            throw new ForbiddenException("Invalid standalone Mooveinn session token.");

        using var hmac = new HMACSHA256(ResolveSecret());
        var expectedSig = hmac.ComputeHash(Encoding.UTF8.GetBytes(parts[1]));
        byte[] providedSig;
        try { providedSig = Convert.FromBase64String(parts[2]); }
        catch { throw new ForbiddenException("Malformed standalone Mooveinn session token."); }

        if (!CryptographicOperations.FixedTimeEquals(expectedSig, providedSig))
            throw new ForbiddenException("Standalone Mooveinn token signature mismatch.");

        var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(parts[1])).Split('|');
        if (decoded.Length != 3 || !Guid.TryParse(decoded[0], out var listerId) || !long.TryParse(decoded[2], out var exp))
            throw new ForbiddenException("Malformed standalone Mooveinn token payload.");

        if (DateTimeOffset.FromUnixTimeSeconds(exp) < DateTimeOffset.UtcNow)
            throw new ForbiddenException("Standalone Mooveinn session expired. Please sign in again.");

        return (listerId, decoded[1]);
    }
}

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record MooveinnListingDto(
    Guid Id,
    MooveinnListingSource Source,
    MooveinnListingStatus Status,
    Guid? PropertyId,
    Guid? ApartmentId,
    Guid? StandaloneListerId,
    string ContactPhoneE164,
    string ContactName,
    string Title,
    string? Description,
    string County,
    string Town,
    string EstateOrArea,
    string? UnitNumberLabel,
    int Bedrooms,
    decimal MonthlyRentKes,
    decimal DepositKes,
    string WaterBillingSummary,
    double? PinLatitude,
    double? PinLongitude,
    int VerificationLevel,
    string VerificationBadge,
    bool HasDatedVacancyPhotos,
    DateTime? VacancyPhotoTakenAtUtc,
    List<string> Photos,
    string? SuggestedByName,
    DateTime? PublishedAtUtc,
    DateTime? ExpiresAtUtc,
    DateTime? ClosedAtUtc,
    string? ClosedReason,
    int ReportCount,
    bool LinkedToMajiLedgerAccount,
    DateTime CreatedAt);

public record MooveinnEnquiryDto(
    Guid Id,
    Guid ListingId,
    string ListingTitle,
    Guid? PropertyId,
    Guid? ApartmentId,
    string? UnitNumberLabel,
    string ProspectName,
    string ProspectPhoneE164,
    DateTime? PreferredMoveInDateUtc,
    string Message,
    MooveinnEnquiryStatus Status,
    string? InternalNotes,
    DateTime CreatedAt);

public record VacantUnitPromptDto(
    Guid PropertyId,
    string PropertyName,
    Guid ApartmentId,
    string UnitNumber,
    string County,
    string Town,
    string EstateOrArea,
    decimal MonthlyRentKes,
    decimal DepositAmountKes,
    int PropertyVerificationLevel,
    bool HasRecentDatedVacancyPhotos,
    bool HasActiveListing,
    Guid? ExistingListingId,
    string? ExistingListingStatus);

public record MooveinnListerProfileDto(
    Guid Id,
    string PhoneE164,
    string FullName,
    string? Email,
    Guid? LinkedPersonId,
    Guid? LinkedAccountId,
    bool HasLinkedMajiLedgerRecord,
    bool IdCheckPassed,
    string? IdNumberMasked,
    string? VerifiedLegalName,
    double? PinLatitude,
    double? PinLongitude,
    bool FirstListingApproved,
    bool IsSuspendedForReview,
    string? SuspensionReason,
    int ReportCount,
    DateTime? InvitedToMajiLedgerAtUtc);

public record StandaloneAuthResponseDto(
    string StandaloneToken,
    MooveinnListerProfileDto Profile);

public record MooveinnDashboardOverviewDto(
    List<VacantUnitPromptDto> VacantUnitsPrompt,
    List<MooveinnListingDto> CaretakerSuggestions,
    List<MooveinnListingDto> MyListings,
    List<MooveinnListingDto> PendingStandaloneReviews,
    List<MooveinnListingDto> ReportedListings,
    List<MooveinnListerProfileDto> StandaloneListers,
    List<MooveinnEnquiryDto> Enquiries,
    int ConfiguredExpiryDays);

public record StandalonePortalOverviewDto(
    MooveinnListerProfileDto Profile,
    List<MooveinnListingDto> MyListings,
    List<MooveinnEnquiryDto> Enquiries,
    int ConfiguredExpiryDays);

// ── Mapping Helper ────────────────────────────────────────────────────────────

internal static class MooveinnMapper
{
    public static List<string> ParsePhotos(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<string>>(json) ?? []; }
        catch { return []; }
    }

    public static MooveinnListingDto ToDto(MooveinnListing x, bool linkedAccount = false) => new(
        x.Id, x.Source, x.Status, x.PropertyId, x.ApartmentId, x.StandaloneListerId,
        x.ContactPhoneE164, x.ContactName, x.Title, x.Description,
        x.County, x.Town, x.EstateOrArea, x.UnitNumberLabel, x.Bedrooms,
        x.MonthlyRentKes, x.DepositKes, x.WaterBillingSummary,
        x.PinLatitude, x.PinLongitude, x.VerificationLevel, x.VerificationBadge,
        x.HasDatedVacancyPhotos, x.VacancyPhotoTakenAtUtc, ParsePhotos(x.PhotosJson),
        x.SuggestedByName, x.PublishedAtUtc, x.ExpiresAtUtc, x.ClosedAtUtc, x.ClosedReason,
        x.ReportCount, linkedAccount || x.PropertyId.HasValue, x.CreatedAt);

    public static MooveinnListerProfileDto ToProfileDto(MooveinnListerProfile p) => new(
        p.Id, p.PhoneE164, p.FullName, p.Email, p.LinkedPersonId, p.LinkedAccountId,
        p.LinkedPersonId.HasValue || p.LinkedAccountId.HasValue,
        p.IdCheckPassed, p.IdNumberMasked, p.VerifiedLegalName,
        p.PinLatitude, p.PinLongitude, p.FirstListingApproved, p.IsSuspendedForReview,
        p.SuspensionReason, p.ReportCount, p.InvitedToMajiLedgerAtUtc);
}

// ── 1. Public Marketplace Search & Actions ────────────────────────────────────

public record SearchPublicMooveinnListingsQuery(
    string? Search = null,
    string? County = null,
    decimal? MaxRentKes = null,
    int? MinVerificationLevel = null) : IRequest<List<MooveinnListingDto>>;

public class SearchPublicMooveinnListingsHandler(IApplicationDbContext db)
    : IRequestHandler<SearchPublicMooveinnListingsQuery, List<MooveinnListingDto>>
{
    public async Task<List<MooveinnListingDto>> Handle(SearchPublicMooveinnListingsQuery q, CancellationToken ct)
    {
        await MooveinnLifecycleHelper.ExpireOverdueListingsAsync(db, ct);

        var query = db.MooveinnListings.AsNoTracking()
            .Where(l => l.Status == MooveinnListingStatus.Active);

        if (!string.IsNullOrWhiteSpace(q.County))
        {
            var c = q.County.Trim().ToLower();
            query = query.Where(l => l.County.ToLower().Contains(c));
        }

        if (q.MaxRentKes.HasValue && q.MaxRentKes > 0)
            query = query.Where(l => l.MonthlyRentKes <= q.MaxRentKes.Value);

        if (q.MinVerificationLevel.HasValue && q.MinVerificationLevel > 0)
            query = query.Where(l => l.VerificationLevel >= q.MinVerificationLevel.Value);

        var list = await query
            .OrderByDescending(l => l.VerificationLevel)
            .ThenByDescending(l => l.HasDatedVacancyPhotos)
            .ThenByDescending(l => l.PublishedAtUtc ?? l.CreatedAt)
            .Take(120)
            .ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            list = list.Where(l =>
                l.Title.Contains(s, StringComparison.OrdinalIgnoreCase)
                || l.EstateOrArea.Contains(s, StringComparison.OrdinalIgnoreCase)
                || l.Town.Contains(s, StringComparison.OrdinalIgnoreCase)
                || l.County.Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return list.Select(l => MooveinnMapper.ToDto(l)).ToList();
    }
}

public record SubmitMooveinnEnquiryCommand(
    Guid ListingId,
    string ProspectName,
    string ProspectPhone,
    DateTime? PreferredMoveInDateUtc = null,
    string Message = "Interested in viewing this apartment.") : IRequest<MooveinnEnquiryDto>;

public class SubmitMooveinnEnquiryHandler(
    IApplicationDbContext db,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<SubmitMooveinnEnquiryCommand, MooveinnEnquiryDto>
{
    public async Task<MooveinnEnquiryDto> Handle(SubmitMooveinnEnquiryCommand cmd, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(cmd.ProspectName))
            throw new ValidationException(nameof(cmd.ProspectName), "Your name is required.");

        var prospectPhone = PhoneNormalizer.ToE164(cmd.ProspectPhone);
        var listing = await db.MooveinnListings.FirstOrDefaultAsync(l => l.Id == cmd.ListingId, ct)
            ?? throw new NotFoundException(nameof(MooveinnListing), cmd.ListingId);

        if (listing.Status != MooveinnListingStatus.Active)
            throw new ConflictException("This Mooveinn listing is no longer active.");

        var enquiry = MooveinnEnquiry.Create(
            listing.Id,
            listing.PropertyId,
            listing.ApartmentId,
            listing.StandaloneListerId,
            cmd.ProspectName,
            prospectPhone,
            cmd.PreferredMoveInDateUtc,
            cmd.Message);

        db.MooveinnEnquiries.Add(enquiry);

        if (listing.PropertyId.HasValue)
        {
            var prop = await db.Properties.AsNoTracking().FirstOrDefaultAsync(p => p.Id == listing.PropertyId.Value, ct);
            db.PropertyActivities.Add(PropertyActivity.Log(
                listing.PropertyId.Value,
                prop?.AccountId,
                "MooveinnEnquiryReceived",
                $"Mooveinn enquiry from {enquiry.ProspectName} ({prospectPhone}) for {listing.UnitNumberLabel ?? listing.Title}",
                prospectPhone));

            var owner = await db.PropertyOwnerships.AsNoTracking()
                .Where(o => o.PropertyId == listing.PropertyId.Value && o.Role == OwnershipRole.PrimaryOwner && o.EffectiveTo == null)
                .Select(o => (Guid?)o.OwnerId)
                .FirstOrDefaultAsync(ct);

            var targetUserId = await db.PropertyRoles.AsNoTracking()
                .Where(r => r.PropertyId == listing.PropertyId.Value && r.Status == PropertyRoleStatus.Active && r.ApplicationUserId != null)
                .Select(r => r.ApplicationUserId)
                .FirstOrDefaultAsync(ct);

            if (targetUserId.HasValue)
            {
                db.AppNotifications.Add(AppNotification.Create(
                    targetUserId.Value,
                    NotificationType.General,
                    "Mooveinn Enquiry Received",
                    $"{enquiry.ProspectName} ({prospectPhone}) enquired on Mooveinn for {listing.Title}.",
                    owner,
                    "MooveinnEnquiry",
                    enquiry.Id));
            }
        }

        await db.SaveChangesAsync(ct);

        if (smsGateway != null && !string.IsNullOrWhiteSpace(listing.ContactPhoneE164))
        {
            try
            {
                await smsGateway.SendSmsAsync(
                    PhoneNormalizer.NormalizeDigits(listing.ContactPhoneE164),
                    $"Mooveinn: New house-hunter enquiry for {listing.Title} from {enquiry.ProspectName} ({prospectPhone}). Check MajiLedger Enquiries.",
                    ct);
            }
            catch { }
        }

        return new MooveinnEnquiryDto(
            enquiry.Id, listing.Id, listing.Title, listing.PropertyId, listing.ApartmentId,
            listing.UnitNumberLabel, enquiry.ProspectName, enquiry.ProspectPhoneE164,
            enquiry.PreferredMoveInDateUtc, enquiry.Message, enquiry.Status, enquiry.InternalNotes, enquiry.CreatedAt);
    }
}

public record ReportMooveinnListingCommand(
    Guid ListingId,
    string Reason,
    string? ReporterPhone = null,
    string? Details = null) : IRequest<MooveinnListingDto>;

public class ReportMooveinnListingHandler(IApplicationDbContext db)
    : IRequestHandler<ReportMooveinnListingCommand, MooveinnListingDto>
{
    public async Task<MooveinnListingDto> Handle(ReportMooveinnListingCommand cmd, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(cmd.Reason))
            throw new ValidationException(nameof(cmd.Reason), "Report reason is required.");

        var listing = await db.MooveinnListings.FirstOrDefaultAsync(l => l.Id == cmd.ListingId, ct)
            ?? throw new NotFoundException(nameof(MooveinnListing), cmd.ListingId);

        var reporter = string.IsNullOrWhiteSpace(cmd.ReporterPhone)
            ? "anonymous"
            : PhoneNormalizer.Mask(cmd.ReporterPhone);

        var existingReports = new List<object>();
        try
        {
            existingReports = JsonSerializer.Deserialize<List<object>>(listing.ReportsJson) ?? [];
        }
        catch { }

        existingReports.Add(new
        {
            reportedAtUtc = DateTime.UtcNow,
            reporter,
            reason = cmd.Reason.Trim(),
            details = cmd.Details?.Trim()
        });

        listing.RecordReport(JsonSerializer.Serialize(existingReports), reporter, autoSuspendThreshold: 3);

        if (listing.StandaloneListerId.HasValue)
        {
            var lister = await db.MooveinnListerProfiles.FirstOrDefaultAsync(p => p.Id == listing.StandaloneListerId.Value, ct);
            lister?.IncrementReports(cmd.Reason.Trim(), reporter);
        }

        if (listing.PropertyId.HasValue && listing.ReportCount >= 3)
        {
            var prop = await db.Properties.AsNoTracking().FirstOrDefaultAsync(p => p.Id == listing.PropertyId.Value, ct);
            var alreadyFlagged = await db.FraudFlagRecords.AnyAsync(
                f => f.PropertyId == listing.PropertyId && f.RuleCode == "MOOVEINN_LISTING_REPORTED" && f.Status == FraudFlagStatus.OpenUnderReview, ct);

            if (!alreadyFlagged)
            {
                db.FraudFlagRecords.Add(FraudFlagRecord.Raise(
                    prop?.AccountId,
                    listing.PropertyId,
                    "MOOVEINN_LISTING_REPORTED",
                    FraudFlagSeverity.High,
                    $"Mooveinn listing '{listing.Title}' suspended after {listing.ReportCount} public reports. Latest: {cmd.Reason.Trim()}",
                    pauseAccount: false,
                    listing.ReportsJson,
                    reporter));
            }
        }

        await db.SaveChangesAsync(ct);
        return MooveinnMapper.ToDto(listing);
    }
}

// ── 2. MajiLedger Synced Listings, Caretaker Suggestions & Enquiry Inbox ─────

public record GetMooveinnDashboardOverviewQuery(Guid? PropertyId = null) : IRequest<MooveinnDashboardOverviewDto>;

public class GetMooveinnDashboardOverviewHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetMooveinnDashboardOverviewQuery, MooveinnDashboardOverviewDto>
{
    public async Task<MooveinnDashboardOverviewDto> Handle(GetMooveinnDashboardOverviewQuery q, CancellationToken ct)
    {
        await MooveinnLifecycleHelper.ExpireOverdueListingsAsync(db, ct);

        var expiryDays = await MooveinnLifecycleHelper.ResolveExpiryDaysAsync(db, ct);
        var accessibleIds = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
        if (q.PropertyId.HasValue)
            accessibleIds = accessibleIds.Where(id => id == q.PropertyId.Value).ToList();

        var isCompliance = currentUser.IsInRole("Admin") || currentUser.IsInRole("PlatformAdmin")
                           || currentUser.IsInRole("SalesLead") || currentUser.IsInRole("Operations");

        var props = await db.Properties.AsNoTracking()
            .Where(p => accessibleIds.Contains(p.Id) && p.IsActive)
            .ToDictionaryAsync(p => p.Id, ct);

        var verStates = await db.PropertyVerificationStates.AsNoTracking()
            .Where(v => accessibleIds.Contains(v.PropertyId))
            .ToDictionaryAsync(v => v.PropertyId, ct);

        var vacantUnits = await db.Apartments.AsNoTracking()
            .Where(a => a.PropertyId != null && accessibleIds.Contains(a.PropertyId.Value) && !a.IsArchived && !a.IsOccupied)
            .OrderBy(a => a.UnitNumber)
            .ToListAsync(ct);

        var myListingsEntities = await db.MooveinnListings.AsNoTracking()
            .Where(l => l.PropertyId != null && accessibleIds.Contains(l.PropertyId.Value))
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync(ct);

        // Also surface phone-linked standalone listings if matching current user's phone
        List<MooveinnListing> linkedPhoneListings = [];
        if (Guid.TryParse(currentUser.UserId, out var userId))
        {
            var userPhone = await db.ApplicationUsers.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.PhoneNumber)
                .FirstOrDefaultAsync(ct);
            if (!string.IsNullOrWhiteSpace(userPhone))
            {
                var phoneE164 = PhoneNormalizer.ToE164(userPhone);
                linkedPhoneListings = await db.MooveinnListings.AsNoTracking()
                    .Where(l => l.ContactPhoneE164 == phoneE164 && (l.PropertyId == null || !accessibleIds.Contains(l.PropertyId.Value)))
                    .ToListAsync(ct);
            }
        }

        var allCombined = myListingsEntities.Concat(linkedPhoneListings).ToList();
        var listingByApt = myListingsEntities
            .Where(l => l.ApartmentId.HasValue && (l.Status == MooveinnListingStatus.Active || l.Status == MooveinnListingStatus.PendingReview))
            .GroupBy(l => l.ApartmentId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        var prompts = vacantUnits.Select(a =>
        {
            var prop = props[a.PropertyId!.Value];
            verStates.TryGetValue(prop.Id, out var vs);
            var hasPhotos = MooveinnLifecycleHelper.HasFreshVacancyPhoto(vs);
            listingByApt.TryGetValue(a.Id, out var activeL);
            return new VacantUnitPromptDto(
                prop.Id, prop.Name, a.Id, a.UnitNumber, prop.County ?? "Nairobi", prop.Town ?? "Nairobi", prop.PhysicalAddress ?? prop.Town ?? "Nairobi",
                a.MonthlyRent, a.DepositAmount, prop.VerificationLevel, hasPhotos,
                activeL != null, activeL?.Id, activeL?.Status.ToString());
        }).ToList();

        var caretakerSuggestions = myListingsEntities
            .Where(l => l.Source == MooveinnListingSource.CaretakerSuggested && l.Status == MooveinnListingStatus.PendingReview)
            .Select(l => MooveinnMapper.ToDto(l, true))
            .ToList();

        var pendingStandaloneReviews = isCompliance
            ? (await db.MooveinnListings.AsNoTracking()
                .Where(l => l.Source == MooveinnListingSource.StandaloneLister && l.Status == MooveinnListingStatus.PendingReview)
                .OrderByDescending(l => l.CreatedAt)
                .ToListAsync(ct)).Select(l => MooveinnMapper.ToDto(l)).ToList()
            : [];

        var reportedListings = isCompliance
            ? (await db.MooveinnListings.AsNoTracking()
                .Where(l => l.ReportCount > 0)
                .OrderByDescending(l => l.ReportCount)
                .Take(50)
                .ToListAsync(ct)).Select(l => MooveinnMapper.ToDto(l)).ToList()
            : [];

        var standaloneListers = isCompliance
            ? (await db.MooveinnListerProfiles.AsNoTracking()
                .OrderByDescending(p => p.CreatedAt)
                .Take(100)
                .ToListAsync(ct)).Select(MooveinnMapper.ToProfileDto).ToList()
            : [];

        var listingIds = allCombined.Select(l => l.Id).ToHashSet();
        var listingTitles = allCombined.ToDictionary(l => l.Id, l => (l.Title, l.UnitNumberLabel));
        var enquiries = await db.MooveinnEnquiries.AsNoTracking()
            .Where(e => listingIds.Contains(e.ListingId) || (e.PropertyId != null && accessibleIds.Contains(e.PropertyId.Value)))
            .OrderByDescending(e => e.CreatedAt)
            .Take(100)
            .ToListAsync(ct);

        var enquiryDtos = enquiries.Select(e =>
        {
            listingTitles.TryGetValue(e.ListingId, out var meta);
            return new MooveinnEnquiryDto(
                e.Id, e.ListingId, meta.Title ?? "Vacancy Listing", e.PropertyId, e.ApartmentId,
                meta.UnitNumberLabel, e.ProspectName, e.ProspectPhoneE164, e.PreferredMoveInDateUtc,
                e.Message, e.Status, e.InternalNotes, e.CreatedAt);
        }).ToList();

        return new MooveinnDashboardOverviewDto(
            prompts,
            caretakerSuggestions,
            allCombined.Select(l => MooveinnMapper.ToDto(l)).ToList(),
            pendingStandaloneReviews,
            reportedListings,
            standaloneListers,
            enquiryDtos,
            expiryDays);
    }
}

public record PublishMajiLedgerVacancyListingCommand(
    Guid PropertyId,
    Guid ApartmentId,
    string? Title = null,
    string? Description = null,
    int Bedrooms = 1,
    decimal? MonthlyRentKes = null,
    decimal? DepositKes = null,
    string? WaterBillingSummary = null,
    List<string>? PhotoDataUrls = null,
    bool IsCaretakerSuggestion = false) : IRequest<MooveinnListingDto>;

public class PublishMajiLedgerVacancyListingHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<PublishMajiLedgerVacancyListingCommand, MooveinnListingDto>
{
    public async Task<MooveinnListingDto> Handle(PublishMajiLedgerVacancyListingCommand cmd, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, cmd.PropertyId, ct);
        var apt = await db.Apartments
            .FirstOrDefaultAsync(a => a.Id == cmd.ApartmentId && a.PropertyId == prop.Id && !a.IsArchived, ct)
            ?? throw new NotFoundException(nameof(Apartment), cmd.ApartmentId);

        if (apt.IsOccupied || await db.Tenancies.AnyAsync(t => t.ApartmentId == apt.Id && t.Status == TenancyStatus.Active, ct))
            throw new ConflictException($"Unit {apt.UnitNumber} is currently occupied and cannot be listed on Mooveinn.");

        var duplicateActive = await db.MooveinnListings.FirstOrDefaultAsync(
            l => l.ApartmentId == apt.Id && (l.Status == MooveinnListingStatus.Active || l.Status == MooveinnListingStatus.PendingReview), ct);
        if (duplicateActive != null)
            return MooveinnMapper.ToDto(duplicateActive, true);

        var actor = currentUser.UserId ?? "Manager";
        var isCaretaker = cmd.IsCaretakerSuggestion
                          || await MooveinnLifecycleHelper.IsCaretakerOnlyOnPropertyAsync(db, currentUser, prop.Id, ct);

        var verState = await db.PropertyVerificationStates.AsNoTracking()
            .FirstOrDefaultAsync(v => v.PropertyId == prop.Id, ct);
        var level = Math.Max(prop.VerificationLevel, verState?.VerificationLevel ?? 1);

        var photoList = cmd.PhotoDataUrls?.Where(p => !string.IsNullOrWhiteSpace(p)).Take(6).ToList() ?? [];
        var hasPhotos = photoList.Count > 0 || MooveinnLifecycleHelper.HasFreshVacancyPhoto(verState);
        var photoDate = photoList.Count > 0 ? DateTime.UtcNow : verState?.LatestVacancyPhotoAtUtc;

        var badge = MooveinnLifecycleHelper.ComputeBadge(level, hasPhotos);
        var expiryDays = await MooveinnLifecycleHelper.ResolveExpiryDaysAsync(db, ct);

        string? actorPhone = null;
        string? actorFullName = null;
        if (Guid.TryParse(currentUser.UserId, out var uid))
        {
            var uMeta = await db.ApplicationUsers.AsNoTracking()
                .Where(u => u.Id == uid)
                .Select(u => new { u.PhoneNumber, u.FullName })
                .FirstOrDefaultAsync(ct);
            actorPhone = uMeta?.PhoneNumber;
            actorFullName = uMeta?.FullName;
        }

        var ownerPhone = await db.Accounts.AsNoTracking()
            .Include(a => a.PrimaryPerson)
            .Where(a => a.Id == prop.AccountId)
            .Select(a => a.PrimaryPerson.PhoneNumber)
            .FirstOrDefaultAsync(ct);

        var contactPhone = PhoneNormalizer.ToE164(ownerPhone ?? actorPhone ?? "+254700000000");
        var contactName = prop.Name;
        var hasPrepaid = await db.Meters.AsNoTracking().AnyAsync(
            m => m.CurrentApartmentId == apt.Id && m.Status == MeterStatus.Active && m.Type == MeterType.Prepaid, ct);
        var waterSummary = string.IsNullOrWhiteSpace(cmd.WaterBillingSummary)
            ? (hasPrepaid ? "MajiLedger Prepaid Water Meter" : "Metered Water Billing")
            : cmd.WaterBillingSummary.Trim();

        var listing = MooveinnListing.CreateMajiLedgerOrCaretaker(
            isCaretaker ? MooveinnListingSource.CaretakerSuggested : MooveinnListingSource.MajiLedgerSynced,
            prop.Id,
            apt.Id,
            contactPhone,
            contactName,
            string.IsNullOrWhiteSpace(cmd.Title) ? $"{prop.Name} · Unit {apt.UnitNumber}" : cmd.Title,
            cmd.Description,
            prop.County ?? "Nairobi",
            prop.Town ?? "Nairobi",
            prop.PhysicalAddress ?? prop.Town ?? "Nairobi",
            apt.UnitNumber,
            cmd.Bedrooms,
            cmd.MonthlyRentKes ?? apt.MonthlyRent,
            cmd.DepositKes ?? apt.DepositAmount,
            waterSummary,
            prop.Latitude,
            prop.Longitude,
            level,
            badge,
            hasPhotos,
            photoDate,
            JsonSerializer.Serialize(photoList),
            isCaretaker,
            isCaretaker ? (actorFullName ?? "Caretaker") : null,
            isCaretaker && !string.IsNullOrWhiteSpace(actorPhone) ? PhoneNormalizer.ToE164(actorPhone) : null,
            expiryDays,
            actor);

        db.MooveinnListings.Add(listing);
        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id,
            prop.AccountId,
            isCaretaker ? "MooveinnCaretakerSuggested" : "MooveinnListingPublished",
            isCaretaker
                ? $"Caretaker suggested vacant unit {apt.UnitNumber} for Mooveinn approval."
                : $"Published vacant unit {apt.UnitNumber} directly to Mooveinn ({badge}).",
            actor));

        await db.SaveChangesAsync(ct);

        if (isCaretaker && smsGateway != null && !string.IsNullOrWhiteSpace(ownerPhone))
        {
            try
            {
                await smsGateway.SendSmsAsync(
                    PhoneNormalizer.NormalizeDigits(ownerPhone),
                    $"MajiLedger: Caretaker suggested empty unit {apt.UnitNumber} ({prop.Name}) for Mooveinn. Open Mooveinn Listings to approve.",
                    ct);
            }
            catch { }
        }

        return MooveinnMapper.ToDto(listing, true);
    }
}

public record ApproveCaretakerMooveinnSuggestionCommand(Guid ListingId, bool Approve) : IRequest<MooveinnListingDto>;

public class ApproveCaretakerMooveinnSuggestionHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<ApproveCaretakerMooveinnSuggestionCommand, MooveinnListingDto>
{
    public async Task<MooveinnListingDto> Handle(ApproveCaretakerMooveinnSuggestionCommand cmd, CancellationToken ct)
    {
        var listing = await db.MooveinnListings.FirstOrDefaultAsync(l => l.Id == cmd.ListingId, ct)
            ?? throw new NotFoundException(nameof(MooveinnListing), cmd.ListingId);

        if (!listing.PropertyId.HasValue)
            throw new ValidationException("Listing is not tied to a MajiLedger property.");

        await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, listing.PropertyId.Value, ct);
        if (await MooveinnLifecycleHelper.IsCaretakerOnlyOnPropertyAsync(db, currentUser, listing.PropertyId.Value, ct))
            throw new ForbiddenException("Caretaker suggestions must be approved by the Landlord or Property Manager.");

        var actor = currentUser.UserId ?? "Manager";
        if (cmd.Approve)
        {
            var expiryDays = await MooveinnLifecycleHelper.ResolveExpiryDaysAsync(db, ct);
            listing.ApproveAndActivate(expiryDays, actor);
        }
        else
        {
            listing.Suspend("Caretaker suggestion declined by landlord/manager.", actor);
        }

        await db.SaveChangesAsync(ct);
        return MooveinnMapper.ToDto(listing, true);
    }
}

public record UpdateMooveinnEnquiryStatusCommand(
    Guid EnquiryId,
    MooveinnEnquiryStatus Status,
    string? Notes = null) : IRequest<MooveinnEnquiryDto>;

public class UpdateMooveinnEnquiryStatusHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<UpdateMooveinnEnquiryStatusCommand, MooveinnEnquiryDto>
{
    public async Task<MooveinnEnquiryDto> Handle(UpdateMooveinnEnquiryStatusCommand cmd, CancellationToken ct)
    {
        var enquiry = await db.MooveinnEnquiries
            .Include(e => e.Listing)
            .FirstOrDefaultAsync(e => e.Id == cmd.EnquiryId, ct)
            ?? throw new NotFoundException(nameof(MooveinnEnquiry), cmd.EnquiryId);

        if (enquiry.PropertyId.HasValue)
            await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, enquiry.PropertyId.Value, ct);

        enquiry.UpdateStatus(cmd.Status, cmd.Notes, currentUser.UserId ?? "Manager");
        await db.SaveChangesAsync(ct);

        return new MooveinnEnquiryDto(
            enquiry.Id, enquiry.ListingId, enquiry.Listing.Title, enquiry.PropertyId, enquiry.ApartmentId,
            enquiry.Listing.UnitNumberLabel, enquiry.ProspectName, enquiry.ProspectPhoneE164,
            enquiry.PreferredMoveInDateUtc, enquiry.Message, enquiry.Status, enquiry.InternalNotes, enquiry.CreatedAt);
    }
}

// ── 3. Standalone Mooveinn Auth, ID+Pin Check, First-Listing Review & Invite ──

public record RegisterStandaloneListerCommand(
    string PhoneNumber,
    string FullName,
    string Password,
    string? Email = null) : IRequest<StandaloneAuthResponseDto>;

public class RegisterStandaloneListerHandler(
    IApplicationDbContext db,
    IPasswordHasher passwordHasher)
    : IRequestHandler<RegisterStandaloneListerCommand, StandaloneAuthResponseDto>
{
    public async Task<StandaloneAuthResponseDto> Handle(RegisterStandaloneListerCommand cmd, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(cmd.FullName))
            throw new ValidationException(nameof(cmd.FullName), "Full name is required.");
        if (string.IsNullOrWhiteSpace(cmd.Password) || cmd.Password.Length < 6)
            throw new ValidationException(nameof(cmd.Password), "Password must be at least 6 characters.");

        var phoneE164 = PhoneNormalizer.ToE164(cmd.PhoneNumber);
        var exists = await db.MooveinnListerProfiles.AnyAsync(p => p.PhoneE164 == phoneE164, ct);
        if (exists)
            throw new ConflictException($"A Mooveinn lister profile with phone {phoneE164} already exists. Please sign in.");

        var (personId, accountId) = await MooveinnLifecycleHelper.ResolveMajiLedgerPhoneLinksAsync(db, phoneE164, ct);
        var profile = MooveinnListerProfile.Create(
            phoneE164,
            cmd.FullName,
            passwordHasher.HashPassword(cmd.Password),
            cmd.Email,
            personId,
            accountId);

        db.MooveinnListerProfiles.Add(profile);
        await db.SaveChangesAsync(ct);

        var token = MooveinnStandaloneTokenHelper.IssueToken(profile.Id, profile.PhoneE164);
        return new StandaloneAuthResponseDto(token, MooveinnMapper.ToProfileDto(profile));
    }
}

public record LoginStandaloneListerCommand(string PhoneNumber, string Password) : IRequest<StandaloneAuthResponseDto>;

public class LoginStandaloneListerHandler(
    IApplicationDbContext db,
    IPasswordHasher passwordHasher)
    : IRequestHandler<LoginStandaloneListerCommand, StandaloneAuthResponseDto>
{
    public async Task<StandaloneAuthResponseDto> Handle(LoginStandaloneListerCommand cmd, CancellationToken ct)
    {
        var phoneE164 = PhoneNormalizer.ToE164(cmd.PhoneNumber);
        var profile = await db.MooveinnListerProfiles.FirstOrDefaultAsync(p => p.PhoneE164 == phoneE164, ct)
            ?? throw new ForbiddenException("Invalid Mooveinn standalone phone number or password.");

        if (!passwordHasher.VerifyPassword(cmd.Password ?? string.Empty, profile.PasswordHash))
            throw new ForbiddenException("Invalid Mooveinn standalone phone number or password.");

        // Synchronize MajiLedger Person/Account link by phone while preserving separate standalone login credentials
        var (personId, accountId) = await MooveinnLifecycleHelper.ResolveMajiLedgerPhoneLinksAsync(db, phoneE164, ct);
        profile.LinkMajiLedgerRecords(personId, accountId, phoneE164);
        profile.RecordLogin();

        await db.SaveChangesAsync(ct);
        var token = MooveinnStandaloneTokenHelper.IssueToken(profile.Id, profile.PhoneE164);
        return new StandaloneAuthResponseDto(token, MooveinnMapper.ToProfileDto(profile));
    }
}

public record VerifyStandaloneIdAndPinCommand(
    string StandaloneToken,
    string IdType,
    string IdNumber,
    string DeclaredFullName,
    double PinLatitude,
    double PinLongitude) : IRequest<MooveinnListerProfileDto>;

public class VerifyStandaloneIdAndPinHandler(
    IApplicationDbContext db,
    IIdentityVerificationProvider idProvider)
    : IRequestHandler<VerifyStandaloneIdAndPinCommand, MooveinnListerProfileDto>
{
    public async Task<MooveinnListerProfileDto> Handle(VerifyStandaloneIdAndPinCommand cmd, CancellationToken ct)
    {
        var (listerId, _) = MooveinnStandaloneTokenHelper.ValidateToken(cmd.StandaloneToken);
        var profile = await db.MooveinnListerProfiles.FirstOrDefaultAsync(p => p.Id == listerId, ct)
            ?? throw new NotFoundException(nameof(MooveinnListerProfile), listerId);

        if (cmd.PinLatitude == 0 && cmd.PinLongitude == 0)
            throw new ValidationException("A valid property GPS pin location is required.");

        var res = await idProvider.VerifyIdentityAsync(cmd.IdType, cmd.IdNumber, cmd.DeclaredFullName, ct);
        var idSha = VaultCryptoHelper.Sha256Hex(cmd.IdNumber);

        profile.RecordIdAndPinVerification(
            cmd.IdType,
            res.MaskedIdNumber,
            idSha,
            res.MatchedLegalName,
            res.ProviderReference,
            res.Verified,
            (decimal)cmd.PinLatitude,
            (decimal)cmd.PinLongitude,
            profile.PhoneE164);

        await db.SaveChangesAsync(ct);
        return MooveinnMapper.ToProfileDto(profile);
    }
}

public record GetStandalonePortalOverviewQuery(string StandaloneToken) : IRequest<StandalonePortalOverviewDto>;

public class GetStandalonePortalOverviewHandler(IApplicationDbContext db)
    : IRequestHandler<GetStandalonePortalOverviewQuery, StandalonePortalOverviewDto>
{
    public async Task<StandalonePortalOverviewDto> Handle(GetStandalonePortalOverviewQuery q, CancellationToken ct)
    {
        await MooveinnLifecycleHelper.ExpireOverdueListingsAsync(db, ct);
        var (listerId, _) = MooveinnStandaloneTokenHelper.ValidateToken(q.StandaloneToken);
        var profile = await db.MooveinnListerProfiles.FirstOrDefaultAsync(p => p.Id == listerId, ct)
            ?? throw new NotFoundException(nameof(MooveinnListerProfile), listerId);

        var (personId, accountId) = await MooveinnLifecycleHelper.ResolveMajiLedgerPhoneLinksAsync(db, profile.PhoneE164, ct);
        if (personId != profile.LinkedPersonId || accountId != profile.LinkedAccountId)
        {
            profile.LinkMajiLedgerRecords(personId, accountId, profile.PhoneE164);
            await db.SaveChangesAsync(ct);
        }

        var listings = await db.MooveinnListings.AsNoTracking()
            .Where(l => l.StandaloneListerId == listerId || l.ContactPhoneE164 == profile.PhoneE164)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync(ct);

        var listingIds = listings.Select(l => l.Id).ToHashSet();
        var titleLookup = listings.ToDictionary(l => l.Id, l => (l.Title, l.UnitNumberLabel));
        var enquiries = await db.MooveinnEnquiries.AsNoTracking()
            .Where(e => listingIds.Contains(e.ListingId))
            .OrderByDescending(e => e.CreatedAt)
            .ToListAsync(ct);

        var expiryDays = await MooveinnLifecycleHelper.ResolveExpiryDaysAsync(db, ct);

        return new StandalonePortalOverviewDto(
            MooveinnMapper.ToProfileDto(profile),
            listings.Select(l => MooveinnMapper.ToDto(l)).ToList(),
            enquiries.Select(e =>
            {
                titleLookup.TryGetValue(e.ListingId, out var meta);
                return new MooveinnEnquiryDto(
                    e.Id, e.ListingId, meta.Title ?? "Listing", e.PropertyId, e.ApartmentId,
                    meta.UnitNumberLabel, e.ProspectName, e.ProspectPhoneE164,
                    e.PreferredMoveInDateUtc, e.Message, e.Status, e.InternalNotes, e.CreatedAt);
            }).ToList(),
            expiryDays);
    }
}

public record PublishStandaloneListingCommand(
    string StandaloneToken,
    string Title,
    string? Description,
    string County,
    string Town,
    string EstateOrArea,
    string? UnitNumberLabel,
    int Bedrooms,
    decimal MonthlyRentKes,
    decimal DepositKes,
    string WaterBillingSummary = "Direct municipal / borehole billing",
    double? PinLatitude = null,
    double? PinLongitude = null,
    List<string>? PhotoDataUrls = null) : IRequest<MooveinnListingDto>;

public class PublishStandaloneListingHandler(IApplicationDbContext db)
    : IRequestHandler<PublishStandaloneListingCommand, MooveinnListingDto>
{
    public async Task<MooveinnListingDto> Handle(PublishStandaloneListingCommand cmd, CancellationToken ct)
    {
        var (listerId, _) = MooveinnStandaloneTokenHelper.ValidateToken(cmd.StandaloneToken);
        var profile = await db.MooveinnListerProfiles.FirstOrDefaultAsync(p => p.Id == listerId, ct)
            ?? throw new NotFoundException(nameof(MooveinnListerProfile), listerId);

        if (profile.IsSuspendedForReview)
            throw new ForbiddenException($"Mooveinn listing blocked: {profile.SuspensionReason ?? "Account under review."}");

        if (!profile.IdCheckPassed)
            throw new ValidationException("Complete your National ID/Passport verification before publishing a Mooveinn listing.");

        var lat = cmd.PinLatitude ?? profile.PinLatitude;
        var lng = cmd.PinLongitude ?? profile.PinLongitude;
        if (!lat.HasValue || !lng.HasValue || (lat == 0 && lng == 0))
            throw new ValidationException("Confirm a GPS pin location for the property before publishing.");

        var photos = cmd.PhotoDataUrls?.Where(p => !string.IsNullOrWhiteSpace(p)).Take(6).ToList() ?? [];
        var hasPhotos = photos.Count > 0;
        var level = 1;
        var badge = MooveinnLifecycleHelper.ComputeBadge(level, hasPhotos);
        var expiryDays = await MooveinnLifecycleHelper.ResolveExpiryDaysAsync(db, ct);

        Guid? linkedPropertyId = null;
        if (profile.LinkedAccountId.HasValue)
        {
            linkedPropertyId = await db.Properties.AsNoTracking()
                .Where(p => p.AccountId == profile.LinkedAccountId && p.IsActive)
                .Select(p => (Guid?)p.Id)
                .FirstOrDefaultAsync(ct);
        }

        // First listing by a standalone lister MUST go through first-listing compliance review
        var requiresReview = !profile.FirstListingApproved;

        var listing = MooveinnListing.CreateStandalone(
            profile.Id,
            linkedPropertyId,
            profile.PhoneE164,
            profile.VerifiedLegalName ?? profile.FullName,
            cmd.Title,
            cmd.Description,
            cmd.County,
            cmd.Town,
            cmd.EstateOrArea,
            cmd.UnitNumberLabel,
            cmd.Bedrooms,
            cmd.MonthlyRentKes,
            cmd.DepositKes,
            cmd.WaterBillingSummary,
            lat.Value,
            lng.Value,
            level,
            badge,
            hasPhotos,
            hasPhotos ? DateTime.UtcNow : null,
            JsonSerializer.Serialize(photos),
            requiresReview,
            expiryDays,
            profile.PhoneE164);

        db.MooveinnListings.Add(listing);
        await db.SaveChangesAsync(ct);

        return MooveinnMapper.ToDto(listing, profile.LinkedAccountId.HasValue);
    }
}

public record ModerateStandaloneListingCommand(
    Guid ListingId,
    bool Approve,
    string? Notes = null) : IRequest<MooveinnListingDto>;

public class ModerateStandaloneListingHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<ModerateStandaloneListingCommand, MooveinnListingDto>
{
    public async Task<MooveinnListingDto> Handle(ModerateStandaloneListingCommand cmd, CancellationToken ct)
    {
        var isAllowed = currentUser.IsInRole("Admin") || currentUser.IsInRole("PlatformAdmin")
                        || currentUser.IsInRole("SalesLead") || currentUser.IsInRole("Operations");
        if (!isAllowed)
            throw new ForbiddenException("Only SpaceKC Compliance / Sales Lead / Admin can review standalone listings.");

        var listing = await db.MooveinnListings.FirstOrDefaultAsync(l => l.Id == cmd.ListingId, ct)
            ?? throw new NotFoundException(nameof(MooveinnListing), cmd.ListingId);

        var actor = currentUser.UserId ?? "Compliance";
        if (cmd.Approve)
        {
            var expiryDays = await MooveinnLifecycleHelper.ResolveExpiryDaysAsync(db, ct);
            listing.ApproveAndActivate(expiryDays, actor);

            if (listing.StandaloneListerId.HasValue)
            {
                var lister = await db.MooveinnListerProfiles.FirstOrDefaultAsync(p => p.Id == listing.StandaloneListerId.Value, ct);
                lister?.MarkFirstListingApproved(actor);
            }
        }
        else
        {
            listing.Suspend(string.IsNullOrWhiteSpace(cmd.Notes) ? "Declined in first-listing / moderation review." : cmd.Notes, actor);
        }

        await db.SaveChangesAsync(ct);

        if (cmd.Approve && smsGateway != null)
        {
            try
            {
                await smsGateway.SendSmsAsync(
                    PhoneNormalizer.NormalizeDigits(listing.ContactPhoneE164),
                    $"Mooveinn: Your listing '{listing.Title}' passed review and is now live for {MooveinnListing.DefaultExpiryDays} days!",
                    ct);
            }
            catch { }
        }

        return MooveinnMapper.ToDto(listing);
    }
}

public record RenewOrCloseMooveinnListingCommand(
    Guid ListingId,
    bool CloseTenantPlaced = false,
    string? StandaloneToken = null) : IRequest<MooveinnListingDto>;

public class RenewOrCloseMooveinnListingHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<RenewOrCloseMooveinnListingCommand, MooveinnListingDto>
{
    public async Task<MooveinnListingDto> Handle(RenewOrCloseMooveinnListingCommand cmd, CancellationToken ct)
    {
        var listing = await db.MooveinnListings.FirstOrDefaultAsync(l => l.Id == cmd.ListingId, ct)
            ?? throw new NotFoundException(nameof(MooveinnListing), cmd.ListingId);

        var actor = currentUser.UserId ?? "Lister";
        if (!string.IsNullOrWhiteSpace(cmd.StandaloneToken))
        {
            var (listerId, phone) = MooveinnStandaloneTokenHelper.ValidateToken(cmd.StandaloneToken);
            if (listing.StandaloneListerId != listerId && listing.ContactPhoneE164 != phone)
                throw new ForbiddenException("You do not own this standalone listing.");
            actor = phone;
        }
        else if (listing.PropertyId.HasValue)
        {
            await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, listing.PropertyId.Value, ct);
        }
        else if (!currentUser.IsInRole("Admin") && !currentUser.IsInRole("PlatformAdmin"))
        {
            throw new ForbiddenException("Authorization required to modify this listing.");
        }

        if (cmd.CloseTenantPlaced)
        {
            listing.CloseTenantPlaced(actor, "Closed manually: unit taken / tenant placed.");
        }
        else
        {
            var expiryDays = await MooveinnLifecycleHelper.ResolveExpiryDaysAsync(db, ct);
            listing.Renew(expiryDays, actor);
        }

        await db.SaveChangesAsync(ct);
        return MooveinnMapper.ToDto(listing);
    }
}

public record InviteStandaloneListerToMajiLedgerCommand(
    Guid ListerProfileId,
    string? SiteOriginUrl = null) : IRequest<MooveinnListerProfileDto>;

public class InviteStandaloneListerToMajiLedgerHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<InviteStandaloneListerToMajiLedgerCommand, MooveinnListerProfileDto>
{
    public async Task<MooveinnListerProfileDto> Handle(InviteStandaloneListerToMajiLedgerCommand cmd, CancellationToken ct)
    {
        var profile = await db.MooveinnListerProfiles.FirstOrDefaultAsync(p => p.Id == cmd.ListerProfileId, ct)
            ?? throw new NotFoundException(nameof(MooveinnListerProfile), cmd.ListerProfileId);

        var actor = currentUser.UserId ?? "Sales";
        profile.MarkInvitedToMajiLedger(actor);
        await db.SaveChangesAsync(ct);

        if (smsGateway != null)
        {
            var origin = (cmd.SiteOriginUrl ?? "https://majiledger.spacekc.com").TrimEnd('/');
            var signupUrl = $"{origin}/get-started?phone={Uri.EscapeDataString(profile.PhoneE164)}";
            try
            {
                await smsGateway.SendSmsAsync(
                    PhoneNormalizer.NormalizeDigits(profile.PhoneE164),
                    $"SpaceKC: Your Mooveinn listing is live! Manage rent, receipts & free prepaid water meters on MajiLedger Free (up to 100 units): {signupUrl}",
                    ct);
            }
            catch { }
        }

        return MooveinnMapper.ToProfileDto(profile);
    }
}
