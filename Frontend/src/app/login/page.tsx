"use client";

import { useState, useEffect, Suspense } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import Link from "next/link";
import { api } from "@/lib/api/client";
import { useAuth } from "@/contexts/AuthContext";
import type { LoginResult } from "@/types/domain";
import type { PlatformSuite } from "@/contexts/AuthContext";
import {
  Building2,
  Droplets,
  Eye,
  EyeOff,
  AlertCircle,
  ArrowRight,
  ShieldCheck,
  CheckCircle2,
} from "lucide-react";
import ThemeSwitcher from "@/components/ui/ThemeSwitcher";

function LoginForm() {
  const router = useRouter();
  const searchParams = useSearchParams();
  const { login, user, isLoading, setActiveSuite } = useAuth();

  const initialSuiteParam = searchParams.get("suite");
  const [selectedSuite, setSelectedSuite] = useState<PlatformSuite>(
    initialSuiteParam === "water" ? "water" : "property"
  );
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    if (initialSuiteParam === "water" || initialSuiteParam === "property") {
      setSelectedSuite(initialSuiteParam);
    }
  }, [initialSuiteParam]);

  useEffect(() => {
    if (!isLoading && user) {
      if (user.role === "Owner") {
        router.replace(selectedSuite === "water" ? "/dashboard/landlord/water" : "/dashboard/landlord");
      } else if (user.role === "Tenant") {
        router.replace("/dashboard/tenant");
      } else {
        router.replace(selectedSuite === "water" ? "/dashboard/water" : "/dashboard");
      }
    }
  }, [user, isLoading, router, selectedSuite]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!email.trim() || !password) return;
    setSubmitting(true);
    setError("");
    try {
      const result = await api.post<LoginResult>("/api/v1/auth/login", { email: email.trim(), password });
      setActiveSuite(selectedSuite);
      login(result.user, result.token, selectedSuite);
      if (result.user.role === "Owner") {
        router.push(selectedSuite === "water" ? "/dashboard/landlord/water" : "/dashboard/landlord");
      } else if (result.user.role === "Tenant") {
        router.push("/dashboard/tenant");
      } else {
        router.push(selectedSuite === "water" ? "/dashboard/water" : "/dashboard");
      }
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Invalid email or password.");
    } finally {
      setSubmitting(false);
    }
  };

  const isProperty = selectedSuite === "property";
  const brandColor = isProperty ? "#F2A93B" : "#F2A93B";
  const brandDark = "#0B2545";
  const brandGrad = isProperty
    ? "linear-gradient(155deg, #071A33 0%, #0B2545 55%, #12345C 100%)"
    : "linear-gradient(155deg, #071A33 0%, #0B2545 50%, #12345C 100%)";
  const brandLight = "var(--ml-cream)";
  const brandLightBorder = "var(--ml-cream-border)";
  const brandTextAccent = "var(--ml-amber-text)";

  const features = isProperty
    ? ["Multi-property portfolio", "Tenant & lease management", "Rent invoicing & M-Pesa", "Maintenance tracking", "Role-based access control"]
    : ["IEC 62055-41 STS water tokens", "Instant M-Pesa vending 24/7", "No manual meter readings", "QR Scan-to-Pay", "Automatic monthly reconciliation"];

  return (
    <div className="login-container" style={{ display: "flex", minHeight: "100vh", width: "100%" }}>

      {/* ── LEFT PANEL (Brand / Features) ── */}
      <div style={{ flex: "0 0 44%", background: brandGrad, display: "flex", flexDirection: "column", justifyContent: "center", padding: "60px 52px", position: "relative", overflow: "hidden", color: "#fff" }}
        className="login-left-panel"
      >
        {/* Decorative circles */}
        <div style={{ position: "absolute", left: -80, top: -80, width: 300, height: 300, borderRadius: "50%", background: "rgba(242,169,59,0.08)", pointerEvents: "none" }} />
        <div style={{ position: "absolute", right: -60, bottom: -60, width: 240, height: 240, borderRadius: "50%", background: "rgba(255,255,255,0.05)", pointerEvents: "none" }} />

        <Link href="/" style={{ textDecoration: "none", display: "flex", alignItems: "center", gap: 12, marginBottom: 48, position: "relative" }}>
          <div style={{ width: 46, height: 46, borderRadius: "50%", background: "#F2A93B", color: "#0B2545", display: "flex", alignItems: "center", justifyContent: "center", boxShadow: "0 4px 14px rgba(242,169,59,0.3)" }}>
            {isProperty ? (
              <Building2 size={22} strokeWidth={2.2} />
            ) : (
              <svg width="22" height="22" viewBox="0 0 24 24" fill="none" aria-hidden="true">
                <path d="M12 2.5C12 2.5 6 10 6 14.5C6 17.8 8.7 20.5 12 20.5C15.3 20.5 18 17.8 18 14.5C18 10 12 2.5 12 2.5Z" fill="#0B2545" />
              </svg>
            )}
          </div>
          <div>
            <div className="ml-serif" style={{ fontSize: 22, fontWeight: 700, letterSpacing: "-0.02em", color: "#fff" }}>
              {isProperty ? <>Property<span style={{ color: "#F2A93B" }}>Ledger</span></> : <><span style={{ color: "#F2A93B" }}>Maji</span>Ledger</>}
            </div>
            <div style={{ fontSize: 10, color: "#9FB3C8", fontWeight: 700, letterSpacing: "0.1em", textTransform: "uppercase" }}>
              {isProperty ? "Property Management" : "Utility Management"}
            </div>
          </div>
        </Link>

        <div style={{ position: "relative" }}>
          <div style={{ fontSize: 12, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.1em", color: "#F2A93B", marginBottom: 12 }}>
            {isProperty ? "MajiLedger Property" : "MajiLedger Utilities"}
          </div>
          <h1 className="ml-serif" style={{ fontSize: "clamp(28px, 3vw, 40px)", fontWeight: 700, letterSpacing: "-0.025em", margin: "0 0 16px", lineHeight: 1.1 }}>
            {isProperty ? (
              <>Your Property<br />Command Centre</>
            ) : (
              <>Smart Utility<br />Management Hub</>
            )}
          </h1>
          <p style={{ fontSize: 15, color: "#C9D6E5", lineHeight: 1.6, margin: "0 0 36px", maxWidth: 360 }}>
            {isProperty
              ? "Manage your entire property portfolio — tenancies, rent, maintenance and financial reports in one place."
              : "Monitor prepaid water meters, vend STS tokens via M-Pesa, and track consumption telemetry in real time."}
          </p>

          <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
            {features.map(f => (
              <div key={f} style={{ display: "flex", alignItems: "center", gap: 10, fontSize: 14, color: "#C9D6E5" }}>
                <div style={{ width: 22, height: 22, borderRadius: 6, background: "rgba(242,169,59,0.16)", color: "#F2A93B", display: "flex", alignItems: "center", justifyContent: "center", flexShrink: 0 }}>
                  <CheckCircle2 size={13} />
                </div>
                {f}
              </div>
            ))}
          </div>

          {/* Quick credentials hint */}
          <div style={{ marginTop: 40, background: "rgba(7,26,51,0.55)", borderRadius: 12, padding: "16px 18px", border: "1px solid rgba(255,255,255,0.12)" }}>
            <div style={{ fontSize: 10, fontWeight: 800, color: "#F2A93B", textTransform: "uppercase", letterSpacing: "0.1em", marginBottom: 10 }}>
              <ShieldCheck size={11} style={{ verticalAlign: "middle", marginRight: 4 }} />
              Demo Access
            </div>
            {[
              { role: "Admin", email: "admin@majiledger.com", pw: "Admin@123456" },
            ].map(d => (
              <div key={d.role} style={{ display: "flex", justifyContent: "space-between", alignItems: "center", padding: "7px 0", borderBottom: "1px solid rgba(255,255,255,0.08)", fontSize: 12 }}>
                <span style={{ fontWeight: 700, color: "#C9D6E5", minWidth: 50 }}>{d.role}</span>
                <span style={{ color: "#9FB3C8", fontFamily: "monospace", fontSize: 11 }}>{d.email}</span>
                <span style={{ color: "#9FB3C8", fontFamily: "monospace", fontSize: 11 }}>{d.pw}</span>
              </div>
            ))}
          </div>
        </div>
      </div>

      {/* ── RIGHT PANEL (Form) ── */}
      <div className="login-right-panel" style={{ flex: 1, display: "flex", flexDirection: "column", justifyContent: "center", alignItems: "center", background: "var(--ml-surface-tint)", padding: "48px 32px", position: "relative", overflow: "hidden", transition: "background-color 0.2s ease" }}>
        {/* Top bar theme toggle & site link */}
        <div style={{ position: "absolute", top: 20, right: 24, left: 24, display: "flex", justifyContent: "space-between", alignItems: "center", zIndex: 10 }}>
          <Link href="/" style={{ fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", textDecoration: "none" }}>
            &larr; Back to MajiLedger
          </Link>
          <ThemeSwitcher variant="on-surface" />
        </div>

        {/* bg decoration */}
        <div style={{ position: "absolute", right: -80, top: -80, width: 300, height: 300, borderRadius: "50%", background: "radial-gradient(circle, #F2A93B, transparent)", opacity: 0.1, pointerEvents: "none" }} />
        <div style={{ position: "absolute", left: -60, bottom: -60, width: 240, height: 240, borderRadius: "50%", background: "radial-gradient(circle, #0B2545, transparent)", opacity: 0.06, pointerEvents: "none" }} />

        <div style={{ width: "100%", maxWidth: 420, position: "relative", marginTop: 28 }}>

          {/* Mobile-only Brand Header */}
          <div className="login-mobile-brand" style={{ alignItems: "center", justifyContent: "center", gap: 10, marginBottom: 20 }}>
            <div style={{ width: 40, height: 40, borderRadius: "50%", background: "#F2A93B", color: "#0B2545", display: "flex", alignItems: "center", justifyContent: "center", boxShadow: "0 4px 12px rgba(242,169,59,0.28)" }}>
              {isProperty ? <Building2 size={20} strokeWidth={2.2} /> : (
                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" aria-hidden="true">
                  <path d="M12 2.5C12 2.5 6 10 6 14.5C6 17.8 8.7 20.5 12 20.5C15.3 20.5 18 17.8 18 14.5C18 10 12 2.5 12 2.5Z" fill="#0B2545" />
                </svg>
              )}
            </div>
            <div>
              <div className="ml-serif" style={{ fontSize: 19, fontWeight: 700, color: "var(--ml-text-primary)", lineHeight: 1.1 }}>
                {isProperty ? <>Property<span style={{ color: "var(--ml-amber-text)" }}>Ledger</span></> : <><span style={{ color: "var(--ml-amber-text)" }}>Maji</span>Ledger</>}
              </div>
              <div style={{ fontSize: 9, color: "var(--ml-text-secondary)", fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em" }}>
                {isProperty ? "Property Management" : "Utility Management"}
              </div>
            </div>
          </div>

          {/* Suite switcher tabs */}
          <div style={{ background: "var(--ml-surface-soft)", borderRadius: 12, padding: 5, display: "flex", gap: 4, marginBottom: 28, border: "1px solid var(--ml-border)" }}>
            <button
              onClick={() => setSelectedSuite("property")}
              style={{ flex: 1, padding: "10px 0", borderRadius: 8, border: "none", cursor: "pointer", fontSize: 13, fontWeight: 700, transition: "all 0.2s",
                background: isProperty ? "var(--ml-navy-cta-bg)" : "transparent",
                color: isProperty ? "#fff" : "var(--ml-text-secondary)",
                boxShadow: isProperty ? "0 2px 10px rgba(11,37,69,0.22)" : "none" }}
            >
              <Building2 size={14} style={{ verticalAlign: "middle", marginRight: 6, color: isProperty ? "#F2A93B" : "var(--ml-text-secondary)" }} />PropertyLedger
            </button>
            <button
              onClick={() => setSelectedSuite("water")}
              style={{ flex: 1, padding: "10px 0", borderRadius: 8, border: "none", cursor: "pointer", fontSize: 13, fontWeight: 700, transition: "all 0.2s",
                background: !isProperty ? "var(--ml-navy-cta-bg)" : "transparent",
                color: !isProperty ? "#fff" : "var(--ml-text-secondary)",
                boxShadow: !isProperty ? "0 2px 10px rgba(11,37,69,0.22)" : "none" }}
            >
              <Droplets size={14} style={{ verticalAlign: "middle", marginRight: 6, color: !isProperty ? "#F2A93B" : "var(--ml-text-secondary)" }} />MajiLedger
            </button>
          </div>

          {/* Card */}
          <div className="login-card" style={{ background: "var(--ml-surface-card)", borderRadius: 20, padding: "36px 36px 32px", boxShadow: "var(--shadow-card)", border: "1px solid var(--ml-border)" }}>
            <div style={{ marginBottom: 28 }}>
              <h2 className="ml-serif" style={{ fontSize: 26, fontWeight: 700, color: "var(--ml-text-primary)", letterSpacing: "-0.02em", margin: "0 0 6px" }}>
                Sign In to {isProperty ? "PropertyLedger" : "MajiLedger"}
              </h2>
              <p style={{ fontSize: 13, color: "var(--ml-text-secondary)", margin: 0 }}>
                {isProperty ? "Manage your properties, tenants & rent collection" : "Utility Management — smart water meters, STS tokens & payouts"}
              </p>
            </div>

            {error && (
              <div style={{ display: "flex", alignItems: "center", gap: 8, padding: "11px 14px", background: "var(--ml-danger-bg)", color: "var(--ml-danger)", borderRadius: 10, marginBottom: 20, fontSize: 13, border: "1px solid var(--ml-danger-border)" }}>
                <AlertCircle size={16} style={{ flexShrink: 0 }} />
                {error}
              </div>
            )}

            <form onSubmit={handleSubmit} style={{ display: "flex", flexDirection: "column", gap: 18 }}>
              <div>
                <label htmlFor="login-email" style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-primary)", marginBottom: 6 }}>
                  Email Address
                </label>
                <input
                  id="login-email"
                  type="email"
                  required
                  autoComplete="email"
                  value={email}
                  onChange={e => setEmail(e.target.value)}
                  placeholder="you@example.com"
                  style={{ width: "100%", padding: "12px 14px", borderRadius: 10, border: "1px solid var(--ml-input-border)", fontSize: 14, color: "var(--ml-text-primary)", background: "var(--ml-input-bg)", boxSizing: "border-box", outline: "none", fontFamily: "inherit", transition: "border-color 0.15s" }}
                  onFocus={e => (e.target.style.borderColor = "#F2A93B")}
                  onBlur={e => (e.target.style.borderColor = "var(--ml-input-border)")}
                />
              </div>

              <div>
                <label htmlFor="login-password" style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-primary)", marginBottom: 6 }}>
                  Password
                </label>
                <div style={{ position: "relative" }}>
                  <input
                    id="login-password"
                    type={showPassword ? "text" : "password"}
                    required
                    autoComplete="current-password"
                    value={password}
                    onChange={e => setPassword(e.target.value)}
                    placeholder="••••••••••••"
                    style={{ width: "100%", padding: "12px 44px 12px 14px", borderRadius: 10, border: "1px solid var(--ml-input-border)", fontSize: 14, color: "var(--ml-text-primary)", background: "var(--ml-input-bg)", boxSizing: "border-box", outline: "none", fontFamily: "inherit", transition: "border-color 0.15s" }}
                    onFocus={e => (e.target.style.borderColor = "#F2A93B")}
                    onBlur={e => (e.target.style.borderColor = "var(--ml-input-border)")}
                  />
                  <button type="button" onClick={() => setShowPassword(!showPassword)} tabIndex={-1}
                    style={{ position: "absolute", right: 12, top: "50%", transform: "translateY(-50%)", background: "none", border: "none", cursor: "pointer", color: "var(--ml-text-dim)", padding: 4, display: "flex", alignItems: "center" }}>
                    {showPassword ? <EyeOff size={16} /> : <Eye size={16} />}
                  </button>
                </div>
              </div>

              <button
                type="submit"
                disabled={submitting}
                style={{ width: "100%", padding: "13px 18px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontSize: 14, fontWeight: 700, cursor: submitting ? "not-allowed" : "pointer", opacity: submitting ? 0.75 : 1, display: "flex", alignItems: "center", justifyContent: "center", gap: 8, boxShadow: "0 4px 14px rgba(242,169,59,0.28)", transition: "all 0.2s" }}
              >
                {submitting ? (
                  <>
                    <div style={{ width: 16, height: 16, borderRadius: "50%", border: "2px solid rgba(11,37,69,0.3)", borderTopColor: "#0B2545", animation: "spin 0.7s linear infinite" }} />
                    Authenticating…
                  </>
                ) : (
                  <>Sign In to {isProperty ? "PropertyLedger" : "MajiLedger"} <ArrowRight size={16} /></>
                )}
              </button>

              <style>{`@keyframes spin{to{transform:rotate(360deg)}}`}</style>
            </form>

            <div style={{ marginTop: 20, padding: "14px 16px", background: brandLight, borderRadius: 12, border: `1px solid ${brandLightBorder}` }}>
              <div style={{ fontSize: 11, fontWeight: 700, color: brandTextAccent, textTransform: "uppercase", letterSpacing: "0.08em", marginBottom: 8 }}>
                {isProperty ? "PropertyLedger" : "MajiLedger"} — Portal Access
              </div>
              <div style={{ display: "flex", flexDirection: "column", gap: 4 }}>
                {isProperty ? (
                  <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}><strong style={{ color: "var(--ml-text-primary)" }}>Admin/Manager:</strong> admin@majiledger.com · Admin@123456</div>
                ) : (
                  <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}><strong style={{ color: "var(--ml-text-primary)" }}>Utility Admin:</strong> admin@majiledger.com · Admin@123456</div>
                )}
                <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>
                  <strong style={{ color: "var(--ml-text-primary)" }}>Property Owners:</strong> Sign in with the email &amp; password provisioned in User Management to access your scoped Rentals &amp; Water Usage portal.
                </div>
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}

export default function LoginPage() {
  return (
    <Suspense fallback={
      <div style={{ minHeight: "100vh", display: "flex", alignItems: "center", justifyContent: "center", background: "var(--ml-surface-tint)" }}>
        <div style={{ display: "flex", flexDirection: "column", alignItems: "center", gap: 12 }}>
          <div style={{ width: 40, height: 40, borderRadius: "50%", border: "3px solid var(--ml-border)", borderTopColor: "#F2A93B", animation: "spin 0.8s linear infinite" }} />
          <p style={{ color: "var(--ml-text-primary)", fontWeight: 700 }}>Loading portal…</p>
          <style>{`@keyframes spin{to{transform:rotate(360deg)}}`}</style>
        </div>
      </div>
    }>
      <LoginForm />
    </Suspense>
  );
}
