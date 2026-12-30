using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.Security;

// ── RFC 6238 TOTP & Salted PIN Crypto Utility ─────────────────────────────────

public static class SecurityCryptoHelper
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string GenerateBase32Secret(int byteLength = 20)
    {
        Span<byte> bytes = stackalloc byte[byteLength];
        RandomNumberGenerator.Fill(bytes);
        var sb = new StringBuilder();
        int buffer = bytes[0];
        int next = 1;
        int bitsLeft = 8;
        while (bitsLeft > 0 || next < bytes.Length)
        {
            if (bitsLeft < 5)
            {
                if (next < bytes.Length)
                {
                    buffer <<= 8;
                    buffer |= bytes[next++];
                    bitsLeft += 8;
                }
                else
                {
                    int pad = 5 - bitsLeft;
                    buffer <<= pad;
                    bitsLeft += pad;
                }
            }
            int idx = 0x1F & (buffer >> (bitsLeft - 5));
            bitsLeft -= 5;
            sb.Append(Base32Alphabet[idx]);
        }
        return sb.ToString();
    }

    public static byte[] Base32Decode(string secret)
    {
        var clean = (secret ?? string.Empty).Trim().Replace(" ", "").ToUpperInvariant();
        if (clean.Length == 0) return [];
        var bytes = new List<byte>();
        int buffer = 0;
        int bitsLeft = 0;
        foreach (char c in clean)
        {
            int val = Base32Alphabet.IndexOf(c);
            if (val < 0) continue;
            buffer <<= 5;
            buffer |= val & 0x1F;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                bytes.Add((byte)((buffer >> (bitsLeft - 8)) & 0xFF));
                bitsLeft -= 8;
            }
        }
        return bytes.ToArray();
    }

    public static string ComputeTotpCode(string base32Secret, DateTime utcNow, int timeStepSeconds = 30, int digits = 6)
    {
        var key = Base32Decode(base32Secret);
        if (key.Length == 0) return string.Empty;
        long timestep = DateTimeOffset.UtcNow == default
            ? new DateTimeOffset(utcNow).ToUnixTimeSeconds() / timeStepSeconds
            : new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).ToUnixTimeSeconds() / timeStepSeconds;

        Span<byte> counter = stackalloc byte[8];
        for (int i = 7; i >= 0; i--)
        {
            counter[i] = (byte)(timestep & 0xFF);
            timestep >>= 8;
        }

        using var hmac = new HMACSHA1(key);
        var hash = hmac.ComputeHash(counter.ToArray());
        int offset = hash[^1] & 0x0F;
        int binary = ((hash[offset] & 0x7F) << 24)
                   | ((hash[offset + 1] & 0xFF) << 16)
                   | ((hash[offset + 2] & 0xFF) << 8)
                   | (hash[offset + 3] & 0xFF);
        int otp = binary % (int)Math.Pow(10, digits);
        return otp.ToString(new string('0', digits));
    }

    public static bool VerifyTotpCode(string base32Secret, string code, DateTime? nowUtc = null)
    {
        var clean = (code ?? string.Empty).Trim().Replace(" ", "");
        if (clean.Length != 6 || !clean.All(char.IsDigit)) return false;
        var utc = nowUtc ?? DateTime.UtcNow;
        for (int skew = -1; skew <= 1; skew++)
        {
            var candidate = ComputeTotpCode(base32Secret, utc.AddSeconds(skew * 30));
            if (CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(candidate), Encoding.UTF8.GetBytes(clean)))
                return true;
        }
        return false;
    }

    public static string HashPin(string pin)
    {
        var salt = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
        var hash = Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(pin), Convert.FromBase64String(salt), 10000, HashAlgorithmName.SHA256, 32));
        return $"{salt}.{hash}";
    }

    public static bool VerifyPin(string pin, string storedHash)
    {
        var parts = (storedHash ?? string.Empty).Split('.');
        if (parts.Length != 2) return false;
        try
        {
            var salt = Convert.FromBase64String(parts[0]);
            var expected = Convert.FromBase64String(parts[1]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes((pin ?? string.Empty).Trim()), salt, 10000, HashAlgorithmName.SHA256, 32);
            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }
        catch { return false; }
    }

    public static string SignStepUpToken(Guid userId, DateTime expiresAtUtc)
    {
        var payload = $"{userId:N}:{expiresAtUtc.Ticks}";
        var secret = Encoding.UTF8.GetBytes("MajiLedger_StepUp_2FA_SigningKey_Phase2_Secure!");
        using var hmac = new HMACSHA256(secret);
        var sig = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload)));
        return Convert.ToBase64String(Encoding.UTF8.GetBytes($"{payload}|{sig}"));
    }

    public static bool VerifyStepUpToken(string? token, Guid expectedUserId, DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;
        try
        {
            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(token.Trim()));
            var outer = decoded.Split('|');
            if (outer.Length != 2) return false;
            var payload = outer[0];
            var inner = payload.Split(':');
            if (inner.Length != 2 || !Guid.TryParseExact(inner[0], "N", out var uid) || uid != expectedUserId)
                return false;
            if (!long.TryParse(inner[1], out var ticks) || new DateTime(ticks, DateTimeKind.Utc) < nowUtc)
                return false;
            var secret = Encoding.UTF8.GetBytes("MajiLedger_StepUp_2FA_SigningKey_Phase2_Secure!");
            using var hmac = new HMACSHA256(secret);
            var expectedSig = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload)));
            return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expectedSig), Encoding.UTF8.GetBytes(outer[1]));
        }
        catch { return false; }
    }

    public static string? ExtractJtiFromJwt(string jwt)
    {
        try
        {
            var parts = jwt.Split('.');
            if (parts.Length < 2) return null;
            var b64 = parts[1].Replace('-', '+').Replace('_', '/');
            b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(b64));
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("jti", out var jtiProp))
                return jtiProp.GetString();
        }
        catch { }
        return null;
    }
}

// ── Step-Up, New-Device & Large-Refund Enforcement Helpers ────────────────────

public static class StepUpSecurityHelper
{
    public static async Task RequireStepUpIfConfiguredAsync(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        string operationName,
        CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var userId)) return;

        var setting = await db.UserSecuritySettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.UserId == userId, ct);

        if (setting == null || !setting.IsEnabled) return;

        var now = DateTime.UtcNow;
        if (SecurityCryptoHelper.VerifyStepUpToken(currentUser.StepUpToken, userId, now))
            return;

        if (setting.HasValidRecentStepUp(now))
            return;

        throw new ForbiddenException(
            $"Step-up 2FA verification required to {operationName}. Please verify your {setting.Method} in Security Settings or the Step-Up prompt.");
    }

    public static async Task RecordSessionAndDetectNewDeviceAsync(
        IApplicationDbContext db,
        ISmsGatewayService? smsGateway,
        ApplicationUser user,
        string jwtToken,
        string? deviceFingerprint,
        string? ipAddress,
        CancellationToken ct)
    {
        var jti = SecurityCryptoHelper.ExtractJtiFromJwt(jwtToken);
        if (string.IsNullOrWhiteSpace(jti)) return;

        var cleanDevice = string.IsNullOrWhiteSpace(deviceFingerprint) ? "Web Session" : deviceFingerprint.Trim();
        var cleanIp = string.IsNullOrWhiteSpace(ipAddress) ? "127.0.0.1" : ipAddress.Trim();

        var priorSessions = await db.UserSessionRecords
            .Where(s => s.UserId == user.Id)
            .OrderByDescending(s => s.IssuedAtUtc)
            .Take(20)
            .ToListAsync(ct);

        var isNewDevice = priorSessions.Count > 0 &&
                          !priorSessions.Any(s => string.Equals(s.DeviceFingerprint, cleanDevice, StringComparison.OrdinalIgnoreCase));

        db.UserSessionRecords.Add(UserSessionRecord.Create(
            user.Id, jti, cleanDevice, cleanIp, DateTime.UtcNow.AddDays(7), user.Email));

        if (isNewDevice)
        {
            var msg = $"Security notice: New device signed in to {user.Email} ({cleanDevice[..Math.Min(45, cleanDevice.Length)]}, IP {cleanIp}). Sign out unknown devices immediately in Security Settings.";
            bool smsSent = false;
            if (smsGateway != null && !string.IsNullOrWhiteSpace(user.PhoneNumber))
            {
                try
                {
                    await smsGateway.SendSmsAsync(PhoneNormalizer.NormalizeDigits(user.PhoneNumber), msg, ct);
                    smsSent = true;
                }
                catch { }
            }

            db.SecurityAlertEvents.Add(SecurityAlertEvent.Create(
                user.Id, null, "NewDeviceLogin", "Warning",
                "New Device Sign-In Detected", msg, smsSent,
                $"{{\"device\":\"{cleanDevice.Replace("\"", "'")}\",\"ip\":\"{cleanIp}\"}}", user.Email));
        }

        await db.SaveChangesAsync(ct);
    }

    public static async Task CheckAndTriggerLargeRefundAlertAsync(
        IApplicationDbContext db,
        ISmsGatewayService? smsGateway,
        Guid propertyId,
        Guid? initiatorUserId,
        decimal refundAmountKes,
        string unitLabel,
        string mpesaReceipt,
        CancellationToken ct)
    {
        decimal threshold = 50000m;
        if (initiatorUserId.HasValue)
        {
            var setting = await db.UserSecuritySettings.AsNoTracking()
                .FirstOrDefaultAsync(s => s.UserId == initiatorUserId.Value, ct);
            if (setting != null && setting.LargeRefundAlertThresholdKes > 0m)
                threshold = setting.LargeRefundAlertThresholdKes;
        }

        if (refundAmountKes < threshold) return;

        var prop = await db.Properties.AsNoTracking()
            .Include(p => p.Account).ThenInclude(a => a != null ? a.PrimaryPerson : null)
            .FirstOrDefaultAsync(p => p.Id == propertyId, ct);

        var msg = $"HIGH ALERT: Large deposit refund of KES {refundAmountKes:N0} issued for Unit {unitLabel} ({prop?.Name ?? "Property"}). Ref: {mpesaReceipt}. Threshold: KES {threshold:N0}.";
        bool smsSent = false;

        var notifyPhone = prop?.Account?.PrimaryPerson?.PhoneNumber;
        if (smsGateway != null && !string.IsNullOrWhiteSpace(notifyPhone))
        {
            try
            {
                await smsGateway.SendSmsWithSenderAsync(
                    PhoneNormalizer.NormalizeDigits(notifyPhone), msg, prop?.Account?.ActiveSenderId, ct);
                smsSent = true;
            }
            catch { }
        }

        db.SecurityAlertEvents.Add(SecurityAlertEvent.Create(
            initiatorUserId, propertyId, "LargeRefund", "High",
            $"Large Refund Alert (KES {refundAmountKes:N0})",
            msg, smsSent, $"{{\"unit\":\"{unitLabel}\",\"receipt\":\"{mpesaReceipt}\"}}", "System"));
        await db.SaveChangesAsync(ct);
    }
}

// ── DTOs & Queries / Commands ─────────────────────────────────────────────────

public record UserSessionDto(
    Guid Id,
    string DeviceFingerprint,
    string IpAddress,
    DateTime IssuedAtUtc,
    DateTime LastSeenAtUtc,
    bool IsCurrentSession,
    bool IsRevoked,
    string? RevokedReason);

public record SecurityAlertDto(
    Guid Id,
    string AlertType,
    string Severity,
    string Title,
    string Message,
    bool SmsDispatched,
    bool IsAcknowledged,
    DateTime CreatedAt);

public record PayoutHoldSummaryDto(
    Guid PropertyId,
    string PropertyName,
    DateTime PayoutHoldUntilUtc);

public record SecurityOverviewDto(
    bool IsEnabled,
    SecondFactorMethod Method,
    bool IsMoneyRole,
    int IdleTimeoutMinutes,
    decimal LargeRefundAlertThresholdKes,
    bool HasActiveStepUp,
    DateTime? LastStepUpVerifiedAtUtc,
    List<UserSessionDto> Sessions,
    List<SecurityAlertDto> Alerts,
    List<PayoutHoldSummaryDto> ActivePayoutHolds);

public record AuthenticatorSetupInitDto(
    string Base32Secret,
    string OtpAuthUri);

public record StepUpVerificationResultDto(
    bool Verified,
    string StepUpToken,
    DateTime ExpiresAtUtc);

public record GetSecurityOverviewQuery : IRequest<SecurityOverviewDto>;
public record ConfigurePinTwoFactorCommand(string NewPin, string? CurrentPinOrOtp = null) : IRequest<SecurityOverviewDto>;
public record BeginAuthenticatorSetupCommand : IRequest<AuthenticatorSetupInitDto>;
public record ConfirmAuthenticatorSetupCommand(string TotpCode) : IRequest<SecurityOverviewDto>;
public record DisableTwoFactorCommand(string VerificationCode) : IRequest<SecurityOverviewDto>;
public record VerifyStepUpCommand(string VerificationCode) : IRequest<StepUpVerificationResultDto>;
public record UpdateSecurityPolicyCommand(int IdleTimeoutMinutes, decimal LargeRefundAlertThresholdKes) : IRequest<SecurityOverviewDto>;
public record RevokeDeviceSessionCommand(Guid? SessionId = null, bool SignOutAllOtherDevices = false) : IRequest<int>;
public record AcknowledgeSecurityAlertCommand(Guid AlertId) : IRequest<Unit>;

// ── Handlers ──────────────────────────────────────────────────────────────────

public class GetSecurityOverviewHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetSecurityOverviewQuery, SecurityOverviewDto>
{
    public async Task<SecurityOverviewDto> Handle(GetSecurityOverviewQuery request, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var userId))
            throw new ForbiddenException("Authentication required.");

        var setting = await db.UserSecuritySettings.FirstOrDefaultAsync(s => s.UserId == userId, ct);
        if (setting == null)
        {
            setting = UserSecuritySetting.CreateDefault(userId, currentUser.Email ?? "User");
            db.UserSecuritySettings.Add(setting);
            await db.SaveChangesAsync(ct);
        }

        var isMoneyRole = currentUser.IsInRole("Admin") || currentUser.IsInRole("Owner") || currentUser.IsInRole("FinanceOfficer");
        var currentJti = currentUser.SessionJti;

        var sessions = await db.UserSessionRecords.AsNoTracking()
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.IssuedAtUtc)
            .Take(20)
            .Select(s => new UserSessionDto(
                s.Id, s.DeviceFingerprint, s.IpAddress, s.IssuedAtUtc, s.LastSeenAtUtc,
                currentJti != null && s.TokenJti == currentJti, s.IsRevoked, s.RevokedReason))
            .ToListAsync(ct);

        var accessibleProps = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
        var alerts = await db.SecurityAlertEvents.AsNoTracking()
            .Where(a => a.UserId == userId || (a.PropertyId.HasValue && accessibleProps.Contains(a.PropertyId.Value)))
            .OrderByDescending(a => a.CreatedAt)
            .Take(30)
            .Select(a => new SecurityAlertDto(a.Id, a.AlertType, a.Severity, a.Title, a.Message, a.SmsDispatched, a.IsAcknowledged, a.CreatedAt))
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        var holds = await db.PropertyPaymentSettings.AsNoTracking()
            .Include(p => p.Property)
            .Where(p => accessibleProps.Contains(p.PropertyId) && p.PayoutHoldUntilUtc.HasValue && p.PayoutHoldUntilUtc.Value > now)
            .Select(p => new PayoutHoldSummaryDto(p.PropertyId, p.Property.Name, p.PayoutHoldUntilUtc!.Value))
            .ToListAsync(ct);

        return new SecurityOverviewDto(
            setting.IsEnabled,
            setting.Method,
            isMoneyRole,
            setting.IdleTimeoutMinutes,
            setting.LargeRefundAlertThresholdKes,
            setting.HasValidRecentStepUp(now),
            setting.LastStepUpVerifiedAtUtc,
            sessions,
            alerts,
            holds);
    }
}

public class SecurityConfigurationHandlers(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<ConfigurePinTwoFactorCommand, SecurityOverviewDto>,
      IRequestHandler<BeginAuthenticatorSetupCommand, AuthenticatorSetupInitDto>,
      IRequestHandler<ConfirmAuthenticatorSetupCommand, SecurityOverviewDto>,
      IRequestHandler<DisableTwoFactorCommand, SecurityOverviewDto>,
      IRequestHandler<VerifyStepUpCommand, StepUpVerificationResultDto>,
      IRequestHandler<UpdateSecurityPolicyCommand, SecurityOverviewDto>,
      IRequestHandler<RevokeDeviceSessionCommand, int>,
      IRequestHandler<AcknowledgeSecurityAlertCommand, Unit>
{
    private Guid RequireUserId() =>
        Guid.TryParse(currentUser.UserId, out var id) ? id : throw new ForbiddenException("Authentication required.");

    private async Task<UserSecuritySetting> EnsureSettingAsync(Guid userId, CancellationToken ct)
    {
        var setting = await db.UserSecuritySettings.FirstOrDefaultAsync(s => s.UserId == userId, ct);
        if (setting != null) return setting;
        setting = UserSecuritySetting.CreateDefault(userId, currentUser.Email ?? "User");
        db.UserSecuritySettings.Add(setting);
        await db.SaveChangesAsync(ct);
        return setting;
    }

    private static void VerifyConfiguredFactor(UserSecuritySetting s, string code)
    {
        var clean = (code ?? string.Empty).Trim();
        var ok = s.Method switch
        {
            SecondFactorMethod.Pin => !string.IsNullOrWhiteSpace(s.PinHash) && SecurityCryptoHelper.VerifyPin(clean, s.PinHash),
            SecondFactorMethod.AuthenticatorTotp => !string.IsNullOrWhiteSpace(s.TotpSecretBase32) && SecurityCryptoHelper.VerifyTotpCode(s.TotpSecretBase32, clean),
            _ => false
        };
        if (!ok)
            throw new ValidationException("Invalid 2FA PIN or Authenticator code.");
    }

    public async Task<SecurityOverviewDto> Handle(ConfigurePinTwoFactorCommand request, CancellationToken ct)
    {
        var userId = RequireUserId();
        var pin = (request.NewPin ?? string.Empty).Trim();
        if (pin.Length is < 4 or > 8 || !pin.All(char.IsDigit))
            throw new ValidationException("Security PIN must be 4 to 8 digits.");

        var setting = await EnsureSettingAsync(userId, ct);
        if (setting.IsEnabled)
            VerifyConfiguredFactor(setting, request.CurrentPinOrOtp ?? string.Empty);

        setting.EnablePin(SecurityCryptoHelper.HashPin(pin), currentUser.Email ?? userId.ToString());
        await db.SaveChangesAsync(ct);

        return await new GetSecurityOverviewHandler(db, currentUser).Handle(new GetSecurityOverviewQuery(), ct);
    }

    public async Task<AuthenticatorSetupInitDto> Handle(BeginAuthenticatorSetupCommand request, CancellationToken ct)
    {
        var userId = RequireUserId();
        var setting = await EnsureSettingAsync(userId, ct);
        var secret = SecurityCryptoHelper.GenerateBase32Secret();
        setting.SetPendingTotpSecret(secret, currentUser.Email ?? userId.ToString());
        await db.SaveChangesAsync(ct);

        var label = Uri.EscapeDataString($"MajiLedger:{currentUser.Email ?? userId.ToString()}");
        var uri = $"otpauth://totp/{label}?secret={secret}&issuer=MajiLedger";
        return new AuthenticatorSetupInitDto(secret, uri);
    }

    public async Task<SecurityOverviewDto> Handle(ConfirmAuthenticatorSetupCommand request, CancellationToken ct)
    {
        var userId = RequireUserId();
        var setting = await EnsureSettingAsync(userId, ct);
        if (string.IsNullOrWhiteSpace(setting.PendingTotpSecretBase32))
            throw new ValidationException("Begin authenticator setup first to generate a QR secret.");

        if (!SecurityCryptoHelper.VerifyTotpCode(setting.PendingTotpSecretBase32, request.TotpCode))
            throw new ValidationException("The 6-digit authenticator code does not match. Check your device clock and try again.");

        setting.ConfirmTotpEnabled(currentUser.Email ?? userId.ToString());
        await db.SaveChangesAsync(ct);

        return await new GetSecurityOverviewHandler(db, currentUser).Handle(new GetSecurityOverviewQuery(), ct);
    }

    public async Task<SecurityOverviewDto> Handle(DisableTwoFactorCommand request, CancellationToken ct)
    {
        var userId = RequireUserId();
        var setting = await EnsureSettingAsync(userId, ct);
        if (setting.IsEnabled)
            VerifyConfiguredFactor(setting, request.VerificationCode);
        setting.Disable(currentUser.Email ?? userId.ToString());
        await db.SaveChangesAsync(ct);

        return await new GetSecurityOverviewHandler(db, currentUser).Handle(new GetSecurityOverviewQuery(), ct);
    }

    public async Task<StepUpVerificationResultDto> Handle(VerifyStepUpCommand request, CancellationToken ct)
    {
        var userId = RequireUserId();
        var setting = await EnsureSettingAsync(userId, ct);
        if (!setting.IsEnabled)
        {
            var freeExp = DateTime.UtcNow.AddMinutes(setting.StepUpValidityMinutes);
            return new StepUpVerificationResultDto(true, SecurityCryptoHelper.SignStepUpToken(userId, freeExp), freeExp);
        }

        VerifyConfiguredFactor(setting, request.VerificationCode);
        setting.RecordStepUpSuccess(currentUser.Email ?? userId.ToString());
        await db.SaveChangesAsync(ct);

        var expiresAt = DateTime.UtcNow.AddMinutes(setting.StepUpValidityMinutes);
        var token = SecurityCryptoHelper.SignStepUpToken(userId, expiresAt);
        return new StepUpVerificationResultDto(true, token, expiresAt);
    }

    public async Task<SecurityOverviewDto> Handle(UpdateSecurityPolicyCommand request, CancellationToken ct)
    {
        var userId = RequireUserId();
        var setting = await EnsureSettingAsync(userId, ct);
        setting.UpdatePolicies(request.IdleTimeoutMinutes, request.LargeRefundAlertThresholdKes, currentUser.Email ?? userId.ToString());
        await db.SaveChangesAsync(ct);

        return await new GetSecurityOverviewHandler(db, currentUser).Handle(new GetSecurityOverviewQuery(), ct);
    }

    public async Task<int> Handle(RevokeDeviceSessionCommand request, CancellationToken ct)
    {
        var userId = RequireUserId();
        var actor = currentUser.Email ?? userId.ToString();
        var sessions = await db.UserSessionRecords
            .Where(s => s.UserId == userId && !s.IsRevoked)
            .ToListAsync(ct);

        int count = 0;
        var currentJti = currentUser.SessionJti;

        foreach (var s in sessions)
        {
            var matchSpecific = request.SessionId.HasValue && s.Id == request.SessionId.Value;
            var matchOther = request.SignOutAllOtherDevices && (currentJti == null || s.TokenJti != currentJti);
            if (matchSpecific || matchOther)
            {
                s.Revoke(request.SignOutAllOtherDevices ? "Signed out all other devices" : "Signed out remotely", actor);
                count++;
            }
        }

        if (count > 0)
        {
            db.SecurityAlertEvents.Add(SecurityAlertEvent.Create(
                userId, null, "DeviceSignedOut", "Info",
                $"Signed out {count} device session(s)",
                $"Revoked {count} active login session(s) from Security Settings.",
                false, null, actor));
            await db.SaveChangesAsync(ct);
        }

        return count;
    }

    public async Task<Unit> Handle(AcknowledgeSecurityAlertCommand request, CancellationToken ct)
    {
        var alert = await db.SecurityAlertEvents.FirstOrDefaultAsync(a => a.Id == request.AlertId, ct)
            ?? throw new NotFoundException(nameof(SecurityAlertEvent), request.AlertId);
        alert.Acknowledge(currentUser.Email ?? currentUser.UserId ?? "User");
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
