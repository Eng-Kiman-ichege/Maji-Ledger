"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import type { GeneratedTokenLogDto } from "@/types/domain";
import StsLiveVendingPanel from "@/components/water/StsLiveVendingPanel";
import {
  Key,
  Copy,
  CheckCircle2,
  Clock,
  AlertTriangle,
  Search,
  RefreshCw,
} from "lucide-react";

export default function WaterTokensPage() {
  const [tokens, setTokens] = useState<GeneratedTokenLogDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [search, setSearch] = useState("");
  const [statusFilter, setStatusFilter] = useState("");
  const [kindFilter, setKindFilter] = useState("");
  const [copiedId, setCopiedId] = useState<string | null>(null);

  useEffect(() => {
    loadTokens();
  }, [statusFilter, kindFilter]);

  const loadTokens = async () => {
    setLoading(true);
    setLoadError(null);
    try {
      const params = new URLSearchParams();
      if (statusFilter) params.append("status", statusFilter);
      if (kindFilter) params.append("tokenKind", kindFilter);
      const query = params.toString();
      const res = await api.get<GeneratedTokenLogDto[]>(
        `/api/v1/tokens/generated${query ? `?${query}` : ""}`
      );
      setTokens(res);
    } catch (err: any) {
      setLoadError(
        err?.message ||
          "Unable to load generated tokens. Please verify the backend server is running."
      );
    } finally {
      setLoading(false);
    }
  };

  const handleCopy = (token: string, id: string) => {
    navigator.clipboard.writeText(token);
    setCopiedId(id);
    setTimeout(() => setCopiedId(null), 2000);
  };

  const filtered = tokens.filter((t) => {
    const q = search.trim().toLowerCase();
    if (!q) return true;
    return (
      (t.tokenValue && t.tokenValue.toLowerCase().includes(q)) ||
      t.meterNumber.toLowerCase().includes(q) ||
      (t.propertyName && t.propertyName.toLowerCase().includes(q)) ||
      (t.unitNumber && t.unitNumber.toLowerCase().includes(q)) ||
      (t.phoneNumber && t.phoneNumber.toLowerCase().includes(q)) ||
      t.reference.toLowerCase().includes(q) ||
      (t.customerName && t.customerName.toLowerCase().includes(q))
    );
  });

  const totalGenerated = tokens.filter((t) => Boolean(t.tokenValue)).length;
  const deliveredCount = tokens.filter((t) => t.status === "Delivered").length;
  const liveCount = tokens.filter((t) => t.vendingMode === "Live").length;
  const totalUnits = tokens.reduce((sum, t) => sum + Number(t.unitsCalculated || 0), 0);
  const totalAmount = tokens.reduce((sum, t) => sum + Number(t.amount || 0), 0);
  const pendingCount = tokens.filter((t) => t.status === "Pending").length;
  const failedCount = tokens.filter((t) => t.status === "Failed").length;
  const deliveryPct = totalGenerated > 0 ? Math.round((deliveredCount / totalGenerated) * 100) : 0;

  return (
    <div style={{ padding: "28px 32px", maxWidth: 1440, margin: "0 auto", display: "flex", flexDirection: "column", gap: 24, paddingBottom: 40 }}>
      {/* ── HERO BANNER ── */}
      <div
        style={{
          background: "linear-gradient(135deg, #071A33 0%, #0B2545 55%, #12345C 100%)",
          borderRadius: 20,
          padding: "32px 36px",
          position: "relative",
          overflow: "hidden",
          color: "#ffffff",
          boxShadow: "0 10px 30px -10px rgba(11,37,69,0.4)",
        }}
      >
        <div style={{ position: "absolute", right: -50, top: -50, width: 220, height: 220, borderRadius: "50%", background: "rgba(255,255,255,0.06)", pointerEvents: "none" }} />
        <div style={{ position: "absolute", right: 80, bottom: -60, width: 160, height: 160, borderRadius: "50%", background: "rgba(255,255,255,0.08)", pointerEvents: "none" }} />

        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", flexWrap: "wrap", gap: 16, position: "relative" }}>
          <div>
            <div style={{ display: "flex", alignItems: "center", gap: 10, marginBottom: 8 }}>
              <div style={{ background: "rgba(255,255,255,0.15)", borderRadius: 8, padding: "5px 12px", fontSize: 11, fontWeight: 700, letterSpacing: "0.08em", textTransform: "uppercase" }}>
                💧 MajiLedger
              </div>
              <div style={{ background: "rgba(242,169,59,0.22)", borderRadius: 6, padding: "4px 10px", fontSize: 11, fontWeight: 800, border: "1px solid rgba(255,255,255,0.2)" }}>
                STS Vending Hub
              </div>
            </div>
            <h1 style={{ fontSize: "clamp(22px, 3vw, 30px)", fontWeight: 900, margin: "0 0 6px", letterSpacing: "-0.5px" }}>
              STS 20-Digit Token Dispatch &amp; History
            </h1>
            <p style={{ fontSize: 14, color: "rgba(255,255,255,0.75)", margin: 0 }}>
              Every generated water token (direct STS vending, meter maintenance tokens, and Scan-to-Pay/M-Pesa purchases) with full meter and unit breakdown.
            </p>
          </div>
        </div>

        {/* Quick stat pills */}
        <div style={{ display: "flex", gap: 14, marginTop: 24, flexWrap: "wrap", position: "relative" }}>
          {[
            { label: "Tokens Generated", value: totalGenerated, icon: "🔑" },
            { label: "Live STS Hardware", value: liveCount, icon: "⚡" },
            { label: "Units Issued (m³)", value: totalUnits.toFixed(2), icon: "💧" },
            { label: "Total Value", value: `KES ${totalAmount.toLocaleString("en-KE", { maximumFractionDigits: 0 })}`, icon: "💰" },
            { label: "SMS Delivered", value: `${deliveredCount} (${deliveryPct}%)`, icon: "📲" },
          ].map((s) => (
            <div
              key={s.label}
              style={{
                background: "rgba(255,255,255,0.1)",
                backdropFilter: "blur(8px)",
                border: "1px solid rgba(255,255,255,0.15)",
                borderRadius: 12,
                padding: "8px 16px",
                display: "flex",
                flexDirection: "column",
                gap: 2,
                minWidth: 130,
              }}
            >
              <span style={{ fontSize: 9, fontWeight: 700, letterSpacing: "0.08em", textTransform: "uppercase", color: "rgba(255,255,255,0.65)" }}>
                {s.icon} {s.label}
              </span>
              <span style={{ fontSize: 19, fontWeight: 900, lineHeight: 1.2 }}>{s.value}</span>
            </div>
          ))}
        </div>
      </div>

      {/* ── KPI CARDS ── */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(260px, 1fr))", gap: 18 }}>
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, padding: 22, border: "1px solid var(--ml-border)", boxShadow: "0 4px 18px -4px rgba(0,0,0,0.06)" }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", marginBottom: 12 }}>
            <div>
              <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-accent-link)", textTransform: "uppercase", letterSpacing: "0.07em" }}>
                Total Generated Tokens
              </div>
              <div style={{ fontSize: 28, fontWeight: 900, color: "var(--ml-text-primary)", lineHeight: 1.1, marginTop: 4 }}>
                {totalGenerated}
              </div>
              <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 2 }}>
                {liveCount} via live STS server · {totalGenerated - liveCount} local/payment
              </div>
            </div>
            <div style={{ background: "var(--ml-surface-soft)", borderRadius: 12, padding: "10px 12px", border: "1px solid var(--ml-input-border)" }}>
              <CheckCircle2 size={22} color="var(--ml-accent-link)" />
            </div>
          </div>
          <div style={{ background: "var(--ml-surface-soft)", borderRadius: 8, padding: "8px 12px", fontSize: 12, color: "var(--ml-text-primary)", fontWeight: 600 }}>
            All vended tokens are automatically logged here
          </div>
        </div>

        <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, padding: 22, border: `1px solid ${pendingCount > 0 ? "#F2A93B" : "var(--ml-border)"}`, boxShadow: "0 4px 18px -4px rgba(0,0,0,0.06)" }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", marginBottom: 12 }}>
            <div>
              <div style={{ fontSize: 11, fontWeight: 700, color: pendingCount > 0 ? "var(--ml-amber-text)" : "var(--ml-success)", textTransform: "uppercase", letterSpacing: "0.07em" }}>
                Pending SMS Delivery
              </div>
              <div style={{ fontSize: 28, fontWeight: 900, color: pendingCount > 0 ? "var(--ml-amber-text)" : "var(--ml-text-primary)", lineHeight: 1.1, marginTop: 4 }}>
                {pendingCount} <span style={{ fontSize: 16, color: "var(--ml-text-secondary)" }}>Queued</span>
              </div>
              <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 2 }}>
                {pendingCount > 0 ? "Tokens queued for SMS dispatch" : "SMS outbound queue empty"}
              </div>
            </div>
            <div style={{ background: pendingCount > 0 ? "var(--ml-cream)" : "var(--ml-success-bg)", borderRadius: 12, padding: "10px 12px", border: `1px solid ${pendingCount > 0 ? "#F2A93B" : "var(--ml-success-border)"}` }}>
              <Clock size={22} color={pendingCount > 0 ? "var(--ml-amber-text)" : "var(--ml-success)"} />
            </div>
          </div>
          <div style={{ background: pendingCount > 0 ? "var(--ml-cream)" : "var(--ml-success-bg)", borderRadius: 8, padding: "8px 12px", fontSize: 12, color: pendingCount > 0 ? "var(--ml-amber-text)" : "var(--ml-success)", fontWeight: 600 }}>
            {pendingCount > 0 ? "Waiting for SMS gateway delivery" : "No queued outbound SMS"}
          </div>
        </div>

        <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, padding: 22, border: `1px solid ${failedCount > 0 ? "var(--ml-danger-border)" : "var(--ml-border)"}`, boxShadow: "0 4px 18px -4px rgba(0,0,0,0.06)" }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", marginBottom: 12 }}>
            <div>
              <div style={{ fontSize: 11, fontWeight: 700, color: failedCount > 0 ? "var(--ml-danger-accent)" : "var(--ml-success)", textTransform: "uppercase", letterSpacing: "0.07em" }}>
                Failed Generations
              </div>
              <div style={{ fontSize: 28, fontWeight: 900, color: failedCount > 0 ? "var(--ml-danger-accent)" : "var(--ml-text-primary)", lineHeight: 1.1, marginTop: 4 }}>
                {failedCount} <span style={{ fontSize: 16, color: "var(--ml-text-secondary)" }}>Alerts</span>
              </div>
              <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 2 }}>
                {failedCount > 0 ? "Tokens needing manual intervention" : "Zero token vending generation failures"}
              </div>
            </div>
            <div style={{ background: failedCount > 0 ? "var(--ml-danger-bg)" : "var(--ml-success-bg)", borderRadius: 12, padding: "10px 12px", border: `1px solid ${failedCount > 0 ? "var(--ml-danger-border)" : "var(--ml-success-border)"}` }}>
              {failedCount > 0 ? <AlertTriangle size={22} color="var(--ml-danger-accent)" /> : <CheckCircle2 size={22} color="var(--ml-success)" />}
            </div>
          </div>
          <div style={{ background: failedCount > 0 ? "var(--ml-danger-bg)" : "var(--ml-success-bg)", borderRadius: 8, padding: "8px 12px", fontSize: 12, color: failedCount > 0 ? "var(--ml-danger)" : "var(--ml-success)", fontWeight: 600 }}>
            {failedCount > 0 ? "Check security server STS key derivation" : "STS token generation healthy"}
          </div>
        </div>
      </div>

      {/* ── DIRECT STS VENDING & MAINTENANCE HUB ── */}
      <StsLiveVendingPanel onTokenIssued={loadTokens} />

      {loadError && (
        <div
          style={{
            background: "var(--ml-danger-bg)",
            border: "1px solid var(--ml-danger-border)",
            borderRadius: 12,
            padding: "12px 16px",
            display: "flex",
            alignItems: "center",
            justifyContent: "space-between",
            gap: 12,
            flexWrap: "wrap",
            color: "var(--ml-danger)",
            fontSize: 13,
            fontWeight: 600,
          }}
        >
          <span>{loadError}</span>
          <button
            type="button"
            onClick={loadTokens}
            style={{
              background: "var(--ml-danger-accent)",
              color: "#ffffff",
              border: "none",
              borderRadius: 8,
              padding: "6px 12px",
              fontSize: 12,
              fontWeight: 700,
              cursor: "pointer",
            }}
          >
            Retry
          </button>
        </div>
      )}

      {/* ── FILTER & SEARCH BAR ── */}
      <div
        style={{
          background: "var(--ml-surface-card)",
          borderRadius: 14,
          padding: "16px 20px",
          border: "1px solid var(--ml-border)",
          boxShadow: "0 2px 10px -2px rgba(0,0,0,0.04)",
          display: "flex",
          gap: 12,
          flexWrap: "wrap",
          alignItems: "center",
          justifyContent: "space-between",
        }}
      >
        <div style={{ display: "flex", gap: 10, alignItems: "center", flexWrap: "wrap", flex: 1 }}>
          <div style={{ position: "relative", flex: 1, minWidth: 240 }}>
            <Search
              size={15}
              style={{ position: "absolute", left: 12, top: "50%", transform: "translateY(-50%)", color: "var(--ml-text-dim)" }}
            />
            <input
              type="text"
              placeholder="Search by token code, meter #, apartment/unit, or reference..."
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              style={{
                width: "100%",
                padding: "9px 14px 9px 36px",
                borderRadius: 8,
                border: "1.5px solid var(--ml-border)",
                fontSize: 13,
                outline: "none",
                background: "var(--ml-surface-tint)",
                color: "var(--ml-text-primary)",
                boxSizing: "border-box",
              }}
            />
          </div>

          <select
            value={kindFilter}
            onChange={(e) => setKindFilter(e.target.value)}
            style={{
              padding: "8px 12px",
              borderRadius: 8,
              border: "1.5px solid var(--ml-border)",
              fontSize: 13,
              outline: "none",
              background: "var(--ml-surface-tint)",
              color: "var(--ml-text-primary)",
              cursor: "pointer",
            }}
          >
            <option value="">All Token Types</option>
            <option value="Recharge">Direct STS Recharge</option>
            <option value="PaymentVend">Scan-to-Pay / M-Pesa Vend</option>
            <option value="ClearCredit">Clear Credit Token</option>
            <option value="ClearTamper">Clear Tamper Token</option>
          </select>

          <select
            value={statusFilter}
            onChange={(e) => setStatusFilter(e.target.value)}
            style={{
              padding: "8px 12px",
              borderRadius: 8,
              border: "1.5px solid var(--ml-border)",
              fontSize: 13,
              outline: "none",
              background: "var(--ml-surface-tint)",
              color: "var(--ml-text-primary)",
              cursor: "pointer",
            }}
          >
            <option value="">All Statuses</option>
            <option value="Generated">Generated</option>
            <option value="Delivered">Delivered</option>
            <option value="Pending">Pending</option>
            <option value="Failed">Failed</option>
          </select>

          <button
            onClick={loadTokens}
            style={{
              display: "inline-flex",
              alignItems: "center",
              gap: 6,
              padding: "8px 14px",
              background: "var(--ml-surface-tint)",
              border: "1.5px solid var(--ml-border)",
              borderRadius: 8,
              fontSize: 13,
              fontWeight: 600,
              cursor: "pointer",
              color: "var(--ml-text-secondary)",
            }}
          >
            <RefreshCw size={13} /> Refresh
          </button>
        </div>

        <div style={{ fontSize: 13, color: "var(--ml-text-secondary)", fontWeight: 600 }}>
          Showing <span style={{ color: "var(--ml-text-primary)", fontWeight: 800 }}>{filtered.length}</span> tokens
        </div>
      </div>

      {/* Table */}
      <div
        style={{
          background: "var(--ml-surface-card)",
          borderRadius: 12,
          border: "1px solid var(--ml-border)",
          overflow: "hidden",
        }}
      >
        {loading ? (
          <div style={{ padding: 48, textAlign: "center", color: "var(--ml-text-secondary)" }}>Loading generated tokens log...</div>
        ) : filtered.length === 0 ? (
          <div style={{ padding: 48, textAlign: "center" }}>
            <Key size={40} style={{ color: "#C9D6E5", margin: "0 auto 12px" }} />
            <div style={{ fontSize: 16, fontWeight: 600, color: "var(--ml-text-secondary)" }}>No tokens found</div>
            <div style={{ fontSize: 14, color: "var(--ml-text-secondary)", marginTop: 4 }}>
              Generate a token above or from the Water Meters page and it will appear here immediately.
            </div>
          </div>
        ) : (
          <div style={{ overflowX: "auto" }}>
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 14 }}>
              <thead>
                <tr style={{ background: "var(--ml-surface-tint)", borderBottom: "1px solid var(--ml-border)", textAlign: "left" }}>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>STS Token Code & Type</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>Meter & Apartment</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>Units & Rate</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>Issued By / Channel</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>Generated At</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>Status</th>
                </tr>
              </thead>
              <tbody>
                {filtered.map((t) => (
                  <tr key={t.id} style={{ borderBottom: "1px solid var(--ml-surface-soft)" }}>
                    <td style={{ padding: "14px 16px" }}>
                      {t.tokenValue ? (
                        <div>
                          <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
                            <code
                              style={{
                                fontSize: 13,
                                fontWeight: 700,
                                color: "var(--ml-text-primary)",
                                background: "var(--ml-surface-soft)",
                                padding: "4px 8px",
                                borderRadius: 4,
                                letterSpacing: "0.05em",
                              }}
                            >
                              {t.tokenValue}
                            </code>
                            <button
                              onClick={() => handleCopy(t.tokenValue, t.id)}
                              style={{
                                border: "none",
                                background: "none",
                                cursor: "pointer",
                                color: copiedId === t.id ? "var(--ml-success)" : "var(--ml-text-dim)",
                              }}
                              title="Copy Token"
                            >
                              {copiedId === t.id ? <CheckCircle2 size={16} /> : <Copy size={16} />}
                            </button>
                          </div>
                          <div style={{ display: "flex", gap: 6, alignItems: "center", marginTop: 4 }}>
                            <span style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-primary)", background: "var(--ml-surface-soft)", padding: "1px 6px", borderRadius: 4 }}>
                              {t.tokenKind}
                            </span>
                            <span style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>
                              {t.vendingMode} · {t.reference}
                            </span>
                          </div>
                        </div>
                      ) : (
                        <span style={{ fontSize: 13, color: "var(--ml-danger-accent)", fontWeight: 600 }}>
                          {t.failureReason || "Generation Failed"}
                        </span>
                      )}
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      <div style={{ fontWeight: 700, color: "var(--ml-accent-link)", fontFamily: "monospace" }}>{t.meterNumber}</div>
                      <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
                        {t.propertyName
                          ? `${t.propertyName}${t.buildingName ? ` · ${t.buildingName}` : ""} · Unit ${t.unitNumber || "—"}`
                          : "Unassigned meter"}
                      </div>
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      {t.tokenKind === "ClearCredit" || t.tokenKind === "ClearTamper" ? (
                        <span style={{ fontSize: 12, color: "var(--ml-text-secondary)", fontWeight: 600 }}>Maintenance Token</span>
                      ) : (
                        <div>
                          <div style={{ fontWeight: 700, color: "var(--ml-success)" }}>
                            {Number(t.unitsCalculated || 0).toFixed(3)} m³
                          </div>
                          <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>
                            KES {Number(t.amount || 0).toLocaleString("en-KE", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}
                            {t.unitRateApplied ? ` · @ KES ${t.unitRateApplied}/m³` : ""}
                            {t.tariffLabel ? ` (${t.tariffLabel})` : ""}
                          </div>
                        </div>
                      )}
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      <div style={{ fontWeight: 600, color: "var(--ml-text-primary)" }}>{t.customerName || t.issuedBy || "Operator"}</div>
                      <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>{t.phoneNumber || "Direct STS"}</div>
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      <div style={{ color: "var(--ml-text-secondary)" }}>{new Date(t.issuedAt).toLocaleDateString()}</div>
                      <div style={{ fontSize: 11, color: "var(--ml-text-dim)" }}>
                        {new Date(t.issuedAt).toLocaleTimeString()}
                      </div>
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      <span
                        style={{
                          display: "inline-block",
                          padding: "3px 10px",
                          borderRadius: 12,
                          fontSize: 12,
                          fontWeight: 600,
                          color:
                            t.status === "Delivered"
                              ? "var(--ml-success)"
                              : t.status === "Generated"
                              ? "var(--ml-accent-link)"
                              : t.status === "Pending"
                              ? "var(--ml-amber-text)"
                              : "var(--ml-danger-accent)",
                          background:
                            t.status === "Delivered"
                              ? "var(--ml-success-bg)"
                              : t.status === "Generated"
                              ? "var(--ml-surface-soft)"
                              : t.status === "Pending"
                              ? "var(--ml-cream)"
                              : "var(--ml-danger-bg)",
                          border: `1px solid ${
                            t.status === "Delivered"
                              ? "var(--ml-success-border)"
                              : t.status === "Generated"
                              ? "var(--ml-input-border)"
                              : t.status === "Pending"
                              ? "#F2A93B"
                              : "var(--ml-danger-border)"
                          }`,
                        }}
                      >
                        {t.status}
                      </span>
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
