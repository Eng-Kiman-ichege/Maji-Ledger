"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { api } from "@/lib/api/client";
import type {
  GeneratedTokenLogDto,
  LandlordPortalPropertyDto,
  WaterMeterDto,
  WaterTransactionDto,
} from "@/types/domain";
import {
  Droplets,
  Search,
  Gauge,
  Zap,
  ArrowUpRight,
  Copy,
  CheckCircle2,
  Building2,
} from "lucide-react";

function formatKes(n: number) {
  return `KES ${(n || 0).toLocaleString("en-KE", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
}

export default function LandlordWaterPage() {
  const [properties, setProperties] = useState<LandlordPortalPropertyDto[]>([]);
  const [selectedPropertyId, setSelectedPropertyId] = useState<string>("");
  const [meters, setMeters] = useState<WaterMeterDto[]>([]);
  const [tokens, setTokens] = useState<GeneratedTokenLogDto[]>([]);
  const [transactions, setTransactions] = useState<WaterTransactionDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [search, setSearch] = useState("");
  const [activeTab, setActiveTab] = useState<"usage" | "meters">("usage");
  const [copiedId, setCopiedId] = useState<string | null>(null);

  useEffect(() => {
    api
      .get<LandlordPortalPropertyDto[]>("/api/v1/landlord-portal/properties")
      .then((res) => setProperties(res || []))
      .catch(() => {});
  }, []);

  useEffect(() => {
    let active = true;
    async function load() {
      setLoading(true);
      setError("");
      try {
        const propQuery = selectedPropertyId ? `?propertyId=${selectedPropertyId}` : "";
        const [meterRes, tokenRes, txRes] = await Promise.all([
          api.get<WaterMeterDto[]>(`/api/v1/water/meters${propQuery}`).catch(() => []),
          api.get<GeneratedTokenLogDto[]>("/api/v1/tokens/generated").catch(() => []),
          api.get<WaterTransactionDto[]>(`/api/v1/water/transactions${propQuery}`).catch(() => []),
        ]);
        if (!active) return;
        setMeters(meterRes || []);
        const filteredTokens = selectedPropertyId
          ? (tokenRes || []).filter((t) => t.propertyId === selectedPropertyId)
          : tokenRes || [];
        setTokens(filteredTokens);
        setTransactions(txRes || []);
      } catch (err) {
        if (active) setError(err instanceof Error ? err.message : "Failed to load water telemetry.");
      } finally {
        if (active) setLoading(false);
      }
    }
    load();
    return () => {
      active = false;
    };
  }, [selectedPropertyId]);

  const q = search.trim().toLowerCase();

  const filteredMeters = meters.filter((m) => {
    if (!q) return true;
    return (
      m.meterNumber.toLowerCase().includes(q) ||
      (m.unitNumber && m.unitNumber.toLowerCase().includes(q)) ||
      (m.propertyName && m.propertyName.toLowerCase().includes(q)) ||
      (m.buildingName && m.buildingName.toLowerCase().includes(q))
    );
  });

  const filteredTokens = tokens.filter((t) => {
    if (!q) return true;
    return (
      t.meterNumber.toLowerCase().includes(q) ||
      (t.unitNumber && t.unitNumber.toLowerCase().includes(q)) ||
      (t.propertyName && t.propertyName.toLowerCase().includes(q)) ||
      t.reference.toLowerCase().includes(q) ||
      t.tokenValue.toLowerCase().includes(q)
    );
  });

  const filteredTx = transactions.filter((tx) => {
    if (!q) return true;
    return (
      (tx.transactionReference && tx.transactionReference.toLowerCase().includes(q)) ||
      (tx.meterNumber && tx.meterNumber.toLowerCase().includes(q)) ||
      (tx.unitNumber && tx.unitNumber.toLowerCase().includes(q)) ||
      (tx.phoneNumber && tx.phoneNumber.includes(q))
    );
  });

  // Use unified generated tokens log (includes both STS vending & water transactions) when available
  const useTokensSource = filteredTokens.length > 0 || filteredTx.length === 0;
  const totalVendedAmount = useTokensSource
    ? filteredTokens.filter((t) => t.status !== "Failed").reduce((acc, t) => acc + (t.amount || 0), 0)
    : filteredTx.reduce((acc, tx) => acc + (tx.amount || 0), 0);
  const totalUnits = useTokensSource
    ? filteredTokens.filter((t) => t.status !== "Failed").reduce((acc, t) => acc + (t.unitsCalculated || 0), 0)
    : filteredTx.reduce((acc, tx) => acc + (tx.unitsPurchased || 0), 0);

  const handleCopy = (id: string, value: string) => {
    navigator.clipboard.writeText(value);
    setCopiedId(id);
    setTimeout(() => setCopiedId(null), 2000);
  };

  return (
    <div style={{ display: "flex", flexDirection: "column", gap: 24 }}>
      {/* Hero Banner */}
      <div
        style={{
          background: "linear-gradient(135deg, #071A33 0%, #0B2545 55%, #12345C 100%)",
          borderRadius: 18,
          padding: "26px 28px",
          color: "#ffffff",
          display: "flex",
          justifyContent: "space-between",
          alignItems: "center",
          flexWrap: "wrap",
          gap: 16,
        }}
      >
        <div>
          <div style={{ fontSize: 11, fontWeight: 800, letterSpacing: "0.08em", textTransform: "uppercase", color: "#C9D6E5", marginBottom: 6 }}>
            💧 MajiLedger — Owner Utility Management Portal
          </div>
          <h1 style={{ fontSize: 24, fontWeight: 900, margin: 0 }}>Water Usage, Meters &amp; Revenue</h1>
          <p style={{ fontSize: 13, color: "rgba(255,255,255,0.78)", margin: "4px 0 0" }}>
            Track prepaid water consumption (m³), active property meters, STS tokens issued, and collections.
          </p>
        </div>

        <Link
          href="/dashboard/landlord"
          style={{
            display: "inline-flex",
            alignItems: "center",
            gap: 6,
            padding: "9px 15px",
            borderRadius: 10,
            background: "rgba(255,255,255,0.16)",
            border: "1px solid rgba(255,255,255,0.3)",
            color: "#ffffff",
            fontSize: 13,
            fontWeight: 700,
            textDecoration: "none",
          }}
        >
          <Building2 size={15} /> Rentals &amp; Portfolio <ArrowUpRight size={14} />
        </Link>
      </div>

      {/* Filters */}
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 12 }}>
        <div style={{ display: "flex", gap: 8 }}>
          <button
            onClick={() => setActiveTab("usage")}
            style={{
              padding: "8px 16px",
              borderRadius: 9,
              border: activeTab === "usage" ? "1px solid var(--ml-accent-link)" : "1px solid var(--ml-input-border)",
              background: activeTab === "usage" ? "var(--ml-panel-cta-bg)" : "var(--ml-surface-card)",
              color: activeTab === "usage" ? "#ffffff" : "var(--ml-text-secondary)",
              fontSize: 13,
              fontWeight: 700,
              cursor: "pointer",
            }}
          >
            Water Usage &amp; Tokens ({filteredTokens.length})
          </button>
          <button
            onClick={() => setActiveTab("meters")}
            style={{
              padding: "8px 16px",
              borderRadius: 9,
              border: activeTab === "meters" ? "1px solid var(--ml-accent-link)" : "1px solid var(--ml-input-border)",
              background: activeTab === "meters" ? "var(--ml-panel-cta-bg)" : "var(--ml-surface-card)",
              color: activeTab === "meters" ? "#ffffff" : "var(--ml-text-secondary)",
              fontSize: 13,
              fontWeight: 700,
              cursor: "pointer",
            }}
          >
            Assigned Meters ({filteredMeters.length})
          </button>
        </div>

        <div style={{ display: "flex", gap: 10, flexWrap: "wrap" }}>
          <select
            value={selectedPropertyId}
            onChange={(e) => setSelectedPropertyId(e.target.value)}
            style={{
              padding: "9px 12px",
              borderRadius: 8,
              border: "1px solid var(--ml-input-border)",
              fontSize: 13,
              background: "var(--ml-surface-card)",
              color: "var(--ml-text-primary)",
              outline: "none",
            }}
          >
            <option value="">All Assigned Properties</option>
            {properties.map((p) => (
              <option key={p.id} value={p.id}>
                {p.name}
              </option>
            ))}
          </select>

          <div style={{ position: "relative", minWidth: 220 }}>
            <Search size={16} color="var(--ml-text-dim)" style={{ position: "absolute", left: 12, top: 11 }} />
            <input
              type="text"
              placeholder="Search meter, unit, ref, token..."
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              style={{
                width: "100%",
                padding: "9px 14px 9px 36px",
                borderRadius: 8,
                border: "1px solid var(--ml-input-border)",
                fontSize: 13,
                background: "var(--ml-surface-card)",
                outline: "none",
              }}
            />
          </div>
        </div>
      </div>

      {error && (
        <div style={{ padding: 14, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", borderRadius: 10, fontSize: 13 }}>
          {error}
        </div>
      )}

      {/* Summary KPI Cards */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(200px, 1fr))", gap: 16 }}>
        <div style={{ background: "var(--ml-surface-card)", padding: 18, borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", fontWeight: 600 }}>Water Revenue</div>
          <div style={{ fontSize: 22, fontWeight: 800, color: "var(--ml-accent-link)", marginTop: 4 }}>{formatKes(totalVendedAmount)}</div>
        </div>
        <div style={{ background: "var(--ml-surface-card)", padding: 18, borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", fontWeight: 600 }}>Water Volume Used</div>
          <div style={{ fontSize: 22, fontWeight: 800, color: "var(--ml-text-primary)", marginTop: 4 }}>{totalUnits.toFixed(2)} m³</div>
        </div>
        <div style={{ background: "var(--ml-surface-card)", padding: 18, borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", fontWeight: 600 }}>Active Water Meters</div>
          <div style={{ fontSize: 22, fontWeight: 800, color: "var(--ml-success)", marginTop: 4 }}>
            {filteredMeters.filter((m) => m.status === "Active").length} / {filteredMeters.length}
          </div>
        </div>
        <div style={{ background: "var(--ml-surface-card)", padding: 18, borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", fontWeight: 600 }}>Tokens Issued</div>
          <div style={{ fontSize: 22, fontWeight: 800, color: "var(--ml-amber-text)", marginTop: 4 }}>{filteredTokens.length}</div>
        </div>
      </div>

      {/* Main Content */}
      {loading ? (
        <div style={{ padding: 48, textAlign: "center", color: "var(--ml-text-secondary)", background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          Loading water meters &amp; consumption logs...
        </div>
      ) : activeTab === "meters" ? (
        filteredMeters.length === 0 ? (
          <div style={{ padding: 48, textAlign: "center", background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)" }}>
            <Gauge size={40} color="var(--ml-text-dim)" style={{ margin: "0 auto 12px" }} />
            <h3 style={{ fontSize: 16, fontWeight: 700, color: "var(--ml-text-primary)", marginBottom: 4 }}>No Water Meters Linked</h3>
            <p style={{ fontSize: 13, color: "var(--ml-text-secondary)" }}>No water meters are currently linked to your assigned properties.</p>
          </div>
        ) : (
          <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)", overflow: "hidden" }}>
            <div style={{ overflowX: "auto" }}>
              <table style={{ width: "100%", borderCollapse: "collapse", textAlign: "left", fontSize: 13 }}>
                <thead>
                  <tr style={{ background: "var(--ml-surface-tint)", borderBottom: "1px solid var(--ml-border)", color: "var(--ml-text-secondary)" }}>
                    <th style={{ padding: "12px 16px" }}>Meter Number</th>
                    <th style={{ padding: "12px 16px" }}>Property &amp; House/Unit</th>
                    <th style={{ padding: "12px 16px" }}>Type / Integration</th>
                    <th style={{ padding: "12px 16px" }}>Tariff Rate</th>
                    <th style={{ padding: "12px 16px" }}>Status</th>
                  </tr>
                </thead>
                <tbody>
                  {filteredMeters.map((m) => (
                    <tr key={m.id} style={{ borderBottom: "1px solid var(--ml-surface-soft)" }}>
                      <td style={{ padding: "14px 16px", fontFamily: "monospace", fontWeight: 800, color: "var(--ml-accent-link)" }}>
                        {m.meterNumber}
                      </td>
                      <td style={{ padding: "14px 16px" }}>
                        <div style={{ fontWeight: 700, color: "var(--ml-text-primary)" }}>{m.propertyName || "Unassigned"}</div>
                        <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
                          {m.buildingName ? `${m.buildingName} • ` : ""}
                          {m.unitNumber ? `Unit ${m.unitNumber}` : "No unit assigned"}
                        </div>
                      </td>
                      <td style={{ padding: "14px 16px", color: "var(--ml-text-secondary)" }}>
                        {m.type} • {m.integrationType}
                      </td>
                      <td style={{ padding: "14px 16px", fontWeight: 600, color: "var(--ml-text-primary)" }}>
                        {m.effectiveUnitRate != null ? `KES ${m.effectiveUnitRate}/m³` : "Default"}
                      </td>
                      <td style={{ padding: "14px 16px" }}>
                        <span
                          style={{
                            padding: "4px 10px",
                            borderRadius: 9999,
                            fontSize: 11,
                            fontWeight: 700,
                            background: m.status === "Active" ? "var(--ml-success-bg)" : "var(--ml-cream)",
                            color: m.status === "Active" ? "var(--ml-success)" : "var(--ml-amber-text)",
                          }}
                        >
                          {m.status}
                        </span>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )
      ) : filteredTokens.length === 0 && filteredTx.length === 0 ? (
        <div style={{ padding: 48, textAlign: "center", background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <Droplets size={40} color="var(--ml-text-dim)" style={{ margin: "0 auto 12px" }} />
          <h3 style={{ fontSize: 16, fontWeight: 700, color: "var(--ml-text-primary)", marginBottom: 4 }}>No Water Usage Recorded Yet</h3>
          <p style={{ fontSize: 13, color: "var(--ml-text-secondary)" }}>
            Once water tokens are vended or tenant payments settle for your properties, m³ usage and amounts appear here.
          </p>
        </div>
      ) : (
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)", overflow: "hidden" }}>
          <div style={{ overflowX: "auto" }}>
            <table style={{ width: "100%", borderCollapse: "collapse", textAlign: "left", fontSize: 13 }}>
              <thead>
                <tr style={{ background: "var(--ml-surface-tint)", borderBottom: "1px solid var(--ml-border)", color: "var(--ml-text-secondary)" }}>
                  <th style={{ padding: "12px 16px" }}>Date &amp; Ref</th>
                  <th style={{ padding: "12px 16px" }}>Meter / Unit</th>
                  <th style={{ padding: "12px 16px" }}>Volume (m³)</th>
                  <th style={{ padding: "12px 16px" }}>Amount</th>
                  <th style={{ padding: "12px 16px" }}>STS Token</th>
                  <th style={{ padding: "12px 16px" }}>Status</th>
                </tr>
              </thead>
              <tbody>
                {filteredTokens.map((t) => (
                  <tr key={t.id} style={{ borderBottom: "1px solid var(--ml-surface-soft)" }}>
                    <td style={{ padding: "14px 16px" }}>
                      <div style={{ fontWeight: 700, color: "var(--ml-text-primary)" }}>{new Date(t.issuedAt).toLocaleDateString()}</div>
                      <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", fontFamily: "monospace" }}>{t.reference}</div>
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      <div style={{ fontWeight: 700, color: "var(--ml-accent-link)" }}>{t.meterNumber}</div>
                      <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>
                        {t.propertyName || "Property"} • {t.unitNumber ? `Unit ${t.unitNumber}` : "Unassigned"}
                      </div>
                    </td>
                    <td style={{ padding: "14px 16px", fontWeight: 800, color: "var(--ml-text-primary)" }}>
                      {(t.unitsCalculated || 0).toFixed(2)} m³
                    </td>
                    <td style={{ padding: "14px 16px", fontWeight: 700, color: "var(--ml-success)" }}>
                      {formatKes(t.amount)}
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      {t.tokenValue ? (
                        <div style={{ display: "inline-flex", alignItems: "center", gap: 6 }}>
                          <span style={{ fontFamily: "monospace", fontWeight: 700, color: "var(--ml-text-primary)", background: "var(--ml-surface-soft)", padding: "4px 8px", borderRadius: 4 }}>
                            {t.tokenValue}
                          </span>
                          <button
                            onClick={() => handleCopy(t.id, t.tokenValue)}
                            title="Copy token"
                            style={{ background: "none", border: "none", cursor: "pointer", color: "var(--ml-text-secondary)", padding: 2 }}
                          >
                            {copiedId === t.id ? <CheckCircle2 size={14} color="var(--ml-success)" /> : <Copy size={14} />}
                          </button>
                        </div>
                      ) : (
                        <span style={{ color: "var(--ml-text-dim)" }}>—</span>
                      )}
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      <span
                        style={{
                          padding: "4px 8px",
                          borderRadius: 6,
                          fontSize: 11,
                          fontWeight: 700,
                          background: t.status === "Failed" ? "var(--ml-danger-bg)" : "var(--ml-success-bg)",
                          color: t.status === "Failed" ? "var(--ml-danger)" : "var(--ml-success)",
                        }}
                      >
                        <Zap size={10} style={{ verticalAlign: "middle", marginRight: 3 }} />
                        {t.status}
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  );
}
