"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import type { AuditLogSummaryDto } from "@/types/domain";
import { Activity, Search, Filter } from "lucide-react";

export default function AdminAuditPage() {
  const [logs, setLogs] = useState<AuditLogSummaryDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [entityType, setEntityType] = useState("");
  const [performedBy, setPerformedBy] = useState("");

  useEffect(() => {
    fetchLogs();
  }, []);

  const fetchLogs = async () => {
    try {
      setLoading(true);
      const params = new URLSearchParams();
      if (entityType) params.append("entityType", entityType);
      if (performedBy) params.append("performedBy", performedBy);

      const res = await api.get<AuditLogSummaryDto[]>(`/api/v1/admin/control/audit-logs?${params.toString()}`);
      setLogs(res || []);
    } catch {
      setLogs([]);
    } finally {
      setLoading(false);
    }
  };

  const handleFilter = (e: React.FormEvent) => {
    e.preventDefault();
    fetchLogs();
  };

  return (
    <div style={{ padding: "28px 36px", maxWidth: 1200, margin: "0 auto", display: "flex", flexDirection: "column", gap: 24 }}>
      <div>
        <span style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-text-primary)", background: "var(--ml-surface-soft)", padding: "3px 8px", borderRadius: 6 }}>
          Compliance & Security
        </span>
        <h1 style={{ margin: "6px 0 2px", fontSize: 24, fontWeight: 800, color: "var(--ml-text-primary)" }}>
          Platform Audit Trail
        </h1>
        <p style={{ margin: 0, fontSize: 13, color: "var(--ml-text-secondary)" }}>
          Immutable activity tracking for user actions, financial overrides, and system changes.
        </p>
      </div>

      {/* Filter Bar */}
      <form onSubmit={handleFilter} style={{ display: "flex", gap: 12, flexWrap: "wrap", background: "var(--ml-surface-card)", padding: 16, borderRadius: 10, border: "1px solid var(--ml-border)" }}>
        <input
          type="text"
          placeholder="Filter by entity type (e.g. RentPayment, Meter)..."
          value={entityType}
          onChange={(e) => setEntityType(e.target.value)}
          style={{ flex: 1, minWidth: 200, padding: "8px 12px", borderRadius: 6, border: "1px solid var(--ml-input-border)", fontSize: 13 }}
        />
        <input
          type="text"
          placeholder="Filter by user email or ID..."
          value={performedBy}
          onChange={(e) => setPerformedBy(e.target.value)}
          style={{ flex: 1, minWidth: 200, padding: "8px 12px", borderRadius: 6, border: "1px solid var(--ml-input-border)", fontSize: 13 }}
        />
        <button
          type="submit"
          style={{ padding: "8px 16px", background: "var(--ml-panel-cta-bg)", color: "#ffffff", borderRadius: 6, border: "none", fontSize: 13, fontWeight: 600, cursor: "pointer", display: "flex", alignItems: "center", gap: 6 }}
        >
          <Search size={14} /> Filter
        </button>
      </form>

      {/* Table */}
      <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)", overflow: "hidden" }}>
        {loading ? (
          <div style={{ padding: 40, textAlign: "center", color: "var(--ml-text-secondary)" }}>Loading audit trail...</div>
        ) : logs.length === 0 ? (
          <div style={{ padding: 40, textAlign: "center", color: "var(--ml-text-dim)" }}>No audit records found matching criteria.</div>
        ) : (
          <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 13 }}>
            <thead>
              <tr style={{ background: "var(--ml-surface-tint)", textAlign: "left", color: "var(--ml-text-secondary)", borderBottom: "1px solid var(--ml-border)" }}>
                <th style={{ padding: "12px 18px" }}>Timestamp</th>
                <th style={{ padding: "12px 18px" }}>Event Type</th>
                <th style={{ padding: "12px 18px" }}>Entity</th>
                <th style={{ padding: "12px 18px" }}>Performed By</th>
                <th style={{ padding: "12px 18px" }}>Details / Notes</th>
              </tr>
            </thead>
            <tbody>
              {logs.map((l) => (
                <tr key={l.id} style={{ borderBottom: "1px solid var(--ml-surface-soft)" }}>
                  <td style={{ padding: "12px 18px", color: "var(--ml-text-secondary)", whiteSpace: "nowrap" }}>
                    {new Date(l.occurredAt).toLocaleString()}
                  </td>
                  <td style={{ padding: "12px 18px", fontWeight: 700, color: "var(--ml-text-primary)" }}>
                    {l.eventType}
                  </td>
                  <td style={{ padding: "12px 18px", color: "var(--ml-accent-link)", fontWeight: 600 }}>
                    {l.entityType}
                  </td>
                  <td style={{ padding: "12px 18px", color: "var(--ml-text-secondary)" }}>
                    {l.performedBy}
                  </td>
                  <td style={{ padding: "12px 18px", color: "var(--ml-text-secondary)" }}>
                    {l.notes ?? "—"}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
    </div>
  );
}
