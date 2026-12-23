"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import type { WaterMeterDto } from "@/types/domain";
import {
  Zap,
  ShieldAlert,
  RotateCcw,
  Copy,
  CheckCircle2,
  AlertCircle,
  Loader2,
  Gauge,
} from "lucide-react";

interface StsVendResult {
  token: string;
  meterCode: string;
  tariff?: string | null;
  serviceCharge?: number | null;
  vendingAmount?: number | null;
  vendingQuantity?: number | null;
  mode: string;
  smsSent?: boolean;
  smsReference?: string | null;
  smsError?: string | null;
}

export default function StsLiveVendingPanel({ onTokenIssued }: { onTokenIssued?: () => void }) {
  const [stsStatus, setStsStatus] = useState<{ enabled: boolean; mode: string } | null>(null);
  const [meters, setMeters] = useState<WaterMeterDto[]>([]);
  const [meterCode, setMeterCode] = useState("0152110203170");
  const [vendingType, setVendingType] = useState<0 | 1>(1); // 1 = quantity m³, 0 = amount KES
  const [amountOrQuantity, setAmountOrQuantity] = useState("1");
  const [recipientPhone, setRecipientPhone] = useState("");

  const [loading, setLoading] = useState(false);
  const [maintLoading, setMaintLoading] = useState<"credit" | "tamper" | null>(null);
  const [error, setError] = useState("");
  const [result, setResult] = useState<StsVendResult | null>(null);
  const [maintResult, setMaintResult] = useState<{ type: string; token: string; meter: string } | null>(null);
  const [copied, setCopied] = useState<string | null>(null);

  useEffect(() => {
    api.get<{ enabled: boolean; mode: string }>("/api/v1/tokens/sts/status")
      .then(setStsStatus)
      .catch(() => {});

    api.get<WaterMeterDto[]>("/api/v1/water/meters")
      .then((list) => {
        setMeters(list);
        if (list.length > 0 && !list.some((m) => m.meterNumber === "0152110203170")) {
          setMeterCode(list[0].meterNumber);
        }
      })
      .catch(() => {});
  }, []);

  const copyToken = (val: string, key: string) => {
    navigator.clipboard.writeText(val);
    setCopied(key);
    setTimeout(() => setCopied(null), 2000);
  };

  const handleVend = async (e: React.FormEvent) => {
    e.preventDefault();
    setLoading(true);
    setError("");
    setResult(null);
    try {
      const res = await api.post<StsVendResult>("/api/v1/tokens/sts/vend", {
        meterNumber: meterCode.trim(),
        amountOrQuantity: Number(amountOrQuantity),
        vendingType,
        recipientPhone: recipientPhone.trim() || null,
      });
      setResult(res);
      onTokenIssued?.();
    } catch (err: any) {
      setError(err?.message || "Failed to generate STS token");
    } finally {
      setLoading(false);
    }
  };

  const handleMaintenanceToken = async (kind: "credit" | "tamper") => {
    if (!meterCode.trim()) {
      setError("Enter a meter code first.");
      return;
    }
    setMaintLoading(kind);
    setError("");
    setMaintResult(null);
    try {
      const endpoint =
        kind === "credit" ? "/api/v1/tokens/sts/clear-credit" : "/api/v1/tokens/sts/clear-tamper";
      const res = await api.post<{ meterNumber: string; token: string }>(endpoint, {
        meterNumber: meterCode.trim(),
      });
      setMaintResult({
        type: kind === "credit" ? "Clear Meter Credit Token" : "Clear Meter Tamper Sign Token",
        token: res.token,
        meter: res.meterNumber,
      });
      onTokenIssued?.();
    } catch (err: any) {
      setError(err?.message || `Failed to generate ${kind} token`);
    } finally {
      setMaintLoading(null);
    }
  };

  const isLive = stsStatus?.mode === "Live";

  return (
    <div
      style={{
        background: "var(--ml-surface-card)",
        borderRadius: 18,
        border: "1px solid var(--ml-input-border)",
        boxShadow: "0 8px 24px -6px rgba(11,37,69,0.14)",
        padding: 24,
      }}
    >
      <div
        style={{
          display: "flex",
          justifyContent: "space-between",
          alignItems: "center",
          flexWrap: "wrap",
          gap: 12,
          marginBottom: 18,
          paddingBottom: 14,
          borderBottom: "1px solid var(--ml-surface-soft)",
        }}
      >
        <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
          <div
            style={{
              width: 38,
              height: 38,
              borderRadius: 10,
              background: "linear-gradient(135deg, #0B2545, #12345C)",
              display: "flex",
              alignItems: "center",
              justifyContent: "center",
              color: "#fff",
            }}
          >
            <Zap size={18} />
          </div>
          <div>
            <h2 style={{ fontSize: 16, fontWeight: 800, color: "var(--ml-text-primary)", margin: 0 }}>
              Direct STS Token Vending &amp; Maintenance
            </h2>
            <p style={{ fontSize: 12, color: "var(--ml-text-secondary)", margin: "2px 0 0" }}>
              Generate recharge, clear-credit, and clear-tamper 20-digit STS tokens directly from MajiLedger
            </p>
          </div>
        </div>

        <span
          style={{
            padding: "5px 12px",
            borderRadius: 20,
            fontSize: 11,
            fontWeight: 800,
            background: isLive ? "var(--ml-success-bg)" : "var(--ml-cream)",
            color: isLive ? "var(--ml-success)" : "var(--ml-amber-text)",
            border: `1px solid ${isLive ? "var(--ml-success-border)" : "#F2A93B"}`,
          }}
        >
          {isLive ? "● Live STS API Connected" : "● Placeholder Mode"}
        </span>
      </div>

      {error && (
        <div
          style={{
            display: "flex",
            alignItems: "center",
            gap: 8,
            padding: "10px 14px",
            background: "var(--ml-danger-bg)",
            border: "1px solid var(--ml-danger-border)",
            borderRadius: 10,
            color: "var(--ml-danger)",
            fontSize: 13,
            marginBottom: 16,
          }}
        >
          <AlertCircle size={16} style={{ flexShrink: 0 }} />
          <span>{error}</span>
        </div>
      )}

      <div
        style={{
          display: "grid",
          gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))",
          gap: 20,
        }}
      >
        {/* ── Left: Recharge Token Vending ── */}
        <form
          onSubmit={handleVend}
          style={{
            background: "var(--ml-surface-tint)",
            borderRadius: 14,
            padding: 18,
            border: "1px solid var(--ml-border)",
            display: "flex",
            flexDirection: "column",
            gap: 12,
          }}
        >
          <div style={{ fontSize: 12, fontWeight: 800, color: "var(--ml-text-primary)", textTransform: "uppercase", letterSpacing: "0.06em" }}>
            1. Vend Water Recharge Token
          </div>

          <div>
            <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 4 }}>
              Meter Code *
            </label>
            <div style={{ display: "flex", gap: 8 }}>
              <input
                type="text"
                required
                value={meterCode}
                onChange={(e) => setMeterCode(e.target.value)}
                placeholder="e.g. 0152110203170"
                style={{
                  flex: 1,
                  padding: "9px 12px",
                  borderRadius: 8,
                  border: "1.5px solid var(--ml-input-border)",
                  fontSize: 13,
                  fontFamily: "monospace",
                  background: "var(--ml-surface-card)",
                  color: "var(--ml-text-primary)",
                }}
              />
              {meters.length > 0 && (
                <select
                  value=""
                  onChange={(e) => {
                    if (e.target.value) setMeterCode(e.target.value);
                  }}
                  style={{
                    padding: "9px 10px",
                    borderRadius: 8,
                    border: "1.5px solid var(--ml-input-border)",
                    fontSize: 12,
                    background: "var(--ml-surface-card)",
                    color: "var(--ml-text-secondary)",
                    maxWidth: 150,
                  }}
                >
                  <option value="">Pick Meter...</option>
                  {meters.map((m) => (
                    <option key={m.id} value={m.meterNumber}>
                      {m.meterNumber}
                    </option>
                  ))}
                </select>
              )}
            </div>
          </div>

          <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
            <div>
              <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 4 }}>
                Vend By
              </label>
              <select
                value={vendingType}
                onChange={(e) => setVendingType(Number(e.target.value) as 0 | 1)}
                style={{
                  width: "100%",
                  padding: "9px 10px",
                  borderRadius: 8,
                  border: "1.5px solid var(--ml-input-border)",
                  fontSize: 13,
                  background: "var(--ml-surface-card)",
                  color: "var(--ml-text-primary)",
                }}
              >
                <option value={1}>Quantity (m³)</option>
                <option value={0}>Amount (KES)</option>
              </select>
            </div>
            <div>
              <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 4 }}>
                {vendingType === 1 ? "Water (m³) *" : "Amount (KES) *"}
              </label>
              <input
                type="number"
                step="0.001"
                min="0.001"
                required
                value={amountOrQuantity}
                onChange={(e) => setAmountOrQuantity(e.target.value)}
                style={{
                  width: "100%",
                  padding: "9px 12px",
                  borderRadius: 8,
                  border: "1.5px solid var(--ml-input-border)",
                  fontSize: 13,
                  background: "var(--ml-surface-card)",
                  color: "var(--ml-text-primary)",
                }}
              />
            </div>
          </div>

          <div>
            <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 4 }}>
              Send Token via SMS (Optional)
            </label>
            <input
              type="tel"
              placeholder="e.g. 0712345678 or +254..."
              value={recipientPhone}
              onChange={(e) => setRecipientPhone(e.target.value)}
              style={{
                width: "100%",
                padding: "9px 12px",
                borderRadius: 8,
                border: "1.5px solid var(--ml-input-border)",
                fontSize: 13,
                background: "var(--ml-surface-card)",
                color: "var(--ml-text-primary)",
              }}
            />
          </div>

          <button
            type="submit"
            disabled={loading}
            style={{
              display: "flex",
              alignItems: "center",
              justifyContent: "center",
              gap: 8,
              padding: "10px 16px",
              borderRadius: 10,
              border: "none",
              background: "linear-gradient(135deg, #0B2545, #12345C)",
              color: "#fff",
              fontSize: 13,
              fontWeight: 700,
              cursor: loading ? "wait" : "pointer",
              marginTop: 4,
            }}
          >
            {loading ? <Loader2 size={15} className="animate-spin" /> : <Zap size={15} />}
            {loading ? "Generating STS Token..." : "Generate Water Token"}
          </button>

          {result && (
            <div
              style={{
                background: "var(--ml-success-bg)",
                border: "1.5px solid var(--ml-success-border)",
                borderRadius: 12,
                padding: 14,
                marginTop: 4,
              }}
            >
              <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 6 }}>
                <span style={{ fontSize: 11, fontWeight: 800, color: "var(--ml-success)", textTransform: "uppercase" }}>
                  Token Issued ({result.mode})
                </span>
                <button
                  type="button"
                  onClick={() => copyToken(result.token, "vend")}
                  style={{
                    display: "inline-flex",
                    alignItems: "center",
                    gap: 4,
                    padding: "4px 10px",
                    borderRadius: 6,
                    border: "1px solid var(--ml-success-border)",
                    background: "var(--ml-surface-card)",
                    color: "var(--ml-success)",
                    fontSize: 11,
                    fontWeight: 700,
                    cursor: "pointer",
                  }}
                >
                  {copied === "vend" ? <CheckCircle2 size={12} /> : <Copy size={12} />}
                  {copied === "vend" ? "Copied" : "Copy"}
                </button>
              </div>
              <div
                style={{
                  fontFamily: "monospace",
                  fontSize: 18,
                  fontWeight: 900,
                  color: "var(--ml-success)",
                  letterSpacing: "1px",
                }}
              >
                {result.token}
              </div>
              {(result.vendingAmount != null || result.vendingQuantity != null || result.tariff) && (
                <div style={{ fontSize: 11, color: "var(--ml-success)", marginTop: 6, display: "flex", gap: 12, flexWrap: "wrap" }}>
                  {result.vendingQuantity != null && <span>Qty: {result.vendingQuantity} m³</span>}
                  {result.vendingAmount != null && <span>Amount: KES {result.vendingAmount}</span>}
                  {result.tariff && <span>Tariff: {result.tariff}</span>}
                </div>
              )}
              {result.smsSent && (
                <div style={{ fontSize: 11, color: "var(--ml-success)", marginTop: 6, fontWeight: 600 }}>
                  ✓ SMS dispatched {result.smsReference ? `(${result.smsReference})` : ""}
                </div>
              )}
              {result.smsError && (
                <div style={{ fontSize: 11, color: "var(--ml-danger)", marginTop: 6 }}>
                  SMS warning: {result.smsError}
                </div>
              )}
            </div>
          )}
        </form>

        {/* ── Right: Maintenance Tokens (Clear Credit & Clear Tamper) ── */}
        <div
          style={{
            background: "var(--ml-surface-tint)",
            borderRadius: 14,
            padding: 18,
            border: "1px solid var(--ml-border)",
            display: "flex",
            flexDirection: "column",
            gap: 12,
          }}
        >
          <div style={{ fontSize: 12, fontWeight: 800, color: "var(--ml-text-secondary)", textTransform: "uppercase", letterSpacing: "0.06em" }}>
            2. Maintenance &amp; Reset Tokens
          </div>
          <p style={{ fontSize: 12, color: "var(--ml-text-secondary)", margin: 0, lineHeight: 1.5 }}>
            Generate official STS engineering tokens for meter <strong style={{ color: "var(--ml-text-primary)", background: "var(--ml-surface-card)" }}>{meterCode || "—"}</strong> to clear tamper flags or reset credit before reassignment.
          </p>

          <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
            <button
              type="button"
              disabled={maintLoading !== null}
              onClick={() => handleMaintenanceToken("tamper")}
              style={{
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
                gap: 6,
                padding: "11px 12px",
                borderRadius: 10,
                border: "1.5px solid #F2A93B",
                background: "var(--ml-cream)",
                color: "var(--ml-amber-text)",
                fontSize: 12,
                fontWeight: 700,
                cursor: maintLoading ? "wait" : "pointer",
              }}
            >
              <ShieldAlert size={15} />
              {maintLoading === "tamper" ? "Generating..." : "Clear Tamper"}
            </button>

            <button
              type="button"
              disabled={maintLoading !== null}
              onClick={() => handleMaintenanceToken("credit")}
              style={{
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
                gap: 6,
                padding: "11px 12px",
                borderRadius: 10,
                border: "1.5px solid var(--ml-danger-border)",
                background: "var(--ml-danger-bg)",
                color: "var(--ml-danger)",
                fontSize: 12,
                fontWeight: 700,
                cursor: maintLoading ? "wait" : "pointer",
              }}
            >
              <RotateCcw size={15} />
              {maintLoading === "credit" ? "Generating..." : "Clear Credit"}
            </button>
          </div>

          {maintResult && (
            <div
              style={{
                background: "var(--ml-surface-card)",
                border: "1.5px solid var(--ml-input-border)",
                borderRadius: 12,
                padding: 14,
              }}
            >
              <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 6 }}>
                <span style={{ fontSize: 11, fontWeight: 800, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>
                  {maintResult.type}
                </span>
                <button
                  type="button"
                  onClick={() => copyToken(maintResult.token, "maint")}
                  style={{
                    display: "inline-flex",
                    alignItems: "center",
                    gap: 4,
                    padding: "4px 10px",
                    borderRadius: 6,
                    border: "1px solid var(--ml-input-border)",
                    background: "var(--ml-surface-tint)",
                    color: "var(--ml-text-primary)",
                    fontSize: 11,
                    fontWeight: 700,
                    cursor: "pointer",
                  }}
                >
                  {copied === "maint" ? <CheckCircle2 size={12} /> : <Copy size={12} />}
                  {copied === "maint" ? "Copied" : "Copy"}
                </button>
              </div>
              <div style={{ fontFamily: "monospace", fontSize: 18, fontWeight: 900, color: "var(--ml-text-primary)", letterSpacing: "1px" }}>
                {maintResult.token}
              </div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", marginTop: 4 }}>
                <Gauge size={11} style={{ verticalAlign: "middle", marginRight: 4 }} />
                Enter on CIU keypad for meter {maintResult.meter} and press ↵
              </div>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
