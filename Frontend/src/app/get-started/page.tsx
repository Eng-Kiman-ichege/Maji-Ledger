"use client";

import { Suspense, useEffect, useRef, useState } from "react";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { Check, LocateFixed, MapPin, RotateCcw, X } from "lucide-react";
import MarketingHeader from "@/components/marketing/MarketingHeader";
import PhoneCountryInput from "@/components/ui/PhoneCountryInput";
import { BRAND_TOKENS, SITE_CONFIG } from "@/lib/marketing/siteConfig";
import { api } from "@/lib/api/client";
import { useAuth } from "@/contexts/AuthContext";
import type { LoginResult } from "@/types/domain";
import {
  COUNTRY_PHONE_OPTIONS,
  buildFullPhoneNumber,
  detectBrowserCountryIso,
  findCountryByIso,
} from "@/lib/geo/countries";
import { KENYA_COUNTIES, getSubCountiesForCounty } from "@/lib/geo/kenyaLocations";

type ApplicantRole = "Landlord" | "Property manager" | "Agency" | "Caretaker" | "Developer";
type Step = 1 | 2 | 3 | 4;

const DRAFT_STORAGE_KEY = "majiledger_get_started_draft_v1";

const ROLES: ApplicantRole[] = ["Landlord", "Property manager", "Agency", "Caretaker", "Developer"];

const NEEDS_OPTIONS = [
  { id: "Prepaid water meters", title: "Prepaid water meters", subtitle: "No upfront cost" },
  { id: "Rent collection", title: "Rent collection", subtitle: "Invoices, receipts, statements" },
  { id: "Both", title: "Both", subtitle: "The full suite, free on meters" },
  { id: "Bulk SMS & airtime", title: "Bulk SMS & airtime", subtitle: "Notices and reminders" },
] as const;

interface GetStartedDraft {
  step: Step;
  role: ApplicantRole;
  fullName: string;
  countryIso: string;
  phone: string;
  email: string;
  landlordName: string;
  landlordCountryIso: string;
  landlordPhone: string;
  otpSentPhone: string;
  otpCode: string;
  otpInfo: string;
  verifiedToken: string;
  verifiedPhone: string;
  propertyName: string;
  countryName: string;
  county: string;
  subCounty: string;
  customSubCounty: string;
  area: string;
  latitude: number | null;
  longitude: number | null;
  googleMapsUrl: string;
  gpsStatus: string;
  unitCount: string;
  buildingType: string;
  waterBilling: string;
  waterSource: string;
  selectedNeeds: string[];
  bestTime: string;
  consent: boolean;
}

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
  const { login } = useAuth();

  const [isHydrated, setIsHydrated] = useState(false);
  const [hasSavedCountry, setHasSavedCountry] = useState(false);
  const userTouchedCountryRef = useRef(false);
  const gpsRequestSeqRef = useRef(0);

  const [step, setStep] = useState<Step>(1);
  const [errorMsg, setErrorMsg] = useState("");
  const [busy, setBusy] = useState(false);
  const [submitResult, setSubmitResult] = useState<{
    existingAccountLoggedIn?: boolean;
    isDuplicatePropertyFlagged?: boolean;
    duplicateWarning?: string;
    pendingOwnerApproval?: boolean;
    blankUnitsCreated?: number;
    unitsCappedAtFreeLimit?: boolean;
    salesLeadId?: string;
    session?: LoginResult;
  } | null>(null);

  // Step 1 — About you
  const [role, setRole] = useState<ApplicantRole>("Landlord");
  const [fullName, setFullName] = useState("");
  const [countryIso, setCountryIso] = useState("KE");
  const [phone, setPhone] = useState("");
  const [email, setEmail] = useState("");
  const [landlordName, setLandlordName] = useState("");
  const [landlordCountryIso, setLandlordCountryIso] = useState("KE");
  const [landlordPhone, setLandlordPhone] = useState("");

  // OTP state
  const [otpSentPhone, setOtpSentPhone] = useState("");
  const [otpCode, setOtpCode] = useState("");
  const [otpInfo, setOtpInfo] = useState("");
  const [verifiedToken, setVerifiedToken] = useState("");
  const [verifiedPhone, setVerifiedPhone] = useState("");

  // Step 2 — Your building & structured location
  const [propertyName, setPropertyName] = useState("");
  const [countryName, setCountryName] = useState("Kenya");
  const [county, setCounty] = useState("");
  const [subCounty, setSubCounty] = useState("");
  const [customSubCounty, setCustomSubCounty] = useState("");
  const [area, setArea] = useState("");
  const [latitude, setLatitude] = useState<number | null>(null);
  const [longitude, setLongitude] = useState<number | null>(null);
  const [googleMapsUrl, setGoogleMapsUrl] = useState("");
  const [gpsStatus, setGpsStatus] = useState("");
  const [gpsLocating, setGpsLocating] = useState(false);
  const [unitCount, setUnitCount] = useState("");
  const [buildingType, setBuildingType] = useState("Apartments");
  const [waterBilling, setWaterBilling] = useState("Manual meter readings");
  const [waterSource, setWaterSource] = useState("Borehole");

  // Step 3 — What you need
  const [selectedNeeds, setSelectedNeeds] = useState<string[]>(["Prepaid water meters"]);
  const [bestTime, setBestTime] = useState("Morning");
  const [consent, setConsent] = useState(false);

  // 1) Restore saved draft (step + all form fields) across page reloads
  useEffect(() => {
    let restoredDraft = false;
    try {
      const raw = localStorage.getItem(DRAFT_STORAGE_KEY);
      if (raw) {
        const d = JSON.parse(raw) as Partial<GetStartedDraft>;
        restoredDraft = true;
        if (d.step === 1 || d.step === 2 || d.step === 3 || d.step === 4) setStep(d.step);
        if (d.role && ROLES.includes(d.role)) setRole(d.role);
        if (typeof d.fullName === "string") setFullName(d.fullName);
        if (typeof d.countryIso === "string" && d.countryIso) {
          setCountryIso(d.countryIso);
          setHasSavedCountry(true);
        }
        if (typeof d.phone === "string") setPhone(d.phone);
        if (typeof d.email === "string") setEmail(d.email);
        if (typeof d.landlordName === "string") setLandlordName(d.landlordName);
        if (typeof d.landlordCountryIso === "string" && d.landlordCountryIso) {
          setLandlordCountryIso(d.landlordCountryIso);
        }
        if (typeof d.landlordPhone === "string") setLandlordPhone(d.landlordPhone);
        if (typeof d.otpSentPhone === "string") setOtpSentPhone(d.otpSentPhone);
        if (typeof d.otpCode === "string") setOtpCode(d.otpCode);
        if (typeof d.otpInfo === "string") setOtpInfo(d.otpInfo);
        if (typeof d.verifiedToken === "string") setVerifiedToken(d.verifiedToken);
        if (typeof d.verifiedPhone === "string") setVerifiedPhone(d.verifiedPhone);
        if (typeof d.propertyName === "string") setPropertyName(d.propertyName);
        if (typeof d.countryName === "string" && d.countryName) setCountryName(d.countryName);
        if (typeof d.county === "string") setCounty(d.county);
        if (typeof d.subCounty === "string") setSubCounty(d.subCounty);
        if (typeof d.customSubCounty === "string") setCustomSubCounty(d.customSubCounty);
        if (typeof d.area === "string") setArea(d.area);
        if (typeof d.latitude === "number" || d.latitude === null) setLatitude(d.latitude ?? null);
        if (typeof d.longitude === "number" || d.longitude === null) setLongitude(d.longitude ?? null);
        if (typeof d.googleMapsUrl === "string") setGoogleMapsUrl(d.googleMapsUrl);
        if (typeof d.gpsStatus === "string") setGpsStatus(d.gpsStatus);
        if (typeof d.unitCount === "string") setUnitCount(d.unitCount);
        if (typeof d.buildingType === "string" && d.buildingType) setBuildingType(d.buildingType);
        if (typeof d.waterBilling === "string" && d.waterBilling) setWaterBilling(d.waterBilling);
        if (typeof d.waterSource === "string" && d.waterSource) setWaterSource(d.waterSource);
        if (Array.isArray(d.selectedNeeds) && d.selectedNeeds.length > 0) setSelectedNeeds(d.selectedNeeds);
        if (typeof d.bestTime === "string" && d.bestTime) setBestTime(d.bestTime);
        if (typeof d.consent === "boolean") setConsent(d.consent);
      }
    } catch {
      // Ignore corrupt localStorage draft
    }

    if (!restoredDraft) {
      const needParam = searchParams.get("need");
      if (needParam === "sms") {
        setSelectedNeeds(["Bulk SMS & airtime"]);
      }
    }

    setIsHydrated(true);
  }, [searchParams]);

  // 2) Auto-detect user's country via browser timezone/locale + Vercel edge IP geo
  useEffect(() => {
    if (!isHydrated || hasSavedCountry) return;

    const browserIso = detectBrowserCountryIso();
    const browserCountry = findCountryByIso(browserIso);
    setCountryIso(browserCountry.iso);
    setLandlordCountryIso(browserCountry.iso);
    setCountryName(browserCountry.name);

    let active = true;
    fetch("/api/geo", { cache: "no-store" })
      .then((res) => (res.ok ? res.json() : null))
      .then((data: { country?: string | null } | null) => {
        if (!active || !data?.country || userTouchedCountryRef.current) return;
        const detected = findCountryByIso(data.country);
        setCountryIso(detected.iso);
        setLandlordCountryIso(detected.iso);
        setCountryName(detected.name);
      })
      .catch(() => {
        // Fallback already applied from browser timezone/locale
      });

    return () => {
      active = false;
    };
  }, [isHydrated, hasSavedCountry]);

  // 3) Persist draft whenever state updates (after initial hydration)
  useEffect(() => {
    if (!isHydrated) return;
    try {
      const draft: GetStartedDraft = {
        step,
        role,
        fullName,
        countryIso,
        phone,
        email,
        landlordName,
        landlordCountryIso,
        landlordPhone,
        otpSentPhone,
        otpCode,
        otpInfo,
        verifiedToken,
        verifiedPhone,
        propertyName,
        countryName,
        county,
        subCounty,
        customSubCounty,
        area,
        latitude,
        longitude,
        googleMapsUrl,
        gpsStatus,
        unitCount,
        buildingType,
        waterBilling,
        waterSource,
        selectedNeeds,
        bestTime,
        consent,
      };
      localStorage.setItem(DRAFT_STORAGE_KEY, JSON.stringify(draft));
    } catch {
      // Ignore storage quota errors
    }
  }, [
    isHydrated,
    step,
    role,
    fullName,
    countryIso,
    phone,
    email,
    landlordName,
    landlordCountryIso,
    landlordPhone,
    otpSentPhone,
    otpCode,
    otpInfo,
    verifiedToken,
    verifiedPhone,
    propertyName,
    countryName,
    county,
    subCounty,
    customSubCounty,
    area,
    latitude,
    longitude,
    googleMapsUrl,
    gpsStatus,
    unitCount,
    buildingType,
    waterBilling,
    waterSource,
    selectedNeeds,
    bestTime,
    consent,
  ]);

  const clearDraftAndReset = () => {
    gpsRequestSeqRef.current += 1;
    setGpsLocating(false);
    try {
      localStorage.removeItem(DRAFT_STORAGE_KEY);
    } catch {
      // Ignore
    }
    const detected = findCountryByIso(detectBrowserCountryIso());
    setStep(1);
    setErrorMsg("");
    setRole("Landlord");
    setFullName("");
    setCountryIso(detected.iso);
    setPhone("");
    setEmail("");
    setLandlordName("");
    setLandlordCountryIso(detected.iso);
    setLandlordPhone("");
    setOtpSentPhone("");
    setOtpCode("");
    setOtpInfo("");
    setVerifiedToken("");
    setVerifiedPhone("");
    setPropertyName("");
    setCountryName(detected.name);
    setCounty("");
    setSubCounty("");
    setCustomSubCounty("");
    setArea("");
    setLatitude(null);
    setLongitude(null);
    setGoogleMapsUrl("");
    setGpsStatus("");
    setUnitCount("");
    setBuildingType("Apartments");
    setWaterBilling("Manual meter readings");
    setWaterSource("Borehole");
    setSelectedNeeds(["Prepaid water meters"]);
    setBestTime("Morning");
    setConsent(false);
  };

  const fullPhone = buildFullPhoneNumber(countryIso, phone);
  const fullLandlordPhone = buildFullPhoneNumber(landlordCountryIso, landlordPhone);

  const progressPct = step === 1 ? "33%" : step === 2 ? "66%" : "100%";
  const stepRightLabel =
    step === 1 ? "About you" : step === 2 ? "Your building" : step === 3 ? "What you need" : "Account created";

  const isPhoneAlreadyVerified =
    Boolean(verifiedToken) && Boolean(fullPhone) && verifiedPhone === fullPhone;

  const isKenya = countryName.trim().toLowerCase() === "kenya";
  const subCountyOptions = isKenya ? getSubCountiesForCounty(county) : [];
  const effectiveSubCounty = subCounty === "Other" ? customSubCounty.trim() : subCounty.trim();

  const validateStep1Fields = (): string | null => {
    if (!fullName.trim()) return "Please enter your full name.";
    if (!fullPhone || fullPhone.replace(/\D/g, "").length < 8) {
      return "Please enter a valid WhatsApp phone number.";
    }
    if (!email.trim() || !email.includes("@")) return "Please enter a valid email address.";
    if (role === "Caretaker") {
      if (!landlordName.trim()) return "Please enter the landlord or manager's name.";
      if (!fullLandlordPhone || fullLandlordPhone.replace(/\D/g, "").length < 8) {
        return "Please enter a valid phone number for the landlord or manager.";
      }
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
        { phoneNumber: fullPhone }
      );
      setOtpSentPhone(fullPhone);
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

    if (otpSentPhone !== fullPhone) {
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
        { phoneNumber: fullPhone, code: otpCode.trim() }
      );
      if (res.verified && res.verificationToken) {
        setVerifiedToken(res.verificationToken);
        setVerifiedPhone(fullPhone);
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
    const seq = ++gpsRequestSeqRef.current;
    setGpsLocating(true);
    setGpsStatus("Requesting GPS coordinates...");

    navigator.geolocation.getCurrentPosition(
      (pos) => {
        if (gpsRequestSeqRef.current !== seq) return;
        const lat = Number(pos.coords.latitude.toFixed(6));
        const lng = Number(pos.coords.longitude.toFixed(6));
        setLatitude(lat);
        setLongitude(lng);
        setGpsLocating(false);
        setGpsStatus(`Pin dropped at ${lat}, ${lng}`);
      },
      (err) => {
        if (gpsRequestSeqRef.current !== seq) return;
        setGpsLocating(false);
        if (err.code === err.PERMISSION_DENIED) {
          setGpsStatus("Location permission denied — paste a Google Maps link instead.");
        } else if (err.code === err.TIMEOUT) {
          setGpsStatus("Location request timed out — try again or paste a Google Maps link.");
        } else {
          setGpsStatus("Could not determine location — paste a Google Maps link instead.");
        }
      },
      { enableHighAccuracy: true, timeout: 12000 }
    );
  };

  const handleCancelLocationPick = () => {
    gpsRequestSeqRef.current += 1;
    if (gpsLocating) {
      setGpsLocating(false);
      setGpsStatus("Location lookup cancelled.");
      return;
    }
    setLatitude(null);
    setLongitude(null);
    setGoogleMapsUrl("");
    setGpsStatus("");
  };

  const handleMapsUrlChange = (val: string) => {
    setGoogleMapsUrl(val);
    const parsed = parseGoogleMapsCoords(val);
    if (parsed) {
      gpsRequestSeqRef.current += 1;
      setGpsLocating(false);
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
    if (!county.trim()) {
      setErrorMsg(isKenya ? "Please select your county." : "Please enter your county, state, or district.");
      return;
    }
    if (!effectiveSubCounty) {
      setErrorMsg(isKenya ? "Please select or enter your sub-county." : "Please enter your sub-county or town.");
      return;
    }
    if (!area.trim()) {
      setErrorMsg("Please enter the estate, ward, or street.");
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

  const formattedLocation = [area.trim(), effectiveSubCounty, county.trim(), countryName.trim()]
    .filter(Boolean)
    .join(", ");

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
      const res = await api.post<{
        submissionId: string;
        existingAccountLoggedIn?: boolean;
        isDuplicatePropertyFlagged?: boolean;
        duplicateWarning?: string;
        pendingOwnerApproval?: boolean;
        blankUnitsCreated?: number;
        unitsCappedAtFreeLimit?: boolean;
        salesLeadId?: string;
        session?: LoginResult;
      }>("/api/v1/onboarding/submit", {
        role,
        fullName: fullName.trim(),
        phoneNumber: fullPhone,
        email: email.trim(),
        landlordName: role === "Caretaker" ? landlordName.trim() : null,
        landlordPhone: role === "Caretaker" ? fullLandlordPhone : null,
        verificationToken: verifiedToken,
        propertyName: propertyName.trim(),
        location: formattedLocation,
        country: countryName.trim(),
        county: county.trim(),
        subCounty: effectiveSubCounty,
        area: area.trim(),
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
        consentPolicyVersion: "2026-12-SpaceKC-v1",
        consentWording: "I agree to be contacted about MajiLedger and to the Space KC Privacy Policy (version 2026-12-SpaceKC-v1).",
        siteOriginUrl: typeof window !== "undefined" ? window.location.origin : null,
      });
      setSubmitResult(res);
      if (res.session) {
        const targetSuite = selectedNeeds.some((n) => n.toLowerCase().includes("meter")) && !selectedNeeds.includes("Rent collection")
          ? "water"
          : "property";
        login(res.session.user, res.session.token, targetSuite);
      }
      setStep(4);
    } catch (e: unknown) {
      const msg = e instanceof Error ? e.message : "Could not complete registration. Please check your entries.";
      if (msg.toLowerCase().includes("verification has expired") || msg.toLowerCase().includes("invalid")) {
        setVerifiedToken("");
        setVerifiedPhone("");
      }
      setErrorMsg(msg);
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

  const hasSavedWork =
    step > 1 || Boolean(fullName.trim() || phone.trim() || email.trim() || propertyName.trim());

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
              <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", gap: 10, fontSize: 12, fontWeight: 600, color: BRAND_TOKENS.mutedLight, marginBottom: 8 }}>
                <span>{step < 4 ? `Step ${step} of 3` : "Done"}</span>
                <div style={{ display: "flex", alignItems: "center", gap: 12 }}>
                  <span>{stepRightLabel}</span>
                  {hasSavedWork && step < 4 && (
                    <button
                      type="button"
                      onClick={clearDraftAndReset}
                      title="Clear saved draft and start over"
                      style={{
                        display: "inline-flex",
                        alignItems: "center",
                        gap: 4,
                        background: "transparent",
                        border: "none",
                        color: BRAND_TOKENS.mutedLight,
                        fontSize: 11,
                        fontWeight: 600,
                        cursor: "pointer",
                        padding: "2px 4px",
                        textDecoration: "underline",
                      }}
                    >
                      <RotateCcw size={11} />
                      Start over
                    </button>
                  )}
                </div>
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

                <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 220px), 1fr))", gap: 14 }}>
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
                  <PhoneCountryInput
                    id="gs-phone"
                    label="Phone (WhatsApp)"
                    countryIso={countryIso}
                    nationalNumber={phone}
                    autoDetectedHint
                    onCountryChange={(nextIso) => {
                      userTouchedCountryRef.current = true;
                      setCountryIso(nextIso);
                      setVerifiedToken("");
                      setVerifiedPhone("");
                    }}
                    onNumberChange={(nextVal) => {
                      userTouchedCountryRef.current = true;
                      setPhone(nextVal);
                      const nextFull = buildFullPhoneNumber(countryIso, nextVal);
                      if (verifiedPhone && nextFull !== verifiedPhone) {
                        setVerifiedToken("");
                      }
                    }}
                  />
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
                    <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 200px), 1fr))", gap: 12 }}>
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
                      <PhoneCountryInput
                        id="gs-landlord-phone"
                        label="Their phone"
                        countryIso={landlordCountryIso}
                        nationalNumber={landlordPhone}
                        onCountryChange={(nextIso) => setLandlordCountryIso(nextIso)}
                        onNumberChange={(nextVal) => setLandlordPhone(nextVal)}
                      />
                    </div>
                  </div>
                )}

                {otpSentPhone === fullPhone && fullPhone && !isPhoneAlreadyVerified && (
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
                    &check; Phone number verified ({fullPhone})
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
                        : otpSentPhone === fullPhone && fullPhone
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

                {/* Structured Location: Country -> County -> Sub-County -> Estate / Area */}
                <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 190px), 1fr))", gap: 14 }}>
                  <div>
                    <label htmlFor="gs-country" style={labelStyle}>Country</label>
                    <select
                      id="gs-country"
                      value={countryName}
                      onChange={(e) => {
                        setCountryName(e.target.value);
                        setCounty("");
                        setSubCounty("");
                        setCustomSubCounty("");
                      }}
                      style={inputStyle}
                    >
                      {COUNTRY_PHONE_OPTIONS.map((c) => (
                        <option key={c.iso} value={c.name}>
                          {c.flag} {c.name}
                        </option>
                      ))}
                    </select>
                  </div>

                  {isKenya ? (
                    <div>
                      <label htmlFor="gs-county" style={labelStyle}>County</label>
                      <select
                        id="gs-county"
                        value={county}
                        onChange={(e) => {
                          setCounty(e.target.value);
                          setSubCounty("");
                          setCustomSubCounty("");
                        }}
                        style={inputStyle}
                      >
                        <option value="">Select county...</option>
                        {KENYA_COUNTIES.map((c) => (
                          <option key={c.name} value={c.name}>
                            {c.name}
                          </option>
                        ))}
                      </select>
                    </div>
                  ) : (
                    <div>
                      <label htmlFor="gs-county" style={labelStyle}>Region / District / State</label>
                      <input
                        id="gs-county"
                        type="text"
                        value={county}
                        onChange={(e) => setCounty(e.target.value)}
                        placeholder="e.g. Kampala District"
                        style={inputStyle}
                      />
                    </div>
                  )}
                </div>

                <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 190px), 1fr))", gap: 14 }}>
                  {isKenya ? (
                    <div>
                      <label htmlFor="gs-subcounty" style={labelStyle}>Sub-County</label>
                      <select
                        id="gs-subcounty"
                        value={subCounty}
                        disabled={!county}
                        onChange={(e) => {
                          setSubCounty(e.target.value);
                          if (e.target.value !== "Other") setCustomSubCounty("");
                        }}
                        style={{
                          ...inputStyle,
                          opacity: county ? 1 : 0.65,
                          cursor: county ? "pointer" : "not-allowed",
                        }}
                      >
                        <option value="">{county ? "Select sub-county..." : "Choose county first"}</option>
                        {subCountyOptions.map((sc) => (
                          <option key={sc} value={sc}>
                            {sc}
                          </option>
                        ))}
                        {county && <option value="Other">Other (specify)</option>}
                      </select>
                    </div>
                  ) : (
                    <div>
                      <label htmlFor="gs-subcounty" style={labelStyle}>Sub-County / Town / City</label>
                      <input
                        id="gs-subcounty"
                        type="text"
                        value={subCounty}
                        onChange={(e) => setSubCounty(e.target.value)}
                        placeholder="e.g. Makindye"
                        style={inputStyle}
                      />
                    </div>
                  )}

                  <div>
                    <label htmlFor="gs-area" style={labelStyle}>Estate / Ward / Area</label>
                    <input
                      id="gs-area"
                      type="text"
                      value={area}
                      onChange={(e) => setArea(e.target.value)}
                      placeholder="e.g. Kilimani, Ruaka, Membley"
                      style={inputStyle}
                    />
                  </div>
                </div>

                {isKenya && subCounty === "Other" && (
                  <div>
                    <label htmlFor="gs-custom-subcounty" style={labelStyle}>Specify Sub-County / Town</label>
                    <input
                      id="gs-custom-subcounty"
                      type="text"
                      value={customSubCounty}
                      onChange={(e) => setCustomSubCounty(e.target.value)}
                      placeholder="Enter sub-county or town name"
                      style={inputStyle}
                    />
                  </div>
                )}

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
                      disabled={gpsLocating}
                      onClick={handleUseMyLocation}
                      style={{
                        display: "inline-flex",
                        alignItems: "center",
                        gap: 6,
                        background: BRAND_TOKENS.surfaceCard,
                        border: `1px solid ${BRAND_TOKENS.inputBorder}`,
                        color: BRAND_TOKENS.ink,
                        borderRadius: 10,
                        padding: "9px 14px",
                        fontSize: 13,
                        fontWeight: 600,
                        cursor: gpsLocating ? "wait" : "pointer",
                        opacity: gpsLocating ? 0.75 : 1,
                        minHeight: 44,
                      }}
                    >
                      <LocateFixed size={15} />
                      {gpsLocating ? "Picking location..." : "Pick my location"}
                    </button>

                    {(gpsLocating || (latitude !== null && longitude !== null)) && (
                      <button
                        type="button"
                        onClick={handleCancelLocationPick}
                        style={{
                          display: "inline-flex",
                          alignItems: "center",
                          gap: 5,
                          background: "var(--ml-danger-bg)",
                          border: "1px solid var(--ml-danger-border)",
                          color: "var(--ml-danger)",
                          borderRadius: 10,
                          padding: "9px 14px",
                          fontSize: 13,
                          fontWeight: 600,
                          cursor: "pointer",
                          minHeight: 44,
                        }}
                      >
                        <X size={14} />
                        {gpsLocating ? "Cancel" : "Clear location"}
                      </button>
                    )}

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
                            background: active ? BRAND_TOKENS.cream : BRAND_TOKENS.surfaceCard,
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
                  {submitResult?.existingAccountLoggedIn
                    ? `${propertyName} has been added to your existing MajiLedger account with ${submitResult.blankUnitsCreated ?? 0} blank units.`
                    : `Your free MajiLedger account is ready with ${submitResult?.blankUnitsCreated ?? 0} blank units. We've sent your login link by SMS and our team will contact you ${SITE_CONFIG.onboardingResponsePhrase}.`}
                </p>

                {submitResult?.pendingOwnerApproval && (
                  <div style={{ background: BRAND_TOKENS.cream, borderRadius: 12, padding: "12px 14px", fontSize: 13, lineHeight: 1.5, color: BRAND_TOKENS.ink }}>
                    <strong>Pending owner handover:</strong> We sent an SMS invitation to {landlordName} ({fullLandlordPhone}). You can already add unit labels and record manual water readings while waiting for ownership confirmation.
                  </div>
                )}

                {submitResult?.isDuplicatePropertyFlagged && submitResult.duplicateWarning && (
                  <div style={{ background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", borderRadius: 12, padding: "12px 14px", fontSize: 13, lineHeight: 1.5, color: "var(--ml-danger)" }}>
                    <strong>Verification note:</strong> {submitResult.duplicateWarning} SpaceKC support will help resolve this quickly.
                  </div>
                )}

                {submitResult?.unitsCappedAtFreeLimit && (
                  <div style={{ background: BRAND_TOKENS.pageTint, border: `1px solid ${BRAND_TOKENS.border}`, borderRadius: 12, padding: "12px 14px", fontSize: 13, lineHeight: 1.5, color: BRAND_TOKENS.mutedLight }}>
                    Free accounts allow up to 100 active units without prepaid meters. We created your first 100 units automatically.
                  </div>
                )}

                <div style={{ display: "flex", gap: 14, flexWrap: "wrap", alignItems: "center", marginTop: 8 }}>
                  <Link
                    href={submitResult?.session ? "/dashboard/setup" : "/login"}
                    onClick={() => {
                      try {
                        localStorage.removeItem(DRAFT_STORAGE_KEY);
                      } catch {
                        // Ignore
                      }
                    }}
                    style={{
                      background: BRAND_TOKENS.amber,
                      color: BRAND_TOKENS.onAmber,
                      fontWeight: 700,
                      fontSize: 14,
                      padding: "12px 22px",
                      borderRadius: 10,
                      textDecoration: "none",
                      minHeight: 44,
                      display: "inline-flex",
                      alignItems: "center",
                    }}
                  >
                    {submitResult?.session ? "Open Setup Checklist →" : "Sign in →"}
                  </Link>
                  <Link
                    href="/"
                    onClick={() => {
                      try {
                        localStorage.removeItem(DRAFT_STORAGE_KEY);
                      } catch {
                        // Ignore
                      }
                    }}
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
                  <button
                    type="button"
                    onClick={clearDraftAndReset}
                    style={{
                      background: "transparent",
                      border: "none",
                      color: BRAND_TOKENS.mutedLight,
                      fontWeight: 600,
                      fontSize: 13,
                      textDecoration: "underline",
                      cursor: "pointer",
                      minHeight: 44,
                    }}
                  >
                    Add another building
                  </button>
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
