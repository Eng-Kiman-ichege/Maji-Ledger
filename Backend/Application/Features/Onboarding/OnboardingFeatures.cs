using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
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
    string SalesNotificationStatus);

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
    string? Area = null) : IRequest<SubmitOnboardingResultDto>;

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
    ILogger<SubmitOnboardingHandler>? logger = null)
    : IRequestHandler<SubmitOnboardingCommand, SubmitOnboardingResultDto>
{
    public async Task<SubmitOnboardingResultDto> Handle(SubmitOnboardingCommand cmd, CancellationToken ct)
    {
        ValidateRequest(cmd);

        var normalizedEmail = cmd.Email.Trim().ToLowerInvariant();
        var normalizedPhone = OnboardingHelpers.NormalizePhoneNumber(cmd.PhoneNumber);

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

        // Prevent duplicate email or phone accounts
        var rawPhone = cmd.PhoneNumber.Trim();
        var existingUser = await db.ApplicationUsers
            .AnyAsync(u => u.Email == normalizedEmail || u.PhoneNumber == normalizedPhone || u.PhoneNumber == rawPhone, ct);
        if (existingUser)
            throw new ConflictException("An account with this email or phone number already exists. Please sign in instead.");

        var (lat, lng) = ResolveCoordinates(cmd.Latitude, cmd.Longitude, cmd.GoogleMapsUrl);
        var role = MapApplicantRole(cmd.Role);
        var tempPassword = OnboardingHelpers.GenerateTemporaryPassword();
        var passwordHash = passwordHasher.HashPassword(tempPassword);

        // Attach or create Owner record for landlord/manager/agency/developer signups
        Owner? owner = null;
        if (role == UserRole.Owner)
        {
            owner = await db.Owners
                .FirstOrDefaultAsync(o => o.PhoneNumber == normalizedPhone || o.PhoneNumber == rawPhone, ct);
            if (owner == null)
            {
                owner = Owner.Create(
                    cmd.FullName.Trim(),
                    normalizedPhone,
                    email: normalizedEmail,
                    address: cmd.Location.Trim(),
                    createdBy: "SelfSignup");
                db.Owners.Add(owner);
                await db.SaveChangesAsync(ct);
            }
        }

        var user = ApplicationUser.Create(
            email: normalizedEmail,
            phoneNumber: normalizedPhone,
            fullName: cmd.FullName.Trim(),
            passwordHash: passwordHash,
            role: role,
            ownerId: owner?.Id);
        db.ApplicationUsers.Add(user);
        await db.SaveChangesAsync(ct);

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

        var resolvedLocation = BuildFormattedLocation(cmd);
        var resolvedTown = !string.IsNullOrWhiteSpace(cmd.SubCounty)
            ? cmd.SubCounty.Trim()
            : (!string.IsNullOrWhiteSpace(cmd.Area) ? cmd.Area.Trim() : resolvedLocation);

        var property = Property.Create(
            name: cmd.PropertyName.Trim(),
            type: propType,
            physicalAddress: resolvedLocation,
            county: string.IsNullOrWhiteSpace(cmd.County) ? null : Truncate(cmd.County.Trim(), 100),
            town: Truncate(resolvedTown, 100),
            description: propDescription,
            propertyCode: $"ML-{Guid.NewGuid():N}"[..10].ToUpperInvariant(),
            createdBy: normalizedEmail);
        db.Properties.Add(property);
        await db.SaveChangesAsync(ct);

        if (owner != null)
        {
            db.PropertyOwnerships.Add(PropertyOwnership.Create(owner.Id, property.Id, OwnershipRole.PrimaryOwner, normalizedEmail));
        }
        db.PropertyAccesses.Add(PropertyAccess.Grant(user.Id, property.Id, PropertyAccessRole.FullAccess, "SelfSignup"));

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
            consentAccepted: cmd.ConsentAccepted);

        challenge.MarkConsumed(DateTime.UtcNow);
        db.OnboardingSubmissions.Add(submission);

        // Notify administrators inside the portal
        var adminUserIds = await db.ApplicationUsers
            .Where(u => u.Role == UserRole.Admin && u.IsActive)
            .Select(u => u.Id)
            .ToListAsync(ct);

        var referralNote = string.Equals(cmd.Role.Trim(), "Caretaker", StringComparison.OrdinalIgnoreCase)
            ? $" Referral owner: {cmd.LandlordName} ({cmd.LandlordPhone})."
            : string.Empty;

        foreach (var adminId in adminUserIds)
        {
            db.AppNotifications.Add(AppNotification.Create(
                adminId,
                NotificationType.General,
                $"New signup: {cmd.PropertyName.Trim()} ({cmd.UnitCount} units)",
                $"{cmd.FullName.Trim()} ({cmd.Role.Trim()}, {normalizedPhone}, {normalizedEmail}) signed up for {needsCsv}. Best time: {cmd.BestTimeToReach}.{referralNote}",
                relatedEntityType: nameof(OnboardingSubmission),
                relatedEntityId: submission.Id));
        }

        await db.SaveChangesAsync(ct);

        // Send login link & temporary password by SMS to the new user
        var loginUrl = $"{(cmd.SiteOriginUrl ?? "https://app.majiledger.com").TrimEnd('/')}/login";
        var loginSmsSent = false;
        if (smsGateway != null)
        {
            try
            {
                var welcomeSms =
                    $"MajiLedger: Your free account is ready! Sign in at {loginUrl} with {normalizedEmail} and temp password {tempPassword}.";
                await smsGateway.SendSmsAsync(normalizedPhone, welcomeSms, ct);
                loginSmsSent = true;
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Could not dispatch welcome login SMS to {Phone}.", normalizedPhone);
            }
        }

        // Notify sales team via configured WhatsApp / SMS alert channel
        // TODO: Integrate Meta WhatsApp Cloud API webhook when WhatsApp template credentials are configured in User Secrets
        var salesStatus = "LoggedInAdminPortal";
        var salesPhone = cmd.SalesNotifyPhone;
        if (!string.IsNullOrWhiteSpace(salesPhone) && smsGateway != null)
        {
            try
            {
                var leadSummary =
                    $"New MajiLedger lead: {cmd.FullName.Trim()} ({cmd.Role.Trim()}, {normalizedPhone}) | " +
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

        submission.AttachProvisionedAccount(user.Id, owner?.Id, property.Id, salesStatus);
        await db.SaveChangesAsync(ct);

        return new SubmitOnboardingResultDto(
            submission.Id,
            user.Id,
            property.Id,
            user.Email,
            loginSmsSent,
            salesStatus);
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

    private static UserRole MapApplicantRole(string role) =>
        role.Trim().Equals("Caretaker", StringComparison.OrdinalIgnoreCase)
            ? UserRole.Staff
            : UserRole.Owner;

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
