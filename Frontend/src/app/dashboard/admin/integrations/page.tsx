"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import type { IntegrationStatusDto, WaterMeterDto } from "@/types/domain";
import {
  Server,
  CheckCircle2,
  AlertTriangle,
  RefreshCw,
  Smartphone,
  MessageSquare,
  Send,
  Link2,
  Terminal,
  Copy,
} from "lucide-react";

interface SmsDeliveryLogDto {
  id: string;
  recipientPhone: string;
  messageBody: string;
  gatewayRef?: string;
  status: string;
  sentAt: string;
  deliveredAt?: string;
}

interface PaymentConfigDto {
  id: string;
  providerType: string;
  businessShortCode: string;
  displayName: string;
  environmentType: string;
  isActive: boolean;
}

export default function AdminIntegrationsPage() {
  const [integrations, setIntegrations] = useState<IntegrationStatusDto[]>([]);
  const [smsLogs, setSmsLogs] = useState<SmsDeliveryLogDto[]>([]);
  const [meters, setMeters] = useState<WaterMeterDto[]>([]);
  const [configs, setConfigs] = useState<PaymentConfigDto[]>([]);
  const [loading, setLoading] = useState(true);

  // Test SMS State
  const [smsPhone, setSmsPhone] = useState("+2547");
  const [smsMessage, setSmsMessage] = useState("MajiLedger Test SMS: Your utility vending & SMS gateway is active.");
  const [smsBusy, setSmsBusy] = useState(false);
  const [smsFeedback, setSmsFeedback] = useState<{ ok: boolean; text: string } | null>(null);
  const [senderId, setSenderId] = useState("SpaceKc");
  const [fallbackSenderId, setFallbackSenderId] = useState("");
  const [senderBusy, setSenderBusy] = useState(false);

  // Daraja OAuth + C2B + STK Test State
  const [darajaBusy, setDarajaBusy] = useState(false);
  const [darajaFeedback, setDarajaFeedback] = useState<{ ok: boolean; text: string } | null>(null);
  const [originUrl, setOriginUrl] = useState("");
  const [publicBaseUrl, setPublicBaseUrl] = useState("https://majiledger-api.fly.dev");
  const [stkMeterId, setStkMeterId] = useState("");
  const [stkConfigId, setStkConfigId] = useState("");
  const [stkPhone, setStkPhone] = useState("07");
  const [stkAmount, setStkAmount] = useState("10");
  const [lastAttemptId, setLastAttemptId] = useState("");
  const [copiedKey, setCopiedKey] = useState<string | null>(null);

  // Payment Config Form State
  const [newShortCode, setNewShortCode] = useState("7104785");
  const [newDisplayName, setNewDisplayName] = useState("SpaceKC M-Pesa PayBill 7104785");
  const [newEnvironment, setNewEnvironment] = useState<"Sandbox" | "Production">("Production");
  const [cfgBusy, setCfgBusy] = useState(false);
  const [cfgFeedback, setCfgFeedback] = useState<{ ok: boolean; text: string } | null>(null);

  useEffect(() => {
    if (typeof window !== "undefined") {
      const origin = window.location.origin;
      setOriginUrl(origin);
      if (origin.includes("majiledger.spacekc.com") || origin.includes("vercel.app")) {
        setPublicBaseUrl("https://majiledger-api.fly.dev");
      } else if (origin.startsWith("https://") && !origin.includes("localhost") && !origin.includes("127.0.0.1")) {
        setPublicBaseUrl(origin);
      }
    }
    fetchAll();
  }, []);

  const fetchAll = async () => {
    try {
      setLoading(true);
      const [intRes, logsRes, metersRes, cfgRes, senderRes] = await Promise.all([
        api.get<IntegrationStatusDto[]>("/api/v1/admin/control/integrations").catch(() => []),
        api.get<SmsDeliveryLogDto[]>("/api/v1/admin/control/integrations/sms-logs?pageSize=20").catch(() => []),
        api.get<WaterMeterDto[]>("/api/v1/water/meters").catch(() => []),
        api.get<PaymentConfigDto[]>("/api/v1/payment-configs").catch(() => []),
        api.get<{ senderId: string; fallbackSenderId?: string }>("/api/v1/admin/control/integrations/sms-sender").catch(() => null),
      ]);
      setIntegrations(intRes || []);
      setSmsLogs(logsRes || []);
      setMeters(metersRes || []);
      if (senderRes) {
        if (senderRes.senderId) setSenderId(senderRes.senderId);
        setFallbackSenderId(senderRes.fallbackSenderId || "");
      }

      const sortedConfigs = [...(cfgRes || [])].sort((a, b) => {
        const aPlaceholder = a.businessShortCode === "000000" ? 1 : 0;
        const bPlaceholder = b.businessShortCode === "000000" ? 1 : 0;
        return aPlaceholder - bPlaceholder;
      });
      setConfigs(sortedConfigs);

      if (metersRes && metersRes.length > 0 && !stkMeterId) {
        setStkMeterId(metersRes[0].id);
      }
      if (sortedConfigs.length > 0) {
        const current = sortedConfigs.find((c) => c.id === stkConfigId);
        const preferred =
          sortedConfigs.find((c) => c.isActive && c.businessShortCode !== "000000") ||
          sortedConfigs.find((c) => c.isActive) ||
          sortedConfigs[0];
        if (!current || (current.businessShortCode === "000000" && preferred.businessShortCode !== "000000")) {
          setStkConfigId(preferred.id);
        }
      }
    } finally {
      setLoading(false);
    }
  };

  const handleSaveSenderId = async (e: React.FormEvent) => {
    e.preventDefault();
    const cleaned = senderId.trim();
    if (!cleaned) return;
    setSenderBusy(true);
    setSmsFeedback(null);
    try {
      const res = await api.put<{ senderId: string }>("/api/v1/admin/control/integrations/sms-sender", {
        senderId: cleaned,
      });
      setSenderId(res.senderId);
      setSmsFeedback({
        ok: true,
        text: `Active SMS Sender ID saved as "${res.senderId}". Make sure this Sender ID (max 11 chars) is registered and Active under Sender IDs on your Advanta Africa dashboard.`,
      });
    } catch (err: unknown) {
      setSmsFeedback({
        ok: false,
        text: err instanceof Error ? err.message : "Failed to save SMS Sender ID.",
      });
    } finally {
      setSenderBusy(false);
    }
  };

  const handleSendTestSms = async (e: React.FormEvent) => {
    e.preventDefault();
    setSmsBusy(true);
    setSmsFeedback(null);
    try {
      const res = await api.post<{
        success: boolean;
        provider: string;
        environment: string;
        recipientPhone: string;
        messageId?: string;
        status: string;
        cost?: string;
        senderId?: string;
      }>("/api/v1/admin/control/integrations/test-sms", {
        phoneNumber: smsPhone.trim(),
        message: smsMessage.trim(),
      });
      setSmsFeedback({
        ok: true,
        text: `${res.provider} (${res.environment})${res.senderId ? ` · Sender "${res.senderId}"` : ""}: ${res.status}${res.messageId ? ` · Ref: ${res.messageId}` : ""}${res.cost ? ` · Cost: ${res.cost}` : ""}`,
      });
      fetchAll();
    } catch (err: unknown) {
      setSmsFeedback({
        ok: false,
        text: err instanceof Error ? err.message : "Failed to dispatch test SMS.",
      });
    } finally {
      setSmsBusy(false);
    }
  };

  const handleTestDarajaOAuth = async () => {
    setDarajaBusy(true);
    setDarajaFeedback(null);
    try {
      const res = await api.post<{ message: string }>("/api/v1/payments/daraja/test-oauth", {});
      setDarajaFeedback({ ok: true, text: res.message });
    } catch (err: unknown) {
      setDarajaFeedback({
        ok: false,
        text: err instanceof Error ? err.message : "Daraja OAuth test failed.",
      });
    } finally {
      setDarajaBusy(false);
    }
  };

  const handleRegisterC2B = async () => {
    setDarajaBusy(true);
    setDarajaFeedback(null);
    try {
      const normalizedBase = (publicBaseUrl || originUrl || "https://your-public-domain.com").trim().replace(/\/+$/, "");
      const res = await api.post<{ responseDescription: string; validationUrl: string; confirmationUrl: string }>(
        "/api/v1/payments/daraja/register-c2b",
        {
          validationUrl: `${normalizedBase}/api/v1/payments/daraja/c2b/validation`,
          confirmationUrl: `${normalizedBase}/api/v1/payments/daraja/c2b/confirmation`,
          responseType: "Completed",
        }
      );
      setDarajaFeedback({
        ok: true,
        text: `C2B Registered: ${res.responseDescription} (${res.confirmationUrl})`,
      });
    } catch (err: unknown) {
      setDarajaFeedback({
        ok: false,
        text: err instanceof Error ? err.message : "Failed to register Daraja C2B URLs.",
      });
    } finally {
      setDarajaBusy(false);
    }
  };

  const handleTestStkPush = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!stkMeterId || !stkConfigId) {
      setDarajaFeedback({ ok: false, text: "Select an active water meter and Paybill/Payment config first." });
      return;
    }
    setDarajaBusy(true);
    setDarajaFeedback(null);
    try {
      const res = await api.post<{ attemptId: string; providerCheckoutId: string; status: string }>(
        "/api/v1/payments/initiate-direct",
        {
          meterId: stkMeterId,
          paymentProviderConfigId: stkConfigId,
          channel: "MpesaPaybill",
          customerPhone: stkPhone.trim(),
          amount: Number(stkAmount),
        }
      );
      setLastAttemptId(res.attemptId);
      setDarajaFeedback({
        ok: true,
        text: `STK Push initiated! CheckoutID: ${res.providerCheckoutId}. Check your phone and click Sync STK Status if needed.`,
      });
    } catch (err: unknown) {
      setDarajaFeedback({
        ok: false,
        text: err instanceof Error ? err.message : "Failed to trigger STK Push.",
      });
    } finally {
      setDarajaBusy(false);
    }
  };

  const handleSyncStk = async () => {
    if (!lastAttemptId) return;
    setDarajaBusy(true);
    try {
      const res = await api.post<{ status: string; waterToken?: string; failureReason?: string }>(
        `/api/v1/payments/attempts/${lastAttemptId}/sync-stk`,
        {}
      );
      setDarajaFeedback({
        ok: res.status === "Confirmed",
        text:
          res.status === "Confirmed"
            ? `Confirmed! Water Token: ${res.waterToken || "Issued"}`
            : `Attempt status: ${res.status}${res.failureReason ? ` (${res.failureReason})` : ""}`,
      });
      fetchAll();
    } catch (err: unknown) {
      setDarajaFeedback({ ok: false, text: err instanceof Error ? err.message : "STK Query failed." });
    } finally {
      setDarajaBusy(false);
    }
  };

  const copyText = (key: string, val: string) => {
    navigator.clipboard.writeText(val);
    setCopiedKey(key);
    setTimeout(() => setCopiedKey(null), 2000);
  };

  const handleAddPaymentConfig = async (e: React.FormEvent) => {
    e.preventDefault();
    setCfgBusy(true);
    setCfgFeedback(null);
    try {
      await api.post("/api/v1/payment-configs", {
        providerType: "MpesaPaybill",
        businessShortCode: newShortCode.trim(),
        displayName: newDisplayName.trim(),
        environmentType: newEnvironment,
        propertyId: null,
        createdBy: "Admin",
      });
      setCfgFeedback({ ok: true, text: `ShortCode ${newShortCode.trim()} (${newEnvironment}) saved!` });
      fetchAll();
    } catch (err: unknown) {
      setCfgFeedback({ ok: false, text: err instanceof Error ? err.message : "Failed to save payment config." });
    } finally {
      setCfgBusy(false);
    }
  };

  const handleDeactivateConfig = async (id: string) => {
    setCfgBusy(true);
    setCfgFeedback(null);
    try {
      await api.put(`/api/v1/payment-configs/${id}/deactivate`, { updatedBy: "Admin" });
      setCfgFeedback({ ok: true, text: "Payment configuration deactivated." });
      fetchAll();
    } catch (err: unknown) {
      setCfgFeedback({ ok: false, text: err instanceof Error ? err.message : "Failed to deactivate config." });
    } finally {
      setCfgBusy(false);
    }
  };

  const cleanWebhookBase = (publicBaseUrl || originUrl || "https://your-public-url").trim().replace(/\/+$/, "");
  const stkCallbackUrl = `${cleanWebhookBase}/api/v1/payments/daraja/stk-callback`;
  const c2bValidationUrl = `${cleanWebhookBase}/api/v1/payments/daraja/c2b/validation`;
  const c2bConfirmUrl = `${cleanWebhookBase}/api/v1/payments/daraja/c2b/confirmation`;

  return (
    <div className="dashboard-page-container" style={{ padding: "28px 36px", maxWidth: 1200, margin: "0 auto", display: "flex", flexDirection: "column", gap: 24 }}>
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 12 }}>
        <div>
          <span style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-text-primary)", background: "var(--ml-surface-soft)", padding: "3px 8px", borderRadius: 6 }}>
            Infrastructure &amp; Gateways
          </span>
          <h1 style={{ margin: "6px 0 2px", fontSize: 24, fontWeight: 800, color: "var(--ml-text-primary)" }}>
            M-Pesa Daraja, SMS &amp; Hardware Gateways
          </h1>
          <p style={{ margin: 0, fontSize: 13, color: "var(--ml-text-secondary)" }}>
            Monitor and test Safaricom M-Pesa Daraja (STK Push &amp; C2B), Africa&apos;s Talking SMS delivery, and STS token vending.
          </p>
        </div>

        <button
          onClick={fetchAll}
          style={{ display: "flex", alignItems: "center", gap: 6, padding: "8px 14px", background: "var(--ml-surface-card)", border: "1px solid var(--ml-input-border)", borderRadius: 8, fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", cursor: "pointer" }}
        >
          <RefreshCw size={14} /> Refresh Health
        </button>
      </div>

      {/* Status Cards */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 260px), 1fr))", gap: 16 }}>
        {loading ? (
          <div style={{ padding: 40, textAlign: "center", color: "var(--ml-text-secondary)", gridColumn: "1 / -1" }}>
            Diagnosing connectors...
          </div>
        ) : integrations.length === 0 ? (
          <div style={{ padding: 40, textAlign: "center", color: "var(--ml-text-dim)", gridColumn: "1 / -1" }}>
            No integration providers configured.
          </div>
        ) : (
          integrations.map((item, idx) => {
            const isHealthy = item.status === "Active" || item.status === "Healthy" || item.status === "Operational";
            const isPlaceholder = item.status === "Placeholder";
            return (
              <div
                key={idx}
                style={{
                  background: "var(--ml-surface-card)",
                  borderRadius: 12,
                  padding: 20,
                  border: "1px solid var(--ml-border)",
                  boxShadow: "0 1px 3px rgba(0,0,0,0.03)",
                  display: "flex",
                  flexDirection: "column",
                  gap: 10,
                }}
              >
                <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", gap: 8 }}>
                  <div>
                    <div style={{ fontSize: 15, fontWeight: 700, color: "var(--ml-text-primary)" }}>{item.name}</div>
                    <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>{item.type}</div>
                  </div>
                  <span
                    style={{
                      fontSize: 11,
                      fontWeight: 700,
                      padding: "3px 8px",
                      borderRadius: 6,
                      background: isHealthy ? "var(--ml-success-bg)" : isPlaceholder ? "var(--ml-cream)" : "var(--ml-danger-bg)",
                      color: isHealthy ? "var(--ml-success)" : isPlaceholder ? "var(--ml-amber-text)" : "var(--ml-danger)",
                    }}
                  >
                    {item.status}
                  </span>
                </div>

                <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", background: "var(--ml-surface-tint)", padding: "10px 12px", borderRadius: 8, lineHeight: 1.45 }}>
                  {item.details ?? "Operational"}
                </div>

                <div style={{ display: "flex", justifyContent: "space-between", fontSize: 11, color: "var(--ml-text-dim)", marginTop: 2 }}>
                  <span>Env: <strong>{item.environment ?? "Production"}</strong></span>
                  <span>{new Date(item.lastChecked).toLocaleTimeString()}</span>
                </div>
              </div>
            );
          })
        )}
      </div>

      {/* M-Pesa Daraja + Africa's Talking Interactive Test Panels */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 420px), 1fr))", gap: 20 }}>
        {/* Daraja Panel */}
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 14, border: "1px solid var(--ml-border)", padding: 22, display: "flex", flexDirection: "column", gap: 16 }}>
          <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", gap: 10 }}>
            <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
              <div style={{ width: 38, height: 38, borderRadius: 10, background: "var(--ml-success-bg)", color: "var(--ml-success)", display: "flex", alignItems: "center", justifyContent: "center" }}>
                <Smartphone size={20} />
              </div>
              <div>
                <h2 style={{ margin: 0, fontSize: 16, fontWeight: 800, color: "var(--ml-text-primary)" }}>M-Pesa Daraja Test Bench</h2>
                <p style={{ margin: 0, fontSize: 12, color: "var(--ml-text-secondary)" }}>Verify OAuth credentials, register C2B URLs, and test STK Push</p>
              </div>
            </div>
          </div>

          {darajaFeedback && (
            <div
              style={{
                padding: "10px 12px",
                borderRadius: 8,
                fontSize: 12,
                background: darajaFeedback.ok ? "var(--ml-success-bg)" : "var(--ml-danger-bg)",
                border: darajaFeedback.ok ? "1px solid var(--ml-success-border)" : "1px solid var(--ml-danger-border)",
                color: darajaFeedback.ok ? "var(--ml-success)" : "var(--ml-danger)",
              }}
            >
              {darajaFeedback.text}
            </div>
          )}

          <div style={{ display: "flex", gap: 8, flexWrap: "wrap" }}>
            <button
              type="button"
              disabled={darajaBusy}
              onClick={handleTestDarajaOAuth}
              style={{ padding: "8px 12px", borderRadius: 8, border: "1px solid var(--ml-success)", background: "var(--ml-success-bg)", color: "var(--ml-success)", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
            >
              Test Daraja OAuth
            </button>
            <button
              type="button"
              disabled={darajaBusy}
              onClick={handleRegisterC2B}
              style={{ padding: "8px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-tint)", color: "var(--ml-text-secondary)", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
            >
              Register C2B URLs
            </button>
            {lastAttemptId && (
              <button
                type="button"
                disabled={darajaBusy}
                onClick={handleSyncStk}
                style={{ padding: "8px 12px", borderRadius: 8, border: "1px solid var(--ml-accent-link)", background: "var(--ml-surface-soft)", color: "var(--ml-text-primary)", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
              >
                Sync STK Status
              </button>
            )}
          </div>

          <form onSubmit={handleTestStkPush} style={{ display: "flex", flexDirection: "column", gap: 10, paddingTop: 6, borderTop: "1px solid var(--ml-surface-soft)" }}>
            <div style={{ fontSize: 12, fontWeight: 700, color: "var(--ml-text-secondary)" }}>Trigger Test STK Push</div>
            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 8 }}>
              <select
                value={stkMeterId}
                onChange={(e) => setStkMeterId(e.target.value)}
                style={{ padding: "8px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 12 }}
              >
                {meters.length === 0 ? (
                  <option value="">No meters available</option>
                ) : (
                  meters.map((m) => (
                    <option key={m.id} value={m.id}>
                      {m.meterNumber} {m.unitNumber ? `(${m.unitNumber})` : ""}
                    </option>
                  ))
                )}
              </select>
              <select
                value={stkConfigId}
                onChange={(e) => setStkConfigId(e.target.value)}
                style={{ padding: "8px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 12 }}
              >
                {configs.length === 0 ? (
                  <option value="">No Paybill config</option>
                ) : (
                  configs.map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.displayName} ({c.businessShortCode})
                    </option>
                  ))
                )}
              </select>
            </div>
            <div style={{ display: "grid", gridTemplateColumns: "1fr 110px auto", gap: 8 }}>
              <input
                type="tel"
                value={stkPhone}
                onChange={(e) => setStkPhone(e.target.value)}
                placeholder="0712345678"
                required
                style={{ padding: "8px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 13 }}
              />
              <input
                type="number"
                min={1}
                value={stkAmount}
                onChange={(e) => setStkAmount(e.target.value)}
                placeholder="KES"
                required
                style={{ padding: "8px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 13 }}
              />
              <button
                type="submit"
                disabled={darajaBusy || !stkMeterId || !stkConfigId}
                style={{ padding: "8px 14px", borderRadius: 8, border: "none", background: "var(--ml-success)", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
              >
                Send STK
              </button>
            </div>
          </form>
        </div>

        {/* Africa's Talking SMS Test Panel */}
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 14, border: "1px solid var(--ml-border)", padding: 22, display: "flex", flexDirection: "column", gap: 16 }}>
          <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
            <div style={{ width: 38, height: 38, borderRadius: 10, background: "var(--ml-surface-soft)", color: "var(--ml-accent-link)", display: "flex", alignItems: "center", justifyContent: "center" }}>
              <MessageSquare size={20} />
            </div>
            <div>
              <h2 style={{ margin: 0, fontSize: 16, fontWeight: 800, color: "var(--ml-text-primary)" }}>Advanta Africa &amp; SMS Dispatch</h2>
              <p style={{ margin: 0, fontSize: 12, color: "var(--ml-text-secondary)" }}>Send a live test SMS to verify water token delivery after M-Pesa payments</p>
            </div>
          </div>

          {smsFeedback && (
            <div
              style={{
                padding: "10px 12px",
                borderRadius: 8,
                fontSize: 12,
                background: smsFeedback.ok ? "var(--ml-success-bg)" : "var(--ml-danger-bg)",
                border: smsFeedback.ok ? "1px solid var(--ml-success-border)" : "1px solid var(--ml-danger-border)",
                color: smsFeedback.ok ? "var(--ml-success)" : "var(--ml-danger)",
              }}
            >
              {smsFeedback.text}
            </div>
          )}

          {/* Sender ID Configurator */}
          <form onSubmit={handleSaveSenderId} style={{ background: "var(--ml-surface-tint)", border: "1px solid var(--ml-border)", borderRadius: 10, padding: 12, display: "flex", flexDirection: "column", gap: 8 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", gap: 8, flexWrap: "wrap" }}>
              <label style={{ fontSize: 12, fontWeight: 700, color: "var(--ml-text-primary)" }}>
                SMS Sender ID (max 11 chars)
              </label>
              {fallbackSenderId && (
                <span style={{ fontSize: 11, color: "var(--ml-text-dim)" }}>
                  Fallback: <strong>{fallbackSenderId}</strong>
                </span>
              )}
            </div>
            <div style={{ display: "flex", gap: 8, flexWrap: "wrap" }}>
              <input
                type="text"
                maxLength={11}
                value={senderId}
                onChange={(e) => setSenderId(e.target.value)}
                placeholder="SpaceKc"
                required
                style={{ flex: 1, minWidth: 160, padding: "7px 11px", borderRadius: 8, border: "1px solid var(--ml-input-border)", background: "var(--ml-input-bg)", color: "var(--ml-text-primary)", fontSize: 13, fontWeight: 600 }}
              />
              <button
                type="submit"
                disabled={senderBusy}
                style={{ padding: "7px 14px", borderRadius: 8, border: "none", background: "var(--ml-navy-cta-bg)", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
              >
                {senderBusy ? "Saving..." : "Save Sender ID"}
              </button>
            </div>
            <p style={{ margin: 0, fontSize: 11, color: "var(--ml-text-secondary)", lineHeight: 1.45 }}>
              Sent to Advanta Africa as <code>shortcode</code>. Note: Advanta &amp; Kenyan carriers are case-sensitive (currently registered as <strong>SpaceKc</strong> under Partner ID 18082) under <em>More Options &rarr; Sender IDs</em>.
            </p>
          </form>

          <form onSubmit={handleSendTestSms} style={{ display: "flex", flexDirection: "column", gap: 10 }}>
            <div>
              <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 4 }}>
                Recipient Phone Number
              </label>
              <input
                type="tel"
                value={smsPhone}
                onChange={(e) => setSmsPhone(e.target.value)}
                placeholder="+254712345678 or 0712345678"
                required
                style={{ width: "100%", padding: "8px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 13 }}
              />
            </div>
            <div>
              <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 4 }}>
                Test Message
              </label>
              <textarea
                rows={2}
                value={smsMessage}
                onChange={(e) => setSmsMessage(e.target.value)}
                required
                style={{ width: "100%", padding: "8px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 13, fontFamily: "inherit" }}
              />
            </div>
            <button
              type="submit"
              disabled={smsBusy}
              style={{
                display: "inline-flex",
                alignItems: "center",
                justifyContent: "center",
                gap: 6,
                padding: "9px 14px",
                borderRadius: 8,
                border: "none",
                background: "var(--ml-panel-cta-bg)",
                color: "#fff",
                fontSize: 13,
                fontWeight: 700,
                cursor: "pointer",
              }}
            >
              <Send size={14} /> {smsBusy ? "Sending..." : "Send Test SMS"}
            </button>
          </form>
        </div>
      </div>

      {/* Webhook Callback URLs + User Secrets Setup Guide */}
      <div style={{ background: "var(--ml-surface-card)", borderRadius: 14, border: "1px solid var(--ml-border)", padding: 22, display: "flex", flexDirection: "column", gap: 14 }}>
        <h3 style={{ margin: 0, fontSize: 15, fontWeight: 800, color: "var(--ml-text-primary)" }}>Paybill / Till ShortCode Configurations</h3>
        {cfgFeedback && (
          <div
            style={{
              padding: "10px 12px",
              borderRadius: 8,
              fontSize: 12,
              background: cfgFeedback.ok ? "var(--ml-success-bg)" : "var(--ml-danger-bg)",
              border: cfgFeedback.ok ? "1px solid var(--ml-success-border)" : "1px solid var(--ml-danger-border)",
              color: cfgFeedback.ok ? "var(--ml-success)" : "var(--ml-danger)",
            }}
          >
            {cfgFeedback.text}
          </div>
        )}
        <form onSubmit={handleAddPaymentConfig} style={{ display: "grid", gridTemplateColumns: "140px 1fr 130px auto", gap: 10, alignItems: "end" }}>
          <div>
            <label style={{ display: "block", fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", marginBottom: 4 }}>ShortCode</label>
            <input
              type="text"
              value={newShortCode}
              onChange={(e) => setNewShortCode(e.target.value)}
              required
              style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 13 }}
            />
          </div>
          <div>
            <label style={{ display: "block", fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", marginBottom: 4 }}>Display Name</label>
            <input
              type="text"
              value={newDisplayName}
              onChange={(e) => setNewDisplayName(e.target.value)}
              required
              style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 13 }}
            />
          </div>
          <div>
            <label style={{ display: "block", fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", marginBottom: 4 }}>Environment</label>
            <select
              value={newEnvironment}
              onChange={(e) => setNewEnvironment(e.target.value as "Sandbox" | "Production")}
              style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 13 }}
            >
              <option value="Sandbox">Sandbox</option>
              <option value="Production">Production</option>
            </select>
          </div>
          <button
            type="submit"
            disabled={cfgBusy}
            style={{ padding: "9px 16px", borderRadius: 8, border: "none", background: "var(--ml-navy-cta-bg)", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
          >
            Add ShortCode
          </button>
        </form>

        {configs.length > 0 && (
          <div style={{ display: "flex", flexWrap: "wrap", gap: 8 }}>
            {configs.map((c) => (
              <div
                key={c.id}
                style={{
                  display: "inline-flex",
                  alignItems: "center",
                  gap: 10,
                  padding: "6px 12px",
                  borderRadius: 8,
                  background: c.isActive ? "var(--ml-surface-tint)" : "var(--ml-surface-soft)",
                  border: "1px solid var(--ml-border)",
                  fontSize: 12,
                  opacity: c.isActive ? 1 : 0.65,
                }}
              >
                <strong>{c.businessShortCode}</strong>
                <span>{c.displayName} ({c.environmentType})</span>
                {c.isActive && (
                  <button
                    type="button"
                    onClick={() => handleDeactivateConfig(c.id)}
                    style={{ background: "var(--ml-danger-bg)", color: "var(--ml-danger)", border: "none", borderRadius: 5, padding: "2px 7px", fontSize: 11, fontWeight: 700, cursor: "pointer" }}
                  >
                    Deactivate
                  </button>
                )}
              </div>
            ))}
          </div>
        )}
      </div>

      {/* Webhook Callback URLs + User Secrets Setup Guide */}
      <div style={{ background: "var(--ml-surface-card)", borderRadius: 14, border: "1px solid var(--ml-border)", padding: 22, display: "flex", flexDirection: "column", gap: 14 }}>
        <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", flexWrap: "wrap", gap: 10 }}>
          <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
            <Link2 size={18} color="var(--ml-text-primary)" />
            <h3 style={{ margin: 0, fontSize: 15, fontWeight: 800, color: "var(--ml-text-primary)" }}>Webhook URLs &amp; Secure Credentials Setup</h3>
          </div>
          <div style={{ display: "flex", alignItems: "center", gap: 8, flex: "1 1 280px", maxWidth: 460 }}>
            <label style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", whiteSpace: "nowrap" }}>Public HTTPS Base</label>
            <input
              type="url"
              value={publicBaseUrl}
              onChange={(e) => setPublicBaseUrl(e.target.value)}
              placeholder="https://your-tunnel-url.devtunnels.ms"
              style={{ flex: 1, padding: "6px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 12 }}
            />
          </div>
        </div>
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 300px), 1fr))", gap: 10 }}>
          {[
            { key: "stk", label: "Daraja STK Callback URL", value: stkCallbackUrl },
            { key: "val", label: "Daraja C2B Validation URL", value: c2bValidationUrl },
            { key: "conf", label: "Daraja C2B Confirmation URL", value: c2bConfirmUrl },
          ].map((u) => (
            <div key={u.key} style={{ background: "var(--ml-surface-tint)", border: "1px solid var(--ml-border)", borderRadius: 8, padding: "10px 12px" }}>
              <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", marginBottom: 4 }}>{u.label}</div>
              <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", gap: 8 }}>
                <code style={{ fontSize: 11, color: "var(--ml-text-primary)", wordBreak: "break-all" }}>{u.value}</code>
                <button onClick={() => copyText(u.key, u.value)} style={{ background: "none", border: "none", cursor: "pointer", color: "var(--ml-accent-link)", flexShrink: 0 }}>
                  {copiedKey === u.key ? <CheckCircle2 size={14} color="var(--ml-success)" /> : <Copy size={14} />}
                </button>
              </div>
            </div>
          ))}
        </div>

        <div style={{ background: "var(--ml-deep-navy)", color: "#E3EAF2", borderRadius: 10, padding: 14, fontSize: 12, fontFamily: "monospace", overflowX: "auto", border: "1px solid var(--ml-border)" }}>
          <div style={{ color: "#9FB3C8", marginBottom: 6, display: "flex", alignItems: "center", gap: 6 }}>
            <Terminal size={13} /> Run inside Backend/WebAPI to add live keys safely via dotnet user-secrets:
          </div>
          <pre style={{ margin: 0, lineHeight: 1.55 }}>{`dotnet user-secrets set "MpesaDaraja:Enabled" "true"
dotnet user-secrets set "MpesaDaraja:Environment" "Production"
dotnet user-secrets set "MpesaDaraja:ConsumerKey" "<YOUR_CONSUMER_KEY>"
dotnet user-secrets set "MpesaDaraja:ConsumerSecret" "<YOUR_CONSUMER_SECRET>"
dotnet user-secrets set "MpesaDaraja:BusinessShortCode" "7104785"
dotnet user-secrets set "MpesaDaraja:C2BShortCode" "7104785"
dotnet user-secrets set "MpesaDaraja:Passkey" "<YOUR_STK_PUSH_PASSKEY>"
dotnet user-secrets set "MpesaDaraja:CallbackUrl" "${stkCallbackUrl}"

dotnet user-secrets set "SmsGateway:Enabled" "true"
dotnet user-secrets set "SmsGateway:Provider" "AdvantaAfrica"
dotnet user-secrets set "SmsGateway:Environment" "Production"
dotnet user-secrets set "SmsGateway:PartnerId" "18082"
dotnet user-secrets set "SmsGateway:SenderId" "SpaceKc"
dotnet user-secrets set "SmsGateway:ApiKey" "<YOUR_ADVANTA_API_KEY>"`}</pre>
        </div>
      </div>

      {/* Recent Token SMS Delivery Logs */}
      <div style={{ background: "var(--ml-surface-card)", borderRadius: 14, border: "1px solid var(--ml-border)", overflow: "hidden" }}>
        <div style={{ padding: "16px 20px", borderBottom: "1px solid var(--ml-surface-soft)", display: "flex", justifyContent: "space-between", alignItems: "center" }}>
          <h3 style={{ margin: 0, fontSize: 15, fontWeight: 800, color: "var(--ml-text-primary)" }}>Recent SMS Delivery Records</h3>
          <span style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>{smsLogs.length} records</span>
        </div>
        {smsLogs.length === 0 ? (
          <div style={{ padding: 28, textAlign: "center", fontSize: 13, color: "var(--ml-text-dim)" }}>
            No automated token SMS deliveries logged yet.
          </div>
        ) : (
          <div style={{ overflowX: "auto" }}>
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12, textAlign: "left" }}>
              <thead>
                <tr style={{ background: "var(--ml-surface-tint)", borderBottom: "1px solid var(--ml-border)", color: "var(--ml-text-secondary)" }}>
                  <th style={{ padding: "10px 16px" }}>Recipient</th>
                  <th style={{ padding: "10px 16px" }}>Gateway Ref</th>
                  <th style={{ padding: "10px 16px" }}>Message</th>
                  <th style={{ padding: "10px 16px" }}>Status</th>
                  <th style={{ padding: "10px 16px" }}>Sent At</th>
                </tr>
              </thead>
              <tbody>
                {smsLogs.map((l) => (
                  <tr key={l.id} style={{ borderBottom: "1px solid var(--ml-surface-soft)" }}>
                    <td style={{ padding: "10px 16px", fontWeight: 700, color: "var(--ml-text-primary)" }}>{l.recipientPhone}</td>
                    <td style={{ padding: "10px 16px", fontFamily: "monospace", color: "var(--ml-accent-link)" }}>{l.gatewayRef || "—"}</td>
                    <td style={{ padding: "10px 16px", color: "var(--ml-text-secondary)", maxWidth: 380 }}>{l.messageBody}</td>
                    <td style={{ padding: "10px 16px" }}>
                      <span
                        style={{
                          padding: "2px 8px",
                          borderRadius: 6,
                          fontSize: 11,
                          fontWeight: 700,
                          background: l.status === "Delivered" || l.status === "Sent" ? "var(--ml-success-bg)" : "var(--ml-danger-bg)",
                          color: l.status === "Delivered" || l.status === "Sent" ? "var(--ml-success)" : "var(--ml-danger)",
                        }}
                      >
                        {l.status}
                      </span>
                    </td>
                    <td style={{ padding: "10px 16px", color: "var(--ml-text-secondary)", whiteSpace: "nowrap" }}>
                      {new Date(l.sentAt).toLocaleString()}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}
