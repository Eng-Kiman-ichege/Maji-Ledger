"use client";

import { useState } from "react";
import { BRAND_TOKENS } from "@/lib/marketing/siteConfig";
import {
  COUNTRY_PHONE_OPTIONS,
  buildFullPhoneNumber,
  findCountryByIso,
  parsePhoneInputWithAutoCountry,
} from "@/lib/geo/countries";

interface PhoneCountryInputProps {
  id: string;
  label: string;
  countryIso: string;
  nationalNumber: string;
  onCountryChange: (iso: string) => void;
  onNumberChange: (national: string) => void;
  autoDetectedHint?: boolean;
  disabled?: boolean;
}

export default function PhoneCountryInput({
  id,
  label,
  countryIso,
  nationalNumber,
  onCountryChange,
  onNumberChange,
  autoDetectedHint = false,
  disabled = false,
}: PhoneCountryInputProps) {
  const [focused, setFocused] = useState(false);
  const selected = findCountryByIso(countryIso);
  const fullNumber = buildFullPhoneNumber(countryIso, nationalNumber);

  const handleTextChange = (raw: string) => {
    const parsed = parsePhoneInputWithAutoCountry(raw, countryIso);
    if (parsed.countryIso !== countryIso) {
      onCountryChange(parsed.countryIso);
    }
    onNumberChange(parsed.nationalInput);
  };

  return (
    <div>
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", gap: 8, marginBottom: 6 }}>
        <label
          htmlFor={id}
          style={{
            display: "block",
            fontSize: 13,
            fontWeight: 600,
            color: BRAND_TOKENS.ink,
          }}
        >
          {label}
        </label>
        {autoDetectedHint && (
          <span style={{ fontSize: 11, fontWeight: 600, color: BRAND_TOKENS.amberText }}>
            {selected.flag} {selected.iso} (+{selected.dialCode})
          </span>
        )}
      </div>

      <div
        style={{
          display: "flex",
          alignItems: "stretch",
          borderRadius: 10,
          border: `1px solid ${focused ? BRAND_TOKENS.amber : BRAND_TOKENS.inputBorder}`,
          background: BRAND_TOKENS.inputBg,
          minHeight: 44,
          overflow: "hidden",
          transition: "border-color 0.15s ease",
        }}
      >
        <select
          aria-label={`${label} country code`}
          value={selected.iso}
          disabled={disabled}
          onChange={(e) => onCountryChange(e.target.value)}
          onFocus={() => setFocused(true)}
          onBlur={() => setFocused(false)}
          style={{
            border: "none",
            borderRight: `1px solid ${BRAND_TOKENS.border}`,
            background: "transparent",
            color: BRAND_TOKENS.ink,
            fontSize: 13,
            fontWeight: 600,
            padding: "0 8px 0 10px",
            outline: "none",
            cursor: disabled ? "not-allowed" : "pointer",
            fontFamily: "inherit",
            maxWidth: 112,
            flexShrink: 0,
          }}
        >
          {COUNTRY_PHONE_OPTIONS.map((c) => (
            <option key={`${c.iso}-${c.dialCode}`} value={c.iso}>
              {c.flag} +{c.dialCode} ({c.iso})
            </option>
          ))}
        </select>

        <input
          id={id}
          type="tel"
          disabled={disabled}
          value={nationalNumber}
          onChange={(e) => handleTextChange(e.target.value)}
          onFocus={() => setFocused(true)}
          onBlur={() => setFocused(false)}
          placeholder={selected.placeholder}
          style={{
            flex: 1,
            minWidth: 0,
            border: "none",
            background: "transparent",
            color: BRAND_TOKENS.ink,
            fontSize: 14,
            padding: "10px 12px",
            outline: "none",
            fontFamily: "inherit",
          }}
        />
      </div>

      {fullNumber && (
        <div style={{ marginTop: 4, fontSize: 11, color: BRAND_TOKENS.mutedLight }}>
          Number: <strong style={{ color: BRAND_TOKENS.ink }}>{fullNumber}</strong> ({selected.name})
        </div>
      )}
    </div>
  );
}
