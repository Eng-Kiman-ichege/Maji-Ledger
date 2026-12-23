"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import type { LandlordPortalPropertyDto, LandlordStatementDto } from "@/types/domain";
import { Receipt, Printer, Calendar, Building2, CheckCircle2 } from "lucide-react";

function formatKes(n: number) {
  return `KES ${(n || 0).toLocaleString("en-KE", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
}

export default function LandlordStatementsPage() {
  const [properties, setProperties] = useState<LandlordPortalPropertyDto[]>([]);
  const [selectedPropertyId, setSelectedPropertyId] = useState<string>("");
  const [statement, setStatement] = useState<LandlordStatementDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  // Default: Current Year to date
  const now = new Date();
  const yearStart = new Date(now.getFullYear(), 0, 1);
  const [fromDate, setFromDate] = useState(yearStart.toISOString().split("T")[0]);
  const [toDate, setToDate] = useState(now.toISOString().split("T")[0]);

  useEffect(() => {
    api.get<LandlordPortalPropertyDto[]>("/api/v1/landlord-portal/properties")
      .then((props) => setProperties(props || []))
      .catch(() => {});
  }, []);

  useEffect(() => {
    let active = true;
    async function loadStatement() {
      setLoading(true);
      setError("");
      try {
        const params = new URLSearchParams({
          from: new Date(fromDate).toISOString(),
          to: new Date(toDate).toISOString(),
        });
        if (selectedPropertyId) params.append("propertyId", selectedPropertyId);

        const res = await api.get<LandlordStatementDto>(`/api/v1/landlord-portal/statement?${params.toString()}`);
        if (active) setStatement(res);
      } catch (err) {
        if (active) setError(err instanceof Error ? err.message : "Failed to load statement.");
      } finally {
        if (active) setLoading(false);
      }
    }
    loadStatement();
    return () => { active = false; };
  }, [selectedPropertyId, fromDate, toDate]);

  const handlePrint = () => {
    window.print();
  };

  return (
    <div style={{ display: "flex", flexDirection: "column", gap: 24 }}>
      {/* Controls Bar */}
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 16 }}>
        <div>
          <h1 style={{ fontSize: 22, fontWeight: 800, color: "var(--ml-text-primary)", margin: 0 }}>Landlord Financial Statements</h1>
          <p style={{ fontSize: 13, color: "var(--ml-text-secondary)", margin: "4px 0 0" }}>
            Formal period payout statement detailing gross rent, water revenue, maintenance deductions, and net balance.
          </p>
        </div>

        <div style={{ display: "flex", gap: 12, flexWrap: "wrap", alignItems: "center" }}>
          <select
            value={selectedPropertyId}
            onChange={(e) => setSelectedPropertyId(e.target.value)}
            style={{
              padding: "8px 12px",
              borderRadius: 8,
              border: "1px solid var(--ml-input-border)",
              fontSize: 13,
              background: "var(--ml-surface-card)",
              color: "var(--ml-text-primary)",
              outline: "none",
            }}
          >
            <option value="">All Portfolio Properties</option>
            {properties.map((p) => (
              <option key={p.id} value={p.id}>
                {p.name}
              </option>
            ))}
          </select>

          <input
            type="date"
            value={fromDate}
            onChange={(e) => setFromDate(e.target.value)}
            style={{ padding: "7px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 13 }}
          />
          <span style={{ color: "var(--ml-text-secondary)", fontSize: 12 }}>to</span>
          <input
            type="date"
            value={toDate}
            onChange={(e) => setToDate(e.target.value)}
            style={{ padding: "7px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 13 }}
          />

          <button
            onClick={handlePrint}
            style={{
              display: "flex",
              alignItems: "center",
              gap: 6,
              background: "var(--ml-panel-cta-bg)",
              color: "#ffffff",
              border: "none",
              padding: "8px 14px",
              borderRadius: 8,
              fontSize: 13,
              fontWeight: 600,
              cursor: "pointer",
            }}
          >
            <Printer size={16} /> Print Statement
          </button>
        </div>
      </div>

      {error && (
        <div style={{ padding: 14, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", borderRadius: 10, fontSize: 13 }}>
          {error}
        </div>
      )}

      {/* Printable Statement Document Card */}
      <div
        id="printable-statement"
        style={{
          background: "var(--ml-surface-card)",
          borderRadius: 12,
          border: "1px solid var(--ml-border)",
          padding: 36,
          boxShadow: "0 1px 3px rgba(0,0,0,0.05)",
          display: "flex",
          flexDirection: "column",
          gap: 28,
        }}
      >
        {/* Statement Header */}
        <div style={{ display: "flex", justifyContent: "space-between", borderBottom: "2px solid var(--ml-text-primary)", paddingBottom: 20 }}>
          <div>
            <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
              <span style={{ fontSize: 24 }}>🏢</span>
              <span style={{ fontSize: 20, fontWeight: 900, color: "var(--ml-text-primary)" }}>PropertyLedger</span>
            </div>
            <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 4 }}>
              Property &amp; Rent Ledger Remittance Platform
            </div>
          </div>

          <div style={{ textAlign: "right" }}>
            <div style={{ fontSize: 18, fontWeight: 800, color: "var(--ml-text-primary)", textTransform: "uppercase" }}>
              Owner Remittance Statement
            </div>
            <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 2 }}>
              Period: {new Date(fromDate).toLocaleDateString()} – {new Date(toDate).toLocaleDateString()}
            </div>
            <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
              Generated: {new Date().toLocaleDateString()}
            </div>
          </div>
        </div>

        {/* Statement Meta info */}
        <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 24 }}>
          <div>
            <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>Property Scope</div>
            <div style={{ fontSize: 15, fontWeight: 700, color: "var(--ml-text-primary)", marginTop: 2 }}>
              {statement?.propertyName || "All Assigned Portfolio Properties"}
            </div>
          </div>
          <div>
            <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>Remittance Status</div>
            <div style={{ fontSize: 14, fontWeight: 700, color: "var(--ml-success)", marginTop: 2, display: "flex", alignItems: "center", gap: 6 }}>
              <CheckCircle2 size={16} /> Verified Active Account
            </div>
          </div>
        </div>

        {/* Summary Balance Sheet */}
        <div style={{ background: "var(--ml-surface-tint)", borderRadius: 8, padding: 20, border: "1px solid var(--ml-border)" }}>
          <h3 style={{ fontSize: 14, fontWeight: 800, textTransform: "uppercase", color: "var(--ml-text-secondary)", margin: "0 0 14px" }}>
            Financial Summary Recap
          </h3>
          <div style={{ display: "flex", flexDirection: "column", gap: 10 }}>
            <div style={{ display: "flex", justifyContent: "space-between", fontSize: 14 }}>
              <span style={{ color: "var(--ml-text-secondary)" }}>Gross Rent Collected:</span>
              <span style={{ fontWeight: 700, color: "var(--ml-text-primary)" }}>{formatKes(statement?.totalCollectedRent || 0)}</span>
            </div>
            <div style={{ display: "flex", justifyContent: "space-between", fontSize: 14 }}>
              <span style={{ color: "var(--ml-text-secondary)" }}>Maintenance & Repairs Deductions:</span>
              <span style={{ fontWeight: 700, color: "var(--ml-danger-accent)" }}>- {formatKes(statement?.totalMaintenanceCost || 0)}</span>
            </div>
            <div style={{ borderTop: "2px solid var(--ml-input-border)", paddingTop: 10, display: "flex", justifyContent: "space-between", fontSize: 16 }}>
              <span style={{ fontWeight: 800, color: "var(--ml-text-primary)" }}>Net Rental Payout to Landlord:</span>
              <span style={{ fontWeight: 900, color: ((statement?.totalCollectedRent || 0) - (statement?.totalMaintenanceCost || 0)) >= 0 ? "var(--ml-success)" : "var(--ml-danger-accent)" }}>
                {formatKes((statement?.totalCollectedRent || 0) - (statement?.totalMaintenanceCost || 0))}
              </span>
            </div>
          </div>
        </div>

        {/* Itemized Cycles */}
        <div>
          <h3 style={{ fontSize: 14, fontWeight: 800, textTransform: "uppercase", color: "var(--ml-text-secondary)", margin: "0 0 12px" }}>
            Monthly Rent Ledger Activity
          </h3>
          <div style={{ overflowX: "auto" }}>
          <table style={{ width: "100%", borderCollapse: "collapse", textAlign: "left", fontSize: 12 }}>
            <thead>
              <tr style={{ background: "var(--ml-surface-soft)", borderBottom: "1px solid var(--ml-input-border)" }}>
                <th style={{ padding: "8px 12px" }}>Billing Cycle</th>
                <th style={{ padding: "8px 12px" }}>Rent Expected</th>
                <th style={{ padding: "8px 12px" }}>Rent Collected</th>
                <th style={{ padding: "8px 12px" }}>Repairs Expense</th>
                <th style={{ padding: "8px 12px" }}>Net Rent Balance</th>
              </tr>
            </thead>
            <tbody>
              {statement?.monthlyBreakdown?.map((m) => (
                <tr key={m.period} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                  <td style={{ padding: "10px 12px", fontWeight: 700 }}>{m.period}</td>
                  <td style={{ padding: "10px 12px" }}>{formatKes(m.expectedRent)}</td>
                  <td style={{ padding: "10px 12px", color: "var(--ml-success)", fontWeight: 600 }}>{formatKes(m.collectedRent)}</td>
                  <td style={{ padding: "10px 12px", color: "var(--ml-amber-text)" }}>{formatKes(m.maintenanceCost)}</td>
                  <td style={{ padding: "10px 12px", fontWeight: 800, color: (m.collectedRent - m.maintenanceCost) >= 0 ? "var(--ml-success)" : "var(--ml-danger-accent)" }}>
                    {formatKes(m.collectedRent - m.maintenanceCost)}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          </div>
        </div>
      </div>
    </div>
  );
}
