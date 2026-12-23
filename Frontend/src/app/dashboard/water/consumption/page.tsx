"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import type { WaterReadingDto, WaterMeterDto, PropertyDto } from "@/types/domain";
import {
  Droplets,
  Plus,
  Search,
  Filter,
  Calendar,
  AlertTriangle,
  Building2,
  Gauge,
  X,
  RefreshCw,
  TrendingUp,
} from "lucide-react";

export default function WaterConsumptionPage() {
  const [readings, setReadings] = useState<WaterReadingDto[]>([]);
  const [meters, setMeters] = useState<WaterMeterDto[]>([]);
  const [properties, setProperties] = useState<PropertyDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [search, setSearch] = useState("");
  const [propertyFilter, setPropertyFilter] = useState("");
  const [meterFilter, setMeterFilter] = useState("");

  // Record modal
  const [showRecordModal, setShowRecordModal] = useState(false);
  const [selectedMeterId, setSelectedMeterId] = useState("");
  const [currentReadingInput, setCurrentReadingInput] = useState<number | "">("");
  const [readingDate, setReadingDate] = useState(new Date().toISOString().slice(0, 10));
  const [readingSource, setReadingSource] = useState("Physical");
  const [notes, setNotes] = useState("");
  const [submitting, setSubmitting] = useState(false);
  const [actionError, setActionError] = useState("");

  useEffect(() => {
    loadReadings();
    loadMetersAndProperties();
  }, [propertyFilter, meterFilter]);

  const loadMetersAndProperties = async () => {
    try {
      const [pRes, mRes] = await Promise.all([
        api.get<PropertyDto[]>("/api/v1/properties"),
        api.get<WaterMeterDto[]>("/api/v1/water/meters"),
      ]);
      setProperties(pRes);
      setMeters(mRes);
    } catch (err) {
      console.error(err);
    }
  };

  const loadReadings = async () => {
    setLoading(true);
    try {
      const params = new URLSearchParams();
      if (propertyFilter) params.append("propertyId", propertyFilter);
      if (meterFilter) params.append("waterMeterId", meterFilter);
      const res = await api.get<WaterReadingDto[]>(`/api/v1/water/readings?${params.toString()}`);
      setReadings(res);
    } catch (err: any) {
      console.error(err);
    } finally {
      setLoading(false);
    }
  };

  const selectedMeter = meters.find((m) => m.id === selectedMeterId);
  const prevReading = selectedMeter?.lastReading || 0;
  const isNegativeConsumption =
    currentReadingInput !== "" && Number(currentReadingInput) < prevReading;

  const handleRecordReading = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedMeterId) {
      setActionError("Please select a meter.");
      return;
    }
    if (isNegativeConsumption) {
      setActionError(
        `Current reading (${currentReadingInput} m³) cannot be lower than previous reading (${prevReading} m³). Negative consumption is prohibited.`
      );
      return;
    }

    setSubmitting(true);
    setActionError("");
    try {
      await api.post("/api/v1/water/readings", {
        waterMeterId: selectedMeterId,
        currentReading: Number(currentReadingInput),
        readingDate: new Date(readingDate).toISOString(),
        readingSource: readingSource,
        notes: notes.trim() || null,
      });
      setShowRecordModal(false);
      setSelectedMeterId("");
      setCurrentReadingInput("");
      setNotes("");
      await Promise.all([loadReadings(), loadMetersAndProperties()]);
    } catch (err: any) {
      setActionError(err?.message || "Failed to record reading");
    } finally {
      setSubmitting(false);
    }
  };

  const totalConsumption = readings.reduce((sum, r) => sum + (Number(r.consumption) || 0), 0);

  const filtered = readings.filter((r) => {
    const q = search.toLowerCase();
    return (
      r.meterNumber.toLowerCase().includes(q) ||
      (r.propertyName && r.propertyName.toLowerCase().includes(q)) ||
      (r.unitNumber && r.unitNumber.toLowerCase().includes(q)) ||
      (r.readingSource && r.readingSource.toLowerCase().includes(q))
    );
  });

  return (
    <div style={{ padding: "28px 32px", maxWidth: 1400, margin: "0 auto" }}>
      {/* Header */}
      <div
        style={{
          display: "flex",
          justifyContent: "space-between",
          alignItems: "flex-start",
          marginBottom: 24,
          flexWrap: "wrap",
          gap: 16,
        }}
      >
        <div>
          <div style={{ display: "flex", alignItems: "center", gap: 10, marginBottom: 4 }}>
            <span
              style={{
                fontSize: 12,
                fontWeight: 700,
                color: "var(--ml-accent-link)",
                background: "var(--ml-surface-soft)",
                padding: "3px 8px",
                borderRadius: 4,
                border: "1px solid var(--ml-input-border)",
                textTransform: "uppercase",
              }}
            >
              Water Ledger
            </span>
          </div>
          <h1 style={{ fontSize: 24, fontWeight: 800, color: "var(--ml-text-primary)", margin: 0 }}>
            Meter Readings & Consumption
          </h1>
          <p style={{ fontSize: 14, color: "var(--ml-text-secondary)", margin: "4px 0 0" }}>
            Track physical and automatic meter readings with automated delta consumption calculations
          </p>
        </div>

        <button
          onClick={() => {
            setActionError("");
            setShowRecordModal(true);
          }}
          style={{
            display: "inline-flex",
            alignItems: "center",
            gap: 8,
            padding: "10px 18px",
            background: "var(--ml-panel-cta-bg)",
            color: "#fff",
            borderRadius: 8,
            fontWeight: 600,
            fontSize: 14,
            border: "none",
            cursor: "pointer",
            boxShadow: "0 1px 2px rgba(11,37,69,0.2)",
          }}
        >
          <Plus size={16} /> Record Reading
        </button>
      </div>

      {/* KPI Cards */}
      <div
        style={{
          display: "grid",
          gridTemplateColumns: "repeat(auto-fit, minmax(220px, 1fr))",
          gap: 16,
          marginBottom: 24,
        }}
      >
        <div style={{ background: "var(--ml-surface-card)", padding: "16px 20px", borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ fontSize: 12, fontWeight: 600, color: "var(--ml-text-secondary)" }}>Total Recorded Consumption</div>
          <div style={{ fontSize: 22, fontWeight: 800, color: "var(--ml-accent-link)", marginTop: 4 }}>
            {totalConsumption.toFixed(2)} m³
          </div>
        </div>
        <div style={{ background: "var(--ml-surface-card)", padding: "16px 20px", borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ fontSize: 12, fontWeight: 600, color: "var(--ml-text-secondary)" }}>Total Readings Logs</div>
          <div style={{ fontSize: 22, fontWeight: 800, color: "var(--ml-text-primary)", marginTop: 4 }}>
            {readings.length}
          </div>
        </div>
        <div style={{ background: "var(--ml-surface-card)", padding: "16px 20px", borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ fontSize: 12, fontWeight: 600, color: "var(--ml-text-secondary)" }}>Monitored Meters</div>
          <div style={{ fontSize: 22, fontWeight: 800, color: "var(--ml-success)", marginTop: 4 }}>
            {meters.length}
          </div>
        </div>
      </div>

      {/* Filter / Search Bar */}
      <div
        style={{
          background: "var(--ml-surface-card)",
          padding: 16,
          borderRadius: 12,
          border: "1px solid var(--ml-border)",
          marginBottom: 20,
          display: "flex",
          gap: 12,
          flexWrap: "wrap",
          alignItems: "center",
        }}
      >
        <div style={{ position: "relative", flex: 1, minWidth: 260 }}>
          <Search
            size={16}
            style={{ position: "absolute", left: 12, top: "50%", transform: "translateY(-50%)", color: "var(--ml-text-dim)" }}
          />
          <input
            type="text"
            placeholder="Search by meter #, property, unit, or source..."
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            style={{
              width: "100%",
              padding: "9px 12px 9px 36px",
              borderRadius: 8,
              border: "1px solid var(--ml-input-border)",
              fontSize: 14,
              outline: "none",
            }}
          />
        </div>

        <select
          value={propertyFilter}
          onChange={(e) => setPropertyFilter(e.target.value)}
          style={{
            padding: "9px 12px",
            borderRadius: 8,
            border: "1px solid var(--ml-input-border)",
            fontSize: 14,
            outline: "none",
            background: "var(--ml-surface-card)",
            color: "var(--ml-text-secondary)",
          }}
        >
          <option value="">All Properties</option>
          {properties.map((p) => (
            <option key={p.id} value={p.id}>
              {p.propertyName || p.name}
            </option>
          ))}
        </select>

        <select
          value={meterFilter}
          onChange={(e) => setMeterFilter(e.target.value)}
          style={{
            padding: "9px 12px",
            borderRadius: 8,
            border: "1px solid var(--ml-input-border)",
            fontSize: 14,
            outline: "none",
            background: "var(--ml-surface-card)",
            color: "var(--ml-text-secondary)",
          }}
        >
          <option value="">All Meters</option>
          {meters.map((m) => (
            <option key={m.id} value={m.id}>
              {m.meterNumber} ({m.propertyName ? `${m.propertyName} Unit ${m.unitNumber}` : "Unassigned"})
            </option>
          ))}
        </select>

        <button
          onClick={loadReadings}
          style={{
            display: "inline-flex",
            alignItems: "center",
            gap: 6,
            padding: "9px 14px",
            background: "var(--ml-surface-tint)",
            border: "1px solid var(--ml-input-border)",
            borderRadius: 8,
            fontSize: 14,
            fontWeight: 500,
            cursor: "pointer",
            color: "var(--ml-text-secondary)",
          }}
        >
          <RefreshCw size={14} /> Refresh
        </button>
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
          <div style={{ padding: 48, textAlign: "center", color: "var(--ml-text-secondary)" }}>Loading meter readings...</div>
        ) : filtered.length === 0 ? (
          <div style={{ padding: 48, textAlign: "center" }}>
            <Droplets size={40} style={{ color: "#C9D6E5", margin: "0 auto 12px" }} />
            <div style={{ fontSize: 16, fontWeight: 600, color: "var(--ml-text-secondary)" }}>No readings recorded yet</div>
            <div style={{ fontSize: 14, color: "var(--ml-text-secondary)", marginTop: 4 }}>
              Click "Record Reading" to log a meter reading and compute consumption.
            </div>
          </div>
        ) : (
          <div style={{ overflowX: "auto" }}>
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 14 }}>
              <thead>
                <tr style={{ background: "var(--ml-surface-tint)", borderBottom: "1px solid var(--ml-border)", textAlign: "left" }}>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>Reading Date</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>Meter #</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>Property & Unit</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>Previous (m³)</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>Current (m³)</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>Consumption (m³)</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>Source</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>Notes</th>
                </tr>
              </thead>
              <tbody>
                {filtered.map((r) => (
                  <tr key={r.id} style={{ borderBottom: "1px solid var(--ml-surface-soft)" }}>
                    <td style={{ padding: "14px 16px" }}>
                      <div style={{ fontWeight: 600, color: "var(--ml-text-primary)" }}>
                        {new Date(r.readingDate).toLocaleDateString()}
                      </div>
                      <div style={{ fontSize: 11, color: "var(--ml-text-dim)" }}>
                        {new Date(r.readingDate).toLocaleTimeString()}
                      </div>
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      <span
                        style={{
                          fontWeight: 700,
                          color: "var(--ml-accent-link)",
                          fontFamily: "monospace",
                          background: "var(--ml-surface-soft)",
                          padding: "2px 6px",
                          borderRadius: 4,
                          border: "1px solid var(--ml-input-border)",
                        }}
                      >
                        {r.meterNumber}
                      </span>
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      <div style={{ fontWeight: 500, color: "var(--ml-text-secondary)" }}>{r.propertyName || "—"}</div>
                      <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
                        {r.unitNumber ? `Unit ${r.unitNumber}` : ""}
                      </div>
                    </td>
                    <td style={{ padding: "14px 16px", color: "var(--ml-text-secondary)" }}>
                      {Number(r.previousReading).toFixed(2)}
                    </td>
                    <td style={{ padding: "14px 16px", fontWeight: 600, color: "var(--ml-text-primary)" }}>
                      {Number(r.currentReading).toFixed(2)}
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      <span
                        style={{
                          fontWeight: 800,
                          color: "var(--ml-success)",
                          background: "var(--ml-success-bg)",
                          padding: "3px 8px",
                          borderRadius: 6,
                          border: "1px solid var(--ml-success-border)",
                        }}
                      >
                        +{Number(r.consumption).toFixed(2)} m³
                      </span>
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      <span
                        style={{
                          fontSize: 12,
                          color: "var(--ml-text-secondary)",
                          background: "var(--ml-surface-soft)",
                          padding: "2px 8px",
                          borderRadius: 4,
                        }}
                      >
                        {r.readingSource}
                      </span>
                    </td>
                    <td style={{ padding: "14px 16px", fontSize: 12, color: "var(--ml-text-secondary)" }}>
                      {r.notes || "—"}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {/* Modal: Record Reading */}
      {showRecordModal && (
        <div
          style={{
            position: "fixed",
            inset: 0,
            background: "rgba(15, 23, 42, 0.6)",
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
            zIndex: 1000,
            padding: 16,
          }}
        >
          <div
            style={{
              background: "var(--ml-surface-card)",
              borderRadius: 16,
              maxWidth: 480,
              width: "100%",
              padding: 24,
            }}
          >
            <div style={{ display: "flex", justifyContent: "space-between", marginBottom: 16 }}>
              <h2 style={{ fontSize: 18, fontWeight: 700, margin: 0, color: "var(--ml-text-primary)" }}>
                Record Meter Reading
              </h2>
              <button
                onClick={() => setShowRecordModal(false)}
                style={{ background: "none", border: "none", cursor: "pointer", color: "var(--ml-text-secondary)" }}
              >
                <X size={20} />
              </button>
            </div>

            {actionError && (
              <div
                style={{
                  padding: "10px 14px",
                  background: "var(--ml-danger-bg)",
                  border: "1px solid var(--ml-danger-border)",
                  borderRadius: 8,
                  color: "var(--ml-danger-accent)",
                  fontSize: 13,
                  marginBottom: 16,
                }}
              >
                {actionError}
              </div>
            )}

            <form onSubmit={handleRecordReading}>
              <div style={{ marginBottom: 14 }}>
                <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                  Select Meter *
                </label>
                <select
                  required
                  value={selectedMeterId}
                  onChange={(e) => setSelectedMeterId(e.target.value)}
                  style={{
                    width: "100%",
                    padding: "9px 12px",
                    borderRadius: 8,
                    border: "1px solid var(--ml-input-border)",
                    fontSize: 14,
                    background: "var(--ml-surface-card)",
                  }}
                >
                  <option value="">-- Choose Meter --</option>
                  {meters.map((m) => (
                    <option key={m.id} value={m.id}>
                      {m.meterNumber} ({m.propertyName ? `${m.propertyName} Unit ${m.unitNumber}` : "Unassigned"})
                    </option>
                  ))}
                </select>
              </div>

              {selectedMeter && (
                <div
                  style={{
                    padding: "10px 14px",
                    background: "var(--ml-surface-tint)",
                    borderRadius: 8,
                    border: "1px solid var(--ml-border)",
                    marginBottom: 14,
                    display: "flex",
                    justifyContent: "space-between",
                    fontSize: 13,
                  }}
                >
                  <span style={{ color: "var(--ml-text-secondary)" }}>Previous Reading:</span>
                  <strong style={{ color: "var(--ml-text-primary)", background: "var(--ml-surface-card)" }}>{Number(prevReading).toFixed(2)} m³</strong>
                </div>
              )}

              <div style={{ marginBottom: 14 }}>
                <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                  Current Reading (m³) *
                </label>
                <input
                  type="number"
                  step="0.01"
                  required
                  placeholder={`Must be ≥ ${prevReading} m³`}
                  value={currentReadingInput}
                  onChange={(e) =>
                    setCurrentReadingInput(e.target.value === "" ? "" : Number(e.target.value))
                  }
                  style={{
                    width: "100%",
                    padding: "9px 12px",
                    borderRadius: 8,
                    border: isNegativeConsumption ? "1px solid var(--ml-danger-accent)" : "1px solid var(--ml-input-border)",
                    fontSize: 14,
                  }}
                />
                {isNegativeConsumption && (
                  <div style={{ color: "var(--ml-danger-accent)", fontSize: 12, marginTop: 4 }}>
                    Warning: Current reading is lower than previous reading ({prevReading} m³)!
                  </div>
                )}
                {currentReadingInput !== "" && !isNegativeConsumption && selectedMeter && (
                  <div style={{ color: "var(--ml-success)", fontSize: 12, marginTop: 4, fontWeight: 600 }}>
                    Computed Consumption: +{(Number(currentReadingInput) - prevReading).toFixed(2)} m³
                  </div>
                )}
              </div>

              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 14, marginBottom: 14 }}>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                    Reading Date
                  </label>
                  <input
                    type="date"
                    required
                    value={readingDate}
                    onChange={(e) => setReadingDate(e.target.value)}
                    style={{
                      width: "100%",
                      padding: "9px 12px",
                      borderRadius: 8,
                      border: "1px solid var(--ml-input-border)",
                      fontSize: 14,
                    }}
                  />
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                    Source
                  </label>
                  <select
                    value={readingSource}
                    onChange={(e) => setReadingSource(e.target.value)}
                    style={{
                      width: "100%",
                      padding: "9px 12px",
                      borderRadius: 8,
                      border: "1px solid var(--ml-input-border)",
                      fontSize: 14,
                      background: "var(--ml-surface-card)",
                    }}
                  >
                    <option value="Physical">Physical Meter Reader</option>
                    <option value="Automatic">Automatic IoT Pulse</option>
                    <option value="TenantSelf">Tenant Self-Read</option>
                  </select>
                </div>
              </div>

              <div style={{ marginBottom: 16 }}>
                <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                  Notes (optional)
                </label>
                <textarea
                  rows={2}
                  placeholder="Notes, dial condition, technician name..."
                  value={notes}
                  onChange={(e) => setNotes(e.target.value)}
                  style={{
                    width: "100%",
                    padding: "9px 12px",
                    borderRadius: 8,
                    border: "1px solid var(--ml-input-border)",
                    fontSize: 14,
                  }}
                />
              </div>

              <div style={{ display: "flex", justifyContent: "flex-end", gap: 10 }}>
                <button
                  type="button"
                  onClick={() => setShowRecordModal(false)}
                  style={{
                    padding: "9px 16px",
                    background: "var(--ml-surface-soft)",
                    border: "none",
                    borderRadius: 8,
                    fontWeight: 600,
                    color: "var(--ml-text-secondary)",
                    cursor: "pointer",
                  }}
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={submitting || isNegativeConsumption}
                  style={{
                    padding: "9px 20px",
                    background: "var(--ml-panel-cta-bg)",
                    border: "none",
                    borderRadius: 8,
                    fontWeight: 600,
                    color: "#fff",
                    cursor: "pointer",
                    opacity: submitting || isNegativeConsumption ? 0.6 : 1,
                  }}
                >
                  {submitting ? "Saving..." : "Record Reading"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
