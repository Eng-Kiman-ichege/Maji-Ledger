"use client";

import { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import PhoneCountryInput from "@/components/ui/PhoneCountryInput";
import { buildFullPhoneNumber } from "@/lib/geo/countries";
import {
  BadgeCheck,
  Building2,
  Camera,
  CheckCircle2,
  Clock,
  Flag,
  KeyRound,
  LogOut,
  MapPin,
  MessageSquare,
  Plus,
  RefreshCw,
  Search,
  ShieldCheck,
  Sparkles,
  UserPlus,
} from "lucide-react";

interface MooveinnListing {
  id: string;
  source: string | number;
  status: string | number;
  propertyId?: string;
  apartmentId?: string;
  standaloneListerId?: string;
  contactPhoneE164: string;
  contactName: string;
  title: string;
  description?: string;
  county: string;
  town: string;
  estateOrArea: string;
  unitNumberLabel?: string;
  bedrooms: number;
  monthlyRentKes: number;
  depositKes: number;
  waterBillingSummary: string;
  pinLatitude?: number;
  pinLongitude?: number;
  verificationLevel: number;
  verificationBadge: string;
  hasDatedVacancyPhotos: boolean;
  vacancyPhotoTakenAtUtc?: string;
  photos: string[];
  publishedAtUtc?: string;
  expiresAtUtc?: string;
  reportCount: number;
  linkedToMajiLedgerAccount: boolean;
}

interface ListerProfile {
  id: string;
  phoneE164: string;
  fullName: string;
  email?: string;
  linkedPersonId?: string;
  linkedAccountId?: string;
  hasLinkedMajiLedgerRecord: boolean;
  idCheckPassed: boolean;
  idNumberMasked?: string;
  verifiedLegalName?: string;
  pinLatitude?: number;
  pinLongitude?: number;
  firstListingApproved: boolean;
  isSuspendedForReview: boolean;
  suspensionReason?: string;
  reportCount: number;
}

interface StandaloneEnquiry {
  id: string;
  listingTitle: string;
  prospectName: string;
  prospectPhoneE164: string;
  preferredMoveInDateUtc?: string;
  message: string;
  status: string | number;
  createdAt: string;
}

interface StandaloneOverview {
  profile: ListerProfile;
  myListings: MooveinnListing[];
  enquiries: StandaloneEnquiry[];
  configuredExpiryDays: number;
}

const STANDALONE_TOKEN_KEY = "mooveinn_standalone_token";

async function mvRequest<T>(path: string, init?: RequestInit, standaloneToken?: string | null): Promise<T> {
  const headers: Record<string, string> = {
    "Content-Type": "application/json",
  };
  if (standaloneToken) {
    headers["X-Mooveinn-Token"] = standaloneToken;
  }
  const res = await fetch(path, { ...init, headers: { ...headers, ...(init?.headers as Record<string, string> | undefined) } });
  if (!res.ok) {
    const txt = await res.text().catch(() => "");
    let msg = txt || res.statusText;
    try {
      const parsed = JSON.parse(txt);
      msg = parsed.detail || parsed.message || parsed.title || msg;
    } catch { }
    throw new Error(msg);
  }
  return res.json() as Promise<T>;
}

const KENYA_COUNTIES = [
  "", "Nairobi", "Kiambu", "Nakuru", "Mombasa", "Kisumu", "Uasin Gishu", "Machakos", "Kajiado", "Kilifi", "Nyeri",
];

export default function MooveinnMarketplacePage() {
  const [listings, setListings] = useState<MooveinnListing[]>([]);
  const [loading, setLoading] = useState(true);
  const [search, setSearch] = useState("");
  const [county, setCounty] = useState("");
  const [minLevel, setMinLevel] = useState<number>(0);

  // Toast
  const [notice, setNotice] = useState<{ kind: "ok" | "err"; text: string } | null>(null);

  // Enquiry modal
  const [enquireListing, setEnquireListing] = useState<MooveinnListing | null>(null);
  const [prospectName, setProspectName] = useState("");
  const [prospectCountry, setProspectCountry] = useState("KE");
  const [prospectPhone, setProspectPhone] = useState("");
  const [moveInDate, setMoveInDate] = useState("");
  const [enquiryMsg, setEnquiryMsg] = useState("I would like to schedule a viewing for this unit.");
  const [busy, setBusy] = useState(false);

  // Report modal
  const [reportListing, setReportListing] = useState<MooveinnListing | null>(null);
  const [reportReason, setReportReason] = useState("Listing looks duplicate / unit already occupied");
  const [reportDetails, setReportDetails] = useState("");

  // Standalone Portal Drawer
  const [showListerPortal, setShowListerPortal] = useState(false);
  const [standaloneToken, setStandaloneToken] = useState<string | null>(null);
  const [portal, setPortal] = useState<StandaloneOverview | null>(null);
  const [authMode, setAuthMode] = useState<"login" | "register">("register");
  const [authCountry, setAuthCountry] = useState("KE");
  const [authPhone, setAuthPhone] = useState("");
  const [authName, setAuthName] = useState("");
  const [authEmail, setAuthEmail] = useState("");
  const [authPassword, setAuthPassword] = useState("");

  // Standalone ID + Pin verification
  const [idType, setIdType] = useState("NationalId");
  const [idNumber, setIdNumber] = useState("");
  const [declaredName, setDeclaredName] = useState("");
  const [pinLat, setPinLat] = useState("-1.286389");
  const [pinLng, setPinLng] = useState("36.817223");

  // Publish standalone listing form
  const [stTitle, setStTitle] = useState("");
  const [stCounty, setStCounty] = useState("Nairobi");
  const [stTown, setStTown] = useState("Ruaka");
  const [stEstate, setStEstate] = useState("");
  const [stUnit, setStUnit] = useState("");
  const [stBedrooms, setStBedrooms] = useState("1");
  const [stRent, setStRent] = useState("18000");
  const [stDeposit, setStDeposit] = useState("18000");
  const [stWater, setStWater] = useState("MajiLedger / Borehole metered");
  const [stDesc, setStDesc] = useState("");
  const [stPhotos, setStPhotos] = useState<string[]>([]);

  const loadMarketplace = useCallback(async () => {
    setLoading(true);
    try {
      const qs = new URLSearchParams();
      if (search.trim()) qs.set("search", search.trim());
      if (county) qs.set("county", county);
      if (minLevel > 0) qs.set("minVerificationLevel", String(minLevel));
      const res = await mvRequest<MooveinnListing[]>(`/api/v1/mooveinn/public/listings?${qs.toString()}`);
      setListings(res || []);
    } catch (e: unknown) {
      setNotice({ kind: "err", text: e instanceof Error ? e.message : "Failed to load listings." });
    } finally {
      setLoading(false);
    }
  }, [search, county, minLevel]);

  const loadStandalonePortal = useCallback(async (tok: string) => {
    try {
      const res = await mvRequest<StandaloneOverview>("/api/v1/mooveinn/standalone/me", { method: "GET" }, tok);
      setPortal(res);
      setDeclaredName((prev) => prev || res.profile.fullName);
      if (res.profile.pinLatitude && res.profile.pinLongitude) {
        setPinLat(String(res.profile.pinLatitude));
        setPinLng(String(res.profile.pinLongitude));
      }
    } catch {
      localStorage.removeItem(STANDALONE_TOKEN_KEY);
      setStandaloneToken(null);
      setPortal(null);
    }
  }, []);

  useEffect(() => {
    loadMarketplace();
  }, [loadMarketplace]);

  useEffect(() => {
    const saved = typeof window !== "undefined" ? localStorage.getItem(STANDALONE_TOKEN_KEY) : null;
    if (saved) {
      setStandaloneToken(saved);
      loadStandalonePortal(saved);
    }
  }, [loadStandalonePortal]);

  async function handleEnquirySubmit(e: React.FormEvent) {
    e.preventDefault();
    if (!enquireListing) return;
    setBusy(true);
    try {
      const fullPhone = buildFullPhoneNumber(prospectCountry, prospectPhone);
      await mvRequest("/api/v1/mooveinn/public/enquiries", {
        method: "POST",
        body: JSON.stringify({
          listingId: enquireListing.id,
          prospectName,
          prospectPhone: fullPhone,
          preferredMoveInDateUtc: moveInDate ? new Date(moveInDate).toISOString() : null,
          message: enquiryMsg,
        }),
      });
      setNotice({ kind: "ok", text: `Enquiry sent for ${enquireListing.title}. The property team will reach out cleanly.` });
      setEnquireListing(null);
      setProspectName("");
      setProspectPhone("");
    } catch (err: unknown) {
      setNotice({ kind: "err", text: err instanceof Error ? err.message : "Could not send enquiry." });
    } finally {
      setBusy(false);
    }
  }

  async function handleReportSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (!reportListing) return;
    setBusy(true);
    try {
      const updated = await mvRequest<MooveinnListing>(`/api/v1/mooveinn/listings/${reportListing.id}/report`, {
        method: "POST",
        body: JSON.stringify({ reason: reportReason, details: reportDetails }),
      });
      setNotice({
        kind: "ok",
        text: updated.reportCount >= 3
          ? "Report submitted — listing paused for compliance review."
          : "Thank you — your report has been logged for review.",
      });
      setReportListing(null);
      setReportDetails("");
      await loadMarketplace();
    } catch (err: unknown) {
      setNotice({ kind: "err", text: err instanceof Error ? err.message : "Report failed." });
    } finally {
      setBusy(false);
    }
  }

  async function handleStandaloneAuth(e: React.FormEvent) {
    e.preventDefault();
    setBusy(true);
    try {
      const fullPhone = buildFullPhoneNumber(authCountry, authPhone);
      const endpoint = authMode === "register" ? "/api/v1/mooveinn/standalone/register" : "/api/v1/mooveinn/standalone/login";
      const body = authMode === "register"
        ? { phoneNumber: fullPhone, fullName: authName, password: authPassword, email: authEmail || null }
        : { phoneNumber: fullPhone, password: authPassword };
      const res = await mvRequest<{ standaloneToken: string; profile: ListerProfile }>(endpoint, {
        method: "POST",
        body: JSON.stringify(body),
      });
      localStorage.setItem(STANDALONE_TOKEN_KEY, res.standaloneToken);
      setStandaloneToken(res.standaloneToken);
      await loadStandalonePortal(res.standaloneToken);
      setNotice({
        kind: "ok",
        text: res.profile.hasLinkedMajiLedgerRecord
          ? "Signed in to Mooveinn! Phone number linked to existing MajiLedger records."
          : "Signed in to Mooveinn standalone lister portal.",
      });
    } catch (err: unknown) {
      setNotice({ kind: "err", text: err instanceof Error ? err.message : "Authentication failed." });
    } finally {
      setBusy(false);
    }
  }

  async function handleVerifyIdPin(e: React.FormEvent) {
    e.preventDefault();
    if (!standaloneToken) return;
    setBusy(true);
    try {
      await mvRequest("/api/v1/mooveinn/standalone/verify-id-pin", {
        method: "POST",
        body: JSON.stringify({
          idType,
          idNumber,
          declaredFullName: declaredName || portal?.profile.fullName || "",
          pinLatitude: Number(pinLat),
          pinLongitude: Number(pinLng),
        }),
      }, standaloneToken);
      await loadStandalonePortal(standaloneToken);
      setNotice({ kind: "ok", text: "ID & GPS pin check verified! You can now publish listings." });
    } catch (err: unknown) {
      setNotice({ kind: "err", text: err instanceof Error ? err.message : "ID/pin verification failed." });
    } finally {
      setBusy(false);
    }
  }

  async function handlePublishStandalone(e: React.FormEvent) {
    e.preventDefault();
    if (!standaloneToken) return;
    setBusy(true);
    try {
      const created = await mvRequest<MooveinnListing>("/api/v1/mooveinn/standalone/listings", {
        method: "POST",
        body: JSON.stringify({
          title: stTitle,
          description: stDesc,
          county: stCounty,
          town: stTown,
          estateOrArea: stEstate || stTown,
          unitNumberLabel: stUnit || null,
          bedrooms: Number(stBedrooms) || 1,
          monthlyRentKes: Number(stRent) || 0,
          depositKes: Number(stDeposit) || 0,
          waterBillingSummary: stWater,
          pinLatitude: Number(pinLat),
          pinLongitude: Number(pinLng),
          photoDataUrls: stPhotos,
        }),
      }, standaloneToken);
      setNotice({
        kind: "ok",
        text: String(created.status) === "PendingReview" || created.status === 2
          ? "First listing submitted for SpaceKC compliance review. Subsequent verified listings go live immediately!"
          : `Listing published live for ${portal?.configuredExpiryDays ?? 30} days!`,
      });
      setStTitle("");
      setStDesc("");
      setStPhotos([]);
      await loadStandalonePortal(standaloneToken);
      await loadMarketplace();
    } catch (err: unknown) {
      setNotice({ kind: "err", text: err instanceof Error ? err.message : "Publish failed." });
    } finally {
      setBusy(false);
    }
  }

  async function handleRenewOrClose(id: string, closeTenantPlaced: boolean) {
    if (!standaloneToken) return;
    setBusy(true);
    try {
      await mvRequest(`/api/v1/mooveinn/listings/${id}/renew-or-close?closeTenantPlaced=${closeTenantPlaced}`, {
        method: "POST",
      }, standaloneToken);
      await loadStandalonePortal(standaloneToken);
      await loadMarketplace();
      setNotice({ kind: "ok", text: closeTenantPlaced ? "Listing closed (tenant placed)." : "Listing renewed for another 30 days!" });
    } catch (err: unknown) {
      setNotice({ kind: "err", text: err instanceof Error ? err.message : "Action failed." });
    } finally {
      setBusy(false);
    }
  }

  function handlePhotoUpload(files: FileList | null) {
    if (!files) return;
    Array.from(files).slice(0, 4).forEach((file) => {
      const reader = new FileReader();
      reader.onload = () => {
        if (typeof reader.result === "string") {
          setStPhotos((prev) => [...prev.slice(0, 3), reader.result as string]);
        }
      };
      reader.readAsDataURL(file);
    });
  }

  function useBrowserPin() {
    if (!navigator.geolocation) return;
    navigator.geolocation.getCurrentPosition(
      (pos) => {
        setPinLat(pos.coords.latitude.toFixed(6));
        setPinLng(pos.coords.longitude.toFixed(6));
      },
      () => setNotice({ kind: "err", text: "Location permission denied — enter coordinates manually." })
    );
  }

  return (
    <div style={{ minHeight: "100vh", background: "#F4F7FB", color: "#0B2545", fontFamily: "Inter, system-ui, sans-serif" }}>
      {/* Header */}
      <header style={{ background: "#0B2545", color: "#fff", borderBottom: "1px solid #12345C", padding: "14px 24px" }}>
        <div style={{ maxWidth: 1200, margin: "0 auto", display: "flex", alignItems: "center", justifyContent: "space-between", gap: 16, flexWrap: "wrap" }}>
          <div style={{ display: "flex", alignItems: "center", gap: 14 }}>
            <Link href="/" style={{ display: "inline-flex", alignItems: "center", gap: 10, color: "#fff", textDecoration: "none", fontWeight: 800, fontSize: 20 }}>
              <span style={{ width: 32, height: 32, borderRadius: "50%", background: "#F2A93B", color: "#0B2545", display: "inline-flex", alignItems: "center", justifyContent: "center", fontWeight: 900 }}>
                M
              </span>
              Mooveinn
            </Link>
            <span style={{ fontSize: 12, color: "#C9D6E5", background: "#12345C", padding: "4px 10px", borderRadius: 999 }}>
              Verified Vacancies by SpaceKC · Powered by MajiLedger
            </span>
          </div>

          <div style={{ display: "flex", alignItems: "center", gap: 10, flexWrap: "wrap" }}>
            <button
              type="button"
              onClick={() => setShowListerPortal(!showListerPortal)}
              style={{
                padding: "9px 15px",
                borderRadius: 10,
                border: "1.5px solid #6F8AA8",
                background: showListerPortal ? "#12345C" : "transparent",
                color: "#fff",
                fontWeight: 700,
                fontSize: 13,
                cursor: "pointer",
                display: "inline-flex",
                alignItems: "center",
                gap: 6,
              }}
            >
              <Plus size={14} /> {standaloneToken ? "My Standalone Listings" : "Post a Property (Standalone Login)"}
            </button>
            <Link
              href="/login"
              style={{ color: "#C9D6E5", fontSize: 13, fontWeight: 600, textDecoration: "none", padding: "6px 10px" }}
            >
              MajiLedger Sign In
            </Link>
            <Link
              href="/get-started"
              style={{ background: "#F2A93B", color: "#0B2545", padding: "9px 16px", borderRadius: 10, fontWeight: 700, fontSize: 13, textDecoration: "none" }}
            >
              Get MajiLedger Free
            </Link>
          </div>
        </div>
      </header>

      {/* Hero + Filter Bar */}
      <section style={{ background: "#0B2545", color: "#fff", padding: "44px 24px 52px" }}>
        <div style={{ maxWidth: 1200, margin: "0 auto" }}>
          <div style={{ fontSize: 12, fontWeight: 700, letterSpacing: "0.08em", textTransform: "uppercase", color: "#F2A93B", marginBottom: 10 }}>
            VERIFIED RENTAL HOMES IN KENYA
          </div>
          <h1 style={{ fontSize: "clamp(30px, 4vw, 48px)", fontWeight: 800, lineHeight: 1.08, margin: "0 0 12px" }}>
            Real vacancies. Verified buildings. Zero ghost listings.
          </h1>
          <p style={{ color: "#C9D6E5", maxWidth: 680, fontSize: 16, lineHeight: 1.5, marginBottom: 24 }}>
            Every MajiLedger-synced listing updates automatically when tenants move out or move in, with ownership badges and dated vacancy photos.
          </p>

          <div style={{ background: "#fff", color: "#0B2545", borderRadius: 16, padding: 14, display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(180px, 1fr))", gap: 10, boxShadow: "0 12px 30px rgba(7,26,51,0.28)" }}>
            <div style={{ display: "flex", alignItems: "center", gap: 8, padding: "8px 12px", borderRadius: 10, border: "1px solid #C9D6E5" }}>
              <Search size={16} color="#3D5573" />
              <input
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                placeholder="Estate, apartment, or town..."
                style={{ border: "none", outline: "none", width: "100%", fontSize: 14 }}
              />
            </div>
            <select value={county} onChange={(e) => setCounty(e.target.value)} style={{ padding: "10px 12px", borderRadius: 10, border: "1px solid #C9D6E5", fontSize: 14 }}>
              <option value="">All Counties</option>
              {KENYA_COUNTIES.filter(Boolean).map((c) => <option key={c} value={c}>{c}</option>)}
            </select>
            <select value={minLevel} onChange={(e) => setMinLevel(Number(e.target.value))} style={{ padding: "10px 12px", borderRadius: 10, border: "1px solid #C9D6E5", fontSize: 14 }}>
              <option value={0}>All Verification Badges</option>
              <option value={1}>Level 1+ (Phone / ID Checked)</option>
              <option value={2}>Level 2+ (Verified Building)</option>
              <option value={3}>Level 3 (Verified + Dated Photos)</option>
            </select>
            <button
              type="button"
              onClick={loadMarketplace}
              style={{ background: "#F2A93B", color: "#0B2545", border: "none", borderRadius: 10, fontWeight: 700, fontSize: 14, cursor: "pointer", padding: "10px 16px" }}
            >
              Search Homes
            </button>
          </div>
        </div>
      </section>

      <main style={{ maxWidth: 1200, margin: "0 auto", padding: "32px 24px 72px", display: "flex", flexDirection: "column", gap: 28 }}>
        {notice && (
          <div style={{ padding: "12px 16px", borderRadius: 12, background: notice.kind === "ok" ? "#E8F6EE" : "#FDEAEA", color: notice.kind === "ok" ? "#1F7A4D" : "#B42318", border: `1px solid ${notice.kind === "ok" ? "#B8E4CB" : "#F5C2C0"}`, fontWeight: 600, fontSize: 14, display: "flex", justifyContent: "space-between", alignItems: "center" }}>
            <span>{notice.text}</span>
            <button type="button" onClick={() => setNotice(null)} style={{ background: "none", border: "none", cursor: "pointer", fontWeight: 700 }}>✕</button>
          </div>
        )}

        {/* Standalone Mooveinn Lister Portal */}
        {showListerPortal && (
          <section style={{ background: "#fff", borderRadius: 18, border: "1px solid #E3EAF2", padding: 24, boxShadow: "0 6px 20px rgba(11,37,69,0.06)" }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 12, marginBottom: 18 }}>
              <div>
                <div style={{ fontSize: 12, fontWeight: 700, textTransform: "uppercase", color: "#9A5A0B", letterSpacing: "0.06em" }}>
                  STANDALONE MOOVEINN LISTER PORTAL
                </div>
                <h2 style={{ margin: "4px 0", fontSize: 22, fontWeight: 800 }}>
                  List vacancies directly on Mooveinn (separate login · phone-linked)
                </h2>
              </div>
              {standaloneToken && (
                <button
                  type="button"
                  onClick={() => {
                    localStorage.removeItem(STANDALONE_TOKEN_KEY);
                    setStandaloneToken(null);
                    setPortal(null);
                  }}
                  style={{ padding: "8px 14px", borderRadius: 10, border: "1px solid #C9D6E5", background: "#fff", fontWeight: 700, fontSize: 12, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 6 }}
                >
                  <LogOut size={14} /> Sign Out of Standalone Mooveinn
                </button>
              )}
            </div>

            {!standaloneToken || !portal ? (
              <form onSubmit={handleStandaloneAuth} style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(220px, 1fr))", gap: 12, background: "#F4F7FB", padding: 18, borderRadius: 14 }}>
                <div style={{ gridColumn: "1 / -1", display: "flex", gap: 8 }}>
                  <button type="button" onClick={() => setAuthMode("register")} style={{ padding: "7px 14px", borderRadius: 999, border: "none", fontWeight: 700, fontSize: 13, cursor: "pointer", background: authMode === "register" ? "#0B2545" : "#E3EAF2", color: authMode === "register" ? "#fff" : "#0B2545" }}>
                    Create Mooveinn Account
                  </button>
                  <button type="button" onClick={() => setAuthMode("login")} style={{ padding: "7px 14px", borderRadius: 999, border: "none", fontWeight: 700, fontSize: 13, cursor: "pointer", background: authMode === "login" ? "#0B2545" : "#E3EAF2", color: authMode === "login" ? "#fff" : "#0B2545" }}>
                    Standalone Sign In
                  </button>
                </div>

                <div>
                  <PhoneCountryInput
                    id="standalone-phone"
                    label="Phone Number (+254... links MajiLedger automatically)"
                    countryIso={authCountry}
                    nationalNumber={authPhone}
                    onCountryChange={setAuthCountry}
                    onNumberChange={setAuthPhone}
                  />
                </div>
                {authMode === "register" && (
                  <>
                    <div>
                      <label style={{ display: "block", fontSize: 12, fontWeight: 700, marginBottom: 4 }}>Full Name</label>
                      <input required value={authName} onChange={(e) => setAuthName(e.target.value)} placeholder="e.g. Jane Wanjiku" style={{ width: "100%", padding: "10px 12px", borderRadius: 10, border: "1px solid #C9D6E5" }} />
                    </div>
                    <div>
                      <label style={{ display: "block", fontSize: 12, fontWeight: 700, marginBottom: 4 }}>Email (optional)</label>
                      <input type="email" value={authEmail} onChange={(e) => setAuthEmail(e.target.value)} placeholder="jane@example.com" style={{ width: "100%", padding: "10px 12px", borderRadius: 10, border: "1px solid #C9D6E5" }} />
                    </div>
                  </>
                )}
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 700, marginBottom: 4 }}>Standalone Password (separate from MajiLedger)</label>
                  <input required type="password" value={authPassword} onChange={(e) => setAuthPassword(e.target.value)} placeholder="Min 6 characters" style={{ width: "100%", padding: "10px 12px", borderRadius: 10, border: "1px solid #C9D6E5" }} />
                </div>
                <div style={{ display: "flex", alignItems: "flex-end" }}>
                  <button type="submit" disabled={busy} style={{ width: "100%", padding: "11px 16px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", justifyContent: "center", gap: 6 }}>
                    <KeyRound size={15} /> {authMode === "register" ? "Sign Up for Mooveinn" : "Sign In"}
                  </button>
                </div>
              </form>
            ) : (
              <div style={{ display: "flex", flexDirection: "column", gap: 18 }}>
                {/* Profile status bar */}
                <div style={{ display: "flex", flexWrap: "wrap", gap: 10, alignItems: "center", padding: 14, borderRadius: 12, background: "#FDF0DA", border: "1px solid #F2A93B" }}>
                  <span style={{ fontWeight: 700 }}>{portal.profile.fullName} ({portal.profile.phoneE164})</span>
                  {portal.profile.hasLinkedMajiLedgerRecord ? (
                    <span style={{ fontSize: 12, fontWeight: 700, background: "#E8F6EE", color: "#1F7A4D", padding: "4px 10px", borderRadius: 999 }}>
                      Phone linked to MajiLedger records
                    </span>
                  ) : (
                    <Link href={`/get-started?phone=${encodeURIComponent(portal.profile.phoneE164)}`} style={{ fontSize: 12, fontWeight: 700, background: "#0B2545", color: "#fff", padding: "5px 12px", borderRadius: 999, textDecoration: "none" }}>
                      Switch to MajiLedger Free →
                    </Link>
                  )}
                  <span style={{ fontSize: 12, fontWeight: 700, background: portal.profile.idCheckPassed ? "#E8F6EE" : "#fff", color: portal.profile.idCheckPassed ? "#1F7A4D" : "#9A5A0B", padding: "4px 10px", borderRadius: 999 }}>
                    {portal.profile.idCheckPassed ? `ID & Pin Checked (${portal.profile.idNumberMasked})` : "Step 1: Complete ID & GPS Pin Check"}
                  </span>
                  <span style={{ fontSize: 12, fontWeight: 700, background: "#fff", color: "#3D5573", padding: "4px 10px", borderRadius: 999 }}>
                    {portal.profile.firstListingApproved ? "Verified Repeater (Instant Publish)" : "First listing requires compliance review"}
                  </span>
                </div>

                {/* Step 1: ID + Pin Verification */}
                <form onSubmit={handleVerifyIdPin} style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(170px, 1fr))", gap: 10, padding: 14, borderRadius: 12, background: "#F4F7FB", alignItems: "end" }}>
                  <div>
                    <label style={{ display: "block", fontSize: 12, fontWeight: 700, marginBottom: 4 }}>ID Type</label>
                    <select value={idType} onChange={(e) => setIdType(e.target.value)} style={{ width: "100%", padding: 9, borderRadius: 8, border: "1px solid #C9D6E5" }}>
                      <option value="NationalId">Kenya National ID</option>
                      <option value="Passport">Passport</option>
                    </select>
                  </div>
                  <div>
                    <label style={{ display: "block", fontSize: 12, fontWeight: 700, marginBottom: 4 }}>ID / Passport Number</label>
                    <input required value={idNumber} onChange={(e) => setIdNumber(e.target.value)} placeholder="e.g. 28491032" style={{ width: "100%", padding: 9, borderRadius: 8, border: "1px solid #C9D6E5" }} />
                  </div>
                  <div>
                    <label style={{ display: "block", fontSize: 12, fontWeight: 700, marginBottom: 4 }}>Legal Full Name</label>
                    <input required value={declaredName} onChange={(e) => setDeclaredName(e.target.value)} style={{ width: "100%", padding: 9, borderRadius: 8, border: "1px solid #C9D6E5" }} />
                  </div>
                  <div>
                    <label style={{ display: "block", fontSize: 12, fontWeight: 700, marginBottom: 4 }}>GPS Pin (Lat, Lng)</label>
                    <div style={{ display: "flex", gap: 4 }}>
                      <input value={pinLat} onChange={(e) => setPinLat(e.target.value)} style={{ width: "44%", padding: 9, borderRadius: 8, border: "1px solid #C9D6E5", fontSize: 12 }} />
                      <input value={pinLng} onChange={(e) => setPinLng(e.target.value)} style={{ width: "44%", padding: 9, borderRadius: 8, border: "1px solid #C9D6E5", fontSize: 12 }} />
                      <button type="button" onClick={useBrowserPin} title="Use my location" style={{ padding: "0 8px", borderRadius: 8, border: "1px solid #C9D6E5", background: "#fff", cursor: "pointer" }}><MapPin size={14} /></button>
                    </div>
                  </div>
                  <button type="submit" disabled={busy} style={{ padding: "10px 14px", borderRadius: 8, border: "none", background: "#0B2545", color: "#fff", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
                    <ShieldCheck size={14} style={{ display: "inline", marginRight: 5 }} /> Verify ID &amp; Pin
                  </button>
                </form>

                {/* Step 2: Publish Standalone Listing */}
                <form onSubmit={handlePublishStandalone} style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(180px, 1fr))", gap: 10, padding: 14, borderRadius: 12, border: "1px solid #E3EAF2" }}>
                  <div style={{ gridColumn: "1 / -1", fontWeight: 800, fontSize: 14 }}>Publish Standalone Vacancy ({portal.configuredExpiryDays}-day expiry)</div>
                  <input required placeholder="Listing title (e.g. Spacious 2BR in Ruaka)" value={stTitle} onChange={(e) => setStTitle(e.target.value)} style={{ padding: 9, borderRadius: 8, border: "1px solid #C9D6E5" }} />
                  <select value={stCounty} onChange={(e) => setStCounty(e.target.value)} style={{ padding: 9, borderRadius: 8, border: "1px solid #C9D6E5" }}>
                    {KENYA_COUNTIES.filter(Boolean).map((c) => <option key={c} value={c}>{c}</option>)}
                  </select>
                  <input required placeholder="Town / Sub-county" value={stTown} onChange={(e) => setStTown(e.target.value)} style={{ padding: 9, borderRadius: 8, border: "1px solid #C9D6E5" }} />
                  <input required placeholder="Estate / Road" value={stEstate} onChange={(e) => setStEstate(e.target.value)} style={{ padding: 9, borderRadius: 8, border: "1px solid #C9D6E5" }} />
                  <input placeholder="Unit label (optional)" value={stUnit} onChange={(e) => setStUnit(e.target.value)} style={{ padding: 9, borderRadius: 8, border: "1px solid #C9D6E5" }} />
                  <input type="number" min={0} placeholder="Bedrooms" value={stBedrooms} onChange={(e) => setStBedrooms(e.target.value)} style={{ padding: 9, borderRadius: 8, border: "1px solid #C9D6E5" }} />
                  <input type="number" min={0} placeholder="Monthly Rent KES" value={stRent} onChange={(e) => setStRent(e.target.value)} style={{ padding: 9, borderRadius: 8, border: "1px solid #C9D6E5" }} />
                  <input type="number" min={0} placeholder="Deposit KES" value={stDeposit} onChange={(e) => setStDeposit(e.target.value)} style={{ padding: 9, borderRadius: 8, border: "1px solid #C9D6E5" }} />
                  <input placeholder="Water billing" value={stWater} onChange={(e) => setStWater(e.target.value)} style={{ padding: 9, borderRadius: 8, border: "1px solid #C9D6E5" }} />
                  <label style={{ padding: "8px 12px", borderRadius: 8, border: "1px dashed #6F8AA8", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "flex", alignItems: "center", gap: 6 }}>
                    <Camera size={14} /> Dated Vacancy Photos ({stPhotos.length})
                    <input type="file" accept="image/*" multiple onChange={(e) => handlePhotoUpload(e.target.files)} style={{ display: "none" }} />
                  </label>
                  <input placeholder="Description / amenities" value={stDesc} onChange={(e) => setStDesc(e.target.value)} style={{ gridColumn: "1 / -1", padding: 9, borderRadius: 8, border: "1px solid #C9D6E5" }} />
                  <button type="submit" disabled={busy || !portal.profile.idCheckPassed} style={{ gridColumn: "1 / -1", padding: "11px 16px", borderRadius: 10, border: "none", background: portal.profile.idCheckPassed ? "#F2A93B" : "#C9D6E5", color: "#0B2545", fontWeight: 700, cursor: portal.profile.idCheckPassed ? "pointer" : "not-allowed" }}>
                    Submit Listing {!portal.profile.firstListingApproved ? "(Enters First-Listing Review)" : "(Goes Live Immediately)"}
                  </button>
                </form>

                {/* My Standalone Listings */}
                {portal.myListings.length > 0 && (
                  <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
                    <div style={{ fontWeight: 800, fontSize: 14 }}>Your Standalone &amp; Linked Listings ({portal.myListings.length})</div>
                    {portal.myListings.map((l) => (
                      <div key={l.id} style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10, padding: "10px 14px", borderRadius: 10, background: "#F4F7FB", border: "1px solid #E3EAF2" }}>
                        <div>
                          <div style={{ fontWeight: 700, fontSize: 14 }}>{l.title} · KES {l.monthlyRentKes.toLocaleString()}</div>
                          <div style={{ fontSize: 12, color: "#3D5573" }}>
                            Status: <strong>{l.status}</strong> · {l.verificationBadge}
                            {l.expiresAtUtc ? ` · Expires ${new Date(l.expiresAtUtc).toLocaleDateString()}` : ""}
                          </div>
                        </div>
                        <div style={{ display: "flex", gap: 8 }}>
                          <button type="button" onClick={() => handleRenewOrClose(l.id, false)} style={{ padding: "6px 10px", borderRadius: 8, border: "1px solid #C9D6E5", background: "#fff", fontWeight: 700, fontSize: 12, cursor: "pointer" }}>
                            <RefreshCw size={12} style={{ display: "inline", marginRight: 4 }} /> Renew +30d
                          </button>
                          <button type="button" onClick={() => handleRenewOrClose(l.id, true)} style={{ padding: "6px 10px", borderRadius: 8, border: "none", background: "#0B2545", color: "#fff", fontWeight: 700, fontSize: 12, cursor: "pointer" }}>
                            <CheckCircle2 size={12} style={{ display: "inline", marginRight: 4 }} /> Tenant Placed (Close)
                          </button>
                        </div>
                      </div>
                    ))}
                  </div>
                )}
              </div>
            )}
          </section>
        )}

        {/* Active Listings Marketplace Grid */}
        <section>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "baseline", marginBottom: 18 }}>
            <h2 style={{ fontSize: 24, fontWeight: 800, margin: 0 }}>
              Available Apartments &amp; Houses ({listings.length})
            </h2>
            <span style={{ fontSize: 13, color: "#3D5573" }}>Auto-closed immediately when a tenant moves in</span>
          </div>

          {loading ? (
            <div style={{ background: "#fff", borderRadius: 16, padding: 40, textAlign: "center", color: "#3D5573" }}>
              Loading verified Mooveinn vacancies...
            </div>
          ) : listings.length === 0 ? (
            <div style={{ background: "#fff", borderRadius: 18, border: "1px solid #E3EAF2", padding: 42, textAlign: "center" }}>
              <Building2 size={36} color="#9A5A0B" style={{ margin: "0 auto 10px" }} />
              <div style={{ fontWeight: 800, fontSize: 18, marginBottom: 6 }}>No matching active vacancies yet</div>
              <p style={{ color: "#3D5573", fontSize: 14, maxWidth: 460, margin: "0 auto 16px" }}>
                Landlords and caretakers on MajiLedger can publish vacant units in one click, or standalone listers can verify their ID and post right here.
              </p>
              <button
                type="button"
                onClick={() => setShowListerPortal(true)}
                style={{ background: "#F2A93B", color: "#0B2545", border: "none", borderRadius: 10, padding: "10px 18px", fontWeight: 700, cursor: "pointer" }}
              >
                Post First Vacancy on Mooveinn
              </button>
            </div>
          ) : (
            <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fill, minmax(320px, 1fr))", gap: 20 }}>
              {listings.map((item) => (
                <article key={item.id} style={{ background: "#fff", borderRadius: 18, border: "1px solid #E3EAF2", overflow: "hidden", display: "flex", flexDirection: "column", boxShadow: "0 4px 16px rgba(11,37,69,0.05)" }}>
                  <div style={{ height: 170, background: "#0B2545", position: "relative", display: "flex", alignItems: "center", justifyContent: "center" }}>
                    {item.photos?.[0] ? (
                      <img src={item.photos[0]} alt={item.title} style={{ width: "100%", height: "100%", objectFit: "cover" }} />
                    ) : (
                      <div style={{ textAlign: "center", color: "#C9D6E5" }}>
                        <Building2 size={32} style={{ margin: "0 auto 6px", color: "#F2A93B" }} />
                        <div style={{ fontSize: 12, fontWeight: 600 }}>{item.estateOrArea}, {item.county}</div>
                      </div>
                    )}
                    <div style={{ position: "absolute", top: 12, left: 12, display: "flex", gap: 6, flexWrap: "wrap" }}>
                      <span style={{
                        padding: "4px 10px",
                        borderRadius: 999,
                        fontSize: 11,
                        fontWeight: 700,
                        background: item.verificationLevel >= 3 ? "#F2A93B" : item.verificationLevel >= 2 ? "#E8F6EE" : "#FDF0DA",
                        color: item.verificationLevel >= 2 && item.verificationLevel < 3 ? "#1F7A4D" : "#0B2545",
                        display: "inline-flex",
                        alignItems: "center",
                        gap: 4,
                      }}>
                        <BadgeCheck size={12} /> {item.verificationBadge}
                      </span>
                    </div>
                  </div>

                  <div style={{ padding: 18, display: "flex", flexDirection: "column", gap: 10, flex: 1 }}>
                    <div style={{ display: "flex", justifyContent: "space-between", alignItems: "baseline", gap: 8 }}>
                      <h3 style={{ margin: 0, fontSize: 17, fontWeight: 800 }}>{item.title}</h3>
                      <span style={{ fontSize: 16, fontWeight: 800, color: "#9A5A0B", whiteSpace: "nowrap" }}>
                        KES {item.monthlyRentKes.toLocaleString()}/mo
                      </span>
                    </div>

                    <div style={{ fontSize: 13, color: "#3D5573", display: "flex", alignItems: "center", gap: 6 }}>
                      <MapPin size={14} color="#9A5A0B" /> {item.estateOrArea}, {item.town} · {item.county}
                    </div>

                    <div style={{ display: "flex", flexWrap: "wrap", gap: 6 }}>
                      <span style={{ fontSize: 12, padding: "3px 8px", borderRadius: 6, background: "#F4F7FB", fontWeight: 600 }}>
                        {item.bedrooms === 0 ? "Bedsitter / Studio" : `${item.bedrooms} Bedroom`}
                      </span>
                      <span style={{ fontSize: 12, padding: "3px 8px", borderRadius: 6, background: "#F4F7FB", fontWeight: 600 }}>
                        {item.waterBillingSummary}
                      </span>
                      {item.hasDatedVacancyPhotos && (
                        <span style={{ fontSize: 12, padding: "3px 8px", borderRadius: 6, background: "#E8F6EE", color: "#1F7A4D", fontWeight: 700, display: "inline-flex", alignItems: "center", gap: 4 }}>
                          <Camera size={11} /> Dated photos
                        </span>
                      )}
                    </div>

                    {item.description && (
                      <p style={{ margin: 0, fontSize: 13, color: "#3D5573", lineHeight: 1.45 }}>{item.description}</p>
                    )}

                    <div style={{ marginTop: "auto", paddingTop: 10, borderTop: "1px solid #E3EAF2", display: "flex", justifyContent: "space-between", alignItems: "center", gap: 8 }}>
                      <button
                        type="button"
                        onClick={() => setEnquireListing(item)}
                        style={{ flex: 1, padding: "9px 12px", borderRadius: 10, border: "none", background: "#0B2545", color: "#fff", fontWeight: 700, fontSize: 13, cursor: "pointer", display: "inline-flex", alignItems: "center", justifyContent: "center", gap: 6 }}
                      >
                        <MessageSquare size={14} /> Enquire Now
                      </button>
                      <button
                        type="button"
                        onClick={() => setReportListing(item)}
                        title="Report this listing"
                        style={{ padding: "9px 11px", borderRadius: 10, border: "1px solid #E3EAF2", background: "#fff", color: "#3D5573", fontWeight: 600, fontSize: 12, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 4 }}
                      >
                        <Flag size={13} /> Report
                      </button>
                    </div>
                  </div>
                </article>
              ))}
            </div>
          )}
        </section>

        {/* Bottom MajiLedger Invitation Band */}
        <section style={{ background: "#0B2545", color: "#fff", borderRadius: 20, padding: 28, display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 18 }}>
          <div>
            <div style={{ fontSize: 12, fontWeight: 700, color: "#F2A93B", textTransform: "uppercase", letterSpacing: "0.06em" }}>
              FOR LANDLORDS &amp; PROPERTY MANAGERS
            </div>
            <h3 style={{ margin: "6px 0", fontSize: 22, fontWeight: 800 }}>
              Want automatic rent receipts, prepaid water meters &amp; auto-synced Mooveinn listings?
            </h3>
            <p style={{ margin: 0, color: "#C9D6E5", fontSize: 14 }}>
              Sign up with the same phone number on MajiLedger Free — your listings and verification history follow you automatically.
            </p>
          </div>
          <Link href="/get-started" style={{ background: "#F2A93B", color: "#0B2545", padding: "12px 20px", borderRadius: 12, fontWeight: 700, fontSize: 14, textDecoration: "none", display: "inline-flex", alignItems: "center", gap: 6 }}>
            <UserPlus size={16} /> Get Started Free on MajiLedger
          </Link>
        </section>
      </main>

      {/* Enquiry Modal */}
      {enquireListing && (
        <div style={{ position: "fixed", inset: 0, background: "rgba(7,26,51,0.65)", display: "flex", alignItems: "center", justifyContent: "center", zIndex: 50, padding: 16 }}>
          <form onSubmit={handleEnquirySubmit} style={{ background: "#fff", borderRadius: 18, maxWidth: 460, width: "100%", padding: 24, display: "flex", flexDirection: "column", gap: 12 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <h3 style={{ margin: 0, fontSize: 18, fontWeight: 800 }}>Enquire: {enquireListing.title}</h3>
              <button type="button" onClick={() => setEnquireListing(null)} style={{ background: "none", border: "none", fontSize: 18, cursor: "pointer" }}>✕</button>
            </div>
            <p style={{ margin: 0, fontSize: 13, color: "#3D5573" }}>
              KES {enquireListing.monthlyRentKes.toLocaleString()}/month · {enquireListing.verificationBadge}
            </p>
            <input required placeholder="Your full name" value={prospectName} onChange={(e) => setProspectName(e.target.value)} style={{ padding: 10, borderRadius: 10, border: "1px solid #C9D6E5" }} />
            <PhoneCountryInput
              id="enq-phone"
              label="Your Phone Number (WhatsApp / SMS)"
              countryIso={prospectCountry}
              nationalNumber={prospectPhone}
              onCountryChange={setProspectCountry}
              onNumberChange={setProspectPhone}
            />
            <div>
              <label style={{ display: "block", fontSize: 12, fontWeight: 700, marginBottom: 4 }}>Preferred Move-in Date (optional)</label>
              <input type="date" value={moveInDate} onChange={(e) => setMoveInDate(e.target.value)} style={{ width: "100%", padding: 10, borderRadius: 10, border: "1px solid #C9D6E5" }} />
            </div>
            <textarea rows={3} value={enquiryMsg} onChange={(e) => setEnquiryMsg(e.target.value)} style={{ padding: 10, borderRadius: 10, border: "1px solid #C9D6E5" }} />
            <button type="submit" disabled={busy} style={{ padding: "11px 16px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, cursor: "pointer" }}>
              Send Viewing Enquiry
            </button>
          </form>
        </div>
      )}

      {/* Report Modal */}
      {reportListing && (
        <div style={{ position: "fixed", inset: 0, background: "rgba(7,26,51,0.65)", display: "flex", alignItems: "center", justifyContent: "center", zIndex: 50, padding: 16 }}>
          <form onSubmit={handleReportSubmit} style={{ background: "#fff", borderRadius: 18, maxWidth: 440, width: "100%", padding: 24, display: "flex", flexDirection: "column", gap: 12 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <h3 style={{ margin: 0, fontSize: 18, fontWeight: 800 }}>Report this listing</h3>
              <button type="button" onClick={() => setReportListing(null)} style={{ background: "none", border: "none", fontSize: 18, cursor: "pointer" }}>✕</button>
            </div>
            <p style={{ margin: 0, fontSize: 13, color: "#3D5573" }}>Help keep Mooveinn safe. Listings reaching report thresholds are suspended automatically.</p>
            <select value={reportReason} onChange={(e) => setReportReason(e.target.value)} style={{ padding: 10, borderRadius: 10, border: "1px solid #C9D6E5" }}>
              <option>Listing looks duplicate / unit already occupied</option>
              <option>Wrong rent price or misleading photos</option>
              <option>Suspicious agent / asked for viewing fee before visit</option>
              <option>Property location pin does not match description</option>
            </select>
            <textarea rows={3} placeholder="Additional details (optional)" value={reportDetails} onChange={(e) => setReportDetails(e.target.value)} style={{ padding: 10, borderRadius: 10, border: "1px solid #C9D6E5" }} />
            <button type="submit" disabled={busy} style={{ padding: "11px 16px", borderRadius: 10, border: "none", background: "#B42318", color: "#fff", fontWeight: 700, cursor: "pointer" }}>
              Submit Report
            </button>
          </form>
        </div>
      )}
    </div>
  );
}
