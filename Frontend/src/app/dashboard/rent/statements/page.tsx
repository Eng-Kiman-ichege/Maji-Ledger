"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { api } from "@/lib/api/client";
import type { TenantStatementDto, TenancySummaryDto } from "@/types/domain";
import {
  BarChart3,
  Search,
  Printer,
  Calendar,
  Building2,
  User,
  ArrowDownLeft,
  ArrowUpRight,
  CreditCard,
} from "lucide-react";

export default function TenantStatementsPage() {
  const [activeTenancies, setActiveTenancies] = useState<TenancySummaryDto[]>([]);
  const [selectedTenancyId, setSelectedTenancyId] = useState("");
  const [statement, setStatement] = useState<TenantStatementDto | null>(null);
  const [loadingTenancies, setLoadingTenancies] = useState(true);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");

  const [fromDate, setFromDate] = useState("");
  const [toDate, setToDate] = useState("");

  useEffect(() => {
    loadTenancies();
  }, []);

  useEffect(() => {
    if (selectedTenancyId) {
      loadStatement();
    } else {
      setStatement(null);
    }
  }, [selectedTenancyId, fromDate, toDate]);

  const loadTenancies = async () => {
    setLoadingTenancies(true);
    setError("");
    try {
      const res = await api.get<TenancySummaryDto[]>("/api/v1/tenancies");
      const list = res || [];
      setActiveTenancies(list);
      if (list.length > 0) {
        const preferred = list.find((t) => t.status === "Active") || list[0];
        setSelectedTenancyId(preferred.id);
      }
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Failed to load tenant leases.");
    } finally {
      setLoadingTenancies(false);
    }
  };

  const loadStatement = async () => {
    if (!selectedTenancyId) return;
    setLoading(true);
    setError("");

    try {
      const params = new URLSearchParams();
      if (fromDate) params.append("fromDate", fromDate);
      if (toDate) params.append("toDate", toDate);

      const res = await api.get<TenantStatementDto>(
        `/api/v1/rent/statements/${selectedTenancyId}?${params.toString()}`
      );
      setStatement(res);
    } catch (err: any) {
      setError(err?.message || "Failed to load statement");
      setStatement(null);
    } finally {
      setLoading(false);
    }
  };

  const formatKes = (amount: number) => {
    return `KES ${Number(amount || 0).toLocaleString("en-KE", {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    })}`;
  };

  return (
    <div className="dashboard-page-container" style={{ padding: "28px 32px", maxWidth: 1400, margin: "0 auto" }}>
      {/* Header */}
      <div
        style={{
          display: "flex",
          justifyContent: "space-between",
          alignItems: "flex-start",
          marginBottom: 24,
        }}
      >
        <div>
          <h1 style={{ fontSize: 24, fontWeight: 800, color: "var(--ml-text-primary)", margin: 0 }}>
            Tenant Ledger Statements
          </h1>
          <p style={{ color: "var(--ml-text-secondary)", fontSize: 14, margin: "4px 0 0" }}>
            Comprehensive chronological financial ledger showing rent charges, payments, and running balance.
          </p>
        </div>

        {statement && (
          <button
            onClick={() => window.print()}
            style={{
              display: "flex",
              alignItems: "center",
              gap: 8,
              padding: "10px 16px",
              background: "var(--ml-surface-card)",
              border: "1px solid var(--ml-input-border)",
              borderRadius: 10,
              color: "var(--ml-text-secondary)",
              fontSize: 13,
              fontWeight: 600,
              cursor: "pointer",
            }}
          >
            <Printer size={16} />
            Print Statement
          </button>
        )}
      </div>

      {/* Tenancy & Date Filter Bar */}
      <div
        style={{
          display: "flex",
          gap: 12,
          marginBottom: 24,
          background: "var(--ml-surface-card)",
          padding: 16,
          borderRadius: 12,
          border: "1px solid var(--ml-border)",
          alignItems: "center",
          flexWrap: "wrap",
        }}
      >
        <div style={{ flex: 1, minWidth: 280 }}>
          <label style={{ display: "block", fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", marginBottom: 4 }}>
            SELECT TENANT / UNIT
          </label>
          <select
            value={selectedTenancyId}
            onChange={(e) => setSelectedTenancyId(e.target.value)}
            disabled={loadingTenancies || activeTenancies.length === 0}
            style={{
              width: "100%",
              padding: "9px 12px",
              borderRadius: 8,
              border: "1px solid var(--ml-input-border)",
              fontSize: 13,
              color: "var(--ml-text-primary)",
              background: "var(--ml-surface-card)",
              fontWeight: 600,
            }}
          >
            {loadingTenancies ? (
              <option value="">Loading tenant leases...</option>
            ) : activeTenancies.length === 0 ? (
              <option value="">No tenant leases found yet</option>
            ) : (
              activeTenancies.map((t) => (
                <option key={t.id} value={t.id}>
                  {t.primaryTenant?.fullName || "Tenant"} — Unit {t.unitNumber} ({t.propertyName}) • Rent: {formatKes(t.monthlyRent)} ({t.status})
                </option>
              ))
            )}
          </select>
        </div>

        <div>
          <label style={{ display: "block", fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", marginBottom: 4 }}>
            FROM DATE
          </label>
          <input
            type="date"
            value={fromDate}
            onChange={(e) => setFromDate(e.target.value)}
            style={{
              padding: "8px 12px",
              borderRadius: 8,
              border: "1px solid var(--ml-input-border)",
              fontSize: 13,
            }}
          />
        </div>

        <div>
          <label style={{ display: "block", fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", marginBottom: 4 }}>
            TO DATE
          </label>
          <input
            type="date"
            value={toDate}
            onChange={(e) => setToDate(e.target.value)}
            style={{
              padding: "8px 12px",
              borderRadius: 8,
              border: "1px solid var(--ml-input-border)",
              fontSize: 13,
            }}
          />
        </div>

        {(fromDate || toDate) && (
          <button
            onClick={() => {
              setFromDate("");
              setToDate("");
            }}
            style={{
              padding: "8px 12px",
              background: "var(--ml-surface-soft)",
              border: "none",
              borderRadius: 8,
              fontSize: 12,
              fontWeight: 600,
              color: "var(--ml-text-secondary)",
              marginTop: 18,
              cursor: "pointer",
            }}
          >
            Clear Dates
          </button>
        )}
      </div>

      {error && (
        <div style={{ padding: 16, background: "var(--ml-danger-bg)", color: "var(--ml-danger)", borderRadius: 10, marginBottom: 20 }}>
          {error}
        </div>
      )}

      {!loadingTenancies && activeTenancies.length === 0 && !error && (
        <div
          style={{
            background: "var(--ml-surface-card)",
            borderRadius: 14,
            border: "1px solid var(--ml-border)",
            padding: "32px 24px",
            textAlign: "center",
            marginBottom: 24,
          }}
        >
          <BarChart3 size={36} color="var(--ml-accent-link)" style={{ margin: "0 auto 12px" }} />
          <h3 style={{ margin: "0 0 6px", fontSize: 17, fontWeight: 800, color: "var(--ml-text-primary)" }}>
            No Active or Past Leases Yet
          </h3>
          <p style={{ margin: "0 auto 18px", maxWidth: 480, fontSize: 13, color: "var(--ml-text-secondary)" }}>
            Tenant ledger statements require at least one tenancy record. Add a tenant and assign an apartment lease first, then view itemized rent charges and payments here.
          </p>
          <div style={{ display: "flex", gap: 10, justifyContent: "center", flexWrap: "wrap" }}>
            <Link
              href="/dashboard/rent"
              style={{ padding: "9px 16px", background: "var(--ml-navy-cta-bg)", color: "#fff", borderRadius: 8, fontSize: 13, fontWeight: 700, textDecoration: "none" }}
            >
              Go to Rent Dashboard
            </Link>
            <Link
              href="/dashboard/rent/charges"
              style={{ padding: "9px 16px", background: "var(--ml-surface-soft)", color: "var(--ml-text-secondary)", borderRadius: 8, fontSize: 13, fontWeight: 600, textDecoration: "none" }}
            >
              Invoicing &amp; Charges
            </Link>
          </div>
        </div>
      )}

      {/* Statement Header Card */}
      {statement && (
        <div
          style={{
            background: "var(--ml-surface-card)",
            borderRadius: 14,
            border: "1px solid var(--ml-border)",
            padding: 24,
            marginBottom: 24,
          }}
        >
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", marginBottom: 20 }}>
            <div>
              <div style={{ fontSize: 20, fontWeight: 800, color: "var(--ml-text-primary)" }}>
                {statement.tenantName}
              </div>
              <div style={{ fontSize: 13, color: "var(--ml-text-secondary)", marginTop: 2 }}>
                Phone: {statement.phoneNumber} • Unit {statement.unitNumber} • {statement.propertyName}
              </div>
              <div style={{ fontSize: 12, color: "var(--ml-text-dim)", marginTop: 4 }}>
                Lease Started: {new Date(statement.startDate).toLocaleDateString()} • Agreed Rent:{" "}
                <strong style={{ color: "var(--ml-text-primary)", background: "var(--ml-surface-card)" }}>{formatKes(statement.monthlyRent)}/mo</strong>
              </div>
            </div>

            <div style={{ textAlign: "right" }}>
              <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>Current Outstanding Balance</div>
              <div
                style={{
                  fontSize: 26,
                  fontWeight: 800,
                  color: statement.totalOutstanding > 0 ? "var(--ml-danger-accent)" : "var(--ml-success)",
                  marginTop: 2,
                }}
              >
                {formatKes(statement.totalOutstanding)}
              </div>
            </div>
          </div>

          <div
            style={{
              display: "grid",
              gridTemplateColumns: "repeat(auto-fit, minmax(200px, 1fr))",
              gap: 16,
              paddingTop: 18,
              borderTop: "1px solid var(--ml-surface-soft)",
            }}
          >
            <div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", fontWeight: 600 }}>TOTAL BILLED</div>
              <div style={{ fontSize: 16, fontWeight: 700, color: "var(--ml-text-primary)", marginTop: 2 }}>
                {formatKes(statement.totalCharged)}
              </div>
            </div>
            <div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", fontWeight: 600 }}>TOTAL PAID</div>
              <div style={{ fontSize: 16, fontWeight: 700, color: "var(--ml-success)", marginTop: 2 }}>
                {formatKes(statement.totalPaid)}
              </div>
            </div>
            <div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", fontWeight: 600 }}>STATEMENT AS OF</div>
              <div style={{ fontSize: 14, fontWeight: 600, color: "var(--ml-text-secondary)", marginTop: 2 }}>
                {new Date(statement.statementDate).toLocaleDateString("en-KE", {
                  day: "numeric",
                  month: "short",
                  year: "numeric",
                })}
              </div>
            </div>
          </div>
        </div>
      )}

      {/* Ledger Lines Table */}
      <div
        style={{
          background: "var(--ml-surface-card)",
          borderRadius: 14,
          border: "1px solid var(--ml-border)",
          overflow: "hidden",
        }}
      >
        <div style={{ overflowX: "auto" }}>
          <table style={{ width: "100%", borderCollapse: "collapse", textAlign: "left", fontSize: 13 }}>
            <thead>
              <tr style={{ background: "var(--ml-surface-tint)", borderBottom: "1px solid var(--ml-border)", color: "var(--ml-text-secondary)" }}>
                <th style={{ padding: "12px 16px", fontWeight: 600 }}>Date</th>
                <th style={{ padding: "12px 16px", fontWeight: 600 }}>Transaction Type</th>
                <th style={{ padding: "12px 16px", fontWeight: 600 }}>Reference</th>
                <th style={{ padding: "12px 16px", fontWeight: 600 }}>Description</th>
                <th style={{ padding: "12px 16px", fontWeight: 600, textAlign: "right" }}>Charge (Debit)</th>
                <th style={{ padding: "12px 16px", fontWeight: 600, textAlign: "right" }}>Payment (Credit)</th>
                <th style={{ padding: "12px 16px", fontWeight: 600, textAlign: "right" }}>Running Balance</th>
              </tr>
            </thead>
            <tbody>
              {statement?.lines?.map((line, idx) => {
                const isCharge = line.type === "Charge";
                return (
                  <tr key={idx} style={{ borderBottom: "1px solid var(--ml-surface-soft)" }}>
                    <td style={{ padding: "12px 16px", color: "var(--ml-text-secondary)" }}>
                      {new Date(line.date).toLocaleDateString("en-KE", {
                        day: "numeric",
                        month: "short",
                        year: "numeric",
                      })}
                    </td>
                    <td style={{ padding: "12px 16px" }}>
                      <span
                        style={{
                          fontSize: 11,
                          fontWeight: 700,
                          padding: "3px 8px",
                          borderRadius: 6,
                          background: isCharge ? "var(--ml-danger-bg)" : "var(--ml-success-bg)",
                          color: isCharge ? "var(--ml-danger-accent)" : "var(--ml-success)",
                          border: isCharge ? "1px solid var(--ml-danger-border)" : "1px solid var(--ml-success-border)",
                        }}
                      >
                        {line.type}
                      </span>
                    </td>
                    <td style={{ padding: "12px 16px", fontFamily: "monospace", color: "var(--ml-text-primary)", fontWeight: 600 }}>
                      {line.reference}
                    </td>
                    <td style={{ padding: "12px 16px", color: "var(--ml-text-secondary)" }}>
                      {line.description || "—"}
                    </td>
                    <td style={{ padding: "12px 16px", textAlign: "right", color: line.debit > 0 ? "var(--ml-danger-accent)" : "var(--ml-text-dim)" }}>
                      {line.debit > 0 ? formatKes(line.debit) : "—"}
                    </td>
                    <td style={{ padding: "12px 16px", textAlign: "right", color: line.credit > 0 ? "var(--ml-success)" : "var(--ml-text-dim)", fontWeight: 600 }}>
                      {line.credit > 0 ? formatKes(line.credit) : "—"}
                    </td>
                    <td
                      style={{
                        padding: "12px 16px",
                        textAlign: "right",
                        fontWeight: 700,
                        color: line.runningBalance > 0 ? "var(--ml-danger-accent)" : "var(--ml-text-primary)",
                      }}
                    >
                      {formatKes(line.runningBalance)}
                    </td>
                  </tr>
                );
              })}
              {(!statement?.lines || statement.lines.length === 0) && (
                <tr>
                  <td colSpan={7} style={{ padding: 32, textAlign: "center", color: "var(--ml-text-dim)" }}>
                    {loading ? "Loading statement ledger..." : "No financial transactions recorded for this lease."}
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
