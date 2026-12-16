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
  const [smsMessage, setSmsMessage] = useState("Maji Ledger Test SMS: Your water vending & SMS gateway is active.");
  const [smsBusy, setSmsBusy] = useState(false);
  const [smsFeedback, setSmsFeedback] = useState<{ ok: boolean; text: string } | null>(null);

  // Daraja OAuth + C2B + STK Test State
  const [darajaBusy, setDarajaBusy] = useState(false);
  const [darajaFeedback, setDarajaFeedback] = useState<{ ok: boolean; text: string } | null>(null);
  const [originUrl, setOriginUrl] = useState("");
  const [publicBaseUrl, setPublicBaseUrl] = useState("https://tl4sj92v-3000.eun1.devtunnels.ms");
  const [stkMeterId, setStkMeterId] = useState("");
  const [stkConfigId, setStkConfigId] = useState("");
  const [stkPhone, setStkPhone] = useState("07");
  const [stkAmount, setStkAmount] = useState("10");
  const [lastAttemptId, setLastAttemptId] = useState("");
  const [copiedKey, setCopiedKey] = useState<string | null>(null);

  // Payment Config Form State
  const [newShortCode, setNewShortCode] = useState("174379");
  const [newDisplayName, setNewDisplayName] = useState("Maji Ledger Daraja Sandbox");
  const [newEnvironment, setNewEnvironment] = useState<"Sandbox" | "Production">("Sandbox");
  const [cfgBusy, setCfgBusy] = useState(false);
  const [cfgFeedback, setCfgFeedback] = useState<{ ok: boolean; text: string } | null>(null);

  useEffect(() => {
    if (typeof window !== "undefined") {
      const origin = window.location.origin;
      setOriginUrl(origin);
      if (origin.startsWith("https://") && !origin.includes("localhost") && !origin.includes("127.0.0.1")) {
        setPublicBaseUrl(origin);
      }
    }
    fetchAll();
  }, []);

  const fetchAll = async () => {
    try {
      setLoading(true);
      const [intRes, logsRes, metersRes, cfgRes] = await Promise.all([
        api.get<IntegrationStatusDto[]>("/api/v1/admin/control/integrations").catch(() => []),
        api.get<SmsDeliveryLogDto[]>("/api/v1/admin/control/integrations/sms-logs?pageSize=20").catch(() => []),
        api.get<WaterMeterDto[]>("/api/v1/water/meters").catch(() => []),
        api.get<PaymentConfigDto[]>("/api/v1/payment-configs").catch(() => []),
      ]);
      setIntegrations(intRes || []);
      setSmsLogs(logsRes || []);
      setMeters(metersRes || []);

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
      }>("/api/v1/admin/control/integrations/test-sms", {
        phoneNumber: smsPhone.trim(),
        message: smsMessage.trim(),
      });
      setSmsFeedback({
        ok: true,
        text: `${res.provider} (${res.environment}): ${res.status}${res.messageId ? ` · Ref: ${res.messageId}` : ""}${res.cost ? ` · Cost: ${res.cost}` : ""}`,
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
          <span style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "#0369a1", background: "#e0f2fe", padding: "3px 8px", borderRadius: 6 }}>
            Infrastructure &amp; Gateways
          </span>
          <h1 style={{ margin: "6px 0 2px", fontSize: 24, fontWeight: 800, color: "#0f172a" }}>
            M-Pesa Daraja, SMS &amp; Hardware Gateways
          </h1>
          <p style={{ margin: 0, fontSize: 13, color: "#64748b" }}>
            Monitor and test Safaricom M-Pesa Daraja (STK Push &amp; C2B), Africa&apos;s Talking SMS delivery, and STS token vending.
          </p>
        </div>

        <button
          onClick={fetchAll}
          style={{ display: "flex", alignItems: "center", gap: 6, padding: "8px 14px", background: "#ffffff", border: "1px solid #cbd5e1", borderRadius: 8, fontSize: 13, fontWeight: 600, color: "#334155", cursor: "pointer" }}
        >
          <RefreshCw size={14} /> Refresh Health
        </button>
      </div>

      {/* Status Cards */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 260px), 1fr))", gap: 16 }}>
        {loading ? (
          <div style={{ padding: 40, textAlign: "center", color: "#64748b", gridColumn: "1 / -1" }}>
            Diagnosing connectors...
          </div>
        ) : integrations.length === 0 ? (
          <div style={{ padding: 40, textAlign: "center", color: "#94a3b8", gridColumn: "1 / -1" }}>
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
                  background: "#ffffff",
                  borderRadius: 12,
                  padding: 20,
                  border: "1px solid #e2e8f0",
                  boxShadow: "0 1px 3px rgba(0,0,0,0.03)",
                  display: "flex",
                  flexDirection: "column",
                  gap: 10,
                }}
              >
                <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", gap: 8 }}>
                  <div>
                    <div style={{ fontSize: 15, fontWeight: 700, color: "#0f172a" }}>{item.name}</div>
                    <div style={{ fontSize: 12, color: "#64748b" }}>{item.type}</div>
                  </div>
                  <span
                    style={{
                      fontSize: 11,
                      fontWeight: 700,
                      padding: "3px 8px",
                      borderRadius: 6,
                      background: isHealthy ? "#dcfce7" : isPlaceholder ? "#fef3c7" : "#fee2e2",
                      color: isHealthy ? "#166534" : isPlaceholder ? "#92400e" : "#991b1b",
                    }}
                  >
                    {item.status}
                  </span>
                </div>

                <div style={{ fontSize: 12, color: "#475569", background: "#f8fafc", padding: "10px 12px", borderRadius: 8, lineHeight: 1.45 }}>
                  {item.details ?? "Operational"}
                </div>

                <div style={{ display: "flex", justifyContent: "space-between", fontSize: 11, color: "#94a3b8", marginTop: 2 }}>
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
        <div style={{ background: "#ffffff", borderRadius: 14, border: "1px solid #e2e8f0", padding: 22, display: "flex", flexDirection: "column", gap: 16 }}>
          <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", gap: 10 }}>
            <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
              <div style={{ width: 38, height: 38, borderRadius: 10, background: "#dcfce7", color: "#15803d", display: "flex", alignItems: "center", justifyContent: "center" }}>
                <Smartphone size={20} />
              </div>
              <div>
                <h2 style={{ margin: 0, fontSize: 16, fontWeight: 800, color: "#0f172a" }}>M-Pesa Daraja Test Bench</h2>
                <p style={{ margin: 0, fontSize: 12, color: "#64748b" }}>Verify OAuth credentials, register C2B URLs, and test STK Push</p>
              </div>
            </div>
          </div>

          {darajaFeedback && (
            <div
              style={{
                padding: "10px 12px",
                borderRadius: 8,
                fontSize: 12,
                background: darajaFeedback.ok ? "#f0fdf4" : "#fef2f2",
                border: darajaFeedback.ok ? "1px solid #bbf7d0" : "1px solid #fecaca",
                color: darajaFeedback.ok ? "#166534" : "#991b1b",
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
              style={{ padding: "8px 12px", borderRadius: 8, border: "1px solid #16a34a", background: "#f0fdf4", color: "#15803d", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
            >
              Test Daraja OAuth
            </button>
            <button
              type="button"
              disabled={darajaBusy}
              onClick={handleRegisterC2B}
              style={{ padding: "8px 12px", borderRadius: 8, border: "1px solid #cbd5e1", background: "#f8fafc", color: "#334155", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
            >
              Register C2B URLs
            </button>
            {lastAttemptId && (
              <button
                type="button"
                disabled={darajaBusy}
                onClick={handleSyncStk}
                style={{ padding: "8px 12px", borderRadius: 8, border: "1px solid #0284c7", background: "#e0f2fe", color: "#0369a1", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
              >
                Sync STK Status
              </button>
            )}
          </div>

          <form onSubmit={handleTestStkPush} style={{ display: "flex", flexDirection: "column", gap: 10, paddingTop: 6, borderTop: "1px solid #f1f5f9" }}>
            <div style={{ fontSize: 12, fontWeight: 700, color: "#334155" }}>Trigger Test STK Push</div>
            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 8 }}>
              <select
                value={stkMeterId}
                onChange={(e) => setStkMeterId(e.target.value)}
                style={{ padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 12 }}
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
                style={{ padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 12 }}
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
                style={{ padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }}
              />
              <input
                type="number"
                min={1}
                value={stkAmount}
                onChange={(e) => setStkAmount(e.target.value)}
                placeholder="KES"
                required
                style={{ padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }}
              />
              <button
                type="submit"
                disabled={darajaBusy || !stkMeterId || !stkConfigId}
                style={{ padding: "8px 14px", borderRadius: 8, border: "none", background: "#16a34a", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
              >
                Send STK
              </button>
            </div>
          </form>
        </div>

        {/* Africa's Talking SMS Test Panel */}
        <div style={{ background: "#ffffff", borderRadius: 14, border: "1px solid #e2e8f0", padding: 22, display: "flex", flexDirection: "column", gap: 16 }}>
          <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
            <div style={{ width: 38, height: 38, borderRadius: 10, background: "#e0f2fe", color: "#0284c7", display: "flex", alignItems: "center", justifyContent: "center" }}>
              <MessageSquare size={20} />
            </div>
            <div>
              <h2 style={{ margin: 0, fontSize: 16, fontWeight: 800, color: "#0f172a" }}>Africa&apos;s Talking SMS Dispatch</h2>
              <p style={{ margin: 0, fontSize: 12, color: "#64748b" }}>Send a live or sandbox test SMS to verify token notifications</p>
            </div>
          </div>

          {smsFeedback && (
            <div
              style={{
                padding: "10px 12px",
                borderRadius: 8,
                fontSize: 12,
                background: smsFeedback.ok ? "#f0fdf4" : "#fef2f2",
                border: smsFeedback.ok ? "1px solid #bbf7d0" : "1px solid #fecaca",
                color: smsFeedback.ok ? "#166534" : "#991b1b",
              }}
            >
              {smsFeedback.text}
            </div>
          )}

          <form onSubmit={handleSendTestSms} style={{ display: "flex", flexDirection: "column", gap: 10 }}>
            <div>
              <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#334155", marginBottom: 4 }}>
                Recipient Phone Number
              </label>
              <input
                type="tel"
                value={smsPhone}
                onChange={(e) => setSmsPhone(e.target.value)}
                placeholder="+254712345678 or 0712345678"
                required
                style={{ width: "100%", padding: "8px 12px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }}
              />
            </div>
            <div>
              <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#334155", marginBottom: 4 }}>
                Test Message
              </label>
              <textarea
                rows={2}
                value={smsMessage}
                onChange={(e) => setSmsMessage(e.target.value)}
                required
                style={{ width: "100%", padding: "8px 12px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13, fontFamily: "inherit" }}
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
                background: "#0284c7",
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
      <div style={{ background: "#ffffff", borderRadius: 14, border: "1px solid #e2e8f0", padding: 22, display: "flex", flexDirection: "column", gap: 14 }}>
        <h3 style={{ margin: 0, fontSize: 15, fontWeight: 800, color: "#0f172a" }}>Paybill / Till ShortCode Configurations</h3>
        {cfgFeedback && (
          <div
            style={{
              padding: "10px 12px",
              borderRadius: 8,
              fontSize: 12,
              background: cfgFeedback.ok ? "#f0fdf4" : "#fef2f2",
              border: cfgFeedback.ok ? "1px solid #bbf7d0" : "1px solid #fecaca",
              color: cfgFeedback.ok ? "#166534" : "#991b1b",
            }}
          >
            {cfgFeedback.text}
          </div>
        )}
        <form onSubmit={handleAddPaymentConfig} style={{ display: "grid", gridTemplateColumns: "140px 1fr 130px auto", gap: 10, alignItems: "end" }}>
          <div>
            <label style={{ display: "block", fontSize: 11, fontWeight: 700, color: "#64748b", marginBottom: 4 }}>ShortCode</label>
            <input
              type="text"
              value={newShortCode}
              onChange={(e) => setNewShortCode(e.target.value)}
              required
              style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }}
            />
          </div>
          <div>
            <label style={{ display: "block", fontSize: 11, fontWeight: 700, color: "#64748b", marginBottom: 4 }}>Display Name</label>
            <input
              type="text"
              value={newDisplayName}
              onChange={(e) => setNewDisplayName(e.target.value)}
              required
              style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }}
            />
          </div>
          <div>
            <label style={{ display: "block", fontSize: 11, fontWeight: 700, color: "#64748b", marginBottom: 4 }}>Environment</label>
            <select
              value={newEnvironment}
              onChange={(e) => setNewEnvironment(e.target.value as "Sandbox" | "Production")}
              style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }}
            >
              <option value="Sandbox">Sandbox</option>
              <option value="Production">Production</option>
            </select>
          </div>
          <button
            type="submit"
            disabled={cfgBusy}
            style={{ padding: "9px 16px", borderRadius: 8, border: "none", background: "#4f46e5", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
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
                  background: c.isActive ? "#f8fafc" : "#f1f5f9",
                  border: "1px solid #e2e8f0",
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
                    style={{ background: "#fee2e2", color: "#991b1b", border: "none", borderRadius: 5, padding: "2px 7px", fontSize: 11, fontWeight: 700, cursor: "pointer" }}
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
      <div style={{ background: "#ffffff", borderRadius: 14, border: "1px solid #e2e8f0", padding: 22, display: "flex", flexDirection: "column", gap: 14 }}>
        <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", flexWrap: "wrap", gap: 10 }}>
          <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
            <Link2 size={18} color="#4f46e5" />
            <h3 style={{ margin: 0, fontSize: 15, fontWeight: 800, color: "#0f172a" }}>Webhook URLs &amp; Secure Credentials Setup</h3>
          </div>
          <div style={{ display: "flex", alignItems: "center", gap: 8, flex: "1 1 280px", maxWidth: 460 }}>
            <label style={{ fontSize: 11, fontWeight: 700, color: "#64748b", whiteSpace: "nowrap" }}>Public HTTPS Base</label>
            <input
              type="url"
              value={publicBaseUrl}
              onChange={(e) => setPublicBaseUrl(e.target.value)}
              placeholder="https://your-tunnel-url.devtunnels.ms"
              style={{ flex: 1, padding: "6px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 12 }}
            />
          </div>
        </div>
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 300px), 1fr))", gap: 10 }}>
          {[
            { key: "stk", label: "Daraja STK Callback URL", value: stkCallbackUrl },
            { key: "val", label: "Daraja C2B Validation URL", value: c2bValidationUrl },
            { key: "conf", label: "Daraja C2B Confirmation URL", value: c2bConfirmUrl },
          ].map((u) => (
            <div key={u.key} style={{ background: "#f8fafc", border: "1px solid #e2e8f0", borderRadius: 8, padding: "10px 12px" }}>
              <div style={{ fontSize: 11, fontWeight: 700, color: "#64748b", marginBottom: 4 }}>{u.label}</div>
              <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", gap: 8 }}>
                <code style={{ fontSize: 11, color: "#0f172a", wordBreak: "break-all" }}>{u.value}</code>
                <button onClick={() => copyText(u.key, u.value)} style={{ background: "none", border: "none", cursor: "pointer", color: "#0284c7", flexShrink: 0 }}>
                  {copiedKey === u.key ? <CheckCircle2 size={14} color="#16a34a" /> : <Copy size={14} />}
                </button>
              </div>
            </div>
          ))}
        </div>

        <div style={{ background: "#0f172a", color: "#e2e8f0", borderRadius: 10, padding: 14, fontSize: 12, fontFamily: "monospace", overflowX: "auto" }}>
          <div style={{ color: "#94a3b8", marginBottom: 6, display: "flex", alignItems: "center", gap: 6 }}>
            <Terminal size={13} /> Run inside Backend/WebAPI to add live keys safely via dotnet user-secrets:
          </div>
          <pre style={{ margin: 0, lineHeight: 1.55 }}>{`dotnet user-secrets set "MpesaDaraja:Enabled" "true"
dotnet user-secrets set "MpesaDaraja:Environment" "Sandbox"
dotnet user-secrets set "MpesaDaraja:ConsumerKey" "<YOUR_CONSUMER_KEY>"
dotnet user-secrets set "MpesaDaraja:ConsumerSecret" "<YOUR_CONSUMER_SECRET>"
dotnet user-secrets set "MpesaDaraja:BusinessShortCode" "174379"
dotnet user-secrets set "MpesaDaraja:Passkey" "<YOUR_DARAJA_PASSKEY>"
dotnet user-secrets set "MpesaDaraja:CallbackUrl" "${stkCallbackUrl}"

dotnet user-secrets set "SmsGateway:Enabled" "true"
dotnet user-secrets set "SmsGateway:Environment" "Sandbox"
dotnet user-secrets set "SmsGateway:Username" "sandbox"
dotnet user-secrets set "SmsGateway:ApiKey" "<YOUR_AFRICASTALKING_API_KEY>"`}</pre>
        </div>
      </div>

      {/* Recent Token SMS Delivery Logs */}
      <div style={{ background: "#ffffff", borderRadius: 14, border: "1px solid #e2e8f0", overflow: "hidden" }}>
        <div style={{ padding: "16px 20px", borderBottom: "1px solid #f1f5f9", display: "flex", justifyContent: "space-between", alignItems: "center" }}>
          <h3 style={{ margin: 0, fontSize: 15, fontWeight: 800, color: "#0f172a" }}>Recent SMS Delivery Records</h3>
          <span style={{ fontSize: 12, color: "#64748b" }}>{smsLogs.length} records</span>
        </div>
        {smsLogs.length === 0 ? (
          <div style={{ padding: 28, textAlign: "center", fontSize: 13, color: "#94a3b8" }}>
            No automated token SMS deliveries logged yet.
          </div>
        ) : (
          <div style={{ overflowX: "auto" }}>
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12, textAlign: "left" }}>
              <thead>
                <tr style={{ background: "#f8fafc", borderBottom: "1px solid #e2e8f0", color: "#475569" }}>
                  <th style={{ padding: "10px 16px" }}>Recipient</th>
                  <th style={{ padding: "10px 16px" }}>Gateway Ref</th>
                  <th style={{ padding: "10px 16px" }}>Message</th>
                  <th style={{ padding: "10px 16px" }}>Status</th>
                  <th style={{ padding: "10px 16px" }}>Sent At</th>
                </tr>
              </thead>
              <tbody>
                {smsLogs.map((l) => (
                  <tr key={l.id} style={{ borderBottom: "1px solid #f1f5f9" }}>
                    <td style={{ padding: "10px 16px", fontWeight: 700, color: "#0f172a" }}>{l.recipientPhone}</td>
                    <td style={{ padding: "10px 16px", fontFamily: "monospace", color: "#0284c7" }}>{l.gatewayRef || "—"}</td>
                    <td style={{ padding: "10px 16px", color: "#475569", maxWidth: 380 }}>{l.messageBody}</td>
                    <td style={{ padding: "10px 16px" }}>
                      <span
                        style={{
                          padding: "2px 8px",
                          borderRadius: 6,
                          fontSize: 11,
                          fontWeight: 700,
                          background: l.status === "Delivered" || l.status === "Sent" ? "#dcfce7" : "#fee2e2",
                          color: l.status === "Delivered" || l.status === "Sent" ? "#166534" : "#991b1b",
                        }}
                      >
                        {l.status}
                      </span>
                    </td>
                    <td style={{ padding: "10px 16px", color: "#64748b", whiteSpace: "nowrap" }}>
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
