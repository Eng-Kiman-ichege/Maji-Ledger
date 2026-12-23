"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import { useAuth } from "@/contexts/AuthContext";
import type { MeterDto, MeterStatus } from "@/types/domain";
import { Gauge, Search, CheckCircle2 } from "lucide-react";

const STATUS_STYLE: Record<MeterStatus, { color: string; bg: string; border: string }> = {
  Active: {
    color: "var(--ml-success)",
    bg: "var(--ml-success-bg)",
    border: "var(--ml-success-border)",
  },
  Inactive: {
    color: "var(--ml-text-secondary)",
    bg: "var(--ml-surface-soft)",
    border: "var(--ml-input-border)",
  },
  Suspended: {
    color: "var(--ml-amber-text)",
    bg: "var(--ml-cream)",
    border: "#F2A93B",
  },
  Decommissioned: {
    color: "var(--ml-danger-accent)",
    bg: "var(--ml-danger-bg)",
    border: "var(--ml-danger-border)",
  },
  Faulty: {
    color: "var(--ml-danger-accent)",
    bg: "var(--ml-danger-bg)",
    border: "var(--ml-danger-border)",
  },
  Disconnected: {
    color: "var(--ml-amber-text)",
    bg: "var(--ml-cream)",
    border: "#F2A93B",
  },
  UnderMaintenance: {
    color: "var(--ml-accent-link)",
    bg: "var(--ml-surface-soft)",
    border: "var(--ml-input-border)",
  },
};

function MeterStatusBadge({ status }: { status: MeterStatus }) {
  const s = STATUS_STYLE[status] ?? STATUS_STYLE.Inactive;
  return (
    <span
      style={{
        display: "inline-block",
        padding: "3px 10px",
        borderRadius: 9999,
        fontSize: 12,
        fontWeight: 600,
        color: s.color,
        background: s.bg,
        border: `1px solid ${s.border}`,
      }}
    >
      {status}
    </span>
  );
}

export default function MetersClient() {
  const { isAdmin, isOwner } = useAuth();
  const [meters, setMeters] = useState<MeterDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [search, setSearch] = useState("");
  const [filterStatus, setFilterStatus] = useState<string>("all");

  useEffect(() => {
    let mounted = true;
    api
      .get<MeterDto[]>("/api/v1/meters")
      .then((data) => mounted && setMeters(data))
      .catch((e) => mounted && setError(e instanceof Error ? e.message : "Failed to load meters."))
      .finally(() => mounted && setLoading(false));
    return () => {
      mounted = false;
    };
  }, []);

  const filtered = meters.filter((m) => {
    const matchSearch =
      m.meterNumber.toLowerCase().includes(search.toLowerCase()) ||
      (m.currentUnitNumber ?? "").toLowerCase().includes(search.toLowerCase()) ||
      (m.serialNumber ?? "").toLowerCase().includes(search.toLowerCase());
    const matchStatus = filterStatus === "all" || m.status === filterStatus;
    return matchSearch && matchStatus;
  });

  const statusCounts = meters.reduce<Record<string, number>>((acc, m) => {
    acc[m.status] = (acc[m.status] ?? 0) + 1;
    return acc;
  }, {});

  const columns = isAdmin
    ? ["Meter Number", "Serial", "Type", "Status", "Assigned Unit", "QR Code"]
    : ["Meter Number", "Serial", "Type", "Status", "Assigned Unit"];

  return (
    <div style={{ padding: "32px 36px 80px", maxWidth: 1440, margin: "0 auto" }}>
      {/* Header */}
      <div style={{ marginBottom: 28 }}>
        <h1
          style={{
            fontFamily: "var(--font-serif), 'Source Serif 4', Georgia, serif",
            fontSize: 28,
            fontWeight: 800,
            letterSpacing: "-0.5px",
            color: "var(--ml-text-primary)",
            marginBottom: 6,
          }}
        >
          {isOwner ? "My Water Meters Telemetry" : "Smart Water Meters"}
        </h1>
        <p style={{ fontSize: 14, color: "var(--ml-text-secondary)", margin: 0 }}>
          {isOwner
            ? "Status and telemetry for prepaid water meters installed in your properties."
            : "Hardware telemetry, STS prepaid association, and QR scan-to-pay provisioning."}
        </p>
      </div>

      {error && (
        <div
          style={{
            background: "var(--ml-danger-bg)",
            border: "1px solid var(--ml-danger-border)",
            color: "var(--ml-danger)",
            borderRadius: 10,
            padding: "12px 16px",
            fontSize: 13,
            marginBottom: 24,
          }}
        >
          ⚠️ {error}
        </div>
      )}

      {/* Status filter pills */}
      {!loading && (
        <div style={{ display: "flex", gap: 8, flexWrap: "wrap", marginBottom: 20 }}>
          {[
            { key: "all", label: `All (${meters.length})` },
            { key: "Active", label: `Active (${statusCounts.Active ?? 0})` },
            { key: "Inactive", label: `Inactive (${statusCounts.Inactive ?? 0})` },
            { key: "Suspended", label: `Suspended (${statusCounts.Suspended ?? 0})` },
            { key: "Decommissioned", label: `Decommissioned (${statusCounts.Decommissioned ?? 0})` },
          ].map((f) => (
            <button
              key={f.key}
              onClick={() => setFilterStatus(f.key)}
              style={{
                padding: "6px 14px",
                borderRadius: 9999,
                fontSize: 12,
                fontWeight: 600,
                cursor: "pointer",
                border: `1px solid ${filterStatus === f.key ? "var(--ml-accent-link)" : "var(--ml-border)"}`,
                background: filterStatus === f.key ? "var(--ml-surface-soft)" : "var(--ml-surface-card)",
                color: filterStatus === f.key ? "var(--ml-accent-link)" : "var(--ml-text-secondary)",
                transition: "all 0.15s",
                boxShadow: "var(--shadow-sm)",
              }}
            >
              {f.label}
            </button>
          ))}
        </div>
      )}

      {/* Search */}
      <div style={{ position: "relative", maxWidth: 440, marginBottom: 20 }}>
        <Search
          size={16}
          color="var(--ml-text-dim)"
          style={{ position: "absolute", left: 12, top: "50%", transform: "translateY(-50%)" }}
        />
        <input
          type="text"
          placeholder="Search by meter number, serial, or unit..."
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          className="input-base"
          style={{ paddingLeft: 36 }}
        />
      </div>

      {/* Table */}
      {loading ? (
        <div className="glass-card" style={{ padding: "48px", textAlign: "center", color: "var(--ml-text-secondary)" }}>
          Loading meters telemetry...
        </div>
      ) : filtered.length === 0 ? (
        <div className="glass-card" style={{ padding: "48px", textAlign: "center" }}>
          <div style={{ fontSize: 36, marginBottom: 10 }}>💧</div>
          <p style={{ color: "var(--ml-text-secondary)", fontWeight: 700, fontSize: 14, margin: 0 }}>
            {search || filterStatus !== "all"
              ? "No meters match the current filters."
              : "No meters registered yet."}
          </p>
        </div>
      ) : (
        <div
          className="glass-card"
          style={{
            background: "var(--ml-surface-card)",
            border: "1px solid var(--ml-border)",
            borderRadius: 16,
            overflow: "hidden",
            boxShadow: "0 2px 12px -2px rgba(15, 23, 42, 0.06)",
          }}
        >
          <div style={{ overflowX: "auto" }}>
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 13 }}>
              <thead>
                <tr style={{ borderBottom: "1px solid var(--ml-border)", background: "var(--ml-surface-tint)" }}>
                  {columns.map((h) => (
                    <th
                      key={h}
                      style={{
                        padding: "12px 16px",
                        textAlign: "left",
                        fontWeight: 700,
                        fontSize: 12,
                        color: "var(--ml-text-secondary)",
                        textTransform: "uppercase",
                        letterSpacing: "0.03em",
                        whiteSpace: "nowrap",
                      }}
                    >
                      {h}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {filtered.map((m) => (
                  <tr
                    key={m.id}
                    style={{ borderBottom: "1px solid var(--ml-surface-soft)" }}
                    onMouseEnter={(e) => ((e.currentTarget as HTMLElement).style.background = "var(--ml-surface-tint)")}
                    onMouseLeave={(e) => ((e.currentTarget as HTMLElement).style.background = "transparent")}
                  >
                    <td
                      style={{
                        padding: "12px 16px",
                        fontFamily: "monospace",
                        fontSize: 13,
                        fontWeight: 700,
                        color: "var(--ml-accent-link)",
                      }}
                    >
                      {m.maskedIdentifier}
                      <div style={{ fontSize: 11, fontFamily: "monospace", color: "var(--ml-text-dim)", marginTop: 2 }}>
                        {m.meterNumber}
                      </div>
                    </td>
                    <td style={{ padding: "12px 16px", color: "var(--ml-text-secondary)", fontFamily: "monospace", fontSize: 12 }}>
                      {m.serialNumber ?? "—"}
                    </td>
                    <td style={{ padding: "12px 16px", color: "var(--ml-text-secondary)", fontWeight: 500 }}>
                      {m.type}
                    </td>
                    <td style={{ padding: "12px 16px" }}>
                      <MeterStatusBadge status={m.status} />
                    </td>
                    <td style={{ padding: "12px 16px", color: "var(--ml-text-secondary)" }}>
                      {m.currentUnitNumber ? (
                        <span style={{ fontWeight: 600 }}>Unit {m.currentUnitNumber}</span>
                      ) : (
                        <span style={{ color: "var(--ml-text-dim)", fontStyle: "italic" }}>Unassigned</span>
                      )}
                    </td>
                    {isAdmin && (
                      <td style={{ padding: "12px 16px" }}>
                        {m.hasActiveQrCode ? (
                          <span
                            style={{
                              display: "inline-flex",
                              alignItems: "center",
                              gap: 5,
                              fontSize: 12,
                              color: "var(--ml-success)",
                              fontWeight: 600,
                            }}
                          >
                            <CheckCircle2 size={13} />
                            Active
                          </span>
                        ) : (
                          <span style={{ fontSize: 12, color: "var(--ml-text-dim)" }}>—</span>
                        )}
                      </td>
                    )}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div
            style={{
              padding: "12px 16px",
              borderTop: "1px solid var(--ml-surface-soft)",
              fontSize: 12,
              color: "var(--ml-text-secondary)",
              background: "var(--ml-surface-tint)",
            }}
          >
            Showing {filtered.length} of {meters.length} meter{meters.length !== 1 ? "s" : ""}
          </div>
        </div>
      )}
    </div>
  );
}
