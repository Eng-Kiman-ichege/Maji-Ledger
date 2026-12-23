"use client";

import { Suspense, useEffect, useState } from "react";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { Check, MapPin } from "lucide-react";
import MarketingHeader from "@/components/marketing/MarketingHeader";
import { BRAND_TOKENS, SITE_CONFIG } from "@/lib/marketing/siteConfig";
import { api } from "@/lib/api/client";

type ApplicantRole = "Landlord" | "Property manager" | "Agency" | "Caretaker" | "Developer";
type Step = 1 | 2 | 3 | 4;

const ROLES: ApplicantRole[] = ["Landlord", "Property manager", "Agency", "Caretaker", "Developer"];

const NEEDS_OPTIONS = [
  { id: "Prepaid water meters", title: "Prepaid water meters", subtitle: "No upfront cost" },
  { id: "Rent collection", title: "Rent collection", subtitle: "Invoices, receipts, statements" },
  { id: "Both", title: "Both", subtitle: "The full suite, free on meters" },
  { id: "Bulk SMS & airtime", title: "Bulk SMS & airtime", subtitle: "Notices and reminders" },
] as const;

function parseGoogleMapsCoords(url: string): { lat: number; lng: number } | null {
  const match = url.match(/(@|[?&](?:q|ll)=)(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)/);
  if (!match) return null;
  const lat = Number(match[2]);
  const lng = Number(match[3]);
  if (Number.isNaN(lat) || Number.isNaN(lng)) return null;
  return { lat, lng };
}

function GetStartedContent() {
  const searchParams = useSearchParams();

  const [step, setStep] = useState<Step>(1);
  const [errorMsg, setErrorMsg] = useState("");
  const [busy, setBusy] = useState(false);

  // Step 1 — About you
  const [role, setRole] = useState<ApplicantRole>("Landlord");
  const [fullName, setFullName] = useState("");
  const [phone, setPhone] = useState("");
  const [email, setEmail] = useState("");
  const [landlordName, setLandlordName] = useState("");
  const [landlordPhone, setLandlordPhone] = useState("");

  // OTP state
  const [otpSentPhone, setOtpSentPhone] = useState("");
  const [otpCode, setOtpCode] = useState("");
  const [otpInfo, setOtpInfo] = useState("");
  const [verifiedToken, setVerifiedToken] = useState("");
  const [verifiedPhone, setVerifiedPhone] = useState("");

  // Step 2 — Your building
  const [propertyName, setPropertyName] = useState("");
  const [location, setLocation] = useState("");
  const [latitude, setLatitude] = useState<number | null>(null);
  const [longitude, setLongitude] = useState<number | null>(null);
  const [googleMapsUrl, setGoogleMapsUrl] = useState("");
  const [gpsStatus, setGpsStatus] = useState("");
  const [unitCount, setUnitCount] = useState("");
  const [buildingType, setBuildingType] = useState("Apartments");
  const [waterBilling, setWaterBilling] = useState("Manual meter readings");
  const [waterSource, setWaterSource] = useState("Borehole");

  // Step 3 — What you need
  const [selectedNeeds, setSelectedNeeds] = useState<string[]>(["Prepaid water meters"]);
  const [bestTime, setBestTime] = useState("Morning");
  const [consent, setConsent] = useState(false);

  useEffect(() => {
    const needParam = searchParams.get("need");
    if (needParam === "sms") {
      setSelectedNeeds(["Bulk SMS & airtime"]);
    }
  }, [searchParams]);

  const progressPct = step === 1 ? "33%" : step === 2 ? "66%" : "100%";
  const stepRightLabel =
    step === 1 ? "About you" : step === 2 ? "Your building" : step === 3 ? "What you need" : "Account created";

  const isPhoneAlreadyVerified =
    Boolean(verifiedToken) && verifiedPhone.trim() === phone.trim();

  const validateStep1Fields = (): string | null => {
    if (!fullName.trim()) return "Please enter your full name.";
    if (!phone.trim()) return "Please enter your WhatsApp phone number.";
    if (!email.trim() || !email.includes("@")) return "Please enter a valid email address.";
    if (role === "Caretaker") {
      if (!landlordName.trim()) return "Please enter the landlord or manager's name.";
      if (!landlordPhone.trim()) return "Please enter the landlord or manager's phone number.";
    }
    return null;
  };

  const handleSendOtp = async () => {
    const err = validateStep1Fields();
    if (err) {
      setErrorMsg(err);
      return;
    }

    setBusy(true);
    setErrorMsg("");
    try {
      const res = await api.post<{ sent: boolean; maskedPhone: string; message: string }>(
        "/api/v1/onboarding/send-otp",
        { phoneNumber: phone.trim() }
      );
      setOtpSentPhone(phone.trim());
      setOtpInfo(res.message || `Verification code sent by SMS to ${res.maskedPhone}.`);
    } catch (e: unknown) {
      setErrorMsg(e instanceof Error ? e.message : "Could not send verification SMS. Please check your phone number.");
    } finally {
      setBusy(false);
    }
  };

  const handleStep1Next = async () => {
    const err = validateStep1Fields();
    if (err) {
      setErrorMsg(err);
      return;
    }

    if (isPhoneAlreadyVerified) {
      setErrorMsg("");
      setStep(2);
      return;
    }

    if (otpSentPhone !== phone.trim()) {
      await handleSendOtp();
      return;
    }

    if (!otpCode.trim() || otpCode.trim().length < 6) {
      setErrorMsg("Enter the 6-digit SMS code sent to your phone.");
      return;
    }

    setBusy(true);
    setErrorMsg("");
    try {
      const res = await api.post<{ verified: boolean; verificationToken: string }>(
        "/api/v1/onboarding/verify-otp",
        { phoneNumber: phone.trim(), code: otpCode.trim() }
      );
      if (res.verified && res.verificationToken) {
        setVerifiedToken(res.verificationToken);
        setVerifiedPhone(phone.trim());
        setStep(2);
      }
    } catch (e: unknown) {
      setErrorMsg(e instanceof Error ? e.message : "Invalid verification code.");
    } finally {
      setBusy(false);
    }
  };

  const handleUseMyLocation = () => {
    setErrorMsg("");
    if (typeof navigator === "undefined" || !navigator.geolocation) {
      setGpsStatus("Location access is unavailable in this browser — paste a Google Maps link below.");
      return;
    }
    setGpsStatus("Requesting GPS coordinates...");
    navigator.geolocation.getCurrentPosition(
      (pos) => {
        const lat = Number(pos.coords.latitude.toFixed(6));
        const lng = Number(pos.coords.longitude.toFixed(6));
        setLatitude(lat);
        setLongitude(lng);
        setGpsStatus(`Pin dropped at ${lat}, ${lng}`);
      },
      () => {
        setGpsStatus("Location permission denied — paste a Google Maps link instead.");
      },
      { enableHighAccuracy: true, timeout: 10000 }
    );
  };

  const handleMapsUrlChange = (val: string) => {
    setGoogleMapsUrl(val);
    const parsed = parseGoogleMapsCoords(val);
    if (parsed) {
      setLatitude(parsed.lat);
      setLongitude(parsed.lng);
      setGpsStatus(`Pin set from link: ${parsed.lat.toFixed(5)}, ${parsed.lng.toFixed(5)}`);
    }
  };

  const handleStep2Next = () => {
    if (!propertyName.trim()) {
      setErrorMsg("Please enter your property name.");
      return;
    }
    if (!location.trim()) {
      setErrorMsg("Please enter the property estate, area, or town.");
      return;
    }
    const parsedUnits = Number(unitCount);
    if (!unitCount.trim() || !Number.isFinite(parsedUnits) || parsedUnits < 1) {
      setErrorMsg("Please enter the number of units (at least 1).");
      return;
    }
    setErrorMsg("");
    setStep(3);
  };

  const toggleNeed = (needId: string) => {
    setSelectedNeeds((prev) => {
      const has = prev.includes(needId);
      if (needId === "Both") {
        if (has) {
          return prev.filter((x) => x !== "Both");
        }
        const next = new Set(prev);
        next.add("Both");
        next.add("Prepaid water meters");
        next.add("Rent collection");
        return Array.from(next);
      }

      const updated = has ? prev.filter((x) => x !== needId) : [...prev, needId];
      const hasWater = updated.includes("Prepaid water meters");
      const hasRent = updated.includes("Rent collection");
      if (hasWater && hasRent && !updated.includes("Both")) {
        return [...updated, "Both"];
      }
      if ((!hasWater || !hasRent) && updated.includes("Both")) {
        return updated.filter((x) => x !== "Both");
      }
      return updated;
    });
  };

  const handleSubmit = async () => {
    if (selectedNeeds.length === 0) {
      setErrorMsg("Pick at least one service under What do you need.");
      return;
    }
    if (!consent) {
      setErrorMsg("Please agree to be contacted and accept the privacy policy to continue.");
      return;
    }

    setBusy(true);
    setErrorMsg("");
    try {
      await api.post("/api/v1/onboarding/submit", {
        role,
        fullName: fullName.trim(),
        phoneNumber: phone.trim(),
        email: email.trim(),
        landlordName: role === "Caretaker" ? landlordName.trim() : null,
        landlordPhone: role === "Caretaker" ? landlordPhone.trim() : null,
        verificationToken: verifiedToken,
        propertyName: propertyName.trim(),
        location: location.trim(),
        latitude,
        longitude,
        googleMapsUrl: googleMapsUrl.trim() || null,
        unitCount: Math.max(1, Math.round(Number(unitCount))),
        buildingType,
        currentWaterBilling: waterBilling,
        waterSource,
        needs: selectedNeeds,
        bestTimeToReach: bestTime,
        consentAccepted: consent,
        siteOriginUrl: typeof window !== "undefined" ? window.location.origin : null,
      });
      setStep(4);
    } catch (e: unknown) {
      setErrorMsg(e instanceof Error ? e.message : "Could not complete registration. Please check your entries.");
    } finally {
      setBusy(false);
    }
  };

  const inputStyle: React.CSSProperties = {
    width: "100%",
    padding: "11px 14px",
    borderRadius: 10,
    border: `1px solid ${BRAND_TOKENS.inputBorder}`,
    fontSize: 14,
    color: BRAND_TOKENS.ink,
    background: BRAND_TOKENS.inputBg,
    outline: "none",
    fontFamily: "inherit",
    minHeight: 44,
  };

  const labelStyle: React.CSSProperties = {
    display: "block",
    fontSize: 13,
    fontWeight: 600,
    color: BRAND_TOKENS.ink,
    marginBottom: 6,
  };

  return (
    <div style={{ minHeight: "100vh", background: BRAND_TOKENS.pageTint, color: BRAND_TOKENS.ink }}>
      <MarketingHeader activePath="/get-started" minimal />

      <main style={{ maxWidth: 1120, margin: "0 auto", padding: "52px 24px 80px" }}>
        <div
          style={{
            display: "grid",
            gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))",
            gap: 48,
            alignItems: "start",
          }}
        >
          {/* Left Info Column */}
          <div style={{ paddingTop: 8 }}>
            <div
              style={{
                fontSize: 13,
                fontWeight: 600,
                textTransform: "uppercase",
                letterSpacing: "0.08em",
                color: BRAND_TOKENS.amberText,
                marginBottom: 14,
              }}
            >
              Get Started Free
            </div>
            <h1
              className="ml-serif"
              style={{
                fontSize: "clamp(34px, 5vw, 48px)",
                fontWeight: 700,
                lineHeight: 1.06,
                letterSpacing: "-0.02em",
                margin: "0 0 18px",
                color: BRAND_TOKENS.ink,
              }}
            >
              Tell us about your building.
            </h1>
            <p style={{ fontSize: 16, lineHeight: 1.65, color: BRAND_TOKENS.mutedLight, margin: "0 0 26px", maxWidth: 420 }}>
              Three quick steps, about two minutes. We&apos;ll set up your free account and show you what MajiLedger can do for your building.
            </p>

            <div style={{ display: "flex", flexDirection: "column", gap: 12, marginBottom: 28 }}>
              {[
                "Free up to 100 units",
                "No card, no contract",
                "Meters at no upfront cost, if you want them",
              ].map((benefit) => (
                <div key={benefit} style={{ display: "flex", alignItems: "center", gap: 10, fontSize: 15, color: BRAND_TOKENS.ink }}>
                  <Check size={16} color={BRAND_TOKENS.amberText} strokeWidth={2.5} />
                  <span>{benefit}</span>
                </div>
              ))}
            </div>

            <div style={{ fontSize: 13, lineHeight: 1.6, color: BRAND_TOKENS.mutedLight, maxWidth: 380 }}>
              We only use your details to set up your account and contact you. Questions?{" "}
              <a href={`mailto:${SITE_CONFIG.contactEmail}`} style={{ color: BRAND_TOKENS.ink, textDecoration: "underline" }}>
                {SITE_CONFIG.contactEmail}
              </a>
            </div>
          </div>

          {/* Right Form Card */}
          <div
            style={{
              background: BRAND_TOKENS.surfaceCard,
              border: `1px solid ${BRAND_TOKENS.border}`,
              borderRadius: 18,
              padding: "28px 30px",
              boxShadow: "0 10px 30px -12px rgba(11, 37, 69, 0.08)",
            }}
          >
            {/* Progress Bar Header */}
            <div style={{ marginBottom: 24 }}>
              <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", fontSize: 12, fontWeight: 600, color: BRAND_TOKENS.mutedLight, marginBottom: 8 }}>
                <span>{step < 4 ? `Step ${step} of 3` : "Done"}</span>
                <span>{stepRightLabel}</span>
              </div>
              <div style={{ height: 6, borderRadius: 999, background: BRAND_TOKENS.border, overflow: "hidden" }}>
                <div style={{ width: progressPct, height: "100%", background: BRAND_TOKENS.amber, borderRadius: 999, transition: "width 0.25s ease" }} />
              </div>
            </div>

            {errorMsg && (
              <div
                role="alert"
                style={{
                  background: "var(--ml-danger-bg)",
                  border: "1px solid var(--ml-danger-border)",
                  color: "var(--ml-danger)",
                  fontSize: 13,
                  borderRadius: 10,
                  padding: "10px 14px",
                  marginBottom: 18,
                }}
              >
                {errorMsg}
              </div>
            )}

            {/* STEP 1 */}
            {step === 1 && (
              <div style={{ display: "flex", flexDirection: "column", gap: 18 }}>
                <h2 className="ml-serif" style={{ fontSize: 24, fontWeight: 700, margin: 0, color: BRAND_TOKENS.ink }}>
                  About you
                </h2>

                <div>
                  <div style={labelStyle}>I am a</div>
                  <div style={{ display: "flex", flexWrap: "wrap", gap: 8 }}>
                    {ROLES.map((r) => {
                      const active = role === r;
                      return (
                        <button
                          key={r}
                          type="button"
                          onClick={() => setRole(r)}
                          style={{
                            padding: "9px 16px",
                            minHeight: 44,
                            borderRadius: 999,
                            border: active ? `1px solid ${BRAND_TOKENS.navy}` : `1px solid ${BRAND_TOKENS.inputBorder}`,
                            background: active ? BRAND_TOKENS.navyCta : BRAND_TOKENS.surfaceCard,
                            color: active ? "#FFFFFF" : BRAND_TOKENS.ink,
                            fontSize: 13,
                            fontWeight: 600,
                            cursor: "pointer",
                          }}
                        >
                          {r}
                        </button>
                      );
                    })}
                  </div>
                </div>

                <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 200px), 1fr))", gap: 14 }}>
                  <div>
                    <label htmlFor="gs-fullname" style={labelStyle}>Full name</label>
                    <input
                      id="gs-fullname"
                      type="text"
                      value={fullName}
                      onChange={(e) => setFullName(e.target.value)}
                      placeholder="e.g. Jane Wanjiku"
                      style={inputStyle}
                    />
                  </div>
                  <div>
                    <label htmlFor="gs-phone" style={labelStyle}>Phone (WhatsApp)</label>
                    <input
                      id="gs-phone"
                      type="tel"
                      value={phone}
                      onChange={(e) => {
                        setPhone(e.target.value);
                        if (verifiedPhone && e.target.value.trim() !== verifiedPhone) {
                          setVerifiedToken("");
                        }
                      }}
                      placeholder="07XX XXX XXX"
                      style={inputStyle}
                    />
                  </div>
                </div>

                <div>
                  <label htmlFor="gs-email" style={labelStyle}>Email</label>
                  <input
                    id="gs-email"
                    type="email"
                    value={email}
                    onChange={(e) => setEmail(e.target.value)}
                    placeholder="you@example.com"
                    style={inputStyle}
                  />
                </div>

                {role === "Caretaker" && (
                  <div
                    style={{
                      background: BRAND_TOKENS.cream,
                      borderRadius: 14,
                      padding: "18px 18px",
                      display: "flex",
                      flexDirection: "column",
                      gap: 12,
                    }}
                  >
                    <div style={{ fontSize: 14, fontWeight: 700, color: BRAND_TOKENS.ink }}>
                      Who owns or manages this building?
                    </div>
                    <p style={{ margin: 0, fontSize: 13, lineHeight: 1.5, color: BRAND_TOKENS.mutedLight }}>
                      We&apos;ll introduce MajiLedger to them. If they sign up, {SITE_CONFIG.caretakerRewardPhrase}
                    </p>
                    <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 180px), 1fr))", gap: 12 }}>
                      <div>
                        <label htmlFor="gs-landlord-name" style={labelStyle}>Their name</label>
                        <input
                          id="gs-landlord-name"
                          type="text"
                          value={landlordName}
                          onChange={(e) => setLandlordName(e.target.value)}
                          placeholder="Landlord or manager"
                          style={inputStyle}
                        />
                      </div>
                      <div>
                        <label htmlFor="gs-landlord-phone" style={labelStyle}>Their phone</label>
                        <input
                          id="gs-landlord-phone"
                          type="tel"
                          value={landlordPhone}
                          onChange={(e) => setLandlordPhone(e.target.value)}
                          placeholder="07XX XXX XXX"
                          style={inputStyle}
                        />
                      </div>
                    </div>
                  </div>
                )}

                {otpSentPhone === phone.trim() && phone.trim() && !isPhoneAlreadyVerified && (
                  <div
                    style={{
                      background: BRAND_TOKENS.pageTint,
                      border: `1px solid ${BRAND_TOKENS.border}`,
                      borderRadius: 12,
                      padding: "14px 16px",
                      display: "flex",
                      flexDirection: "column",
                      gap: 10,
                    }}
                  >
                    <div style={{ fontSize: 13, fontWeight: 600, color: BRAND_TOKENS.ink }}>
                      {otpInfo || "Enter the 6-digit SMS verification code"}
                    </div>
                    <div style={{ display: "flex", gap: 10, alignItems: "center", flexWrap: "wrap" }}>
                      <input
                        type="text"
                        inputMode="numeric"
                        maxLength={6}
                        value={otpCode}
                        onChange={(e) => setOtpCode(e.target.value.replace(/\D/g, ""))}
                        placeholder="6-digit OTP"
                        style={{ ...inputStyle, width: 160, letterSpacing: "0.18em", fontWeight: 700, textAlign: "center" }}
                      />
                      <button
                        type="button"
                        disabled={busy}
                        onClick={handleSendOtp}
                        style={{
                          background: "transparent",
                          border: "none",
                          color: BRAND_TOKENS.amberText,
                          fontSize: 13,
                          fontWeight: 700,
                          cursor: "pointer",
                          textDecoration: "underline",
                          minHeight: 44,
                        }}
                      >
                        Resend code
                      </button>
                    </div>
                  </div>
                )}

                {isPhoneAlreadyVerified && (
                  <div style={{ fontSize: 13, fontWeight: 600, color: BRAND_TOKENS.successLight }}>
                    &check; Phone number verified
                  </div>
                )}

                <div style={{ borderTop: `1px solid ${BRAND_TOKENS.border}`, paddingTop: 18, display: "flex", justifyContent: "flex-end" }}>
                  <button
                    type="button"
                    disabled={busy}
                    onClick={handleStep1Next}
                    style={{
                      background: BRAND_TOKENS.amber,
                      color: BRAND_TOKENS.onAmber,
                      border: "none",
                      borderRadius: 10,
                      padding: "11px 24px",
                      fontSize: 14,
                      fontWeight: 700,
                      cursor: busy ? "not-allowed" : "pointer",
                      minHeight: 44,
                    }}
                  >
                    {busy
                      ? "Please wait..."
                      : isPhoneAlreadyVerified
                        ? "Next"
                        : otpSentPhone === phone.trim() && phone.trim()
                          ? "Verify & Next"
                          : "Next"}
                  </button>
                </div>
              </div>
            )}

            {/* STEP 2 */}
            {step === 2 && (
              <div style={{ display: "flex", flexDirection: "column", gap: 16 }}>
                <h2 className="ml-serif" style={{ fontSize: 24, fontWeight: 700, margin: 0, color: BRAND_TOKENS.ink }}>
                  Your building
                </h2>

                <div>
                  <label htmlFor="gs-prop-name" style={labelStyle}>Property name</label>
                  <input
                    id="gs-prop-name"
                    type="text"
                    value={propertyName}
                    onChange={(e) => setPropertyName(e.target.value)}
                    placeholder="e.g. Sunrise Apartments"
                    style={inputStyle}
                  />
                </div>

                <div>
                  <label htmlFor="gs-location" style={labelStyle}>Location</label>
                  <input
                    id="gs-location"
                    type="text"
                    value={location}
                    onChange={(e) => setLocation(e.target.value)}
                    placeholder="Estate or area, town"
                    style={inputStyle}
                  />
                </div>

                <div>
                  <div style={labelStyle}>Pin location</div>
                  {/* Placeholder vector map graphic matching design */}
                  <div
                    style={{
                      position: "relative",
                      height: 112,
                      borderRadius: 12,
                      background: "#E7EEF6",
                      border: `1px solid ${BRAND_TOKENS.border}`,
                      overflow: "hidden",
                      marginBottom: 10,
                      display: "flex",
                      alignItems: "center",
                      justifyContent: "center",
                    }}
                  >
                    <svg width="100%" height="112" viewBox="0 0 500 112" preserveAspectRatio="none" style={{ position: "absolute", inset: 0 }}>
                      <path d="M-20 40 L520 75" stroke="var(--ml-surface-base)" strokeWidth="8" fill="none" />
                      <path d="M120 -10 L180 125" stroke="var(--ml-surface-base)" strokeWidth="8" fill="none" />
                      <path d="M320 -10 L290 125" stroke="var(--ml-surface-base)" strokeWidth="8" fill="none" />
                      <path d="M-20 92 L520 20" stroke="var(--ml-surface-base)" strokeWidth="6" fill="none" />
                    </svg>
                    <div
                      style={{
                        position: "relative",
                        zIndex: 2,
                        display: "flex",
                        flexDirection: "column",
                        alignItems: "center",
                        gap: 4,
                      }}
                    >
                      <span
                        style={{
                          width: 30,
                          height: 30,
                          borderRadius: "50%",
                          background: BRAND_TOKENS.amber,
                          border: `2.5px solid ${BRAND_TOKENS.onAmber}`,
                          color: BRAND_TOKENS.onAmber,
                          display: "inline-flex",
                          alignItems: "center",
                          justifyContent: "center",
                          boxShadow: "0 4px 10px rgba(11,37,69,0.22)",
                        }}
                      >
                        <MapPin size={15} />
                      </span>
                      {latitude !== null && longitude !== null && (
                        <span style={{ background: BRAND_TOKENS.navyCta, color: "#FFFFFF", fontSize: 11, fontWeight: 600, padding: "2px 8px", borderRadius: 999 }}>
                          {latitude.toFixed(5)}, {longitude.toFixed(5)}
                        </span>
                      )}
                    </div>
                  </div>

                  <div style={{ display: "flex", alignItems: "center", gap: 10, flexWrap: "wrap", marginBottom: 10 }}>
                    <button
                      type="button"
                      onClick={handleUseMyLocation}
                      style={{
                        background: BRAND_TOKENS.surfaceCard,
                        border: `1px solid ${BRAND_TOKENS.inputBorder}`,
                        color: BRAND_TOKENS.ink,
                        borderRadius: 10,
                        padding: "9px 14px",
                        fontSize: 13,
                        fontWeight: 600,
                        cursor: "pointer",
                        minHeight: 44,
                      }}
                    >
                      Use my location
                    </button>
                    <span style={{ fontSize: 13, color: BRAND_TOKENS.mutedLight }}>or paste a Google Maps link</span>
                  </div>

                  {gpsStatus && (
                    <div style={{ fontSize: 12, color: BRAND_TOKENS.amberText, marginBottom: 8 }}>{gpsStatus}</div>
                  )}

                  <input
                    type="url"
                    value={googleMapsUrl}
                    onChange={(e) => handleMapsUrlChange(e.target.value)}
                    placeholder="https://maps.app.goo.gl/..."
                    style={inputStyle}
                  />
                </div>

                <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 200px), 1fr))", gap: 14 }}>
                  <div>
                    <label htmlFor="gs-units" style={labelStyle}>Number of units</label>
                    <input
                      id="gs-units"
                      type="number"
                      min={1}
                      value={unitCount}
                      onChange={(e) => setUnitCount(e.target.value)}
                      placeholder="e.g. 24"
                      style={inputStyle}
                    />
                  </div>
                  <div>
                    <label htmlFor="gs-btype" style={labelStyle}>Building type</label>
                    <select id="gs-btype" value={buildingType} onChange={(e) => setBuildingType(e.target.value)} style={inputStyle}>
                      <option value="Apartments">Apartments</option>
                      <option value="Bedsitters / single rooms">Bedsitters / single rooms</option>
                      <option value="Mixed">Mixed</option>
                      <option value="Commercial">Commercial</option>
                    </select>
                  </div>
                </div>

                <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 200px), 1fr))", gap: 14 }}>
                  <div>
                    <label htmlFor="gs-billing" style={labelStyle}>How is water billed today?</label>
                    <select id="gs-billing" value={waterBilling} onChange={(e) => setWaterBilling(e.target.value)} style={inputStyle}>
                      <option value="Manual meter readings">Manual meter readings</option>
                      <option value="Flat rate in the rent">Flat rate in the rent</option>
                      <option value="One shared meter">One shared meter</option>
                      <option value="Already prepaid">Already prepaid</option>
                    </select>
                  </div>
                  <div>
                    <label htmlFor="gs-source" style={labelStyle}>Water source</label>
                    <select id="gs-source" value={waterSource} onChange={(e) => setWaterSource(e.target.value)} style={inputStyle}>
                      <option value="Borehole">Borehole</option>
                      <option value="County supply">County supply</option>
                      <option value="Both">Both</option>
                    </select>
                  </div>
                </div>

                <div style={{ borderTop: `1px solid ${BRAND_TOKENS.border}`, paddingTop: 18, display: "flex", justifyContent: "space-between", gap: 12 }}>
                  <button
                    type="button"
                    onClick={() => { setErrorMsg(""); setStep(1); }}
                    style={{
                      background: BRAND_TOKENS.surfaceCard,
                      border: `1px solid ${BRAND_TOKENS.inputBorder}`,
                      color: BRAND_TOKENS.ink,
                      borderRadius: 10,
                      padding: "11px 20px",
                      fontSize: 14,
                      fontWeight: 600,
                      cursor: "pointer",
                      minHeight: 44,
                    }}
                  >
                    Back
                  </button>
                  <button
                    type="button"
                    onClick={handleStep2Next}
                    style={{
                      background: BRAND_TOKENS.amber,
                      color: BRAND_TOKENS.onAmber,
                      border: "none",
                      borderRadius: 10,
                      padding: "11px 24px",
                      fontSize: 14,
                      fontWeight: 700,
                      cursor: "pointer",
                      minHeight: 44,
                    }}
                  >
                    Next
                  </button>
                </div>
              </div>
            )}

            {/* STEP 3 */}
            {step === 3 && (
              <div style={{ display: "flex", flexDirection: "column", gap: 18 }}>
                <h2 className="ml-serif" style={{ fontSize: 24, fontWeight: 700, margin: 0, color: BRAND_TOKENS.ink }}>
                  What do you need?
                </h2>

                <div>
                  <div style={labelStyle}>Pick all that apply</div>
                  <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 200px), 1fr))", gap: 12 }}>
                    {NEEDS_OPTIONS.map((opt) => {
                      const active = selectedNeeds.includes(opt.id);
                      return (
                        <button
                          key={opt.id}
                          type="button"
                          onClick={() => toggleNeed(opt.id)}
                          style={{
                            textAlign: "left",
                            padding: "14px 16px",
                            borderRadius: 12,
                            border: active ? `1.5px solid ${BRAND_TOKENS.amber}` : `1px solid ${BRAND_TOKENS.inputBorder}`,
                            background: active ? BRAND_TOKENS.cream : "#FFFFFF",
                            cursor: "pointer",
                            minHeight: 64,
                          }}
                        >
                          <div style={{ fontSize: 14, fontWeight: 700, color: BRAND_TOKENS.ink, marginBottom: 4 }}>
                            {opt.title}
                          </div>
                          <div style={{ fontSize: 12, color: BRAND_TOKENS.mutedLight }}>{opt.subtitle}</div>
                        </button>
                      );
                    })}
                  </div>
                </div>

                <div>
                  <label htmlFor="gs-best-time" style={labelStyle}>Best time to reach you</label>
                  <select id="gs-best-time" value={bestTime} onChange={(e) => setBestTime(e.target.value)} style={inputStyle}>
                    <option value="Morning">Morning</option>
                    <option value="Afternoon">Afternoon</option>
                    <option value="Evening">Evening</option>
                    <option value="Any time">Any time</option>
                  </select>
                </div>

                <label style={{ display: "flex", alignItems: "center", gap: 10, fontSize: 13, color: BRAND_TOKENS.mutedLight, cursor: "pointer", minHeight: 44 }}>
                  <input
                    type="checkbox"
                    checked={consent}
                    onChange={(e) => setConsent(e.target.checked)}
                    style={{ width: 18, height: 18, accentColor: BRAND_TOKENS.amber, flexShrink: 0 }}
                  />
                  <span>
                    I agree to be contacted about MajiLedger and to the{" "}
                    <Link href="/privacy" style={{ color: BRAND_TOKENS.ink, textDecoration: "underline", fontWeight: 600 }}>
                      privacy policy
                    </Link>
                    .
                  </span>
                </label>

                <div style={{ borderTop: `1px solid ${BRAND_TOKENS.border}`, paddingTop: 18, display: "flex", justifyContent: "space-between", gap: 12 }}>
                  <button
                    type="button"
                    disabled={busy}
                    onClick={() => { setErrorMsg(""); setStep(2); }}
                    style={{
                      background: BRAND_TOKENS.surfaceCard,
                      border: `1px solid ${BRAND_TOKENS.inputBorder}`,
                      color: BRAND_TOKENS.ink,
                      borderRadius: 10,
                      padding: "11px 20px",
                      fontSize: 14,
                      fontWeight: 600,
                      cursor: "pointer",
                      minHeight: 44,
                    }}
                  >
                    Back
                  </button>
                  <button
                    type="button"
                    disabled={busy}
                    onClick={handleSubmit}
                    style={{
                      background: BRAND_TOKENS.amber,
                      color: BRAND_TOKENS.onAmber,
                      border: "none",
                      borderRadius: 10,
                      padding: "11px 24px",
                      fontSize: 14,
                      fontWeight: 700,
                      cursor: busy ? "not-allowed" : "pointer",
                      minHeight: 44,
                    }}
                  >
                    {busy ? "Creating account..." : "Get Started Free"}
                  </button>
                </div>
              </div>
            )}

            {/* DONE CONFIRMATION */}
            {step === 4 && (
              <div style={{ display: "flex", flexDirection: "column", gap: 16, paddingTop: 4, paddingBottom: 8 }}>
                <div
                  style={{
                    width: 44,
                    height: 44,
                    borderRadius: "50%",
                    background: BRAND_TOKENS.cream,
                    color: BRAND_TOKENS.amberText,
                    display: "inline-flex",
                    alignItems: "center",
                    justifyContent: "center",
                  }}
                >
                  <Check size={20} strokeWidth={2.5} />
                </div>

                <h2 className="ml-serif" style={{ fontSize: 30, fontWeight: 700, margin: 0, color: BRAND_TOKENS.ink }}>
                  You&apos;re in.
                </h2>

                <p style={{ margin: 0, fontSize: 15, lineHeight: 1.6, color: BRAND_TOKENS.mutedLight }}>
                  We&apos;ve sent your login link by SMS. Our team will contact you {SITE_CONFIG.onboardingResponsePhrase} to help set up your building.
                </p>

                <div style={{ display: "flex", gap: 14, flexWrap: "wrap", alignItems: "center", marginTop: 8 }}>
                  <Link
                    href="/"
                    style={{
                      background: BRAND_TOKENS.navyCta,
                      color: "#FFFFFF",
                      fontWeight: 700,
                      fontSize: 14,
                      padding: "12px 20px",
                      borderRadius: 10,
                      textDecoration: "none",
                      minHeight: 44,
                      display: "inline-flex",
                      alignItems: "center",
                    }}
                  >
                    Back to the site
                  </Link>
                  <Link
                    href="/login"
                    style={{
                      color: BRAND_TOKENS.amberText,
                      fontWeight: 700,
                      fontSize: 14,
                      textDecoration: "underline",
                      minHeight: 44,
                      display: "inline-flex",
                      alignItems: "center",
                    }}
                  >
                    Sign in &rarr;
                  </Link>
                </div>
              </div>
            )}
          </div>
        </div>
      </main>
    </div>
  );
}

export default function GetStartedPage() {
  return (
    <Suspense fallback={<div style={{ minHeight: "100vh", background: "var(--ml-surface-tint)", padding: 40, color: "var(--ml-text-primary)" }}>Loading...</div>}>
      <GetStartedContent />
    </Suspense>
  );
}
