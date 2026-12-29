export interface CountryPhoneOption {
  iso: string;
  name: string;
  dialCode: string; // digits without "+"
  flag: string;
  placeholder: string;
}

export const COUNTRY_PHONE_OPTIONS: CountryPhoneOption[] = [
  { iso: "KE", name: "Kenya", dialCode: "254", flag: "🇰🇪", placeholder: "712 345 678" },
  { iso: "UG", name: "Uganda", dialCode: "256", flag: "🇺🇬", placeholder: "772 123 456" },
  { iso: "TZ", name: "Tanzania", dialCode: "255", flag: "🇹🇿", placeholder: "712 345 678" },
  { iso: "RW", name: "Rwanda", dialCode: "250", flag: "🇷🇼", placeholder: "788 123 456" },
  { iso: "ET", name: "Ethiopia", dialCode: "251", flag: "🇪🇹", placeholder: "911 234 567" },
  { iso: "SS", name: "South Sudan", dialCode: "211", flag: "🇸🇸", placeholder: "912 345 678" },
  { iso: "SO", name: "Somalia", dialCode: "252", flag: "🇸🇴", placeholder: "615 123 456" },
  { iso: "BI", name: "Burundi", dialCode: "257", flag: "🇧🇮", placeholder: "79 123 456" },
  { iso: "CD", name: "DR Congo", dialCode: "243", flag: "🇨🇩", placeholder: "812 345 678" },
  { iso: "ZA", name: "South Africa", dialCode: "27", flag: "🇿🇦", placeholder: "82 123 4567" },
  { iso: "NG", name: "Nigeria", dialCode: "234", flag: "🇳🇬", placeholder: "803 123 4567" },
  { iso: "GH", name: "Ghana", dialCode: "233", flag: "🇬🇭", placeholder: "24 123 4567" },
  { iso: "ZM", name: "Zambia", dialCode: "260", flag: "🇿🇲", placeholder: "97 123 4567" },
  { iso: "ZW", name: "Zimbabwe", dialCode: "263", flag: "🇿🇼", placeholder: "71 234 5678" },
  { iso: "MW", name: "Malawi", dialCode: "265", flag: "🇲🇼", placeholder: "99 123 4567" },
  { iso: "EG", name: "Egypt", dialCode: "20", flag: "🇪🇬", placeholder: "100 123 4567" },
  { iso: "GB", name: "United Kingdom", dialCode: "44", flag: "🇬🇧", placeholder: "7911 123456" },
  { iso: "US", name: "United States", dialCode: "1", flag: "🇺🇸", placeholder: "202 555 0143" },
  { iso: "CA", name: "Canada", dialCode: "1", flag: "🇨🇦", placeholder: "416 555 0198" },
  { iso: "AE", name: "United Arab Emirates", dialCode: "971", flag: "🇦🇪", placeholder: "50 123 4567" },
  { iso: "SA", name: "Saudi Arabia", dialCode: "966", flag: "🇸🇦", placeholder: "50 123 4567" },
  { iso: "QA", name: "Qatar", dialCode: "974", flag: "🇶🇦", placeholder: "3312 3456" },
  { iso: "IN", name: "India", dialCode: "91", flag: "🇮🇳", placeholder: "98100 12345" },
  { iso: "DE", name: "Germany", dialCode: "49", flag: "🇩🇪", placeholder: "151 23456789" },
  { iso: "FR", name: "France", dialCode: "33", flag: "🇫🇷", placeholder: "6 12 34 56 78" },
  { iso: "AU", name: "Australia", dialCode: "61", flag: "🇦🇺", placeholder: "412 345 678" },
];

const TIMEZONE_TO_ISO: Record<string, string> = {
  "Africa/Nairobi": "KE",
  "Africa/Kampala": "UG",
  "Africa/Dar_es_Salaam": "TZ",
  "Africa/Kigali": "RW",
  "Africa/Addis_Ababa": "ET",
  "Africa/Juba": "SS",
  "Africa/Mogadishu": "SO",
  "Africa/Bujumbura": "BI",
  "Africa/Kinshasa": "CD",
  "Africa/Lubumbashi": "CD",
  "Africa/Johannesburg": "ZA",
  "Africa/Lagos": "NG",
  "Africa/Accra": "GH",
  "Africa/Lusaka": "ZM",
  "Africa/Harare": "ZW",
  "Africa/Blantyre": "MW",
  "Africa/Cairo": "EG",
  "Europe/London": "GB",
  "Europe/Berlin": "DE",
  "Europe/Paris": "FR",
  "Asia/Dubai": "AE",
  "Asia/Riyadh": "SA",
  "Asia/Qatar": "QA",
  "Asia/Kolkata": "IN",
  "Asia/Calcutta": "IN",
  "Australia/Sydney": "AU",
  "Australia/Melbourne": "AU",
  "America/New_York": "US",
  "America/Chicago": "US",
  "America/Denver": "US",
  "America/Los_Angeles": "US",
  "America/Toronto": "CA",
  "America/Vancouver": "CA",
};

export function findCountryByIso(iso?: string | null): CountryPhoneOption {
  if (iso) {
    const match = COUNTRY_PHONE_OPTIONS.find((c) => c.iso.toUpperCase() === iso.toUpperCase());
    if (match) return match;
  }
  return COUNTRY_PHONE_OPTIONS[0]; // Kenya fallback
}

// Match longest dial codes first (e.g. 254 before 20/1, 971 before 91)
const SORTED_BY_DIAL_LENGTH = [...COUNTRY_PHONE_OPTIONS].sort(
  (a, b) => b.dialCode.length - a.dialCode.length
);

/**
 * Automatically recognizes the country ISO code from browser timezone and locale.
 */
export function detectBrowserCountryIso(): string {
  if (typeof window === "undefined") return "KE";
  try {
    const tz = Intl.DateTimeFormat().resolvedOptions().timeZone;
    if (tz && TIMEZONE_TO_ISO[tz]) {
      return TIMEZONE_TO_ISO[tz];
    }
    const langs = navigator.languages?.length ? navigator.languages : [navigator.language];
    for (const lang of langs) {
      if (!lang) continue;
      const parts = lang.split(/[-_]/);
      if (parts.length >= 2) {
        const region = parts[1].toUpperCase();
        if (COUNTRY_PHONE_OPTIONS.some((c) => c.iso === region)) {
          return region;
        }
      }
    }
  } catch {
    // Fallback to Kenya
  }
  return "KE";
}

/**
 * When a user types or pastes a phone number with an explicit country prefix (+256..., 00256..., 254...),
 * automatically switches the detected country and returns the remaining national input.
 */
export function parsePhoneInputWithAutoCountry(
  rawValue: string,
  currentCountryIso: string
): { countryIso: string; nationalInput: string } {
  const trimmed = rawValue.trimStart();

  if (trimmed.startsWith("+") || trimmed.startsWith("00")) {
    const digits = trimmed.replace(/\D/g, "");
    const stripped = trimmed.startsWith("00") ? digits.slice(2) : digits;
    if (stripped.length >= 2) {
      const matched = SORTED_BY_DIAL_LENGTH.find((c) => stripped.startsWith(c.dialCode));
      if (matched) {
        const rest = stripped.slice(matched.dialCode.length);
        return { countryIso: matched.iso, nationalInput: rest };
      }
    }
    return { countryIso: currentCountryIso, nationalInput: trimmed };
  }

  // Also detect pasted raw international digits starting directly with a 2-3 digit dial code (e.g. 254712345678 / 256772123456)
  const digitsOnly = rawValue.replace(/\D/g, "");
  if (!trimmed.startsWith("0") && digitsOnly.length >= 11) {
    const matched = SORTED_BY_DIAL_LENGTH.find((c) => c.dialCode.length >= 2 && digitsOnly.startsWith(c.dialCode));
    if (matched) {
      return {
        countryIso: matched.iso,
        nationalInput: digitsOnly.slice(matched.dialCode.length),
      };
    }
  }

  return { countryIso: currentCountryIso, nationalInput: rawValue };
}

/**
 * Builds canonical E.164 phone string (e.g. "+254712345678") from country + national number.
 */
export function buildFullPhoneNumber(countryIso: string, nationalInput: string): string {
  const country = findCountryByIso(countryIso);
  let digits = nationalInput.replace(/\D/g, "");
  if (!digits) return "";

  if (digits.startsWith(country.dialCode) && digits.length >= country.dialCode.length + 7) {
    return `+${digits}`;
  }

  // Strip trunk '0' prefix common in Kenya/East Africa/UK (e.g. 0712345678 -> 712345678)
  if (digits.startsWith("0")) {
    digits = digits.slice(1);
  }

  return `+${country.dialCode}${digits}`;
}
