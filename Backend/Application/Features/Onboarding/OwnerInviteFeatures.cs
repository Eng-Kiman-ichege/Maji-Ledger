using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.Auth;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MajiLedger.Application.Features.Onboarding;

// ── Owner Invite / Caretaker Hand-Over DTOs ───────────────────────────────────

public record OwnerInviteDetailsDto(
    Guid ReferralId,
    string InviteToken,
    Guid PropertyId,
    string PropertyName,
    string? Location,
    int UnitCount,
    string LandlordName,
    string MaskedLandlordPhone,
    string CaretakerName,
    CaretakerReferralStatus Status,
    decimal RewardAmountKes,
    DateTime CreatedAtUtc);

public record SendOwnerInviteOtpResultDto(
    bool Sent,
    string MaskedPhone,
    string Message);

public record AcceptOwnerInviteResultDto(
    bool Accepted,
    Guid PropertyId,
    Guid AccountId,
    Guid OwnerId,
    CaretakerReferralStatus ReferralStatus,
    LoginResultDto? Session);

// ── Queries & Commands ────────────────────────────────────────────────────────

public record GetOwnerInviteQuery(string Token) : IRequest<OwnerInviteDetailsDto>;

public record SendOwnerInviteOtpCommand(string Token) : IRequest<SendOwnerInviteOtpResultDto>;

public record AcceptOwnerInviteCommand(
    string Token,
    string OtpCode,
    string? FullName = null,
    string? Email = null) : IRequest<AcceptOwnerInviteResultDto>;

// ── Handlers ──────────────────────────────────────────────────────────────────

public class GetOwnerInviteHandler(IApplicationDbContext db)
    : IRequestHandler<GetOwnerInviteQuery, OwnerInviteDetailsDto>
{
    public async Task<OwnerInviteDetailsDto> Handle(GetOwnerInviteQuery request, CancellationToken ct)
    {
        var token = (request.Token ?? string.Empty).Trim().ToUpperInvariant();
        var referral = await db.CaretakerReferrals
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.InviteToken == token, ct)
            ?? throw new NotFoundException(nameof(CaretakerReferral), token);

        var prop = await db.Properties
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == referral.PropertyId, ct)
            ?? throw new NotFoundException(nameof(Property), referral.PropertyId);

        var caretaker = await db.Persons
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == referral.CaretakerPersonId, ct);

        var unitCount = await db.Apartments
            .AsNoTracking()
            .CountAsync(a => a.PropertyId == prop.Id && !a.IsArchived, ct);

        return new OwnerInviteDetailsDto(
            referral.Id,
            referral.InviteToken,
            prop.Id,
            prop.Name,
            prop.PhysicalAddress ?? prop.Town ?? prop.County,
            unitCount,
            referral.LandlordName,
            PhoneNormalizer.Mask(referral.LandlordPhoneE164),
            caretaker?.FullName ?? "Your caretaker",
            referral.Status,
            referral.RewardAmountKes,
            referral.CreatedAt);
    }
}

public class SendOwnerInviteOtpHandler(
    IApplicationDbContext db,
    ISmsGatewayService? smsGateway = null,
    ILogger<SendOwnerInviteOtpHandler>? logger = null)
    : IRequestHandler<SendOwnerInviteOtpCommand, SendOwnerInviteOtpResultDto>
{
    public async Task<SendOwnerInviteOtpResultDto> Handle(SendOwnerInviteOtpCommand request, CancellationToken ct)
    {
        var token = (request.Token ?? string.Empty).Trim().ToUpperInvariant();
        var referral = await db.CaretakerReferrals
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.InviteToken == token, ct)
            ?? throw new NotFoundException(nameof(CaretakerReferral), token);

        var digits = PhoneNormalizer.NormalizeDigits(referral.LandlordPhoneE164);
        var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(CultureInfo.InvariantCulture);
        var hash = AuthSessionBuilder.HashOtp(digits, code);

        db.PhoneOtpChallenges.Add(PhoneOtpChallenge.Create(digits, hash, DateTime.UtcNow.AddMinutes(10), "OwnerInvite"));
        await db.SaveChangesAsync(ct);

        var msg = $"MajiLedger: Your ownership verification code is {code}. Valid for 10 minutes.";
        if (smsGateway != null)
            await smsGateway.SendSmsAsync(digits, msg, ct);
        else
            logger?.LogWarning("Owner invite OTP generated for referral {ReferralId} without live SMS gateway.", referral.Id);

        return new SendOwnerInviteOtpResultDto(
            true,
            PhoneNormalizer.Mask(referral.LandlordPhoneE164),
            $"Verification SMS sent to {PhoneNormalizer.Mask(referral.LandlordPhoneE164)}.");
    }
}

public class AcceptOwnerInviteHandler(
    IApplicationDbContext db,
    IPasswordHasher passwordHasher,
    IJwtTokenService? jwtTokenService = null)
    : IRequestHandler<AcceptOwnerInviteCommand, AcceptOwnerInviteResultDto>
{
    public async Task<AcceptOwnerInviteResultDto> Handle(AcceptOwnerInviteCommand request, CancellationToken ct)
    {
        var token = (request.Token ?? string.Empty).Trim().ToUpperInvariant();
        var referral = await db.CaretakerReferrals
            .FirstOrDefaultAsync(r => r.InviteToken == token, ct)
            ?? throw new NotFoundException(nameof(CaretakerReferral), token);

        if (referral.Status is CaretakerReferralStatus.RewardPaid or CaretakerReferralStatus.Cancelled)
            throw new ValidationException("This invitation has already been completed or cancelled.");

        var digits = PhoneNormalizer.NormalizeDigits(referral.LandlordPhoneE164);
        var e164 = PhoneNormalizer.ToE164(referral.LandlordPhoneE164);
        var cleanCode = (request.OtpCode ?? string.Empty).Trim();
        if (cleanCode.Length != 6 || !cleanCode.All(char.IsDigit))
            throw new ValidationException("Enter the 6-digit SMS verification code.");

        var challenge = await db.PhoneOtpChallenges
            .Where(c => c.PhoneNormalized == digits && c.Purpose == "OwnerInvite" && c.ConsumedAtUtc == null)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct)
            ?? throw new ValidationException("No verification code found. Request a new SMS code first.");

        if (challenge.IsExpired(DateTime.UtcNow))
            throw new ValidationException("Verification code expired. Request a new SMS code.");

        var expectedBytes = Encoding.UTF8.GetBytes(challenge.CodeHash);
        var actualBytes = Encoding.UTF8.GetBytes(AuthSessionBuilder.HashOtp(digits, cleanCode));
        if (expectedBytes.Length != actualBytes.Length || !CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes))
        {
            challenge.RegisterFailedAttempt();
            await db.SaveChangesAsync(ct);
            throw new ValidationException("Incorrect SMS code.");
        }

        var now = DateTime.UtcNow;
        challenge.MarkVerified(now);
        challenge.MarkConsumed(now);

        var property = await db.Properties.FirstOrDefaultAsync(p => p.Id == referral.PropertyId, ct)
            ?? throw new NotFoundException(nameof(Property), referral.PropertyId);
        var account = await db.Accounts.FirstOrDefaultAsync(a => a.Id == referral.AccountId, ct)
            ?? throw new NotFoundException(nameof(Account), referral.AccountId);

        var ownerName = string.IsNullOrWhiteSpace(request.FullName) ? referral.LandlordName : request.FullName.Trim();
        var ownerEmail = string.IsNullOrWhiteSpace(request.Email) ? $"{digits}@owner.majiledger.local" : request.Email.Trim().ToLowerInvariant();

        var person = await db.Persons.FirstOrDefaultAsync(p => p.PhoneNumber == e164 || p.PhoneNumber == digits, ct);
        if (person == null)
        {
            person = Person.Create(e164, ownerName, ownerEmail, phoneConfirmed: true, consentAccepted: true, consentPolicyVersion: "OwnerInvite", consentWording: "Accepted property ownership handover.", createdBy: "OwnerInvite");
            db.Persons.Add(person);
            await db.SaveChangesAsync(ct);
        }
        else
        {
            person.ConfirmPhone(now);
            person.UpdateContact(ownerName, request.Email, "OwnerInvite");
        }

        var owner = await db.Owners.FirstOrDefaultAsync(o => o.PhoneNumber == e164 || o.PhoneNumber == digits, ct);
        if (owner == null)
        {
            owner = Owner.Create(ownerName, e164, ownerEmail, address: property.PhysicalAddress, createdBy: "OwnerInvite");
            db.Owners.Add(owner);
            await db.SaveChangesAsync(ct);
        }

        var ownerUser = await AuthSessionBuilder.FindActiveUserByPhoneAsync(db, e164, ct);
        if (ownerUser == null)
        {
            var uniqueEmail = await db.ApplicationUsers.AnyAsync(u => u.Email == ownerEmail, ct)
                ? $"{digits}.{Guid.NewGuid():N}"[..24] + "@owner.majiledger.local"
                : ownerEmail;
            ownerUser = ApplicationUser.Create(
                uniqueEmail,
                e164,
                ownerName,
                passwordHasher.HashPassword(Guid.NewGuid().ToString("N")),
                UserRole.Owner,
                ownerId: owner.Id,
                personId: person.Id,
                phoneConfirmed: true);
            db.ApplicationUsers.Add(ownerUser);
            await db.SaveChangesAsync(ct);
        }
        else
        {
            ownerUser.ConfirmPhone(now);
            if (!ownerUser.PersonId.HasValue) ownerUser.LinkPerson(person.Id);
            if (!ownerUser.OwnerId.HasValue) ownerUser.LinkToOwner(owner.Id);
        }

        // Transfer primary account ownership & grant Landlord role + PropertyOwnership
        account.TransferOwnership(person.Id, owner.Id, $"{ownerName} Account", ownerUser.Email);

        if (!await db.PropertyOwnerships.AnyAsync(po => po.PropertyId == property.Id && po.OwnerId == owner.Id && po.EffectiveTo == null, ct))
            db.PropertyOwnerships.Add(PropertyOwnership.Create(owner.Id, property.Id, OwnershipRole.PrimaryOwner, ownerUser.Email));

        if (!await db.PropertyAccesses.AnyAsync(pa => pa.ApplicationUserId == ownerUser.Id && pa.PropertyId == property.Id && pa.RevokedAt == null, ct))
            db.PropertyAccesses.Add(PropertyAccess.Grant(ownerUser.Id, property.Id, PropertyAccessRole.FullAccess, "OwnerInvite"));

        var landlordTemplate = PermissionEngine.GetTemplate("Landlord");
        if (!await db.PropertyRoles.AnyAsync(r => r.PropertyId == property.Id && r.PersonId == person.Id && r.Status == PropertyRoleStatus.Active, ct))
        {
            db.PropertyRoles.Add(PropertyRole.CreateActive(
                account.Id,
                property.Id,
                person.Id,
                ownerUser.Id,
                PropertyRoleType.Landlord,
                landlordTemplate.DisplayName,
                landlordTemplate.Key,
                PermissionEngine.SerializeMatrix(landlordTemplate.DefaultLevels),
                ownerUser.Email));
        }

        property.SetSetupStatus(PropertySetupStatus.SettingUp, ownerUser.Email);
        referral.MarkOwnerAccepted(owner.Id, person.Id, ownerUser.Email);

        db.PropertyActivities.Add(PropertyActivity.Log(
            property.Id,
            account.Id,
            "OwnerAcceptedHandover",
            $"{ownerName} verified ownership & took over {property.Name} from caretaker",
            ownerName,
            $"Caretaker referral reward status: {referral.Status} (KES {referral.RewardAmountKes:N0})"));

        await db.SaveChangesAsync(ct);

        LoginResultDto? session = null;
        if (jwtTokenService != null)
        {
            var reloaded = await db.ApplicationUsers
                .Include(u => u.PropertyAccesses.Where(pa => pa.RevokedAt == null))
                .FirstAsync(u => u.Id == ownerUser.Id, ct);
            session = await AuthSessionBuilder.BuildLoginResultAsync(db, jwtTokenService, reloaded, ct);
        }

        return new AcceptOwnerInviteResultDto(
            true,
            property.Id,
            account.Id,
            owner.Id,
            referral.Status,
            session);
    }
}
