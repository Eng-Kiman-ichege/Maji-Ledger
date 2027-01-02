using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.Auth;
using MajiLedger.Application.Features.SalesPipeline;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MajiLedger.Application.Features.Onboarding;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record SendOnboardingOtpResultDto(
    bool Sent,
    string NormalizedPhone,
    string MaskedPhone,
    string Message);

public record VerifyOnboardingOtpResultDto(
    bool Verified,
    Guid VerificationToken);

public record SubmitOnboardingResultDto(
    Guid SubmissionId,
    Guid UserId,
    Guid PropertyId,
    string Email,
    bool LoginSmsSent,
    string SalesNotificationStatus,
    Guid? AccountId = null,
    Guid? PersonId = null,
    Guid? SalesLeadId = null,
    bool ExistingAccountLoggedIn = false,
    bool IsDuplicatePropertyFlagged = false,
    string? DuplicateWarning = null,
    bool PendingOwnerApproval = false,
    int BlankUnitsCreated = 0,
    bool UnitsCappedAtFreeLimit = false,
    LoginResultDto? Session = null);

public record OnboardingSubmissionSummaryDto(
    Guid Id,
    string ApplicantRole,
    string FullName,
    string PhoneNumber,
    string Email,
    string? LandlordName,
    string? LandlordPhone,
    string PropertyName,
    string Location,
    double? Latitude,
    double? Longitude,
    int UnitCount,
    string BuildingType,
    string CurrentWaterBilling,
    string WaterSource,
    string NeedsCsv,
    string BestTimeToReach,
    string SalesNotificationStatus,
    DateTime CreatedAt);

// ── Commands & Queries ────────────────────────────────────────────────────────

public record SendOnboardingOtpCommand(string PhoneNumber) : IRequest<SendOnboardingOtpResultDto>;

public record VerifyOnboardingOtpCommand(string PhoneNumber, string Code) : IRequest<VerifyOnboardingOtpResultDto>;

public record SubmitOnboardingCommand(
    string Role,
    string FullName,
    string PhoneNumber,
    string Email,
    string? LandlordName,
    string? LandlordPhone,
    Guid VerificationToken,
    string PropertyName,
    string Location,
    double? Latitude,
    double? Longitude,
    string? GoogleMapsUrl,
    int UnitCount,
    string BuildingType,
    string CurrentWaterBilling,
    string WaterSource,
    List<string> Needs,
    string BestTimeToReach,
    bool ConsentAccepted,
    string? SiteOriginUrl = null,
    string? SalesNotifyPhone = null,
    string? Country = null,
    string? County = null,
    string? SubCounty = null,
    string? Area = null,
    string? ConsentPolicyVersion = null,
    string? ConsentWording = null) : IRequest<SubmitOnboardingResultDto>;

public record GetOnboardingSubmissionsQuery(int PageSize = 50) : IRequest<List<OnboardingSubmissionSummaryDto>>;

// ── Handlers ──────────────────────────────────────────────────────────────────

public class SendOnboardingOtpHandler(
    IApplicationDbContext db,
    ISmsGatewayService? smsGateway = null,
    ILogger<SendOnboardingOtpHandler>? logger = null)
    : IRequestHandler<SendOnboardingOtpCommand, SendOnboardingOtpResultDto>
{
    public async Task<SendOnboardingOtpResultDto> Handle(SendOnboardingOtpCommand req, CancellationToken ct)
    {
        var normalizedPhone = OnboardingHelpers.NormalizePhoneNumber(req.PhoneNumber);
        var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(CultureInfo.InvariantCulture);
        var hash = OnboardingHelpers.HashOtp(normalizedPhone, code);

        var challenge = PhoneOtpChallenge.Create(
            normalizedPhone,
            hash,
            DateTime.UtcNow.AddMinutes(10),
            "Onboarding");

        db.PhoneOtpChallenges.Add(challenge);
        await db.SaveChangesAsync(ct);

        var smsBody = $"MajiLedger: Your verification code is {code}. Enter it to verify your phone number (valid 10 mins).";
        if (smsGateway != null)
        {
            await smsGateway.SendSmsAsync(normalizedPhone, smsBody, ct);
        }
        else
        {
            logger?.LogWarning("No ISmsGatewayService registered; OTP challenge {ChallengeId} saved without SMS dispatch.", challenge.Id);
        }

        return new SendOnboardingOtpResultDto(
            Sent: true,
            NormalizedPhone: normalizedPhone,
            MaskedPhone: OnboardingHelpers.MaskPhone(normalizedPhone),
            Message: $"Verification code sent to {OnboardingHelpers.MaskPhone(normalizedPhone)}.");
    }
}

public class VerifyOnboardingOtpHandler(IApplicationDbContext db)
    : IRequestHandler<VerifyOnboardingOtpCommand, VerifyOnboardingOtpResultDto>
{
    public async Task<VerifyOnboardingOtpResultDto> Handle(VerifyOnboardingOtpCommand req, CancellationToken ct)
    {
        var normalizedPhone = OnboardingHelpers.NormalizePhoneNumber(req.PhoneNumber);
        var cleanCode = (req.Code ?? string.Empty).Trim();
        if (cleanCode.Length != 6 || !cleanCode.All(char.IsDigit))
            throw new ValidationException("Enter the 6-digit verification code sent to your phone.");

        var challenge = await db.PhoneOtpChallenges
            .Where(c => c.PhoneNormalized == normalizedPhone && c.ConsumedAtUtc == null)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct)
            ?? throw new ValidationException("No active verification code was found for this phone number. Please request a new code.");

        if (challenge.IsExpired(DateTime.UtcNow))
            throw new ValidationException("Your verification code has expired. Please request a new code.");

        if (challenge.AttemptCount >= 5)
            throw new ValidationException("Too many incorrect attempts. Please request a new verification code.");

        var expectedBytes = Encoding.UTF8.GetBytes(challenge.CodeHash);
        var actualBytes = Encoding.UTF8.GetBytes(OnboardingHelpers.HashOtp(normalizedPhone, cleanCode));
        if (expectedBytes.Length != actualBytes.Length || !CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes))
        {
            challenge.RegisterFailedAttempt();
            await db.SaveChangesAsync(ct);
            throw new ValidationException("Invalid verification code. Please check the SMS and try again.");
        }

        challenge.MarkVerified(DateTime.UtcNow);
        await db.SaveChangesAsync(ct);

        return new VerifyOnboardingOtpResultDto(true, challenge.Id);
    }
}

public class SubmitOnboardingHandler(
    IApplicationDbContext db,
    IPasswordHasher passwordHasher,
    ISmsGatewayService? smsGateway = null,
    ILogger<SubmitOnboardingHandler>? logger = null,
    IJwtTokenService? jwtTokenService = null)
    : IRequestHandler<SubmitOnboardingCommand, SubmitOnboardingResultDto>
{
    public const string DefaultConsentPolicyVersion = "2026-12-SpaceKC-v1";
    public const string DefaultConsentWording =
        "I agree to be contacted about MajiLedger and to the Space KC Privacy Policy.";

    public async Task<SubmitOnboardingResultDto> Handle(SubmitOnboardingCommand cmd, CancellationToken ct)
    {
        ValidateRequest(cmd);

        var normalizedEmail = cmd.Email.Trim().ToLowerInvariant();
        var normalizedPhone = OnboardingHelpers.NormalizePhoneNumber(cmd.PhoneNumber);
        var phoneE164 = PhoneNormalizer.ToE164(cmd.PhoneNumber);
        var isCaretaker = string.Equals(cmd.Role.Trim(), "Caretaker", StringComparison.OrdinalIgnoreCase);

        // Verify phone OTP challenge
        var challenge = await db.PhoneOtpChallenges
            .FirstOrDefaultAsync(c => c.Id == cmd.VerificationToken, ct);

        if (challenge == null ||
            challenge.PhoneNormalized != normalizedPhone ||
            !challenge.IsVerified ||
            challenge.IsConsumed ||
            challenge.VerifiedAtUtc!.Value.AddMinutes(30) < DateTime.UtcNow)
        {
            throw new ValidationException("Phone verification has expired or is invalid. Please verify your phone number in Step 1.");
        }

        var now = DateTime.UtcNow;
        var consentVersion = string.IsNullOrWhiteSpace(cmd.ConsentPolicyVersion) ? DefaultConsentPolicyVersion : cmd.ConsentPolicyVersion.Trim();
        var consentWording = string.IsNullOrWhiteSpace(cmd.ConsentWording) ? DefaultConsentWording : cmd.ConsentWording.Trim();

        // Unique Person key (+2547...): existing phone logs in & adds the property instead of duplicating accounts
        var rawPhone = cmd.PhoneNumber.Trim();
        var existingUser = await db.ApplicationUsers
            .Include(u => u.PropertyAccesses.Where(pa => pa.RevokedAt == null))
            .FirstOrDefaultAsync(u =>
                u.PhoneNumber == phoneE164 ||
                u.PhoneNumber == normalizedPhone ||
                u.PhoneNumber == rawPhone, ct);

        if (existingUser == null)
        {
            var emailOwnerExists = await db.ApplicationUsers.AnyAsync(u => u.Email == normalizedEmail, ct);
            if (emailOwnerExists)
            {
                throw new ConflictException(
                    "An account with this email address already exists under another phone number. Please sign in instead or use another email.");
            }
        }

        var person = await db.Persons
            .FirstOrDefaultAsync(p => p.PhoneNumber == phoneE164 || p.PhoneNumber == normalizedPhone, ct);

        if (person == null)
        {
            person = Person.Create(
                phoneNumberE164: phoneE164,
                fullName: cmd.FullName.Trim(),
                email: normalizedEmail,
                phoneConfirmed: true,
                consentAccepted: cmd.ConsentAccepted,
                consentPolicyVersion: consentVersion,
                consentWording: consentWording,
                createdBy: "SelfSignup");
            db.Persons.Add(person);
            await db.SaveChangesAsync(ct);
        }
        else
        {
            person.ConfirmPhone(now);
            person.RecordConsent(consentVersion, consentWording, now);
            person.UpdateContact(cmd.FullName.Trim(), normalizedEmail, "SelfSignup");
        }

        var (lat, lng) = ResolveCoordinates(cmd.Latitude, cmd.Longitude, cmd.GoogleMapsUrl);
        var role = MapApplicantRole(cmd.Role);
        var resolvedLocation = BuildFormattedLocation(cmd);
        var tempPassword = OnboardingHelpers.GenerateTemporaryPassword();

        Owner? owner = null;
        if (role == UserRole.Owner)
        {
            owner = await db.Owners
                .FirstOrDefaultAsync(o => o.PhoneNumber == phoneE164 || o.PhoneNumber == normalizedPhone || o.PhoneNumber == rawPhone, ct);
            if (owner == null)
            {
                owner = Owner.Create(
                    cmd.FullName.Trim(),
                    phoneE164,
                    email: normalizedEmail,
                    address: resolvedLocation,
                    createdBy: "SelfSignup");
                db.Owners.Add(owner);
                await db.SaveChangesAsync(ct);
            }
        }
        else if (existingUser?.OwnerId.HasValue == true)
        {
            owner = await db.Owners.FirstOrDefaultAsync(o => o.Id == existingUser.OwnerId.Value, ct);
        }

        bool existingAccountLoggedIn = existingUser != null;
        ApplicationUser user;
        if (existingUser != null)
        {
            user = existingUser;
            user.ConfirmPhone(now);
            if (!user.PersonId.HasValue)
                user.LinkPerson(person.Id);
            if (owner != null && !user.OwnerId.HasValue)
                user.LinkToOwner(owner.Id);
        }
        else
        {
            var passwordHash = passwordHasher.HashPassword(tempPassword);
            user = ApplicationUser.Create(
                email: normalizedEmail,
                phoneNumber: phoneE164,
                fullName: cmd.FullName.Trim(),
                passwordHash: passwordHash,
                role: role,
                ownerId: owner?.Id,
                personId: person.Id,
                phoneConfirmed: true);
            db.ApplicationUsers.Add(user);
            await db.SaveChangesAsync(ct);
        }

        // Reuse existing Account for returning Person or create a new Free Account (up to 100 units)
        var account = await db.Accounts
            .FirstOrDefaultAsync(a => a.PrimaryPersonId == person.Id && a.IsActive, ct);

        if (account == null && user.PersonId.HasValue)
        {
            var viaRoleAccountId = await db.PropertyRoles
                .Where(pr => pr.PersonId == user.PersonId.Value && pr.Status == PropertyRoleStatus.Active)
                .Select(pr => (Guid?)pr.AccountId)
                .FirstOrDefaultAsync(ct);
            if (viaRoleAccountId.HasValue)
                account = await db.Accounts.FirstOrDefaultAsync(a => a.Id == viaRoleAccountId.Value && a.IsActive, ct);
        }

        if (account == null)
        {
            account = Account.Create(
                name: isCaretaker ? $"{cmd.LandlordName!.Trim()} ({cmd.PropertyName.Trim()})" : $"{cmd.FullName.Trim()} Account",
                primaryPersonId: person.Id,
                primaryOwnerId: owner?.Id,
                planType: AccountPlanType.Free,
                unitLimit: Account.DefaultFreeUnitLimit,
                createdBy: normalizedEmail);
            db.Accounts.Add(account);
            await db.SaveChangesAsync(ct);
        }

        // Detect duplicate property name + pin under ANOTHER account
        var normalizedPropName = cmd.PropertyName.Trim().ToLowerInvariant();
        var otherAccountCandidates = await db.Properties
            .AsNoTracking()
            .Where(p => p.AccountId != account.Id && p.Name.ToLower() == normalizedPropName)
            .Select(p => new { p.Id, p.Name, p.AccountId, p.Latitude, p.Longitude, p.County, p.Town })
            .ToListAsync(ct);

        string? duplicateWarning = null;
        foreach (var cand in otherAccountCandidates)
        {
            var pinMatches = lat.HasValue && lng.HasValue && cand.Latitude.HasValue && cand.Longitude.HasValue
                ? Math.Abs(cand.Latitude.Value - lat.Value) <= 0.005 && Math.Abs(cand.Longitude.Value - lng.Value) <= 0.005
                : string.Equals(cand.County, cmd.County?.Trim(), StringComparison.OrdinalIgnoreCase) ||
                  string.Equals(cand.Town, cmd.SubCounty?.Trim() ?? cmd.Area?.Trim(), StringComparison.OrdinalIgnoreCase) ||
                  (!lat.HasValue && !cand.Latitude.HasValue);

            if (pinMatches)
            {
                duplicateWarning = $"Potential duplicate property: '{cand.Name}' with matching name & location pin already exists under another account.";
                break;
            }
        }

        var propType = MapPropertyType(cmd.BuildingType);
        var coordsDesc = lat.HasValue && lng.HasValue
            ? $" GPS: {lat.Value.ToString("F6", CultureInfo.InvariantCulture)}, {lng.Value.ToString("F6", CultureInfo.InvariantCulture)}."
            : string.Empty;
        var mapsDesc = !string.IsNullOrWhiteSpace(cmd.GoogleMapsUrl)
            ? $" Map: {cmd.GoogleMapsUrl.Trim()}"
            : string.Empty;
        var propDescription =
            $"Onboarding signup ({cmd.Role.Trim()}) · {cmd.UnitCount} units ({cmd.BuildingType.Trim()}) · " +
            $"Current water billing: {cmd.CurrentWaterBilling.Trim()} · Water source: {cmd.WaterSource.Trim()}." +
            coordsDesc + mapsDesc;

        var resolvedTown = !string.IsNullOrWhiteSpace(cmd.SubCounty)
            ? cmd.SubCounty.Trim()
            : (!string.IsNullOrWhiteSpace(cmd.Area) ? cmd.Area.Trim() : resolvedLocation);

        var setupStatus = isCaretaker
            ? PropertySetupStatus.PendingOwnerApproval
            : PropertySetupStatus.SettingUp;

        var property = Property.Create(
            name: cmd.PropertyName.Trim(),
            type: propType,
            physicalAddress: resolvedLocation,
            county: string.IsNullOrWhiteSpace(cmd.County) ? null : Truncate(cmd.County.Trim(), 100),
            town: Truncate(resolvedTown, 100),
            description: propDescription,
            propertyCode: $"ML-{Guid.NewGuid():N}"[..10].ToUpperInvariant(),
            createdBy: normalizedEmail,
            accountId: account.Id,
            verificationLevel: 1,
            setupStatus: setupStatus,
            latitude: lat,
            longitude: lng,
            waterSource: cmd.WaterSource.Trim(),
            currentWaterBilling: cmd.CurrentWaterBilling.Trim());

        if (!string.IsNullOrWhiteSpace(duplicateWarning))
            property.FlagDuplicate(duplicateWarning, normalizedEmail);

        db.Properties.Add(property);
        await db.SaveChangesAsync(ct);

        if (owner != null)
            db.PropertyOwnerships.Add(PropertyOwnership.Create(owner.Id, property.Id, OwnershipRole.PrimaryOwner, normalizedEmail));

        db.PropertyAccesses.Add(PropertyAccess.Grant(user.Id, property.Id, PropertyAccessRole.FullAccess, "SelfSignup"));

        // Create PropertyRole from Phase 1 Permission Engine template
        var roleTemplate = PermissionEngine.GetTemplate(cmd.Role);
        var propRole = PropertyRole.CreateActive(
            accountId: account.Id,
            propertyId: property.Id,
            personId: person.Id,
            applicationUserId: user.Id,
            roleType: roleTemplate.RoleType,
            roleName: roleTemplate.DisplayName,
            templateKey: roleTemplate.Key,
            permissionMatrixJson: PermissionEngine.SerializeMatrix(roleTemplate.DefaultLevels),
            createdBy: normalizedEmail);
        db.PropertyRoles.Add(propRole);

        // Auto-create default building & blank units up to account free limit (100 units across account)
        var mainBuilding = Building.Create(property.Id, "Main Block", floorCount: null, description: "Auto-created from onboarding", createdBy: normalizedEmail);
        db.Buildings.Add(mainBuilding);
        await db.SaveChangesAsync(ct);

        var existingAccountUnits = await db.Apartments
            .Where(a => !a.IsArchived && a.Property != null && a.Property.AccountId == account.Id)
            .CountAsync(ct);
        var remainingCapacity = account.PlanType == AccountPlanType.Free
            ? Math.Max(0, account.UnitLimit - existingAccountUnits)
            : cmd.UnitCount;
        var unitsToCreate = Math.Min(cmd.UnitCount, remainingCapacity);
        var unitsCapped = cmd.UnitCount > remainingCapacity;

        for (var i = 1; i <= unitsToCreate; i++)
        {
            db.Apartments.Add(Apartment.Create(
                buildingId: mainBuilding.Id,
                unitNumber: $"Unit {i}",
                createdBy: normalizedEmail,
                propertyId: property.Id));
        }

        // Activity log entries
        db.PropertyActivities.Add(PropertyActivity.Log(
            property.Id,
            account.Id,
            "OnboardingSubmitted",
            $"{property.Name} created via Get Started Free ({unitsToCreate} blank units)",
            cmd.FullName.Trim(),
            $"Role: {cmd.Role.Trim()} | Verification level: 1 | Status: {setupStatus}"));

        if (!string.IsNullOrWhiteSpace(duplicateWarning))
        {
            db.PropertyActivities.Add(PropertyActivity.Log(
                property.Id,
                account.Id,
                "DuplicateFlagged",
                "Potential duplicate property name and pin flagged for SpaceKC review",
                "System",
                duplicateWarning));
        }

        var needsCsv = string.Join(", ", cmd.Needs.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()));
        var submission = OnboardingSubmission.Create(
            applicantRole: cmd.Role,
            fullName: cmd.FullName,
            phoneNumber: normalizedPhone,
            email: normalizedEmail,
            landlordName: cmd.LandlordName,
            landlordPhone: cmd.LandlordPhone,
            phoneVerified: true,
            otpChallengeId: challenge.Id,
            propertyName: cmd.PropertyName,
            location: resolvedLocation,
            latitude: lat,
            longitude: lng,
            googleMapsUrl: cmd.GoogleMapsUrl,
            unitCount: cmd.UnitCount,
            buildingType: cmd.BuildingType,
            currentWaterBilling: cmd.CurrentWaterBilling,
            waterSource: cmd.WaterSource,
            needsCsv: needsCsv,
            bestTimeToReach: cmd.BestTimeToReach,
            consentAccepted: cmd.ConsentAccepted,
            consentPolicyVersion: consentVersion,
            consentWording: consentWording);

        challenge.MarkConsumed(now);
        db.OnboardingSubmissions.Add(submission);

        // Caretaker path: create referral record & dispatch SMS invite to owner
        var publicBaseUrl = (cmd.SiteOriginUrl ?? "https://majiledger.spacekc.com").TrimEnd('/');
        if (isCaretaker && !string.IsNullOrWhiteSpace(cmd.LandlordPhone))
        {
            var landlordDigits = OnboardingHelpers.NormalizePhoneNumber(cmd.LandlordPhone);
            var landlordE164 = PhoneNormalizer.ToE164(cmd.LandlordPhone);
            var inviteToken = Guid.NewGuid().ToString("N")[..16].ToUpperInvariant();

            var rewardSetting = await db.SystemSettings
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Key == "CaretakerReferralRewardKes", ct);
            var rewardKes = rewardSetting != null && decimal.TryParse(rewardSetting.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedReward)
                ? parsedReward
                : 1000m;

            var ownerInviteSmsSent = false;
            if (smsGateway != null)
            {
                try
                {
                    var inviteUrl = $"{publicBaseUrl}/owner-invite?token={inviteToken}";
                    var ownerSms = $"MajiLedger: {cmd.FullName.Trim()} set up {cmd.PropertyName.Trim()} ({cmd.UnitCount} units) for your approval. Review & claim ownership: {inviteUrl}";
                    await smsGateway.SendSmsAsync(landlordDigits, ownerSms, ct);
                    ownerInviteSmsSent = true;
                }
                catch (Exception ex)
                {
                    logger?.LogWarning(ex, "Could not send owner handover invite SMS to {LandlordPhone}.", landlordDigits);
                }
            }

            db.CaretakerReferrals.Add(CaretakerReferral.Create(
                submissionId: submission.Id,
                propertyId: property.Id,
                accountId: account.Id,
                caretakerPersonId: person.Id,
                caretakerUserId: user.Id,
                landlordName: cmd.LandlordName!.Trim(),
                landlordPhoneE164: landlordE164,
                inviteToken: inviteToken,
                inviteSmsSent: ownerInviteSmsSent,
                rewardAmountKes: rewardKes,
                createdBy: normalizedEmail));

            db.PropertyActivities.Add(PropertyActivity.Log(
                property.Id,
                account.Id,
                "OwnerInviteSent",
                $"Owner handover invite sent to {cmd.LandlordName!.Trim()} ({landlordE164})",
                cmd.FullName.Trim(),
                ownerInviteSmsSent ? "SMS invite delivered." : "Invite recorded; SMS gateway unavailable."));
        }

        // Create Sales Lead when Prepaid water meters or Both are picked
        Guid? salesLeadId = null;
        var wantsMeters = cmd.Needs.Any(n =>
            n.Contains("meter", StringComparison.OrdinalIgnoreCase) ||
            n.Trim().Equals("Both", StringComparison.OrdinalIgnoreCase));

        if (wantsMeters)
        {
            var assignedAgentId = await SalesAssignmentHelper.ResolveAgentAsync(db, cmd.County, ct);

            var salesLead = SalesLead.Create(
                propertyName: cmd.PropertyName,
                contactName: cmd.FullName,
                contactPhoneE164: phoneE164,
                estimatedUnits: cmd.UnitCount,
                source: isCaretaker ? SalesLeadSource.CaretakerReferral : SalesLeadSource.Website,
                firstContactDueUtc: PermissionEngine.AddWorkingHours(now, 48),
                contactEmail: normalizedEmail,
                county: cmd.County,
                subCounty: cmd.SubCounty,
                area: cmd.Area ?? resolvedLocation,
                latitude: lat,
                longitude: lng,
                assignedAgentUserId: assignedAgentId,
                propertyId: property.Id,
                accountId: account.Id,
                onboardingSubmissionId: submission.Id,
                isCaretakerReferral: isCaretaker,
                notes: $"Best time: {cmd.BestTimeToReach}. Current water: {cmd.CurrentWaterBilling}. Source: {cmd.WaterSource}.",
                createdBy: "SelfSignup");
            db.SalesLeads.Add(salesLead);
            salesLeadId = salesLead.Id;

            db.PropertyActivities.Add(PropertyActivity.Log(
                property.Id,
                account.Id,
                "SalesLeadCreated",
                $"Prepaid water meter lead {salesLead.LeadCode} created ({cmd.UnitCount} units)",
                "System"));
        }

        // Notify administrators inside the portal
        var adminUserIds = await db.ApplicationUsers
            .Where(u => u.IsActive && (u.Role == UserRole.Admin || u.Role == UserRole.SalesLead))
            .Select(u => u.Id)
            .ToListAsync(ct);

        var referralNote = isCaretaker
            ? $" Referral owner: {cmd.LandlordName} ({cmd.LandlordPhone})."
            : string.Empty;
        var dupNote = string.IsNullOrWhiteSpace(duplicateWarning) ? string.Empty : $" [DUPLICATE FLAG: {duplicateWarning}]";

        foreach (var adminId in adminUserIds)
        {
            db.AppNotifications.Add(AppNotification.Create(
                adminId,
                NotificationType.General,
                $"New signup: {cmd.PropertyName.Trim()} ({cmd.UnitCount} units)",
                $"{cmd.FullName.Trim()} ({cmd.Role.Trim()}, {phoneE164}, {normalizedEmail}) signed up for {needsCsv}. Best time: {cmd.BestTimeToReach}.{referralNote}{dupNote}",
                relatedEntityType: nameof(OnboardingSubmission),
                relatedEntityId: submission.Id));
        }

        await db.SaveChangesAsync(ct);

        // Send login link & temporary password (or property-added confirmation) by SMS to the user
        var loginUrl = $"{publicBaseUrl}/login";
        var loginSmsSent = false;
        if (smsGateway != null)
        {
            try
            {
                var welcomeSms = existingAccountLoggedIn
                    ? $"MajiLedger: {cmd.PropertyName.Trim()} has been added to your account. Sign in at {loginUrl} with your phone number."
                    : $"MajiLedger: Your free account is ready! Sign in at {loginUrl} with your phone ({phoneE164}) or email {normalizedEmail} and temp password {tempPassword}.";
                await smsGateway.SendSmsAsync(normalizedPhone, welcomeSms, ct);
                loginSmsSent = true;
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Could not dispatch welcome login SMS to {Phone}.", normalizedPhone);
            }
        }

        var salesStatus = "LoggedInAdminPortal";
        var salesPhone = cmd.SalesNotifyPhone;
        if (!string.IsNullOrWhiteSpace(salesPhone) && smsGateway != null)
        {
            try
            {
                var leadSummary =
                    $"New MajiLedger lead: {cmd.FullName.Trim()} ({cmd.Role.Trim()}, {phoneE164}) | " +
                    $"{cmd.PropertyName.Trim()} ({cmd.UnitCount} units, {resolvedLocation}) | Needs: {needsCsv} | Time: {cmd.BestTimeToReach}{referralNote}";
                await smsGateway.SendSmsAsync(salesPhone.Trim(), Truncate(leadSummary, 320), ct);
                salesStatus = "SalesAlertDispatched";
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Sales notification dispatch failed for submission {SubmissionId}.", submission.Id);
                salesStatus = "SalesAlertFailed";
            }
        }

        submission.AttachProvisionedAccount(
            user.Id,
            owner?.Id,
            property.Id,
            salesStatus,
            accountId: account.Id,
            personId: person.Id,
            salesLeadId: salesLeadId,
            isDuplicateFlagged: !string.IsNullOrWhiteSpace(duplicateWarning));
        await db.SaveChangesAsync(ct);

        LoginResultDto? session = null;
        if (jwtTokenService != null)
        {
            var reloadedUser = await db.ApplicationUsers
                .Include(u => u.PropertyAccesses.Where(pa => pa.RevokedAt == null))
                .FirstAsync(u => u.Id == user.Id, ct);
            session = await AuthSessionBuilder.BuildLoginResultAsync(db, jwtTokenService, reloadedUser, ct);
        }

        return new SubmitOnboardingResultDto(
            submission.Id,
            user.Id,
            property.Id,
            user.Email,
            loginSmsSent,
            salesStatus,
            AccountId: account.Id,
            PersonId: person.Id,
            SalesLeadId: salesLeadId,
            ExistingAccountLoggedIn: existingAccountLoggedIn,
            IsDuplicatePropertyFlagged: !string.IsNullOrWhiteSpace(duplicateWarning),
            DuplicateWarning: duplicateWarning,
            PendingOwnerApproval: isCaretaker,
            BlankUnitsCreated: unitsToCreate,
            UnitsCappedAtFreeLimit: unitsCapped,
            Session: session);
    }

    private static void ValidateRequest(SubmitOnboardingCommand cmd)
    {
        if (string.IsNullOrWhiteSpace(cmd.FullName))
            throw new ValidationException("Full name is required.");
        if (string.IsNullOrWhiteSpace(cmd.Email) || !cmd.Email.Contains('@'))
            throw new ValidationException("A valid email address is required.");
        if (string.Equals(cmd.Role.Trim(), "Caretaker", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(cmd.LandlordName) || string.IsNullOrWhiteSpace(cmd.LandlordPhone))
                throw new ValidationException("Landlord or manager name and phone are required when signing up as a caretaker.");
            OnboardingHelpers.NormalizePhoneNumber(cmd.LandlordPhone);
        }
        if (string.IsNullOrWhiteSpace(cmd.PropertyName))
            throw new ValidationException("Property name is required.");
        if (string.IsNullOrWhiteSpace(BuildFormattedLocation(cmd)))
            throw new ValidationException("Location (county, sub-county, or area) is required.");
        if (cmd.UnitCount < 1)
            throw new ValidationException("Number of units must be at least 1.");
        if (cmd.Needs == null || cmd.Needs.Count == 0 || cmd.Needs.All(string.IsNullOrWhiteSpace))
            throw new ValidationException("Select at least one option under What do you need.");
        if (!cmd.ConsentAccepted)
            throw new ValidationException("Please accept the consent and privacy policy terms before submitting.");
    }

    private static (double? Lat, double? Lng) ResolveCoordinates(double? lat, double? lng, string? googleMapsUrl)
    {
        if (lat.HasValue && lng.HasValue)
            return (lat, lng);

        if (string.IsNullOrWhiteSpace(googleMapsUrl))
            return (null, null);

        var match = Regex.Match(googleMapsUrl, @"(@|[?&](?:q|ll)=)(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)");
        if (match.Success &&
            double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedLat) &&
            double.TryParse(match.Groups[3].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedLng))
        {
            return (parsedLat, parsedLng);
        }

        return (null, null);
    }

    private static UserRole MapApplicantRole(string role)
    {
        var r = role.Trim();
        if (r.Equals("Caretaker", StringComparison.OrdinalIgnoreCase))
            return UserRole.Staff;
        if (r.Contains("Manager", StringComparison.OrdinalIgnoreCase) ||
            r.Equals("Agency", StringComparison.OrdinalIgnoreCase))
            return UserRole.Manager;
        return UserRole.Owner;
    }

    private static PropertyType MapPropertyType(string buildingType)
    {
        var bt = (buildingType ?? string.Empty).Trim();
        if (bt.Contains("Commercial", StringComparison.OrdinalIgnoreCase)) return PropertyType.Commercial;
        if (bt.Contains("Mixed", StringComparison.OrdinalIgnoreCase)) return PropertyType.Mixed;
        return PropertyType.Residential;
    }

    private static string BuildFormattedLocation(SubmitOnboardingCommand cmd)
    {
        if (!string.IsNullOrWhiteSpace(cmd.Location))
            return cmd.Location.Trim();

        var parts = new[] { cmd.Area, cmd.SubCounty, cmd.County, cmd.Country }
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p!.Trim())
            .ToArray();

        return parts.Length > 0 ? string.Join(", ", parts) : string.Empty;
    }

    private static string Truncate(string input, int maxLen) =>
        input.Length <= maxLen ? input : input[..maxLen];
}

public class GetOnboardingSubmissionsHandler(IApplicationDbContext db)
    : IRequestHandler<GetOnboardingSubmissionsQuery, List<OnboardingSubmissionSummaryDto>>
{
    public async Task<List<OnboardingSubmissionSummaryDto>> Handle(GetOnboardingSubmissionsQuery req, CancellationToken ct)
    {
        return await db.OnboardingSubmissions
            .AsNoTracking()
            .OrderByDescending(s => s.CreatedAt)
            .Take(Math.Clamp(req.PageSize, 1, 200))
            .Select(s => new OnboardingSubmissionSummaryDto(
                s.Id,
                s.ApplicantRole,
                s.FullName,
                s.PhoneNumber,
                s.Email,
                s.LandlordName,
                s.LandlordPhone,
                s.PropertyName,
                s.Location,
                s.Latitude,
                s.Longitude,
                s.UnitCount,
                s.BuildingType,
                s.CurrentWaterBilling,
                s.WaterSource,
                s.NeedsCsv,
                s.BestTimeToReach,
                s.SalesNotificationStatus,
                s.CreatedAt))
            .ToListAsync(ct);
    }
}

internal static class OnboardingHelpers
{
    public static string NormalizePhoneNumber(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            throw new ValidationException("Phone number is required.");

        var trimmed = phone.Trim();
        var digits = new string(trimmed.Where(char.IsDigit).ToArray());

        if (digits.StartsWith("00") && digits.Length > 4)
            digits = digits[2..];

        // Kenyan national formats (07XXXXXXXX / 01XXXXXXXX / 7XXXXXXXX / 1XXXXXXXX / 2547XXXXXXXX)
        if (digits.StartsWith("254") && digits.Length == 12)
            return digits;
        if (digits.StartsWith("0") && digits.Length == 10 && (digits[1] == '7' || digits[1] == '1'))
            return "254" + digits[1..];
        if ((digits.StartsWith("7") || digits.StartsWith("1")) && digits.Length == 9 && !trimmed.StartsWith("+"))
            return "254" + digits;

        // International E.164 formats (e.g. +256..., +255..., +44..., +1...)
        if (!digits.StartsWith("0") && digits.Length is >= 8 and <= 15)
            return digits;

        throw new ValidationException($"Invalid phone number '{phone}'. Include a valid country code (e.g. +254 7XX XXX XXX).");
    }

    public static string MaskPhone(string normalized) =>
        normalized.Length >= 6 ? $"{normalized[..6]}***{normalized[^3..]}" : normalized;

    public static string HashOtp(string normalizedPhone, string code)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{normalizedPhone}:{code}"));
        return Convert.ToHexString(bytes);
    }

    public static string GenerateTemporaryPassword()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#$";
        var buf = new char[12];
        for (var i = 0; i < buf.Length; i++)
        {
            buf[i] = chars[RandomNumberGenerator.GetInt32(chars.Length)];
        }
        return new string(buf);
    }
}
