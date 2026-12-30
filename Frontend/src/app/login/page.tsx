"use client";

import { useState, useEffect, Suspense } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import Link from "next/link";
import { api } from "@/lib/api/client";
import { useAuth } from "@/contexts/AuthContext";
import type { AuthProvidersDto, ExternalLoginResult, LoginResult } from "@/types/domain";
import type { PlatformSuite } from "@/contexts/AuthContext";
import PhoneCountryInput from "@/components/ui/PhoneCountryInput";
import { buildFullPhoneNumber, detectBrowserCountryIso } from "@/lib/geo/countries";
import {
  Building2,
  Droplets,
  Eye,
  EyeOff,
  AlertCircle,
  ArrowRight,
  CheckCircle2,
  Smartphone,
  Mail,
} from "lucide-react";
import ThemeSwitcher from "@/components/ui/ThemeSwitcher";

declare global {
  interface Window {
    google?: {
      accounts?: {
        id?: {
          initialize: (cfg: { client_id: string; callback: (resp: { credential: string }) => void }) => void;
          prompt: () => void;
          renderButton: (el: HTMLElement, opts: Record<string, unknown>) => void;
        };
      };
    };
    AppleID?: {
      auth?: {
        init: (cfg: { clientId: string; scope: string; redirectURI: string; usePopup: boolean }) => void;
        signIn: () => Promise<{ authorization?: { id_token?: string } }>;
      };
    };
  }
}

function resolvePostLoginPath(role: string, suite: PlatformSuite): string {
  if (role === "Owner") return suite === "water" ? "/dashboard/landlord/water" : "/dashboard/landlord";
  if (role === "Tenant") return "/dashboard/tenant";
  if (role === "SalesLead" || role === "SalesAgent" || role === "FieldAgent") return "/dashboard/sales";
  if (role === "Staff" || role === "Manager") return suite === "water" ? "/dashboard/water/readings" : "/dashboard/setup";
  return suite === "water" ? "/dashboard/water" : "/dashboard";
}

function LoginForm() {
  const router = useRouter();
  const searchParams = useSearchParams();
  const { login, user, isLoading, setActiveSuite } = useAuth();

  const initialSuiteParam = searchParams.get("suite");
  const [selectedSuite, setSelectedSuite] = useState<PlatformSuite>(
    initialSuiteParam === "water" ? "water" : "property"
  );
  const [authMode, setAuthMode] = useState<"phone" | "email">("phone");

  // Phone OTP state
  const [countryIso, setCountryIso] = useState("KE");
  const [phoneInput, setPhoneInput] = useState("");
  const [otpSentPhone, setOtpSentPhone] = useState("");
  const [otpCode, setOtpCode] = useState("");
  const [otpInfo, setOtpInfo] = useState("");

  // Email/password state
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);

  // External OAuth state
  const [providers, setProviders] = useState<AuthProvidersDto | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    if (initialSuiteParam === "water" || initialSuiteParam === "property") {
      setSelectedSuite(initialSuiteParam);
    }
  }, [initialSuiteParam]);

  useEffect(() => {
    setCountryIso(detectBrowserCountryIso());
    fetch("/api/geo")
      .then((r) => (r.ok ? r.json() : null))
      .then((d: { countryIso?: string } | null) => {
        if (d?.countryIso) setCountryIso(d.countryIso);
      })
      .catch(() => {});

    api.get<AuthProvidersDto>("/api/v1/auth/providers")
      .then(setProviders)
      .catch(() => {});
  }, []);

  useEffect(() => {
    if (!isLoading && user) {
      router.replace(resolvePostLoginPath(user.role, selectedSuite));
    }
  }, [user, isLoading, router, selectedSuite]);

  const completeSession = (result: LoginResult) => {
    setActiveSuite(selectedSuite);
    login(result.user, result.token, selectedSuite);
    router.push(resolvePostLoginPath(result.user.role, selectedSuite));
  };

  const fullPhone = buildFullPhoneNumber(countryIso, phoneInput);

  const handleSendLoginOtp = async () => {
    if (!fullPhone || fullPhone.replace(/\D/g, "").length < 8) {
      setError("Enter a valid phone number.");
      return;
    }
    setSubmitting(true);
    setError("");
    try {
      const res = await api.post<{ sent: boolean; message: string }>("/api/v1/auth/send-login-otp", {
        phoneNumber: fullPhone,
      });
      setOtpSentPhone(fullPhone);
      setOtpInfo(res.message);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Could not send SMS verification code.");
    } finally {
      setSubmitting(false);
    }
  };

  const handlePhoneOtpSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (otpSentPhone !== fullPhone) {
      await handleSendLoginOtp();
      return;
    }
    if (otpCode.trim().length !== 6) {
      setError("Enter the 6-digit SMS code sent to your phone.");
      return;
    }
    setSubmitting(true);
    setError("");
    try {
      const result = await api.post<LoginResult>("/api/v1/auth/verify-login-otp", {
        phoneNumber: fullPhone,
        code: otpCode.trim(),
      });
      completeSession(result);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Incorrect or expired SMS verification code.");
    } finally {
      setSubmitting(false);
    }
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!email.trim() || !password) return;
    setSubmitting(true);
    setError("");
    try {
      const result = await api.post<LoginResult>("/api/v1/auth/login", { email: email.trim(), password });
      completeSession(result);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Invalid email or password.");
    } finally {
      setSubmitting(false);
    }
  };

  const handleExternalToken = async (provider: "Google" | "Apple", idToken: string) => {
    setSubmitting(true);
    setError("");
    try {
      const res = await api.post<ExternalLoginResult>("/api/v1/auth/external-login", { provider, idToken });
      if (res.authenticated && res.session) {
        completeSession(res.session);
        return;
      }
      if (res.needsOnboarding) {
        const q = new URLSearchParams();
        if (res.suggestedEmail) q.set("email", res.suggestedEmail);
        if (res.suggestedFullName) q.set("name", res.suggestedFullName);
        router.push(`/get-started?${q.toString()}`);
        return;
      }
      setError(res.message);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : `${provider} sign-in failed.`);
    } finally {
      setSubmitting(false);
    }
  };

  const triggerGoogleLogin = () => {
    setError("");
    if (!providers?.googleEnabled || !providers.googleClientId) {
      setError("Google Sign-In is awaiting OAuth:Google:ClientId configuration on the server. Use Phone SMS OTP or Email sign-in right now.");
      return;
    }
    const gId = window.google?.accounts?.id;
    if (gId) {
      gId.initialize({
        client_id: providers.googleClientId,
        callback: (resp) => {
          if (resp?.credential) void handleExternalToken("Google", resp.credential);
        },
      });
      gId.prompt();
      return;
    }
    const script = document.createElement("script");
    script.src = "https://accounts.google.com/gsi/client";
    script.async = true;
    script.onload = () => {
      const loadedGId = window.google?.accounts?.id;
      if (loadedGId && providers.googleClientId) {
        loadedGId.initialize({
          client_id: providers.googleClientId,
          callback: (resp) => {
            if (resp?.credential) void handleExternalToken("Google", resp.credential);
          },
        });
        loadedGId.prompt();
      }
    };
    document.head.appendChild(script);
  };

  const triggerAppleLogin = async () => {
    setError("");
    if (!providers?.appleEnabled || !providers.appleClientId) {
      setError("Apple Sign-In is awaiting OAuth:Apple:ClientId configuration on the server. Use Phone SMS OTP or Email sign-in right now.");
      return;
    }
    try {
      if (window.AppleID?.auth) {
        window.AppleID.auth.init({
          clientId: providers.appleClientId,
          scope: "name email",
          redirectURI: window.location.origin + "/login",
          usePopup: true,
        });
        const resp = await window.AppleID.auth.signIn();
        if (resp?.authorization?.id_token) {
          await handleExternalToken("Apple", resp.authorization.id_token);
        }
      } else {
        setError("Apple Identity script did not load in this browser. Use Phone SMS OTP or Email sign-in.");
      }
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Apple sign-in was cancelled or failed.");
    }
  };

  const isProperty = selectedSuite === "property";
  const brandGrad = isProperty
    ? "linear-gradient(155deg, #071A33 0%, #0B2545 55%, #12345C 100%)"
    : "linear-gradient(155deg, #071A33 0%, #0B2545 50%, #12345C 100%)";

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

            {/* Auth Method Toggle (Phone SMS OTP vs Email & Password) */}
            <div style={{ display: "flex", gap: 6, marginBottom: 20, background: "var(--ml-surface-soft)", padding: 4, borderRadius: 10, border: "1px solid var(--ml-border)" }}>
              <button
                type="button"
                onClick={() => { setAuthMode("phone"); setError(""); }}
                style={{
                  flex: 1,
                  padding: "9px 10px",
                  borderRadius: 8,
                  border: "none",
                  cursor: "pointer",
                  fontSize: 12,
                  fontWeight: 700,
                  background: authMode === "phone" ? "var(--ml-surface-card)" : "transparent",
                  color: authMode === "phone" ? "var(--ml-text-primary)" : "var(--ml-text-secondary)",
                  boxShadow: authMode === "phone" ? "0 1px 4px rgba(11,37,69,0.08)" : "none",
                  display: "inline-flex",
                  alignItems: "center",
                  justifyContent: "center",
                  gap: 6,
                }}
              >
                <Smartphone size={14} /> Phone SMS Code
              </button>
              <button
                type="button"
                onClick={() => { setAuthMode("email"); setError(""); }}
                style={{
                  flex: 1,
                  padding: "9px 10px",
                  borderRadius: 8,
                  border: "none",
                  cursor: "pointer",
                  fontSize: 12,
                  fontWeight: 700,
                  background: authMode === "email" ? "var(--ml-surface-card)" : "transparent",
                  color: authMode === "email" ? "var(--ml-text-primary)" : "var(--ml-text-secondary)",
                  boxShadow: authMode === "email" ? "0 1px 4px rgba(11,37,69,0.08)" : "none",
                  display: "inline-flex",
                  alignItems: "center",
                  justifyContent: "center",
                  gap: 6,
                }}
              >
                <Mail size={14} /> Email & Password
              </button>
            </div>

            {authMode === "phone" ? (
              <form onSubmit={handlePhoneOtpSubmit} style={{ display: "flex", flexDirection: "column", gap: 16 }}>
                <PhoneCountryInput
                  id="login-phone"
                  label="Phone Number"
                  countryIso={countryIso}
                  nationalNumber={phoneInput}
                  autoDetectedHint
                  onCountryChange={(iso) => { setCountryIso(iso); setOtpSentPhone(""); setOtpCode(""); }}
                  onNumberChange={(val) => { setPhoneInput(val); }}
                />

                {otpSentPhone === fullPhone && fullPhone && (
                  <div style={{ background: "var(--ml-surface-soft)", border: "1px solid var(--ml-border)", borderRadius: 12, padding: "12px 14px", display: "flex", flexDirection: "column", gap: 8 }}>
                    <div style={{ fontSize: 12, fontWeight: 600, color: "var(--ml-text-primary)" }}>
                      {otpInfo || "Enter the 6-digit SMS code sent to your phone"}
                    </div>
                    <div style={{ display: "flex", gap: 10, alignItems: "center" }}>
                      <input
                        type="text"
                        inputMode="numeric"
                        maxLength={6}
                        value={otpCode}
                        onChange={(e) => setOtpCode(e.target.value.replace(/\D/g, ""))}
                        placeholder="6-digit code"
                        style={{ flex: 1, padding: "10px 12px", borderRadius: 10, border: "1px solid var(--ml-input-border)", fontSize: 16, fontWeight: 700, letterSpacing: "0.22em", textAlign: "center", color: "var(--ml-text-primary)", background: "var(--ml-input-bg)" }}
                      />
                      <button
                        type="button"
                        disabled={submitting}
                        onClick={handleSendLoginOtp}
                        style={{ background: "none", border: "none", color: "var(--ml-amber-text)", fontSize: 12, fontWeight: 700, cursor: "pointer", textDecoration: "underline" }}
                      >
                        Resend
                      </button>
                    </div>
                  </div>
                )}

                <button
                  type="submit"
                  disabled={submitting}
                  style={{ width: "100%", padding: "13px 18px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontSize: 14, fontWeight: 700, cursor: submitting ? "not-allowed" : "pointer", opacity: submitting ? 0.75 : 1, display: "flex", alignItems: "center", justifyContent: "center", gap: 8, boxShadow: "0 4px 14px rgba(242,169,59,0.28)" }}
                >
                  {submitting
                    ? "Please wait…"
                    : otpSentPhone === fullPhone && fullPhone
                      ? <>Verify &amp; Sign In <ArrowRight size={16} /></>
                      : <>Send SMS Sign-In Code <ArrowRight size={16} /></>}
                </button>
              </form>
            ) : (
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
            )}

            {/* Social OAuth options */}
            <div style={{ marginTop: 18, paddingTop: 16, borderTop: "1px solid var(--ml-border)" }}>
              <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase", letterSpacing: "0.08em", textAlign: "center", marginBottom: 10 }}>
                Or continue with
              </div>
              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
                <button
                  type="button"
                  onClick={triggerGoogleLogin}
                  disabled={submitting}
                  style={{
                    padding: "10px 12px",
                    borderRadius: 10,
                    border: "1px solid var(--ml-input-border)",
                    background: "var(--ml-surface-soft)",
                    color: "var(--ml-text-primary)",
                    fontSize: 13,
                    fontWeight: 600,
                    cursor: "pointer",
                    display: "inline-flex",
                    alignItems: "center",
                    justifyContent: "center",
                    gap: 8,
                    minHeight: 42,
                  }}
                >
                  <svg width="16" height="16" viewBox="0 0 24 24" aria-hidden="true">
                    <path fill="#4285F4" d="M23.52 12.27c0-.85-.08-1.68-.22-2.47H12v4.67h6.46a5.52 5.52 0 0 1-2.4 3.62v3.01h3.88c2.27-2.09 3.58-5.17 3.58-8.83z" />
                    <path fill="#34A853" d="M12 24c3.24 0 5.95-1.07 7.93-2.9l-3.88-3.01c-1.08.72-2.45 1.15-4.05 1.15-3.12 0-5.77-2.11-6.72-4.96H1.28v3.1A12 12 0 0 0 12 24z" />
                    <path fill="#FBBC05" d="M5.28 14.28A7.2 7.2 0 0 1 4.9 12c0-.79.14-1.56.38-2.28v-3.1H1.28A12 12 0 0 0 0 12c0 1.94.46 3.77 1.28 5.38l4-3.1z" />
                    <path fill="#EA4335" d="M12 4.75c1.76 0 3.34.61 4.58 1.8l3.44-3.44C17.95 1.19 15.24 0 12 0 7.31 0 3.26 2.69 1.28 6.62l4 3.1C6.23 6.86 8.88 4.75 12 4.75z" />
                  </svg>
                  Google
                </button>
                <button
                  type="button"
                  onClick={triggerAppleLogin}
                  disabled={submitting}
                  style={{
                    padding: "10px 12px",
                    borderRadius: 10,
                    border: "1px solid var(--ml-input-border)",
                    background: "var(--ml-surface-soft)",
                    color: "var(--ml-text-primary)",
                    fontSize: 13,
                    fontWeight: 600,
                    cursor: "pointer",
                    display: "inline-flex",
                    alignItems: "center",
                    justifyContent: "center",
                    gap: 8,
                    minHeight: 42,
                  }}
                >
                  <svg width="15" height="16" viewBox="0 0 170 170" fill="currentColor" aria-hidden="true">
                    <path d="M150.4 130.3c-2.4 5.7-5.3 10.9-8.8 15.7-4.6 6.5-8.4 11-11.4 13.5-4.5 4.1-9.4 6.2-14.6 6.3-3.7 0-8.2-1.1-13.5-3.2-5.3-2.1-10.1-3.2-14.6-3.2-4.6 0-9.6 1.1-14.9 3.2-5.3 2.1-9.6 3.2-12.9 3.3-5 .2-10-1.9-14.9-6.5-3.2-2.7-7.1-7.4-11.8-14-5.1-7.1-9.2-15.4-12.5-24.8-3.5-10.1-5.2-19.9-5.2-29.4 0-10.9 2.4-20.3 7.2-28.2 4.8-7.9 11.4-13.7 19.7-17.4 5.1-2.3 10.8-3.5 17.1-3.6 4.7 0 10.2 1.3 16.5 3.8 6.3 2.5 10.4 3.8 12.2 3.8 1.5 0 6-1.5 13.4-4.4 7-2.7 13-3.8 17.9-3.4 13.3 1.1 23.3 6.3 30 15.7-11.9 7.2-17.8 17.3-17.6 30.3.2 10.1 3.9 18.6 11.1 25.3 5 4.8 10.9 7.9 17.8 9.2-1.4 4.1-3 8.1-4.8 12zM119.2 31c0 7.9-2.9 15.2-8.7 22-7 8.1-15.4 12.8-24.6 12-.1-.9-.2-2-.2-3.2 0-7.6 3.3-15.7 9.2-22.4 2.9-3.4 6.6-6.2 11.1-8.5 4.5-2.2 8.7-3.5 12.7-3.7.3 1.3.5 2.6.5 3.8z" />
                  </svg>
                  Apple
                </button>
              </div>
            </div>

            <div style={{ marginTop: 20, paddingTop: 16, borderTop: "1px solid var(--ml-border)", textAlign: "center", fontSize: 12, color: "var(--ml-text-secondary)" }}>
              Need an account?{" "}
              <Link href="/get-started" style={{ color: "var(--ml-amber-text)", fontWeight: 700, textDecoration: "none" }}>
                Get Started Free &rarr;
              </Link>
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
