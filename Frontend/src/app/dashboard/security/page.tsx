"use client";

import { useCallback, useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import {
  AlertTriangle,
  CheckCircle2,
  KeyRound,
  Lock,
  LogOut,
  MonitorSmartphone,
  ShieldCheck,
  Smartphone,
  Timer,
} from "lucide-react";

interface UserSessionItem {
  id: string;
  deviceFingerprint: string;
  ipAddress: string;
  issuedAtUtc: string;
  lastSeenAtUtc: string;
  isCurrentSession: boolean;
  isRevoked: boolean;
  revokedReason?: string;
}

interface SecurityAlertItem {
  id: string;
  alertType: string;
  severity: string;
  title: string;
  message: string;
  smsDispatched: boolean;
  isAcknowledged: boolean;
  createdAt: string;
}

interface PayoutHoldItem {
  propertyId: string;
  propertyName: string;
  payoutHoldUntilUtc: string;
}

interface SecurityOverview {
  isEnabled: boolean;
  method: "None" | "Pin" | "AuthenticatorTotp";
  isMoneyRole: boolean;
  idleTimeoutMinutes: number;
  largeRefundAlertThresholdKes: number;
  hasActiveStepUp: boolean;
  lastStepUpVerifiedAtUtc?: string;
  sessions: UserSessionItem[];
  alerts: SecurityAlertItem[];
  activePayoutHolds: PayoutHoldItem[];
}

export default function SecuritySettingsPage() {
  const [data, setData] = useState<SecurityOverview | null>(null);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [toast, setToast] = useState("");
  const [error, setError] = useState("");

  // PIN Setup
  const [newPin, setNewPin] = useState("");
  const [currentCode, setCurrentCode] = useState("");

  // Authenticator TOTP Setup
  const [totpSecret, setTotpSecret] = useState("");
  const [otpAuthUri, setOtpAuthUri] = useState("");
  const [totpVerifyCode, setTotpVerifyCode] = useState("");

  // Step-Up Unlock & Disable
  const [stepUpCode, setStepUpCode] = useState("");

  // Policies
  const [idleMinutes, setIdleMinutes] = useState("15");
  const [largeRefundKes, setLargeRefundKes] = useState("50000");

  const load = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const res = await api.get<SecurityOverview>("/api/v1/security/overview");
      setData(res);
      setIdleMinutes(String(res.idleTimeoutMinutes));
      setLargeRefundKes(String(res.largeRefundAlertThresholdKes));
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not load security settings.");
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void load();
  }, [load]);

  const handleSetPin = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError("");
    try {
      const res = await api.post<SecurityOverview>("/api/v1/security/pin", {
        newPin: newPin.trim(),
        currentPinOrOtp: currentCode.trim() || null,
      });
      setData(res);
      setNewPin("");
      setCurrentCode("");
      setToast("2FA Security PIN enabled cleanly.");
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to save PIN.");
    } finally {
      setBusy(false);
    }
  };

  const handleBeginTotp = async () => {
    setBusy(true);
    setError("");
    try {
      const init = await api.post<{ base32Secret: string; otpAuthUri: string }>("/api/v1/security/authenticator/begin", {});
      setTotpSecret(init.base32Secret);
      setOtpAuthUri(init.otpAuthUri);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not start Authenticator setup.");
    } finally {
      setBusy(false);
    }
  };

  const handleConfirmTotp = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError("");
    try {
      const res = await api.post<SecurityOverview>("/api/v1/security/authenticator/confirm", {
        code: totpVerifyCode.trim(),
      });
      setData(res);
      setTotpSecret("");
      setOtpAuthUri("");
      setTotpVerifyCode("");
      setToast("Authenticator App (TOTP) 2FA activated.");
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Verification code did not match.");
    } finally {
      setBusy(false);
    }
  };

  const handleVerifyStepUp = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError("");
    try {
      const res = await api.post<{ verified: boolean; stepUpToken: string; expiresAtUtc: string }>("/api/v1/security/step-up", {
        code: stepUpCode.trim(),
      });
      if (typeof window !== "undefined") {
        sessionStorage.setItem("maji_stepup_token", res.stepUpToken);
      }
      setStepUpCode("");
      setToast(`Step-up session verified until ${new Date(res.expiresAtUtc).toLocaleTimeString()}. Money actions unlocked.`);
      await load();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Step-up check failed.");
    } finally {
      setBusy(false);
    }
  };

  const handleDisable2fa = async () => {
    if (!stepUpCode.trim()) {
      setError("Enter your current PIN or Authenticator code in the Step-Up box to disable 2FA.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      const res = await api.post<SecurityOverview>("/api/v1/security/disable", { code: stepUpCode.trim() });
      setData(res);
      setStepUpCode("");
      setToast("Second-factor check disabled.");
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not disable 2FA.");
    } finally {
      setBusy(false);
    }
  };

  const handleSavePolicy = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError("");
    try {
      const res = await api.post<SecurityOverview>("/api/v1/security/policy", {
        idleTimeoutMinutes: Number(idleMinutes) || 15,
        largeRefundAlertThresholdKes: Number(largeRefundKes) || 50000,
      });
      setData(res);
      setToast("Idle timeout and large-refund threshold updated.");
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not save security policy.");
    } finally {
      setBusy(false);
    }
  };

  const handleRevokeSession = async (sessionId?: string, allOther = false) => {
    setBusy(true);
    setError("");
    try {
      const res = await api.post<{ revokedCount: number }>("/api/v1/security/sessions/revoke", {
        sessionId: sessionId || null,
        signOutAllOtherDevices: allOther,
      });
      setToast(`Signed out ${res.revokedCount} device session(s).`);
      await load();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to sign out device.");
    } finally {
      setBusy(false);
    }
  };

  const handleAckAlert = async (alertId: string) => {
    try {
      await api.post(`/api/v1/security/alerts/${alertId}/acknowledge`, {});
      await load();
    } catch {}
  };

  const inputStyle: React.CSSProperties = {
    width: "100%",
    padding: "9px 12px",
    borderRadius: 9,
    border: "1px solid var(--ml-input-border)",
    fontSize: 13,
    background: "var(--ml-input-bg)",
    color: "var(--ml-text-primary)",
  };

  if (loading && !data) {
    return <div style={{ padding: 28, color: "var(--ml-text-secondary)" }}>Loading security controls...</div>;
  }
  if (!data) return null;

  return (
    <div style={{ padding: "24px 28px 60px", maxWidth: 1180, display: "flex", flexDirection: "column", gap: 22 }}>
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-end", flexWrap: "wrap", gap: 12 }}>
        <div>
          <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 6 }}>
            <ShieldCheck size={14} /> Money-Role Protection &amp; Session Guard
          </div>
          <h1 className="ml-serif" style={{ margin: "4px 0 0", fontSize: 28, fontWeight: 700 }}>
            Security, 2FA &amp; Connected Devices
          </h1>
        </div>

        <div style={{
          padding: "8px 14px",
          borderRadius: 999,
          background: data.isEnabled ? "rgba(31,122,77,0.12)" : "#FDF0DA",
          color: data.isEnabled ? "#1F7A4D" : "#9A5A0B",
          fontWeight: 700,
          fontSize: 13,
          display: "inline-flex",
          alignItems: "center",
          gap: 6,
        }}>
          <Lock size={14} /> {data.isEnabled ? `2FA Active: ${data.method}` : "2FA Not Configured Yet"}
        </div>
      </div>

      {data.isMoneyRole && !data.isEnabled && (
        <div style={{ padding: "12px 16px", borderRadius: 12, background: "#FDF0DA", border: "1px solid #F2A93B", color: "#9A5A0B", fontSize: 13, fontWeight: 700, display: "flex", alignItems: "center", gap: 8 }}>
          <AlertTriangle size={18} /> Recommendation for Owner / Finance roles: Enable a PIN or Authenticator App below to protect payouts, payout destination edits, and large deposit refunds.
        </div>
      )}

      {data.activePayoutHolds.length > 0 && (
        <div style={{ padding: "12px 16px", borderRadius: 12, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13, fontWeight: 700 }}>
          48-Hour Security Payout Hold active on:{" "}
          {data.activePayoutHolds.map((h) => `${h.propertyName} (until ${new Date(h.payoutHoldUntilUtc).toLocaleString()})`).join(", ")}
        </div>
      )}

      {toast && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{toast}</div>}
      {error && <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{error}</div>}

      {/* 2FA Methods + Step-Up Verification */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 300px), 1fr))", gap: 20 }}>
        <form onSubmit={handleSetPin} style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 10 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 18, display: "flex", alignItems: "center", gap: 6 }}>
            <KeyRound size={16} color="#F2A93B" /> Option A: Security PIN
          </h2>
          <p style={{ margin: 0, fontSize: 12, color: "var(--ml-text-secondary)" }}>Set a 4–8 digit numeric PIN for payouts and payout-account updates.</p>
          {data.isEnabled && (
            <input type="password" placeholder="Current PIN / Authenticator code" value={currentCode} onChange={(e) => setCurrentCode(e.target.value)} style={inputStyle} />
          )}
          <input type="password" required minLength={4} maxLength={8} placeholder="New 4-8 digit PIN" value={newPin} onChange={(e) => setNewPin(e.target.value)} style={inputStyle} />
          <button type="submit" disabled={busy} style={{ padding: "9px 14px", borderRadius: 9, border: "none", background: "#0B2545", color: "#fff", fontSize: 13, fontWeight: 700, cursor: "pointer" }}>
            Save Security PIN
          </button>
        </form>

        <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 10 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 18, display: "flex", alignItems: "center", gap: 6 }}>
            <Smartphone size={16} color="#F2A93B" /> Option B: Authenticator App (TOTP)
          </h2>
          <p style={{ margin: 0, fontSize: 12, color: "var(--ml-text-secondary)" }}>Pair Google Authenticator or Authy with a time-based 6-digit code.</p>
          {!totpSecret ? (
            <button type="button" disabled={busy} onClick={handleBeginTotp} style={{ padding: "9px 14px", borderRadius: 9, border: "none", background: "#F2A93B", color: "#0B2545", fontSize: 13, fontWeight: 700, cursor: "pointer" }}>
              Generate Authenticator Secret Key
            </button>
          ) : (
            <form onSubmit={handleConfirmTotp} style={{ display: "flex", flexDirection: "column", gap: 8 }}>
              <div style={{ padding: 10, borderRadius: 8, background: "var(--ml-surface-tint)", fontSize: 12, wordBreak: "break-all" }}>
                <strong>Secret Key:</strong> <code>{totpSecret}</code>
                <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", marginTop: 4 }}>URI: {otpAuthUri}</div>
              </div>
              <input required maxLength={6} placeholder="Enter 6-digit app code" value={totpVerifyCode} onChange={(e) => setTotpVerifyCode(e.target.value)} style={inputStyle} />
              <button type="submit" disabled={busy} style={{ padding: "9px 14px", borderRadius: 9, border: "none", background: "#1F7A4D", color: "#fff", fontSize: 13, fontWeight: 700, cursor: "pointer" }}>
                Confirm &amp; Activate TOTP
              </button>
            </form>
          )}
        </div>

        <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 10 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 18, display: "flex", alignItems: "center", gap: 6 }}>
            <CheckCircle2 size={16} color="#1F7A4D" /> Step-Up Verification Window
          </h2>
          <p style={{ margin: 0, fontSize: 12, color: "var(--ml-text-secondary)" }}>
            Required before changing payout destinations, approving payouts, or issuing large refunds.
            Status: <strong>{data.hasActiveStepUp ? "Unlocked (10 min window active)" : "Locked"}</strong>
          </p>
          <form onSubmit={handleVerifyStepUp} style={{ display: "flex", flexDirection: "column", gap: 8 }}>
            <input required placeholder="Enter PIN or 6-digit TOTP" value={stepUpCode} onChange={(e) => setStepUpCode(e.target.value)} style={inputStyle} />
            <div style={{ display: "flex", gap: 8 }}>
              <button type="submit" disabled={busy} style={{ flex: 1, padding: "9px 12px", borderRadius: 9, border: "none", background: "#1F7A4D", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer" }}>
                Unlock Money Actions
              </button>
              {data.isEnabled && (
                <button type="button" disabled={busy} onClick={handleDisable2fa} style={{ padding: "9px 10px", borderRadius: 9, border: "1px solid var(--ml-danger-border)", background: "var(--ml-danger-bg)", color: "var(--ml-danger)", fontSize: 12, fontWeight: 700, cursor: "pointer" }}>
                  Disable 2FA
                </button>
              )}
            </div>
          </form>
        </div>
      </div>

      {/* Policies & Active Devices */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))", gap: 20 }}>
        <form onSubmit={handleSavePolicy} style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 10 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 18, display: "flex", alignItems: "center", gap: 6 }}>
            <Timer size={16} color="#F2A93B" /> Idle Timeout &amp; Refund Alerts
          </h2>
          <div>
            <label style={{ fontSize: 12, fontWeight: 600 }}>Auto Sign-Out Idle Timeout (minutes)</label>
            <input type="number" min={5} max={240} value={idleMinutes} onChange={(e) => setIdleMinutes(e.target.value)} style={inputStyle} />
          </div>
          <div>
            <label style={{ fontSize: 12, fontWeight: 600 }}>Large Deposit Refund Alert Threshold (KES)</label>
            <input type="number" min={1000} value={largeRefundKes} onChange={(e) => setLargeRefundKes(e.target.value)} style={inputStyle} />
          </div>
          <button type="submit" disabled={busy} style={{ padding: "9px 14px", borderRadius: 9, border: "none", background: "#0B2545", color: "#fff", fontSize: 13, fontWeight: 700, cursor: "pointer" }}>
            Save Guard Policies
          </button>
        </form>

        <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 10 }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 8 }}>
            <h2 className="ml-serif" style={{ margin: 0, fontSize: 18, display: "flex", alignItems: "center", gap: 6 }}>
              <MonitorSmartphone size={16} color="#F2A93B" /> Signed-In Devices ({data.sessions.filter((s) => !s.isRevoked).length})
            </h2>
            <button type="button" disabled={busy} onClick={() => handleRevokeSession(undefined, true)} style={{ padding: "6px 10px", borderRadius: 8, border: "1px solid var(--ml-danger-border)", background: "var(--ml-danger-bg)", color: "var(--ml-danger)", fontSize: 11, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 4 }}>
              <LogOut size={12} /> Sign Out All Other Devices
            </button>
          </div>
          <div style={{ maxHeight: 230, overflowY: "auto", display: "flex", flexDirection: "column", gap: 8 }}>
            {data.sessions.length === 0 ? (
              <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>Current token session active.</div>
            ) : (
              data.sessions.map((s) => (
                <div key={s.id} style={{ padding: "8px 10px", borderRadius: 9, border: "1px solid var(--ml-border)", fontSize: 12, display: "flex", justifyContent: "space-between", alignItems: "center", gap: 8 }}>
                  <div>
                    <strong>{s.deviceFingerprint}</strong> {s.isCurrentSession && <span style={{ color: "#1F7A4D", fontWeight: 700 }}>(This Device)</span>}
                    <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>
                      IP {s.ipAddress} · Last seen {new Date(s.lastSeenAtUtc).toLocaleString()} {s.isRevoked ? `· Signed out (${s.revokedReason})` : ""}
                    </div>
                  </div>
                  {!s.isRevoked && (
                    <button type="button" onClick={() => handleRevokeSession(s.id, false)} style={{ padding: "4px 8px", borderRadius: 6, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 11, fontWeight: 700, cursor: "pointer" }}>
                      Sign Out
                    </button>
                  )}
                </div>
              ))
            )}
          </div>
        </div>
      </div>

      {/* Security Alerts */}
      <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20 }}>
        <h2 className="ml-serif" style={{ margin: "0 0 10px", fontSize: 18 }}>Security Alerts (New Devices, Payout Locks &amp; Large Refunds)</h2>
        {data.alerts.length === 0 ? (
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>No security alerts logged.</div>
        ) : (
          <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
            {data.alerts.map((a) => (
              <div key={a.id} style={{ padding: "10px 12px", borderRadius: 10, border: "1px solid var(--ml-border)", fontSize: 12, display: "flex", justifyContent: "space-between", alignItems: "center", gap: 10 }}>
                <div>
                  <strong>[{a.severity}] {a.title}</strong> · {new Date(a.createdAt).toLocaleString()}
                  <div style={{ color: "var(--ml-text-secondary)", marginTop: 2 }}>{a.message}</div>
                </div>
                {!a.isAcknowledged ? (
                  <button type="button" onClick={() => handleAckAlert(a.id)} style={{ padding: "5px 10px", borderRadius: 7, border: "none", background: "#0B2545", color: "#fff", fontSize: 11, fontWeight: 700, cursor: "pointer", whiteSpace: "nowrap" }}>
                    Acknowledge
                  </button>
                ) : (
                  <span style={{ fontSize: 11, color: "#1F7A4D", fontWeight: 700 }}>Acknowledged</span>
                )}
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
}
