"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import type {
  WaterTariffDto,
  PropertyDto,
  WaterApartmentOptionDto,
} from "@/types/domain";
import StsUseTypesPanel from "@/components/water/StsUseTypesPanel";
import {
  Tag,
  Plus,
  Layers,
  AlertCircle,
  X,
  RefreshCw,
  Pencil,
  Trash2,
  Info,
} from "lucide-react";

type ScopeMode = "global" | "property" | "apartment";

interface TierFormRow {
  tierOrder: number;
  fromUnits: number;
  toUnits: number;
  ratePerUnit: number;
}

export default function WaterTariffsPage() {
  const [tariffs, setTariffs] = useState<WaterTariffDto[]>([]);
  const [properties, setProperties] = useState<PropertyDto[]>([]);
  const [apartments, setApartments] = useState<WaterApartmentOptionDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [propertyFilter, setPropertyFilter] = useState("");

  // Create/Edit modals
  const [showFlatModal, setShowFlatModal] = useState(false);
  const [showTieredModal, setShowTieredModal] = useState(false);
  const [editingTariff, setEditingTariff] = useState<WaterTariffDto | null>(null);

  const [flatForm, setFlatForm] = useState<{
    name: string;
    description: string;
    unitRate: number;
    baseCharge: number;
    scope: ScopeMode;
    propertyId: string;
    apartmentId: string;
  }>({
    name: "",
    description: "",
    unitRate: 150,
    baseCharge: 0,
    scope: "global",
    propertyId: "",
    apartmentId: "",
  });

  const [tieredForm, setTieredForm] = useState<{
    name: string;
    description: string;
    baseCharge: number;
    scope: ScopeMode;
    propertyId: string;
    apartmentId: string;
    tiers: TierFormRow[];
  }>({
    name: "",
    description: "",
    baseCharge: 0,
    scope: "global",
    propertyId: "",
    apartmentId: "",
    tiers: [
      { tierOrder: 1, fromUnits: 0, toUnits: 10, ratePerUnit: 120 },
      { tierOrder: 2, fromUnits: 10, toUnits: 30, ratePerUnit: 150 },
      { tierOrder: 3, fromUnits: 30, toUnits: 999999, ratePerUnit: 200 },
    ],
  });

  const [submitting, setSubmitting] = useState(false);
  const [actionError, setActionError] = useState("");

  useEffect(() => {
    loadTariffs();
    loadMetadata();
  }, [propertyFilter]);

  const loadMetadata = async () => {
    try {
      const [propsRes, aptsRes] = await Promise.all([
        api.get<PropertyDto[]>("/api/v1/properties").catch(() => []),
        api.get<WaterApartmentOptionDto[]>("/api/v1/water/meters/apartments").catch(() => []),
      ]);
      setProperties(propsRes);
      setApartments(aptsRes);
    } catch {
      // Optional scope lists
    }
  };

  const loadTariffs = async () => {
    setLoading(true);
    setLoadError(null);
    try {
      const url = propertyFilter
        ? `/api/v1/tariffs?propertyId=${propertyFilter}`
        : "/api/v1/tariffs";
      const res = await api.get<WaterTariffDto[]>(url);
      setTariffs(res);
    } catch (err: any) {
      setLoadError(err?.message || "Failed to load water tariffs.");
    } finally {
      setLoading(false);
    }
  };

  const resetFlatForm = () =>
    setFlatForm({
      name: "",
      description: "",
      unitRate: 150,
      baseCharge: 0,
      scope: "global",
      propertyId: "",
      apartmentId: "",
    });

  const resetTieredForm = () =>
    setTieredForm({
      name: "",
      description: "",
      baseCharge: 0,
      scope: "global",
      propertyId: "",
      apartmentId: "",
      tiers: [
        { tierOrder: 1, fromUnits: 0, toUnits: 10, ratePerUnit: 120 },
        { tierOrder: 2, fromUnits: 10, toUnits: 30, ratePerUnit: 150 },
        { tierOrder: 3, fromUnits: 30, toUnits: 999999, ratePerUnit: 200 },
      ],
    });

  const openEditTariff = (t: WaterTariffDto) => {
    setActionError("");
    setEditingTariff(t);
    const scope: ScopeMode = t.apartmentId ? "apartment" : t.propertyId ? "property" : "global";
    if (t.isTiered) {
      setTieredForm({
        name: t.name,
        description: t.description || "",
        baseCharge: Number(t.baseCharge || 0),
        scope,
        propertyId: t.propertyId || "",
        apartmentId: t.apartmentId || "",
        tiers:
          t.tiers && t.tiers.length > 0
            ? t.tiers.map((tr) => ({
                tierOrder: tr.tierOrder,
                fromUnits: Number(tr.fromUnits),
                toUnits: tr.toUnits ? Number(tr.toUnits) : 999999,
                ratePerUnit: Number(tr.ratePerUnit),
              }))
            : [{ tierOrder: 1, fromUnits: 0, toUnits: 999999, ratePerUnit: 150 }],
      });
      setShowTieredModal(true);
    } else {
      setFlatForm({
        name: t.name,
        description: t.description || "",
        unitRate: Number(t.unitRate),
        baseCharge: Number(t.baseCharge || 0),
        scope,
        propertyId: t.propertyId || "",
        apartmentId: t.apartmentId || "",
      });
      setShowFlatModal(true);
    }
  };

  const handleSaveFlat = async (e: React.FormEvent) => {
    e.preventDefault();
    setSubmitting(true);
    setActionError("");
    try {
      const propertyId = flatForm.scope === "property" ? flatForm.propertyId || null : null;
      const apartmentId = flatForm.scope === "apartment" ? flatForm.apartmentId || null : null;

      if (editingTariff && !editingTariff.isTiered) {
        await api.put(`/api/v1/tariffs/${editingTariff.id}`, {
          name: flatForm.name.trim(),
          description: flatForm.description.trim() || null,
          unitRate: Number(flatForm.unitRate),
          baseCharge: Number(flatForm.baseCharge || 0),
          isTiered: false,
          propertyId,
          apartmentId,
        });
      } else {
        await api.post("/api/v1/tariffs/flat", {
          name: flatForm.name.trim(),
          description: flatForm.description.trim() || null,
          unitRate: Number(flatForm.unitRate),
          baseCharge: Number(flatForm.baseCharge || 0),
          propertyId,
          apartmentId,
        });
      }
      setShowFlatModal(false);
      setEditingTariff(null);
      resetFlatForm();
      await loadTariffs();
    } catch (err: any) {
      setActionError(err?.message || "Failed to save flat tariff");
    } finally {
      setSubmitting(false);
    }
  };

  const handleSaveTiered = async (e: React.FormEvent) => {
    e.preventDefault();
    setSubmitting(true);
    setActionError("");
    try {
      const propertyId = tieredForm.scope === "property" ? tieredForm.propertyId || null : null;
      const apartmentId = tieredForm.scope === "apartment" ? tieredForm.apartmentId || null : null;
      const tiersPayload = tieredForm.tiers.map((t, idx) => ({
        tierOrder: idx + 1,
        fromUnits: Number(t.fromUnits),
        toUnits: t.toUnits && Number(t.toUnits) < 99999 ? Number(t.toUnits) : null,
        ratePerUnit: Number(t.ratePerUnit),
      }));

      if (editingTariff && editingTariff.isTiered) {
        await api.put(`/api/v1/tariffs/${editingTariff.id}`, {
          name: tieredForm.name.trim(),
          description: tieredForm.description.trim() || null,
          unitRate: 0,
          baseCharge: Number(tieredForm.baseCharge || 0),
          isTiered: true,
          propertyId,
          apartmentId,
          tiers: tiersPayload,
        });
      } else {
        await api.post("/api/v1/tariffs/tiered", {
          name: tieredForm.name.trim(),
          description: tieredForm.description.trim() || null,
          baseCharge: Number(tieredForm.baseCharge || 0),
          propertyId,
          apartmentId,
          tiers: tiersPayload,
        });
      }
      setShowTieredModal(false);
      setEditingTariff(null);
      resetTieredForm();
      await loadTariffs();
    } catch (err: any) {
      setActionError(err?.message || "Failed to save tiered tariff");
    } finally {
      setSubmitting(false);
    }
  };

  const handleDeactivate = async (t: WaterTariffDto) => {
    if (!confirm(`Deactivate tariff "${t.name}"? Existing transactions remain intact.`)) return;
    try {
      await api.delete(`/api/v1/tariffs/${t.id}`);
      await loadTariffs();
    } catch (err: any) {
      setActionError(err?.message || "Failed to deactivate tariff");
    }
  };

  const formatKes = (amount: number) =>
    `KES ${Number(amount || 0).toLocaleString("en-KE", {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    })}`;

  return (
    <div style={{ padding: "28px 32px", maxWidth: 1400, margin: "0 auto" }}>
      {/* Header */}
      <div
        style={{
          display: "flex",
          justifyContent: "space-between",
          alignItems: "flex-start",
          marginBottom: 20,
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
            Water Tariffs &amp; Pricing Schedules (KES / m³)
          </h1>
          <p style={{ fontSize: 14, color: "var(--ml-text-secondary)", margin: "4px 0 0" }}>
            Add and edit water prices per cubic metre (m³) globally, per apartment complex (property), or per individual house/unit
          </p>
        </div>

        <div style={{ display: "flex", gap: 10, flexWrap: "wrap" }}>
          <button
            onClick={() => {
              setEditingTariff(null);
              resetFlatForm();
              setActionError("");
              setShowFlatModal(true);
            }}
            style={{
              display: "inline-flex",
              alignItems: "center",
              gap: 8,
              padding: "10px 16px",
              background: "var(--ml-panel-cta-bg)",
              color: "#fff",
              borderRadius: 8,
              fontWeight: 600,
              fontSize: 14,
              border: "none",
              cursor: "pointer",
            }}
          >
            <Plus size={16} /> Add Flat Rate (KES/m³)
          </button>
          <button
            onClick={() => {
              setEditingTariff(null);
              resetTieredForm();
              setActionError("");
              setShowTieredModal(true);
            }}
            style={{
              display: "inline-flex",
              alignItems: "center",
              gap: 8,
              padding: "10px 16px",
              background: "var(--ml-navy-cta-bg)",
              color: "#fff",
              borderRadius: 8,
              fontWeight: 600,
              fontSize: 14,
              border: "none",
              cursor: "pointer",
            }}
          >
            <Layers size={16} /> Add Tiered Rate
          </button>
        </div>
      </div>

      {/* How Tariffs Work Guide */}
      <div
        style={{
          background: "var(--ml-surface-soft)",
          border: "1px solid var(--ml-input-border)",
          borderRadius: 12,
          padding: "14px 18px",
          marginBottom: 20,
          display: "flex",
          gap: 12,
          alignItems: "flex-start",
        }}
      >
        <Info size={18} style={{ color: "var(--ml-accent-link)", flexShrink: 0, marginTop: 2 }} />
        <div style={{ fontSize: 13, color: "var(--ml-text-primary)", lineHeight: 1.5 }}>
          <strong>How Water Pricing Works:</strong> Each tariff defines the price per <strong>1 m³ (1,000 litres)</strong> of water in KES plus an optional standing/base charge.
          Because rates vary across estates and apartments, tariffs resolve automatically in this priority order:{" "}
          <strong>Meter Override → Specific House/Apartment Unit → Property Default → Global Platform Default</strong>.
          When vending directly through the STS Hardware Server, also verify matching <strong>STS Use Types</strong> in the section below.
        </div>
      </div>

      {loadError && (
        <div
          style={{
            padding: "12px 16px",
            background: "var(--ml-danger-bg)",
            border: "1px solid var(--ml-danger-border)",
            borderRadius: 10,
            color: "var(--ml-danger-accent)",
            fontSize: 13,
            marginBottom: 16,
            display: "flex",
            justifyContent: "space-between",
            alignItems: "center",
          }}
        >
          <span>{loadError}</span>
          <button
            onClick={loadTariffs}
            style={{ background: "var(--ml-danger-accent)", color: "#fff", border: "none", borderRadius: 6, padding: "5px 12px", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
          >
            Retry
          </button>
        </div>
      )}

      {/* Filter */}
      <div
        style={{
          background: "var(--ml-surface-card)",
          padding: 16,
          borderRadius: 12,
          border: "1px solid var(--ml-border)",
          marginBottom: 24,
          display: "flex",
          gap: 12,
          flexWrap: "wrap",
          alignItems: "center",
        }}
      >
        <span style={{ fontSize: 14, fontWeight: 600, color: "var(--ml-text-secondary)" }}>Filter by Property:</span>
        <select
          value={propertyFilter}
          onChange={(e) => setPropertyFilter(e.target.value)}
          style={{
            padding: "8px 12px",
            borderRadius: 8,
            border: "1px solid var(--ml-input-border)",
            fontSize: 14,
            outline: "none",
            background: "var(--ml-surface-card)",
            minWidth: 220,
          }}
        >
          <option value="">All Scopes (Global, Property &amp; Apartment Unit)</option>
          {properties.map((p) => (
            <option key={p.id} value={p.id}>
              {p.propertyName || p.name}
            </option>
          ))}
        </select>
        <button
          onClick={loadTariffs}
          style={{
            display: "inline-flex",
            alignItems: "center",
            gap: 6,
            padding: "8px 12px",
            background: "var(--ml-surface-tint)",
            border: "1px solid var(--ml-input-border)",
            borderRadius: 8,
            fontSize: 13,
            fontWeight: 500,
            cursor: "pointer",
            color: "var(--ml-text-secondary)",
          }}
        >
          <RefreshCw size={14} /> Refresh
        </button>
      </div>

      {/* Tariffs List */}
      {loading ? (
        <div style={{ padding: 48, textAlign: "center", color: "var(--ml-text-secondary)" }}>Loading water tariffs...</div>
      ) : tariffs.length === 0 ? (
        <div
          style={{
            background: "var(--ml-surface-card)",
            padding: 48,
            borderRadius: 12,
            border: "1px solid var(--ml-border)",
            textAlign: "center",
          }}
        >
          <Tag size={40} style={{ color: "#C9D6E5", margin: "0 auto 12px" }} />
          <div style={{ fontSize: 16, fontWeight: 600, color: "var(--ml-text-secondary)" }}>No active water tariffs found</div>
          <div style={{ fontSize: 14, color: "var(--ml-text-secondary)", marginTop: 4 }}>
            Click &ldquo;Add Flat Rate (KES/m³)&rdquo; above to set your water price per cubic metre.
          </div>
        </div>
      ) : (
        <div
          style={{
            display: "grid",
            gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 320px), 1fr))",
            gap: 20,
          }}
        >
          {tariffs.map((t) => {
            const prop = properties.find((p) => p.id === t.propertyId);
            const propName = t.propertyName || prop?.propertyName || prop?.name;
            const scopeBadge = t.apartmentId
              ? `Apartment / House: ${propName || "Property"} · Unit ${t.unitNumber || "Unit"}`
              : t.propertyId
              ? `Property: ${propName || "Custom"}`
              : "Global Scope";

            return (
              <div
                key={t.id}
                style={{
                  background: "var(--ml-surface-card)",
                  borderRadius: 14,
                  border: "1px solid var(--ml-border)",
                  padding: 24,
                  boxShadow: "0 1px 3px rgba(0,0,0,0.03)",
                  display: "flex",
                  flexDirection: "column",
                  justifyContent: "space-between",
                }}
              >
                <div>
                  <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", gap: 8, marginBottom: 12 }}>
                    <div>
                      <div
                        style={{
                          fontSize: 11,
                          fontWeight: 700,
                          textTransform: "uppercase",
                          color: t.apartmentId ? "var(--ml-amber-text)" : t.propertyId ? "var(--ml-accent-link)" : "var(--ml-success)",
                          background: t.apartmentId ? "var(--ml-cream)" : t.propertyId ? "var(--ml-surface-soft)" : "var(--ml-success-bg)",
                          padding: "3px 8px",
                          borderRadius: 4,
                          display: "inline-block",
                          marginBottom: 6,
                        }}
                      >
                        {scopeBadge}
                      </div>
                      <h3 style={{ fontSize: 18, fontWeight: 700, margin: 0, color: "var(--ml-text-primary)" }}>
                        {t.name}
                      </h3>
                      {t.description && (
                        <p style={{ fontSize: 12, color: "var(--ml-text-secondary)", margin: "4px 0 0" }}>{t.description}</p>
                      )}
                    </div>
                    <span
                      style={{
                        padding: "4px 10px",
                        borderRadius: 12,
                        fontSize: 12,
                        fontWeight: 600,
                        whiteSpace: "nowrap",
                        color: t.isTiered ? "var(--ml-amber-text)" : "var(--ml-accent-link)",
                        background: t.isTiered ? "var(--ml-cream)" : "var(--ml-surface-soft)",
                        border: `1px solid ${t.isTiered ? "#F2A93B" : "var(--ml-input-border)"}`,
                      }}
                    >
                      {t.isTiered ? "Tiered Tariff" : "Flat Rate"}
                    </span>
                  </div>

                  <div style={{ display: "flex", gap: 16, margin: "16px 0", padding: "12px 16px", background: "var(--ml-surface-tint)", borderRadius: 8 }}>
                    <div>
                      <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", fontWeight: 600 }}>Base Charge</div>
                      <div style={{ fontSize: 15, fontWeight: 700, color: "var(--ml-text-primary)" }}>{formatKes(t.baseCharge)}</div>
                    </div>
                    <div>
                      <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", fontWeight: 600 }}>
                        {t.isTiered ? "Pricing Model" : "Price per m³"}
                      </div>
                      <div style={{ fontSize: 15, fontWeight: 700, color: "var(--ml-accent-link)" }}>
                        {t.isTiered ? `${t.tiers.length} Tiers Defined` : `${formatKes(t.unitRate)} / m³`}
                      </div>
                    </div>
                  </div>

                  {t.isTiered && t.tiers && t.tiers.length > 0 && (
                    <div style={{ marginBottom: 16 }}>
                      <div style={{ fontSize: 12, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                        Consumption Tiers:
                      </div>
                      <div style={{ border: "1px solid var(--ml-border)", borderRadius: 8, overflow: "hidden" }}>
                        <table style={{ width: "100%", fontSize: 12, borderCollapse: "collapse" }}>
                          <thead>
                            <tr style={{ background: "var(--ml-surface-soft)", textAlign: "left" }}>
                              <th style={{ padding: "6px 10px" }}>Tier</th>
                              <th style={{ padding: "6px 10px" }}>Range (m³)</th>
                              <th style={{ padding: "6px 10px", textAlign: "right" }}>Rate / m³</th>
                            </tr>
                          </thead>
                          <tbody>
                            {t.tiers.map((tr) => (
                              <tr key={tr.id || tr.tierOrder} style={{ borderBottom: "1px solid var(--ml-surface-tint)" }}>
                                <td style={{ padding: "6px 10px", fontWeight: 600 }}>Tier {tr.tierOrder}</td>
                                <td style={{ padding: "6px 10px" }}>
                                  {tr.fromUnits} – {tr.toUnits && tr.toUnits < 99999 ? `${tr.toUnits} m³` : "∞"}
                                </td>
                                <td style={{ padding: "6px 10px", textAlign: "right", fontWeight: 700, color: "var(--ml-accent-link)" }}>
                                  {formatKes(tr.ratePerUnit)}
                                </td>
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      </div>
                    </div>
                  )}
                </div>

                <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", borderTop: "1px solid var(--ml-surface-soft)", paddingTop: 12 }}>
                  <span style={{ fontSize: 12, color: "var(--ml-text-dim)" }}>
                    Effective {new Date(t.effectiveFrom).toLocaleDateString()}
                  </span>
                  <div style={{ display: "flex", gap: 8 }}>
                    <button
                      onClick={() => openEditTariff(t)}
                      style={{
                        display: "inline-flex",
                        alignItems: "center",
                        gap: 4,
                        padding: "6px 10px",
                        borderRadius: 6,
                        border: "1px solid var(--ml-input-border)",
                        background: "var(--ml-surface-soft)",
                        color: "var(--ml-accent-link)",
                        fontSize: 12,
                        fontWeight: 600,
                        cursor: "pointer",
                      }}
                    >
                      <Pencil size={12} /> Edit
                    </button>
                    <button
                      onClick={() => handleDeactivate(t)}
                      style={{
                        display: "inline-flex",
                        alignItems: "center",
                        gap: 4,
                        padding: "6px 10px",
                        borderRadius: 6,
                        border: "1px solid var(--ml-danger-border)",
                        background: "var(--ml-danger-bg)",
                        color: "var(--ml-danger-accent)",
                        fontSize: 12,
                        fontWeight: 600,
                        cursor: "pointer",
                      }}
                    >
                      <Trash2 size={12} /> Deactivate
                    </button>
                  </div>
                </div>
              </div>
            );
          })}
        </div>
      )}

      {/* ── LIVE STS PLATFORM USE TYPES ── */}
      <StsUseTypesPanel />

      {/* Modal: Create / Edit Flat Tariff */}
      {showFlatModal && (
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
          <div className="responsive-modal" style={{ background: "var(--ml-surface-card)", borderRadius: 16, maxWidth: 500, width: "100%", padding: 24 }}>
            <div style={{ display: "flex", justifyContent: "space-between", marginBottom: 16 }}>
              <h2 style={{ fontSize: 18, fontWeight: 700, margin: 0, color: "var(--ml-text-primary)" }}>
                {editingTariff ? `Edit Tariff: ${editingTariff.name}` : "Create Flat Rate Tariff (KES / m³)"}
              </h2>
              <button
                onClick={() => {
                  setShowFlatModal(false);
                  setEditingTariff(null);
                }}
                style={{ background: "none", border: "none", cursor: "pointer", color: "var(--ml-text-secondary)" }}
              >
                <X size={20} />
              </button>
            </div>

            {actionError && (
              <div style={{ padding: "10px 14px", background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", borderRadius: 8, color: "var(--ml-danger-accent)", fontSize: 13, marginBottom: 16 }}>
                <AlertCircle size={14} style={{ display: "inline", marginRight: 6 }} />
                {actionError}
              </div>
            )}

            <form onSubmit={handleSaveFlat}>
              <div style={{ marginBottom: 12 }}>
                <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                  Tariff Name *
                </label>
                <input
                  type="text"
                  required
                  placeholder="e.g. Block A Apartment Water Rate"
                  value={flatForm.name}
                  onChange={(e) => setFlatForm({ ...flatForm, name: e.target.value })}
                  style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 14 }}
                />
              </div>

              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 14, marginBottom: 12 }}>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                    Price per m³ (KES) *
                  </label>
                  <input
                    type="number"
                    step="0.01"
                    min="0.01"
                    required
                    value={flatForm.unitRate}
                    onChange={(e) => setFlatForm({ ...flatForm, unitRate: Number(e.target.value) })}
                    style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 14 }}
                  />
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                    Base / Standing Charge (KES)
                  </label>
                  <input
                    type="number"
                    step="0.01"
                    min="0"
                    value={flatForm.baseCharge}
                    onChange={(e) => setFlatForm({ ...flatForm, baseCharge: Number(e.target.value) })}
                    style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 14 }}
                  />
                </div>
              </div>

              <div style={{ marginBottom: 12 }}>
                <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                  Applies To
                </label>
                <select
                  value={flatForm.scope}
                  onChange={(e) => setFlatForm({ ...flatForm, scope: e.target.value as ScopeMode })}
                  style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 14, background: "var(--ml-surface-card)" }}
                >
                  <option value="global">Global (Default for all apartments &amp; properties)</option>
                  <option value="property">Specific Property (Estate / Apartment Building)</option>
                  <option value="apartment">Specific Apartment / House Unit</option>
                </select>
              </div>

              {flatForm.scope === "property" && (
                <div style={{ marginBottom: 12 }}>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                    Select Property *
                  </label>
                  <select
                    required
                    value={flatForm.propertyId}
                    onChange={(e) => setFlatForm({ ...flatForm, propertyId: e.target.value })}
                    style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 14, background: "var(--ml-surface-card)" }}
                  >
                    <option value="">-- Choose Property --</option>
                    {properties.map((p) => (
                      <option key={p.id} value={p.id}>
                        {p.propertyName || p.name}
                      </option>
                    ))}
                  </select>
                </div>
              )}

              {flatForm.scope === "apartment" && (
                <div style={{ marginBottom: 12 }}>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                    Select Apartment / House Unit *
                  </label>
                  <select
                    required
                    value={flatForm.apartmentId}
                    onChange={(e) => setFlatForm({ ...flatForm, apartmentId: e.target.value })}
                    style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 14, background: "var(--ml-surface-card)" }}
                  >
                    <option value="">-- Choose Apartment / House Unit --</option>
                    {apartments.map((a) => (
                      <option key={a.apartmentId} value={a.apartmentId}>
                        {a.propertyName} · {a.buildingName} · House/Unit {a.unitNumber}
                      </option>
                    ))}
                  </select>
                  {apartments.length === 0 && (
                    <div style={{ fontSize: 12, color: "var(--ml-amber-text)", marginTop: 4 }}>
                      No houses/units registered yet. Assign an apartment &amp; house number in Water Meters first.
                    </div>
                  )}
                </div>
              )}

              <div style={{ marginBottom: 16 }}>
                <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                  Notes / Description (optional)
                </label>
                <input
                  type="text"
                  placeholder="e.g. Borehole water rate for Phase 2 apartments"
                  value={flatForm.description}
                  onChange={(e) => setFlatForm({ ...flatForm, description: e.target.value })}
                  style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 14 }}
                />
              </div>

              <div style={{ display: "flex", justifyContent: "flex-end", gap: 10 }}>
                <button
                  type="button"
                  onClick={() => {
                    setShowFlatModal(false);
                    setEditingTariff(null);
                  }}
                  style={{ padding: "9px 16px", background: "var(--ml-surface-soft)", border: "none", borderRadius: 8, fontWeight: 600, color: "var(--ml-text-secondary)", cursor: "pointer" }}
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={submitting}
                  style={{ padding: "9px 20px", background: "var(--ml-panel-cta-bg)", border: "none", borderRadius: 8, fontWeight: 600, color: "#fff", cursor: "pointer" }}
                >
                  {submitting ? "Saving..." : editingTariff ? "Save Changes" : "Create Tariff"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Modal: Create / Edit Tiered Tariff */}
      {showTieredModal && (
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
          <div className="responsive-modal" style={{ background: "var(--ml-surface-card)", borderRadius: 16, maxWidth: 600, width: "100%", padding: 24, maxHeight: "90vh", overflowY: "auto" }}>
            <div style={{ display: "flex", justifyContent: "space-between", marginBottom: 16 }}>
              <h2 style={{ fontSize: 18, fontWeight: 700, margin: 0, color: "var(--ml-text-primary)" }}>
                {editingTariff ? `Edit Tiered Tariff: ${editingTariff.name}` : "Create Tiered Water Tariff"}
              </h2>
              <button
                onClick={() => {
                  setShowTieredModal(false);
                  setEditingTariff(null);
                }}
                style={{ background: "none", border: "none", cursor: "pointer", color: "var(--ml-text-secondary)" }}
              >
                <X size={20} />
              </button>
            </div>

            {actionError && (
              <div style={{ padding: "10px 14px", background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", borderRadius: 8, color: "var(--ml-danger-accent)", fontSize: 13, marginBottom: 16 }}>
                {actionError}
              </div>
            )}

            <form onSubmit={handleSaveTiered}>
              <div style={{ marginBottom: 12 }}>
                <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                  Tariff Name *
                </label>
                <input
                  type="text"
                  required
                  placeholder="e.g. Progressive Conservation Tariff"
                  value={tieredForm.name}
                  onChange={(e) => setTieredForm({ ...tieredForm, name: e.target.value })}
                  style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 14 }}
                />
              </div>

              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 14, marginBottom: 12 }}>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                    Base Charge (KES)
                  </label>
                  <input
                    type="number"
                    step="0.01"
                    min="0"
                    value={tieredForm.baseCharge}
                    onChange={(e) => setTieredForm({ ...tieredForm, baseCharge: Number(e.target.value) })}
                    style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 14 }}
                  />
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                    Applies To
                  </label>
                  <select
                    value={tieredForm.scope}
                    onChange={(e) => setTieredForm({ ...tieredForm, scope: e.target.value as ScopeMode })}
                    style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 14, background: "var(--ml-surface-card)" }}
                  >
                    <option value="global">Global (All properties)</option>
                    <option value="property">Specific Property</option>
                    <option value="apartment">Specific Apartment / Unit</option>
                  </select>
                </div>
              </div>

              {tieredForm.scope === "property" && (
                <div style={{ marginBottom: 12 }}>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                    Select Property *
                  </label>
                  <select
                    required
                    value={tieredForm.propertyId}
                    onChange={(e) => setTieredForm({ ...tieredForm, propertyId: e.target.value })}
                    style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 14, background: "var(--ml-surface-card)" }}
                  >
                    <option value="">-- Choose Property --</option>
                    {properties.map((p) => (
                      <option key={p.id} value={p.id}>
                        {p.propertyName || p.name}
                      </option>
                    ))}
                  </select>
                </div>
              )}

              {tieredForm.scope === "apartment" && (
                <div style={{ marginBottom: 12 }}>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                    Select Apartment / House Unit *
                  </label>
                  <select
                    required
                    value={tieredForm.apartmentId}
                    onChange={(e) => setTieredForm({ ...tieredForm, apartmentId: e.target.value })}
                    style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 14, background: "var(--ml-surface-card)" }}
                  >
                    <option value="">-- Choose Apartment / House Unit --</option>
                    {apartments.map((a) => (
                      <option key={a.apartmentId} value={a.apartmentId}>
                        {a.propertyName} · {a.buildingName} · House/Unit {a.unitNumber}
                      </option>
                    ))}
                  </select>
                </div>
              )}

              <div style={{ marginBottom: 16 }}>
                <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 8 }}>
                  <label style={{ fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)" }}>
                    Consumption Tiers (KES / m³)
                  </label>
                  <button
                    type="button"
                    onClick={() => {
                      const last = tieredForm.tiers[tieredForm.tiers.length - 1];
                      setTieredForm({
                        ...tieredForm,
                        tiers: [
                          ...tieredForm.tiers,
                          {
                            tierOrder: tieredForm.tiers.length + 1,
                            fromUnits: last ? last.toUnits : 0,
                            toUnits: 999999,
                            ratePerUnit: last ? last.ratePerUnit + 20 : 150,
                          },
                        ],
                      });
                    }}
                    style={{ fontSize: 12, fontWeight: 600, color: "var(--ml-accent-link)", background: "none", border: "none", cursor: "pointer" }}
                  >
                    + Add Tier
                  </button>
                </div>
                <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
                  {tieredForm.tiers.map((tier, idx) => (
                    <div key={idx} style={{ display: "flex", gap: 8, alignItems: "center", flexWrap: "wrap" }}>
                      <span style={{ fontSize: 12, fontWeight: 700, width: 32, color: "var(--ml-text-secondary)" }}>
                        T{idx + 1}
                      </span>
                      <input
                        type="number"
                        step="0.01"
                        placeholder="From m³"
                        value={tier.fromUnits}
                        onChange={(e) => {
                          const newTiers = [...tieredForm.tiers];
                          newTiers[idx].fromUnits = Number(e.target.value);
                          setTieredForm({ ...tieredForm, tiers: newTiers });
                        }}
                        style={{ width: 90, padding: "6px 10px", borderRadius: 6, border: "1px solid var(--ml-input-border)", fontSize: 13 }}
                      />
                      <span style={{ fontSize: 12, color: "var(--ml-text-dim)" }}>to</span>
                      <input
                        type="number"
                        step="0.01"
                        placeholder="To m³ (999999=∞)"
                        value={tier.toUnits}
                        onChange={(e) => {
                          const newTiers = [...tieredForm.tiers];
                          newTiers[idx].toUnits = Number(e.target.value);
                          setTieredForm({ ...tieredForm, tiers: newTiers });
                        }}
                        style={{ width: 110, padding: "6px 10px", borderRadius: 6, border: "1px solid var(--ml-input-border)", fontSize: 13 }}
                      />
                      <input
                        type="number"
                        step="0.01"
                        placeholder="KES / m³"
                        value={tier.ratePerUnit}
                        onChange={(e) => {
                          const newTiers = [...tieredForm.tiers];
                          newTiers[idx].ratePerUnit = Number(e.target.value);
                          setTieredForm({ ...tieredForm, tiers: newTiers });
                        }}
                        style={{ width: 110, padding: "6px 10px", borderRadius: 6, border: "1px solid var(--ml-input-border)", fontSize: 13 }}
                      />
                      <span style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>KES/m³</span>
                      {tieredForm.tiers.length > 1 && (
                        <button
                          type="button"
                          onClick={() =>
                            setTieredForm({
                              ...tieredForm,
                              tiers: tieredForm.tiers.filter((_, i) => i !== idx),
                            })
                          }
                          style={{ border: "none", background: "none", color: "var(--ml-danger-accent)", cursor: "pointer", fontSize: 12 }}
                        >
                          ×
                        </button>
                      )}
                    </div>
                  ))}
                </div>
              </div>

              <div style={{ display: "flex", justifyContent: "flex-end", gap: 10 }}>
                <button
                  type="button"
                  onClick={() => {
                    setShowTieredModal(false);
                    setEditingTariff(null);
                  }}
                  style={{ padding: "9px 16px", background: "var(--ml-surface-soft)", border: "none", borderRadius: 8, fontWeight: 600, color: "var(--ml-text-secondary)", cursor: "pointer" }}
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={submitting}
                  style={{ padding: "9px 20px", background: "var(--ml-navy-cta-bg)", border: "none", borderRadius: 8, fontWeight: 600, color: "#fff", cursor: "pointer" }}
                >
                  {submitting ? "Saving..." : editingTariff ? "Save Changes" : "Create Tiered Tariff"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
