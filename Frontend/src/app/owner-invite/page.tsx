"use client";

import { Suspense, useEffect, useState } from "react";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { Building2, CheckCircle2, AlertCircle, ShieldCheck, ArrowRight } from "lucide-react";
import MarketingHeader from "@/components/marketing/MarketingHeader";
import { BRAND_TOKENS } from "@/lib/marketing/siteConfig";
import { api } from "@/lib/api/client";
import { useAuth } from "@/contexts/AuthContext";
import type { LoginResult } from "@/types/domain";

interface OwnerInviteDetails {
  referralId: string;
  inviteToken: string;
  propertyId: string;
  propertyName: string;
  location?: string;
  unitCount: number;
  landlordName: string;
  maskedLandlordPhone: string;
  caretakerName: string;
  status: string;
  rewardAmountKes: number;
  createdAtUtc: string;
}

function OwnerInviteContent() {
  const searchParams = useSearchParams();
  const router = useRouter();
  const { login } = useAuth();
  const token = (searchParams.get("token") || "").trim();

  const [details, setDetails] = useState<OwnerInviteDetails | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [otpSentMsg, setOtpSentMsg] = useState("");
  const [otpCode, setOtpCode] = useState("");
  const [fullName, setFullName] = useState("");
  const [email, setEmail] = useState("");
  const [busy, setBusy] = useState(false);
  const [accepted, setAccepted] = useState(false);

  useEffect(() => {
    if (!token) {
      setError("Missing owner invitation token.");
      setLoading(false);
      return;
    }
    api.get<OwnerInviteDetails>(`/api/v1/onboarding/owner-invite/${encodeURIComponent(token)}`)
      .then((res) => {
        setDetails(res);
        setFullName(res.landlordName);
      })
      .catch((e: unknown) => {
        setError(e instanceof Error ? e.message : "Invitation link not found or expired.");
      })
      .finally(() => setLoading(false));
  }, [token]);

  const handleSendOtp = async () => {
    if (!token) return;
    setBusy(true);
    setError("");
    try {
      const res = await api.post<{ sent: boolean; message: string }>(
        `/api/v1/onboarding/owner-invite/${encodeURIComponent(token)}/send-otp`,
        {}
      );
      setOtpSentMsg(res.message);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to send SMS verification code.");
    } finally {
      setBusy(false);
    }
  };

  const handleAccept = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!token || otpCode.trim().length !== 6) {
      setError("Enter the 6-digit SMS verification code first.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      const res = await api.post<{
        accepted: boolean;
        propertyId: string;
        session?: LoginResult;
      }>(`/api/v1/onboarding/owner-invite/${encodeURIComponent(token)}/accept`, {
        token,
        otpCode: otpCode.trim(),
        fullName: fullName.trim() || null,
        email: email.trim() || null,
      });
      if (res.session) {
        login(res.session.user, res.session.token, "property");
      }
      setAccepted(true);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not verify code or complete handover.");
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
    minHeight: 44,
  };

  return (
    <div style={{ minHeight: "100vh", background: BRAND_TOKENS.pageTint, color: BRAND_TOKENS.ink }}>
      <MarketingHeader minimal />
      <main style={{ maxWidth: 640, margin: "0 auto", padding: "52px 24px 80px" }}>
        <div
          style={{
            background: BRAND_TOKENS.surfaceCard,
            border: `1px solid ${BRAND_TOKENS.border}`,
            borderRadius: 18,
            padding: "30px 28px",
            boxShadow: "0 10px 30px -12px rgba(11, 37, 69, 0.08)",
          }}
        >
          {loading ? (
            <div style={{ fontSize: 15, color: BRAND_TOKENS.mutedLight }}>Loading property handover details...</div>
          ) : accepted && details ? (
            <div style={{ display: "flex", flexDirection: "column", gap: 16 }}>
              <div style={{ width: 44, height: 44, borderRadius: "50%", background: BRAND_TOKENS.cream, color: BRAND_TOKENS.amberText, display: "inline-flex", alignItems: "center", justifyContent: "center" }}>
                <CheckCircle2 size={22} />
              </div>
              <h1 className="ml-serif" style={{ margin: 0, fontSize: 28, fontWeight: 700, color: BRAND_TOKENS.ink }}>
                Ownership confirmed for {details.propertyName}
              </h1>
              <p style={{ margin: 0, fontSize: 15, lineHeight: 1.6, color: BRAND_TOKENS.mutedLight }}>
                Your building is now under your MajiLedger account, and {details.caretakerName} retains their Caretaker permissions. Your Setup Checklist is ready.
              </p>
              <div style={{ display: "flex", gap: 12, flexWrap: "wrap", marginTop: 6 }}>
                <button
                  type="button"
                  onClick={() => router.push("/dashboard/landlord")}
                  style={{
                    background: BRAND_TOKENS.amber,
                    color: BRAND_TOKENS.onAmber,
                    border: "none",
                    borderRadius: 10,
                    padding: "12px 22px",
                    fontSize: 14,
                    fontWeight: 700,
                    cursor: "pointer",
                    display: "inline-flex",
                    alignItems: "center",
                    gap: 8,
                    minHeight: 44,
                  }}
                >
                  Open Landlord Dashboard <ArrowRight size={16} />
                </button>
                <Link
                  href="/dashboard/setup"
                  style={{
                    background: BRAND_TOKENS.navyCta,
                    color: "#FFFFFF",
                    borderRadius: 10,
                    padding: "12px 20px",
                    fontSize: 14,
                    fontWeight: 700,
                    textDecoration: "none",
                    display: "inline-flex",
                    alignItems: "center",
                    minHeight: 44,
                  }}
                >
                  Continue Setup Checklist
                </Link>
              </div>
            </div>
          ) : error && !details ? (
            <div style={{ display: "flex", alignItems: "center", gap: 10, color: "var(--ml-danger)", fontSize: 14 }}>
              <AlertCircle size={18} />
              <span>{error}</span>
            </div>
          ) : details ? (
            <form onSubmit={handleAccept} style={{ display: "flex", flexDirection: "column", gap: 18 }}>
              <div style={{ display: "inline-flex", alignItems: "center", gap: 8, fontSize: 12, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: BRAND_TOKENS.amberText }}>
                <Building2 size={15} /> Owner Handover Invitation
              </div>
              <h1 className="ml-serif" style={{ margin: 0, fontSize: 28, fontWeight: 700, lineHeight: 1.15, color: BRAND_TOKENS.ink }}>
                Take ownership of {details.propertyName}
              </h1>
              <p style={{ margin: 0, fontSize: 14, lineHeight: 1.6, color: BRAND_TOKENS.mutedLight }}>
                <strong>{details.caretakerName}</strong> set up <strong>{details.propertyName}</strong> ({details.unitCount} units{details.location ? `, ${details.location}` : ""}) for your approval. Verify your phone ({details.maskedLandlordPhone}) to take full ownership.
              </p>

              {error && (
                <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>
                  {error}
                </div>
              )}

              <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(220px, 1fr))", gap: 12 }}>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, marginBottom: 6 }}>Your Full Name</label>
                  <input type="text" value={fullName} onChange={(e) => setFullName(e.target.value)} style={inputStyle} />
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, marginBottom: 6 }}>Your Email (Optional)</label>
                  <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} placeholder="owner@example.com" style={inputStyle} />
                </div>
              </div>

              <div style={{ background: BRAND_TOKENS.cream, borderRadius: 12, padding: "14px 16px", display: "flex", flexDirection: "column", gap: 10 }}>
                <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10 }}>
                  <span style={{ fontSize: 13, fontWeight: 700, color: BRAND_TOKENS.ink }}>
                    <ShieldCheck size={14} style={{ verticalAlign: "middle", marginRight: 6 }} />
                    SMS Phone Verification ({details.maskedLandlordPhone})
                  </span>
                  <button
                    type="button"
                    disabled={busy}
                    onClick={handleSendOtp}
                    style={{
                      background: BRAND_TOKENS.navyCta,
                      color: "#FFFFFF",
                      border: "none",
                      borderRadius: 8,
                      padding: "8px 14px",
                      fontSize: 12,
                      fontWeight: 700,
                      cursor: "pointer",
                      minHeight: 38,
                    }}
                  >
                    {otpSentMsg ? "Resend SMS Code" : "Send Verification SMS"}
                  </button>
                </div>
                {otpSentMsg && <div style={{ fontSize: 12, fontWeight: 600, color: BRAND_TOKENS.successLight }}>{otpSentMsg}</div>}
                <input
                  type="text"
                  inputMode="numeric"
                  maxLength={6}
                  value={otpCode}
                  onChange={(e) => setOtpCode(e.target.value.replace(/\D/g, ""))}
                  placeholder="Enter 6-digit SMS code"
                  style={{ ...inputStyle, width: 200, textAlign: "center", letterSpacing: "0.2em", fontWeight: 700 }}
                />
              </div>

              <button
                type="submit"
                disabled={busy}
                style={{
                  background: BRAND_TOKENS.amber,
                  color: BRAND_TOKENS.onAmber,
                  border: "none",
                  borderRadius: 10,
                  padding: "12px 22px",
                  fontSize: 14,
                  fontWeight: 700,
                  cursor: busy ? "not-allowed" : "pointer",
                  minHeight: 46,
                }}
              >
                {busy ? "Verifying & transferring ownership..." : "Verify & Accept Ownership"}
              </button>
            </form>
          ) : null}
        </div>
      </main>
    </div>
  );
}

export default function OwnerInvitePage() {
  return (
    <Suspense fallback={<div style={{ padding: 40 }}>Loading invitation...</div>}>
      <OwnerInviteContent />
    </Suspense>
  );
}
