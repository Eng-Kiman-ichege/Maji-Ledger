using MajiLedger.Application.Common.Exceptions;

namespace MajiLedger.Application.Common.Security;

/// <summary>
/// Canonical phone helper ensuring every Person identity uses +2547... (or +&lt;country&gt;&lt;digits&gt;)
/// while keeping digit-only MSISDN compatibility (2547...) for Advanta SMS and M-Pesa Daraja.
/// </summary>
public static class PhoneNormalizer
{
    public static string NormalizeDigits(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            throw new ValidationException("Phone number is required.");

        var trimmed = phone.Trim();
        var digits = new string(trimmed.Where(char.IsDigit).ToArray());

        if (digits.StartsWith("00") && digits.Length > 4)
            digits = digits[2..];

        if (digits.StartsWith("254") && digits.Length == 12)
            return digits;
        if (digits.StartsWith("0") && digits.Length == 10 && (digits[1] == '7' || digits[1] == '1'))
            return "254" + digits[1..];
        if ((digits.StartsWith("7") || digits.StartsWith("1")) && digits.Length == 9 && !trimmed.StartsWith("+"))
            return "254" + digits;

        if (!digits.StartsWith("0") && digits.Length is >= 8 and <= 15)
            return digits;

        throw new ValidationException($"Invalid phone number '{phone}'. Include a valid country code (e.g. +254 7XX XXX XXX).");
    }

    public static string ToE164(string phone) => $"+{NormalizeDigits(phone)}";

    public static string Mask(string normalizedDigitsOrE164)
    {
        var clean = normalizedDigitsOrE164.Trim();
        return clean.Length >= 7 ? $"{clean[..7]}***{clean[^3..]}" : clean;
    }
}
