using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.Security;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MajiLedger.Application.Features.Auth;

// ── Phase 1 Auth DTOs ─────────────────────────────────────────────────────────

public record PropertyRoleAssignmentDto(
    Guid PropertyId,
    string PropertyName,
    Guid AccountId,
    string RoleName,
    PropertyRoleType RoleType,
    PropertySetupStatus SetupStatus,
    int VerificationLevel);

public record SendLoginOtpResultDto(
    bool Sent,
    string NormalizedPhone,
    string PhoneE164,
    string MaskedPhone,
    string Message);

public record ExternalLoginResultDto(
    bool Authenticated,
    bool NeedsOnboarding,
    string Provider,
    string? SubjectId,
    string? SuggestedEmail,
    string? SuggestedFullName,
    string Message,
    LoginResultDto? Session);

public record AuthProvidersDto(
    bool PhoneOtpEnabled,
    bool GoogleEnabled,
    string? GoogleClientId,
    bool AppleEnabled,
    string? AppleClientId);

// ── Commands & Queries ────────────────────────────────────────────────────────

public record SendLoginOtpCommand(string PhoneNumber) : IRequest<SendLoginOtpResultDto>;

public record VerifyLoginOtpCommand(string PhoneNumber, string Code) : IRequest<LoginResultDto>;

public record ExternalLoginCommand(string Provider, string IdToken) : IRequest<ExternalLoginResultDto>;

public record GetAuthProvidersQuery : IRequest<AuthProvidersDto>;

// ── Shared Session Builder ────────────────────────────────────────────────────

public static class AuthSessionBuilder
{
    public static async Task<UserDto> BuildUserDtoAsync(
        IApplicationDbContext db,
        ApplicationUser user,
        CancellationToken ct)
    {
        var authorizedPropertyIds = new HashSet<Guid>(
            user.PropertyAccesses.Where(a => a.IsActive).Select(a => a.PropertyId));

        if (user.OwnerId.HasValue)
        {
            var ownedPropertyIds = await db.PropertyOwnerships
                .Where(po => po.OwnerId == user.OwnerId.Value && po.EffectiveTo == null)
                .Select(po => po.PropertyId)
                .ToListAsync(ct);

            foreach (var pid in ownedPropertyIds)
                authorizedPropertyIds.Add(pid);
        }

        // Include properties granted through Phase 1 PropertyRole records
        var roleQuery = db.PropertyRoles
            .AsNoTracking()
            .Include(r => r.Property)
            .Where(r => r.Status == PropertyRoleStatus.Active &&
                        (r.ApplicationUserId == user.Id ||
                         (user.PersonId.HasValue && r.PersonId == user.PersonId.Value)));

        var propertyRoles = await roleQuery
            .Select(r => new PropertyRoleAssignmentDto(
                r.PropertyId,
                r.Property.Name,
                r.AccountId,
                r.RoleName,
                r.RoleType,
                r.Property.SetupStatus,
                r.Property.VerificationLevel))
            .ToListAsync(ct);

        foreach (var pr in propertyRoles)
            authorizedPropertyIds.Add(pr.PropertyId);

        Guid? primaryAccountId = propertyRoles.FirstOrDefault()?.AccountId;
        if (!primaryAccountId.HasValue && user.PersonId.HasValue)
        {
            primaryAccountId = await db.Accounts
                .AsNoTracking()
                .Where(a => a.PrimaryPersonId == user.PersonId.Value && a.IsActive)
                .Select(a => (Guid?)a.Id)
                .FirstOrDefaultAsync(ct);
        }

        var permissions = RolePermissions.GetPermissionsForRole(user.Role).ToList();
        var modules = RolePermissions.GetModulesForRole(user.Role).ToList();

        return new UserDto(
            user.Id,
            user.Email,
            user.FullName,
            user.PhoneNumber,
            user.Role,
            user.OwnerId,
            authorizedPropertyIds.ToList(),
            permissions,
            modules,
            PersonId: user.PersonId,
            AccountId: primaryAccountId,
            PhoneConfirmed: user.PhoneConfirmed,
            PropertyRoles: propertyRoles);
    }

    public static async Task<LoginResultDto> BuildLoginResultAsync(
        IApplicationDbContext db,
        IJwtTokenService jwtTokenService,
        ApplicationUser user,
        CancellationToken ct,
        string? deviceFingerprint = null,
        string? ipAddress = null,
        ISmsGatewayService? smsGateway = null)
    {
        var userDto = await BuildUserDtoAsync(db, user, ct);
        var token = jwtTokenService.GenerateToken(user, userDto.AuthorizedPropertyIds);
        await StepUpSecurityHelper.RecordSessionAndDetectNewDeviceAsync(
            db, smsGateway, user, token, deviceFingerprint, ipAddress, ct);
        return new LoginResultDto(token, userDto);
    }

    public static async Task<ApplicationUser?> FindActiveUserByPhoneAsync(
        IApplicationDbContext db,
        string phoneInput,
        CancellationToken ct)
    {
        var digits = PhoneNormalizer.NormalizeDigits(phoneInput);
        var e164 = PhoneNormalizer.ToE164(phoneInput);
        var raw = phoneInput.Trim();

        // Check via canonical Person key first
        var person = await db.Persons
            .AsNoTracking()
            .FirstOrDefaultAsync(p =>
                p.IsActive &&
                (p.PhoneNumber == e164 || p.PhoneNumber == digits || p.PhoneNumber == raw), ct);

        if (person != null)
        {
            var linkedUser = await db.ApplicationUsers
                .Include(u => u.PropertyAccesses.Where(p => p.RevokedAt == null))
                .FirstOrDefaultAsync(u => u.IsActive && u.PersonId == person.Id, ct);
            if (linkedUser != null)
                return linkedUser;
        }

        return await db.ApplicationUsers
            .Include(u => u.PropertyAccesses.Where(p => p.RevokedAt == null))
            .FirstOrDefaultAsync(u =>
                u.IsActive &&
                (u.PhoneNumber == e164 || u.PhoneNumber == digits || u.PhoneNumber == raw), ct);
    }

    public static string HashOtp(string digits, string code)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{digits}:{code}"));
        return Convert.ToHexString(bytes);
    }
}

// ── Handlers ──────────────────────────────────────────────────────────────────

public class SendLoginOtpHandler(
    IApplicationDbContext db,
    ISmsGatewayService? smsGateway = null,
    ILogger<SendLoginOtpHandler>? logger = null)
    : IRequestHandler<SendLoginOtpCommand, SendLoginOtpResultDto>
{
    public async Task<SendLoginOtpResultDto> Handle(SendLoginOtpCommand request, CancellationToken ct)
    {
        var digits = PhoneNormalizer.NormalizeDigits(request.PhoneNumber);
        var e164 = PhoneNormalizer.ToE164(request.PhoneNumber);

        var user = await AuthSessionBuilder.FindActiveUserByPhoneAsync(db, request.PhoneNumber, ct);
        if (user == null)
        {
            // Also check if a pending team invite exists for this phone number so invited users can verify & activate
            var person = await db.Persons.FirstOrDefaultAsync(p => p.PhoneNumber == e164 || p.PhoneNumber == digits, ct);
            var hasInvite = person != null && await db.PropertyRoles.AnyAsync(r => r.PersonId == person.Id && r.Status == PropertyRoleStatus.Invited, ct);
            if (!hasInvite)
                throw new NotFoundException("Account", e164);
        }

        var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(CultureInfo.InvariantCulture);
        var hash = AuthSessionBuilder.HashOtp(digits, code);

        var challenge = PhoneOtpChallenge.Create(digits, hash, DateTime.UtcNow.AddMinutes(10), "Login");
        db.PhoneOtpChallenges.Add(challenge);
        await db.SaveChangesAsync(ct);

        var msg = $"MajiLedger: Your sign-in verification code is {code}. Valid for 10 minutes.";
        if (smsGateway != null)
        {
            await smsGateway.SendSmsAsync(digits, msg, ct);
        }
        else
        {
            logger?.LogWarning("No ISmsGatewayService registered; Login OTP challenge {ChallengeId} persisted without SMS.", challenge.Id);
        }

        return new SendLoginOtpResultDto(
            Sent: true,
            NormalizedPhone: digits,
            PhoneE164: e164,
            MaskedPhone: PhoneNormalizer.Mask(e164),
            Message: $"Sign-in code sent by SMS to {PhoneNormalizer.Mask(e164)}.");
    }
}

public class VerifyLoginOtpHandler(
    IApplicationDbContext db,
    IJwtTokenService jwtTokenService,
    IPasswordHasher passwordHasher,
    ICurrentUserService? currentUser = null,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<VerifyLoginOtpCommand, LoginResultDto>
{
    public async Task<LoginResultDto> Handle(VerifyLoginOtpCommand request, CancellationToken ct)
    {
        var digits = PhoneNormalizer.NormalizeDigits(request.PhoneNumber);
        var e164 = PhoneNormalizer.ToE164(request.PhoneNumber);
        var cleanCode = (request.Code ?? string.Empty).Trim();

        if (cleanCode.Length != 6 || !cleanCode.All(char.IsDigit))
            throw new ValidationException("Enter the 6-digit SMS code.");

        var challenge = await db.PhoneOtpChallenges
            .Where(c => c.PhoneNormalized == digits && c.Purpose == "Login" && c.ConsumedAtUtc == null)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct)
            ?? throw new ValidationException("No active login code found for this phone number. Request a new code.");

        if (challenge.IsExpired(DateTime.UtcNow))
            throw new ValidationException("Your login code has expired. Please request a new code.");

        if (challenge.AttemptCount >= 5)
            throw new ValidationException("Too many incorrect attempts. Please request a new login code.");

        var expectedBytes = Encoding.UTF8.GetBytes(challenge.CodeHash);
        var actualBytes = Encoding.UTF8.GetBytes(AuthSessionBuilder.HashOtp(digits, cleanCode));
        if (expectedBytes.Length != actualBytes.Length || !CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes))
        {
            challenge.RegisterFailedAttempt();
            await db.SaveChangesAsync(ct);
            throw new ValidationException("Incorrect SMS verification code. Please try again.");
        }

        var now = DateTime.UtcNow;
        challenge.MarkVerified(now);
        challenge.MarkConsumed(now);

        var user = await AuthSessionBuilder.FindActiveUserByPhoneAsync(db, request.PhoneNumber, ct);
        if (user == null)
        {
            // Activate pending invite if invited by SMS
            var invitedPerson = await db.Persons.FirstOrDefaultAsync(p => p.PhoneNumber == e164 || p.PhoneNumber == digits, ct);
            if (invitedPerson != null)
            {
                var invites = await db.PropertyRoles
                    .Where(r => r.PersonId == invitedPerson.Id && r.Status == PropertyRoleStatus.Invited)
                    .ToListAsync(ct);
                if (invites.Count > 0)
                {
                    var mappedRole = invites[0].RoleType switch
                    {
                        PropertyRoleType.Landlord or PropertyRoleType.Developer => UserRole.Owner,
                        PropertyRoleType.PropertyManager or PropertyRoleType.Agency => UserRole.Manager,
                        PropertyRoleType.Accountant => UserRole.FinanceOfficer,
                        _ => UserRole.Staff
                    };

                    Owner? owner = null;
                    if (mappedRole == UserRole.Owner)
                    {
                        owner = await db.Owners.FirstOrDefaultAsync(o => o.PhoneNumber == digits || o.PhoneNumber == e164, ct);
                        if (owner == null)
                        {
                            owner = Owner.Create(invitedPerson.FullName, e164, invitedPerson.Email, createdBy: "TeamInvite");
                            db.Owners.Add(owner);
                            await db.SaveChangesAsync(ct);
                        }
                    }

                    var userEmail = invitedPerson.Email ?? $"{digits}@phone.majiledger.local";
                    user = ApplicationUser.Create(
                        userEmail,
                        e164,
                        invitedPerson.FullName,
                        passwordHasher.HashPassword(Guid.NewGuid().ToString("N")),
                        mappedRole,
                        ownerId: owner?.Id,
                        personId: invitedPerson.Id,
                        phoneConfirmed: true);
                    db.ApplicationUsers.Add(user);
                    await db.SaveChangesAsync(ct);

                    foreach (var inv in invites)
                    {
                        inv.Accept(user.Id);
                        var accessRole = inv.RoleType == PropertyRoleType.Accountant
                            ? PropertyAccessRole.Billing
                            : PropertyAccessRole.FullAccess;
                        var existsAccess = await db.PropertyAccesses
                            .AnyAsync(pa => pa.ApplicationUserId == user.Id && pa.PropertyId == inv.PropertyId && pa.RevokedAt == null, ct);
                        if (!existsAccess)
                            db.PropertyAccesses.Add(PropertyAccess.Grant(user.Id, inv.PropertyId, accessRole, "SmsOtpActivation"));
                    }
                }
            }
        }

        if (user == null)
            throw new NotFoundException("Account", e164);

        user.ConfirmPhone(now);
        if (user.PersonId.HasValue)
        {
            var p = await db.Persons.FirstOrDefaultAsync(x => x.Id == user.PersonId.Value, ct);
            p?.ConfirmPhone(now);
        }

        await db.SaveChangesAsync(ct);
        return await AuthSessionBuilder.BuildLoginResultAsync(
            db, jwtTokenService, user, ct,
            currentUser?.DeviceFingerprint, currentUser?.ClientIpAddress, smsGateway);
    }
}

public class ExternalLoginHandler(
    IApplicationDbContext db,
    IJwtTokenService jwtTokenService,
    IExternalAuthVerifier externalAuthVerifier,
    ICurrentUserService? currentUser = null,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<ExternalLoginCommand, ExternalLoginResultDto>
{
    public async Task<ExternalLoginResultDto> Handle(ExternalLoginCommand request, CancellationToken ct)
    {
        var verified = await externalAuthVerifier.VerifyIdTokenAsync(request.Provider, request.IdToken, ct);
        if (!verified.IsConfigured)
            throw new ValidationException(verified.ErrorMessage ?? $"{request.Provider} sign-in is not configured.");

        if (!verified.Succeeded || verified.Identity == null)
            throw new ValidationException(verified.ErrorMessage ?? $"Could not authenticate with {request.Provider}.");

        var identity = verified.Identity;
        var isGoogle = identity.Provider.Equals("Google", StringComparison.OrdinalIgnoreCase);

        var user = await db.ApplicationUsers
            .Include(u => u.PropertyAccesses.Where(p => p.RevokedAt == null))
            .FirstOrDefaultAsync(u =>
                u.IsActive &&
                ((isGoogle && u.GoogleSubjectId == identity.SubjectId) ||
                 (!isGoogle && u.AppleSubjectId == identity.SubjectId) ||
                 u.Email == identity.Email), ct);

        if (user == null)
        {
            return new ExternalLoginResultDto(
                Authenticated: false,
                NeedsOnboarding: true,
                Provider: identity.Provider,
                SubjectId: identity.SubjectId,
                SuggestedEmail: identity.Email,
                SuggestedFullName: identity.FullName,
                Message: $"No existing MajiLedger account was found for {identity.Email}. Complete Get Started Free once to confirm your phone number.",
                Session: null);
        }

        if (isGoogle && string.IsNullOrWhiteSpace(user.GoogleSubjectId))
            user.LinkGoogleSubject(identity.SubjectId);
        else if (!isGoogle && string.IsNullOrWhiteSpace(user.AppleSubjectId))
            user.LinkAppleSubject(identity.SubjectId);

        if (user.PersonId.HasValue)
        {
            var person = await db.Persons.FirstOrDefaultAsync(p => p.Id == user.PersonId.Value, ct);
            if (person != null)
            {
                if (isGoogle) person.LinkGoogle(identity.SubjectId);
                else person.LinkApple(identity.SubjectId);
            }
        }

        await db.SaveChangesAsync(ct);

        var session = await AuthSessionBuilder.BuildLoginResultAsync(
            db, jwtTokenService, user, ct,
            currentUser?.DeviceFingerprint, currentUser?.ClientIpAddress, smsGateway);
        return new ExternalLoginResultDto(
            Authenticated: true,
            NeedsOnboarding: false,
            Provider: identity.Provider,
            SubjectId: identity.SubjectId,
            SuggestedEmail: identity.Email,
            SuggestedFullName: identity.FullName,
            Message: "Signed in successfully.",
            Session: session);
    }
}

public class GetAuthProvidersHandler(IExternalAuthVerifier verifier)
    : IRequestHandler<GetAuthProvidersQuery, AuthProvidersDto>
{
    public Task<AuthProvidersDto> Handle(GetAuthProvidersQuery request, CancellationToken ct) =>
        Task.FromResult(new AuthProvidersDto(
            PhoneOtpEnabled: true,
            GoogleEnabled: verifier.IsGoogleConfigured,
            GoogleClientId: verifier.GoogleClientId,
            AppleEnabled: verifier.IsAppleConfigured,
            AppleClientId: verifier.AppleClientId));
}
