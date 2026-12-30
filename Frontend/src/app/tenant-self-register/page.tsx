"use client";

import { Suspense, useEffect, useState } from "react";
import { useSearchParams } from "next/navigation";
import { Building2, CheckCircle2, AlertCircle } from "lucide-react";
import MarketingHeader from "@/components/marketing/MarketingHeader";
import PhoneCountryInput from "@/components/ui/PhoneCountryInput";
import { BRAND_TOKENS } from "@/lib/marketing/siteConfig";
import { buildFullPhoneNumber, detectBrowserCountryIso } from "@/lib/geo/countries";
import { api } from "@/lib/api/client";

interface SelfRegDetails {
  inviteToken: string;
  propertyId: string;
  propertyName: string;
  location?: string;
  maskedTargetPhone: string;
  suggestedApartmentId?: string;
  status: string;
  units: { id: string; unitNumber: string; monthlyRent: number; isOccupied: boolean }[];
}

function SelfRegisterContent() {
  const searchParams = useSearchParams();
  const token = (searchParams.get("token") || "").trim();

  const [details, setDetails] = useState<SelfRegDetails | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [fullName, setFullName] = useState("");
  const [countryIso, setCountryIso] = useState("KE");
  const [phone, setPhone] = useState("");
  const [apartmentId, setApartmentId] = useState("");
  const [email, setEmail] = useState("");
  const [nationalId, setNationalId] = useState("");
  const [moveInDate, setMoveInDate] = useState("");
  const [notes, setNotes] = useState("");
  const [busy, setBusy] = useState(false);
  const [done, setDone] = useState(false);

  useEffect(() => {
    setCountryIso(detectBrowserCountryIso());
    if (!token) {
      setError("Missing tenant self-registration token.");
      setLoading(false);
      return;
    }
    api.get<SelfRegDetails>(`/api/v1/imports/tenant-self-register/${encodeURIComponent(token)}`)
      .then((res) => {
        setDetails(res);
        if (res.suggestedApartmentId) setApartmentId(res.suggestedApartmentId);
      })
      .catch((e: unknown) => {
        setError(e instanceof Error ? e.message : "Registration link not found or expired.");
      })
      .finally(() => setLoading(false));
  }, [token]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!fullName.trim()) {
      setError("Please enter your full name.");
      return;
    }
    const fullPhone = buildFullPhoneNumber(countryIso, phone);
    if (!fullPhone || fullPhone.replace(/\D/g, "").length < 8) {
      setError("Please enter a valid mobile number.");
      return;
    }

    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/imports/tenant-self-register/${encodeURIComponent(token)}`, {
        fullName: fullName.trim(),
        phoneNumber: fullPhone,
        apartmentId: apartmentId || null,
        email: email.trim() || null,
        nationalId: nationalId.trim() || null,
        moveInDate: moveInDate ? new Date(moveInDate).toISOString() : null,
        notes: notes.trim() || null,
      });
      setDone(true);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not submit registration.");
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
    minHeight: 44,
  };

  return (
    <div style={{ minHeight: "100vh", background: BRAND_TOKENS.pageTint, color: BRAND_TOKENS.ink }}>
      <MarketingHeader minimal />
      <main style={{ maxWidth: 620, margin: "0 auto", padding: "48px 24px 80px" }}>
        <div style={{ background: BRAND_TOKENS.surfaceCard, border: `1px solid ${BRAND_TOKENS.border}`, borderRadius: 18, padding: "28px 26px" }}>
          {loading ? (
            <div>Loading tenancy registration form...</div>
          ) : done && details ? (
            <div style={{ display: "flex", flexDirection: "column", gap: 14 }}>
              <CheckCircle2 size={34} color="#1F7A4D" />
              <h1 className="ml-serif" style={{ margin: 0, fontSize: 26, fontWeight: 700 }}>
                Details sent to your landlord
              </h1>
              <p style={{ margin: 0, fontSize: 14, lineHeight: 1.6, color: BRAND_TOKENS.mutedLight }}>
                Thank you, {fullName}. Your details for <strong>{details.propertyName}</strong> are waiting for manager approval. Once approved, we&apos;ll send your login link by SMS.
              </p>
            </div>
          ) : error && !details ? (
            <div style={{ display: "flex", alignItems: "center", gap: 8, color: "var(--ml-danger)" }}>
              <AlertCircle size={18} />
              <span>{error}</span>
            </div>
          ) : details ? (
            <form onSubmit={handleSubmit} style={{ display: "flex", flexDirection: "column", gap: 16 }}>
              <div style={{ fontSize: 12, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: BRAND_TOKENS.amberText, display: "inline-flex", alignItems: "center", gap: 6 }}>
                <Building2 size={14} /> Tenant Self-Registration
              </div>
              <h1 className="ml-serif" style={{ margin: 0, fontSize: 26, fontWeight: 700 }}>
                Register at {details.propertyName}
              </h1>
              {details.location && (
                <div style={{ fontSize: 13, color: BRAND_TOKENS.mutedLight }}>{details.location}</div>
              )}
              {error && (
                <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>
                  {error}
                </div>
              )}

              <div>
                <label style={{ display: "block", fontSize: 13, fontWeight: 600, marginBottom: 6 }}>Full Name *</label>
                <input type="text" required value={fullName} onChange={(e) => setFullName(e.target.value)} placeholder="e.g. Jane Wanjiku" style={inputStyle} />
              </div>

              <PhoneCountryInput
                id="sr-phone"
                label="Phone Number (for M-Pesa & SMS alerts) *"
                countryIso={countryIso}
                nationalNumber={phone}
                autoDetectedHint
                onCountryChange={setCountryIso}
                onNumberChange={setPhone}
              />

              <div>
                <label style={{ display: "block", fontSize: 13, fontWeight: 600, marginBottom: 6 }}>Your House / Unit</label>
                <select value={apartmentId} onChange={(e) => setApartmentId(e.target.value)} style={inputStyle}>
                  <option value="">Select unit (or let manager assign)...</option>
                  {details.units.map((u) => (
                    <option key={u.id} value={u.id}>
                      {u.unitNumber} {u.monthlyRent > 0 ? `(KES ${u.monthlyRent.toLocaleString()}/mo)` : ""} {u.isOccupied ? "• Occupied" : ""}
                    </option>
                  ))}
                </select>
              </div>

              <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(200px, 1fr))", gap: 12 }}>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, marginBottom: 6 }}>National ID / Passport</label>
                  <input type="text" value={nationalId} onChange={(e) => setNationalId(e.target.value)} style={inputStyle} />
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, marginBottom: 6 }}>Email (Optional)</label>
                  <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} style={inputStyle} />
                </div>
              </div>

              <div>
                <label style={{ display: "block", fontSize: 13, fontWeight: 600, marginBottom: 6 }}>Move-in Date</label>
                <input type="date" value={moveInDate} onChange={(e) => setMoveInDate(e.target.value)} style={inputStyle} />
              </div>

              <div>
                <label style={{ display: "block", fontSize: 13, fontWeight: 600, marginBottom: 6 }}>Notes for Landlord</label>
                <input type="text" value={notes} onChange={(e) => setNotes(e.target.value)} placeholder="Optional note..." style={inputStyle} />
              </div>

              <button
                type="submit"
                disabled={busy}
                style={{ background: BRAND_TOKENS.amber, color: BRAND_TOKENS.onAmber, border: "none", borderRadius: 10, padding: "12px 22px", fontSize: 14, fontWeight: 700, cursor: busy ? "not-allowed" : "pointer", minHeight: 46 }}
              >
                {busy ? "Submitting..." : "Submit for Landlord Approval"}
              </button>
            </form>
          ) : null}
        </div>
      </main>
    </div>
  );
}

export default function TenantSelfRegisterPage() {
  return (
    <Suspense fallback={<div style={{ padding: 40 }}>Loading...</div>}>
      <SelfRegisterContent />
    </Suspense>
  );
}
