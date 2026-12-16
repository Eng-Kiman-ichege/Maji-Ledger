"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { api } from "@/lib/api/client";
import { useAuth } from "@/contexts/AuthContext";
import type {
  WaterMeterDto,
  WaterMeterDetailDto,
  PropertyDto,
  WaterApartmentOptionDto,
  WaterTariffDto,
  MeterStatus,
  MeterType,
  MeterIntegrationType,
} from "@/types/domain";
import {
  Gauge,
  Plus,
  Search,
  CheckCircle2,
  ArrowRightLeft,
  QrCode,
  Eye,
  Layers,
  Wrench,
  X,
  RefreshCw,
  Zap,
  Copy,
  Pencil,
} from "lucide-react";

const STATUS_CONFIG: Record<
  string,
  { label: string; color: string; bg: string; border: string }
> = {
  Active: { label: "Active", color: "#059669", bg: "#ecfdf5", border: "#a7f3d0" },
  Inactive: { label: "Inactive", color: "#64748b", bg: "#f8fafc", border: "#e2e8f0" },
  Suspended: { label: "Suspended", color: "#d97706", bg: "#fffbeb", border: "#fde68a" },
  Faulty: { label: "Faulty", color: "#dc2626", bg: "#fef2f2", border: "#fecaca" },
  Disconnected: { label: "Disconnected", color: "#9333ea", bg: "#faf5ff", border: "#e9d5ff" },
  UnderMaintenance: { label: "Maintenance", color: "#0284c7", bg: "#f0f9ff", border: "#bae6fd" },
};

function DonutChart({ pct, color = "#0284c7", size = 76 }: { pct: number; color?: string; size?: number }) {
  const r = (size - 14) / 2;
  const circ = 2 * Math.PI * r;
  const fill = Math.min(pct / 100, 1) * circ;
  return (
    <svg width={size} height={size} style={{ transform: "rotate(-90deg)" }}>
      <circle cx={size / 2} cy={size / 2} r={r} fill="none" stroke="#e0f2fe" strokeWidth={10} />
      <circle
        cx={size / 2}
        cy={size / 2}
        r={r}
        fill="none"
        stroke={color}
        strokeWidth={10}
        strokeDasharray={`${fill} ${circ - fill}`}
        strokeLinecap="round"
      />
    </svg>
  );
}

export default function WaterMetersPage() {
  const { isOwner } = useAuth();
  const [meters, setMeters] = useState<WaterMeterDto[]>([]);
  const [properties, setProperties] = useState<PropertyDto[]>([]);
  const [apartments, setApartments] = useState<WaterApartmentOptionDto[]>([]);
  const [tariffs, setTariffs] = useState<WaterTariffDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [search, setSearch] = useState("");
  const [statusFilter, setStatusFilter] = useState("");
  const [propertyFilter, setPropertyFilter] = useState("");

  // Modals
  const [showRegisterModal, setShowRegisterModal] = useState(false);
  const [editModal, setEditModal] = useState<{
    meter: WaterMeterDto;
    meterNumber: string;
    serialNumber: string;
    manufacturer: string;
    model: string;
    type: MeterType;
    integrationType: MeterIntegrationType;
    notes: string;
    assignmentMode: "keep" | "existing" | "custom" | "unassign";
    apartmentId: string;
    propertyName: string;
    buildingName: string;
    unitNumber: string;
    tariffId: string;
  } | null>(null);
  const [showTransferModal, setShowTransferModal] = useState<WaterMeterDto | null>(null);
  const [showStatusModal, setShowStatusModal] = useState<WaterMeterDto | null>(null);
  const [showDetailModal, setShowDetailModal] = useState<WaterMeterDetailDto | null>(null);

  // Form states
  const [registerForm, setRegisterForm] = useState({
    meterNumber: "",
    serialNumber: "",
    manufacturer: "",
    model: "",
    type: "Prepaid" as MeterType,
    integrationType: "ApiIntegrated" as MeterIntegrationType,
    assignmentMode: "custom" as "existing" | "custom" | "none",
    apartmentId: "",
    propertyName: "",
    buildingName: "",
    unitNumber: "",
    tariffId: "",
    notes: "",
    syncToSts: true,
    stsCustomerName: "",
    stsUseTypeId: "RES01",
  });

  const [stsModal, setStsModal] = useState<{
    meterNumber: string;
    loading: boolean;
    error: string;
    contract: any;
    syncSuccess: string;
  } | null>(null);

  const [transferMode, setTransferMode] = useState<"existing" | "custom" | "unassign">("existing");
  const [transferApartmentId, setTransferApartmentId] = useState("");
  const [transferPropertyName, setTransferPropertyName] = useState("");
  const [transferBuildingName, setTransferBuildingName] = useState("");
  const [transferUnitNumber, setTransferUnitNumber] = useState("");
  const [newStatus, setNewStatus] = useState<MeterStatus>("Active");
  const [statusReason, setStatusReason] = useState("");

  const [submitting, setSubmitting] = useState(false);
  const [actionError, setActionError] = useState("");

  const [stsUseTypes, setStsUseTypes] = useState<Array<{ id: string; name: string; price: number }>>([]);
  const [vendModal, setVendModal] = useState<{
    meter: WaterMeterDto;
    vendingType: 0 | 1;
    waterUnits: string;
    amountKes: string;
    unitPrice: number;
    loading: boolean;
    error: string;
    token: string;
    mode: string;
    copied: boolean;
  } | null>(null);

  useEffect(() => {
    loadMeters();
    loadMetadata();
    if (!isOwner) {
      api.get<any>("/api/v1/tokens/sts/use-types")
        .then((res) => {
          const rawList = res?.Data || res?.data || (Array.isArray(res) ? res : []);
          const mapped = rawList.map((u: any) => ({
            id: u.ID || u.id || "",
            name: u.Name || u.name || u.ID || u.id || "",
            price: Number(u.Price ?? u.price ?? 150),
          })).filter((u: any) => u.id);
          setStsUseTypes(mapped);
          if (mapped.length > 0) {
            setRegisterForm((prev) => ({ ...prev, stsUseTypeId: mapped[0].id }));
          }
        })
        .catch(() => {});
    }
  }, [statusFilter, propertyFilter, isOwner]);

  const loadMetadata = async () => {
    try {
      const [propsRes, aptsRes, tariffsRes] = await Promise.all([
        api.get<PropertyDto[]>("/api/v1/properties").catch(() => []),
        api.get<WaterApartmentOptionDto[]>("/api/v1/water/meters/apartments").catch(() => []),
        api.get<WaterTariffDto[]>("/api/v1/tariffs").catch(() => []),
      ]);
      setProperties(propsRes);
      setApartments(aptsRes);
      setTariffs(tariffsRes);
    } catch {
      // Optional lookup data
    }
  };

  const loadMeters = async () => {
    setLoading(true);
    setLoadError(null);
    try {
      const params = new URLSearchParams();
      if (statusFilter) params.append("status", statusFilter);
      if (propertyFilter) params.append("propertyId", propertyFilter);
      const query = params.toString();
      const res = await api.get<WaterMeterDto[]>(`/api/v1/water/meters${query ? `?${query}` : ""}`);
      setMeters(res);
    } catch (err: any) {
      setLoadError(err?.message || "Failed to load water meters.");
    } finally {
      setLoading(false);
    }
  };

  const openEditMeter = (m: WaterMeterDto) => {
    setActionError("");
    setEditModal({
      meter: m,
      meterNumber: m.meterNumber,
      serialNumber: m.serialNumber || "",
      manufacturer: m.manufacturer || "",
      model: m.model || "",
      type: m.type,
      integrationType: m.integrationType,
      notes: m.notes || "",
      assignmentMode: m.currentApartmentId ? "keep" : "custom",
      apartmentId: m.currentApartmentId || "",
      propertyName: m.propertyName || "",
      buildingName: m.buildingName || "",
      unitNumber: m.unitNumber || "",
      tariffId: m.tariffId || "",
    });
  };

  const handleRegister = async (e: React.FormEvent) => {
    e.preventDefault();
    setSubmitting(true);
    setActionError("");
    try {
      const payload: Record<string, any> = {
        meterNumber: registerForm.meterNumber.trim(),
        serialNumber: registerForm.serialNumber.trim() || null,
        manufacturer: registerForm.manufacturer.trim() || null,
        model: registerForm.model.trim() || null,
        type: registerForm.type,
        integrationType: registerForm.integrationType,
        tariffId: registerForm.tariffId || null,
        notes: registerForm.notes.trim() || null,
      };

      if (registerForm.assignmentMode === "existing" && registerForm.apartmentId) {
        payload.apartmentId = registerForm.apartmentId;
      } else if (registerForm.assignmentMode === "custom") {
        if (registerForm.propertyName.trim() || registerForm.unitNumber.trim()) {
          payload.propertyName = registerForm.propertyName.trim() || null;
          payload.buildingName = registerForm.buildingName.trim() || null;
          payload.unitNumber = registerForm.unitNumber.trim() || null;
        }
      }

      await api.post("/api/v1/water/meters", payload);

      if (registerForm.syncToSts) {
        const locationLabel = [registerForm.propertyName.trim(), registerForm.unitNumber.trim()]
          .filter(Boolean)
          .join(" - ");
        try {
          await api.post("/api/v1/tokens/sts/register-meter", {
            meterNumber: registerForm.meterNumber.trim(),
            customerName: registerForm.stsCustomerName.trim() || locationLabel || registerForm.meterNumber.trim(),
            address: locationLabel || registerForm.notes.trim() || "",
            useTypeId: registerForm.stsUseTypeId.trim() || "RES01",
          });
        } catch (stsErr: any) {
          console.warn("Local meter registered, STS sync warning:", stsErr?.message);
        }
      }

      setShowRegisterModal(false);
      setRegisterForm({
        meterNumber: "",
        serialNumber: "",
        manufacturer: "",
        model: "",
        type: "Prepaid",
        integrationType: "ApiIntegrated",
        assignmentMode: apartments.length > 0 ? "existing" : "custom",
        apartmentId: "",
        propertyName: "",
        buildingName: "",
        unitNumber: "",
        tariffId: "",
        notes: "",
        syncToSts: true,
        stsCustomerName: "",
        stsUseTypeId: stsUseTypes[0]?.id || "RES01",
      });
      await Promise.all([loadMeters(), loadMetadata()]);
    } catch (err: any) {
      setActionError(err?.message || "Failed to register meter");
    } finally {
      setSubmitting(false);
    }
  };

  const handleEditSave = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editModal) return;
    setSubmitting(true);
    setActionError("");
    try {
      const payload: Record<string, any> = {
        meterNumber: editModal.meterNumber.trim(),
        serialNumber: editModal.serialNumber.trim() || null,
        manufacturer: editModal.manufacturer.trim() || null,
        model: editModal.model.trim() || null,
        type: editModal.type,
        integrationType: editModal.integrationType,
        notes: editModal.notes.trim() || null,
        clearTariff: !editModal.tariffId,
        tariffId: editModal.tariffId || null,
      };

      if (editModal.assignmentMode === "unassign") {
        payload.unassignApartment = true;
      } else if (editModal.assignmentMode === "existing" && editModal.apartmentId) {
        payload.apartmentId = editModal.apartmentId;
      } else if (editModal.assignmentMode === "custom") {
        if (editModal.propertyName.trim() || editModal.unitNumber.trim()) {
          payload.propertyName = editModal.propertyName.trim() || null;
          payload.buildingName = editModal.buildingName.trim() || null;
          payload.unitNumber = editModal.unitNumber.trim() || null;
        }
      }

      await api.put(`/api/v1/water/meters/${editModal.meter.id}`, payload);
      setEditModal(null);
      await Promise.all([loadMeters(), loadMetadata()]);
    } catch (err: any) {
      setActionError(err?.message || "Failed to update meter");
    } finally {
      setSubmitting(false);
    }
  };

  const openStsContractModal = async (meterNumber: string) => {
    setStsModal({ meterNumber, loading: true, error: "", contract: null, syncSuccess: "" });
    try {
      const res = await api.get<any>(`/api/v1/tokens/sts/contract/${encodeURIComponent(meterNumber)}`);
      setStsModal({ meterNumber, loading: false, error: "", contract: res?.Data || res?.data || res, syncSuccess: "" });
    } catch (err: any) {
      setStsModal({
        meterNumber,
        loading: false,
        error: err?.message || "Could not fetch STS contract info",
        contract: null,
        syncSuccess: "",
      });
    }
  };

  const handleSyncToSts = async (meterNumber: string) => {
    if (!stsModal) return;
    setStsModal({ ...stsModal, loading: true, error: "", syncSuccess: "" });
    try {
      await api.post("/api/v1/tokens/sts/register-meter", {
        meterNumber,
        customerName: meterNumber,
        address: "",
        useTypeId: "RES01",
      });
      const res = await api.get<any>(`/api/v1/tokens/sts/contract/${encodeURIComponent(meterNumber)}`);
      setStsModal({
        meterNumber,
        loading: false,
        error: "",
        contract: res?.Data || res?.data || res,
        syncSuccess: "Meter registered on STS platform!",
      });
    } catch (err: any) {
      setStsModal({
        ...stsModal,
        loading: false,
        error: err?.message || "Failed to register meter on STS platform",
      });
    }
  };

  const openVendModal = async (meter: WaterMeterDto) => {
    const defaultPrice = Number(meter.effectiveUnitRate || stsUseTypes[0]?.price || 150);
    setVendModal({
      meter,
      vendingType: 1,
      waterUnits: "1.000",
      amountKes: defaultPrice.toFixed(2),
      unitPrice: defaultPrice,
      loading: false,
      error: "",
      token: "",
      mode: "",
      copied: false,
    });
  };

  const handleVendSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!vendModal) return;
    setVendModal({ ...vendModal, loading: true, error: "", token: "" });
    try {
      const value = vendModal.vendingType === 1
        ? Number(vendModal.waterUnits)
        : Number(vendModal.amountKes);
      const res = await api.post<{ token: string; mode?: string; vendingAmount?: number; vendingQuantity?: number }>(
        "/api/v1/tokens/sts/vend",
        {
          meterNumber: vendModal.meter.meterNumber,
          amountOrQuantity: value,
          vendingType: vendModal.vendingType,
        }
      );
      setVendModal((prev) =>
        prev
          ? {
              ...prev,
              loading: false,
              token: res.token,
              mode: res.mode || "Unknown",
              waterUnits: res.vendingQuantity != null ? Number(res.vendingQuantity).toFixed(3) : prev.waterUnits,
              amountKes: res.vendingAmount != null ? Number(res.vendingAmount).toFixed(2) : prev.amountKes,
            }
          : null
      );
    } catch (err: any) {
      setVendModal((prev) =>
        prev ? { ...prev, loading: false, error: err?.message || "Failed to vend token" } : null
      );
    }
  };

  const handleTransfer = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!showTransferModal) return;
    setSubmitting(true);
    setActionError("");
    try {
      const payload: Record<string, any> = {};
      if (transferMode === "existing" && transferApartmentId) {
        payload.newApartmentId = transferApartmentId;
      } else if (transferMode === "custom" && (transferPropertyName.trim() || transferUnitNumber.trim())) {
        payload.propertyName = transferPropertyName.trim() || null;
        payload.buildingName = transferBuildingName.trim() || null;
        payload.unitNumber = transferUnitNumber.trim() || null;
      }
      await api.post(`/api/v1/water/meters/${showTransferModal.id}/transfer`, payload);
      setShowTransferModal(null);
      setTransferApartmentId("");
      setTransferPropertyName("");
      setTransferBuildingName("");
      setTransferUnitNumber("");
      await Promise.all([loadMeters(), loadMetadata()]);
    } catch (err: any) {
      setActionError(err?.message || "Failed to transfer meter");
    } finally {
      setSubmitting(false);
    }
  };

  const handleStatusChange = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!showStatusModal) return;
    setSubmitting(true);
    setActionError("");
    try {
      await api.patch(`/api/v1/water/meters/${showStatusModal.id}/status`, {
        status: newStatus,
        reason: statusReason.trim() || null,
      });
      setShowStatusModal(null);
      setStatusReason("");
      await loadMeters();
    } catch (err: any) {
      setActionError(err?.message || "Failed to update status");
    } finally {
      setSubmitting(false);
    }
  };

  const viewDetails = async (id: string) => {
    try {
      const res = await api.get<WaterMeterDetailDto>(`/api/v1/water/meters/${id}`);
      setShowDetailModal(res);
    } catch (err: any) {
      alert("Failed to load meter details: " + err.message);
    }
  };

  const filteredMeters = meters.filter((m) => {
    const q = search.toLowerCase();
    return (
      m.meterNumber.toLowerCase().includes(q) ||
      (m.serialNumber && m.serialNumber.toLowerCase().includes(q)) ||
      (m.propertyName && m.propertyName.toLowerCase().includes(q)) ||
      (m.unitNumber && m.unitNumber.toLowerCase().includes(q)) ||
      (m.manufacturer && m.manufacturer.toLowerCase().includes(q))
    );
  });

  const totalMeters = meters.length;
  const activeMeters = meters.filter((m) => m.status === "Active").length;
  const prepaidCount = meters.filter((m) => m.type === "Prepaid").length;
  const faultyCount = meters.filter(
    (m) => m.status === "Faulty" || m.status === "UnderMaintenance"
  ).length;

  const healthPct = totalMeters > 0 ? Math.round((activeMeters / totalMeters) * 100) : 0;

  return (
    <div style={{ padding: "28px 32px", maxWidth: 1440, margin: "0 auto", display: "flex", flexDirection: "column", gap: 24, paddingBottom: 40 }}>
      {/* ── HERO BANNER ── */}
      <div
        style={{
          background: "linear-gradient(135deg, #082f49 0%, #0c4a6e 35%, #0284c7 70%, #0ea5e9 100%)",
          borderRadius: 20,
          padding: "32px 36px",
          position: "relative",
          overflow: "hidden",
          color: "#ffffff",
          boxShadow: "0 10px 30px -10px rgba(2, 132, 199, 0.4)",
        }}
      >
        <div style={{ position: "absolute", right: -50, top: -50, width: 220, height: 220, borderRadius: "50%", background: "rgba(255,255,255,0.06)", pointerEvents: "none" }} />
        <div style={{ position: "absolute", right: 80, bottom: -60, width: 160, height: 160, borderRadius: "50%", background: "rgba(255,255,255,0.08)", pointerEvents: "none" }} />

        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", flexWrap: "wrap", gap: 16, position: "relative" }}>
          <div>
            <div style={{ display: "flex", alignItems: "center", gap: 10, marginBottom: 8 }}>
              <div style={{ background: "rgba(255,255,255,0.15)", borderRadius: 8, padding: "5px 12px", fontSize: 11, fontWeight: 700, letterSpacing: "0.08em", textTransform: "uppercase" }}>
                💧 Maji Ledger
              </div>
              <div style={{ background: "rgba(14,165,233,0.5)", borderRadius: 6, padding: "4px 10px", fontSize: 11, fontWeight: 800, border: "1px solid rgba(255,255,255,0.2)" }}>
                Meters Registry & Telemetry
              </div>
            </div>
            <h1 style={{ fontSize: "clamp(22px, 3vw, 30px)", fontWeight: 900, margin: "0 0 6px", letterSpacing: "-0.5px" }}>
              Water Meters Fleet
            </h1>
            <p style={{ fontSize: 14, color: "rgba(255,255,255,0.75)", margin: 0 }}>
              IEC 62055-41 STS prepaid meters, apartment unit assignments, QR codes, and hardware telemetry.
            </p>
          </div>

          {!isOwner && (
            <button
              onClick={() => {
                setActionError("");
                setRegisterForm((prev) => ({
                  ...prev,
                  assignmentMode: apartments.length > 0 ? "existing" : "custom",
                }));
                setShowRegisterModal(true);
              }}
              style={{
                display: "inline-flex",
                alignItems: "center",
                gap: 8,
                padding: "10px 18px",
                background: "#ffffff",
                color: "#0369a1",
                borderRadius: 10,
                fontSize: 13,
                fontWeight: 800,
                border: "none",
                cursor: "pointer",
                boxShadow: "0 4px 14px rgba(0,0,0,0.15)",
              }}
            >
              <Plus size={16} /> Register Water Meter
            </button>
          )}
        </div>

        {/* Quick stat pills */}
        <div style={{ display: "flex", gap: 14, marginTop: 24, flexWrap: "wrap", position: "relative" }}>
          {[
            { label: "Total Fleet", value: totalMeters, icon: "⚡" },
            { label: "Active Online", value: activeMeters, icon: "✅" },
            { label: "STS Prepaid", value: prepaidCount, icon: "🔑" },
            { label: "Maintenance / Fault", value: faultyCount, icon: "🔧" },
            { label: "Fleet Health", value: `${healthPct}%`, icon: "📈" },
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
                minWidth: 120,
              }}
            >
              <span style={{ fontSize: 9, fontWeight: 700, letterSpacing: "0.08em", textTransform: "uppercase", color: "rgba(255,255,255,0.6)" }}>
                {s.icon} {s.label}
              </span>
              <span style={{ fontSize: 20, fontWeight: 900, lineHeight: 1.2 }}>{s.value}</span>
            </div>
          ))}
        </div>
      </div>

      {loadError && (
        <div
          style={{
            background: "#fef2f2",
            border: "1px solid #fecaca",
            borderRadius: 12,
            padding: "12px 16px",
            display: "flex",
            alignItems: "center",
            justifyContent: "space-between",
            color: "#991b1b",
            fontSize: 13,
            fontWeight: 600,
          }}
        >
          <span>{loadError}</span>
          <button
            type="button"
            onClick={loadMeters}
            style={{ background: "#dc2626", color: "#fff", border: "none", borderRadius: 8, padding: "6px 12px", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
          >
            Retry
          </button>
        </div>
      )}

      {/* ── KPI CARDS ── */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(260px, 1fr))", gap: 18 }}>
        {/* Fleet Online Donut */}
        <div style={{ background: "#ffffff", borderRadius: 16, padding: 22, border: "1px solid #e2e8f0", boxShadow: "0 4px 18px -4px rgba(0,0,0,0.06)" }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start" }}>
            <div>
              <div style={{ fontSize: 11, fontWeight: 700, color: "#0284c7", textTransform: "uppercase", letterSpacing: "0.07em" }}>
                Fleet Online Health
              </div>
              <div style={{ fontSize: 32, fontWeight: 900, color: "#0f172a", lineHeight: 1.1, marginTop: 4 }}>
                {healthPct}<span style={{ fontSize: 18, color: "#64748b" }}>%</span>
              </div>
              <div style={{ fontSize: 12, color: "#64748b", marginTop: 4 }}>
                {activeMeters} online of {totalMeters} registered meters
              </div>
            </div>
            <div style={{ position: "relative", width: 76, height: 76 }}>
              <DonutChart pct={healthPct} color="#0284c7" size={76} />
              <div style={{ position: "absolute", inset: 0, display: "flex", alignItems: "center", justifyContent: "center", fontSize: 13, fontWeight: 800, color: "#0284c7" }}>
                {healthPct}%
              </div>
            </div>
          </div>
          <div style={{ background: "#f1f5f9", borderRadius: 8, height: 6, overflow: "hidden", marginTop: 16 }}>
            <div style={{ width: `${healthPct}%`, height: "100%", background: "linear-gradient(90deg, #0284c7, #38bdf8)", borderRadius: 8 }} />
          </div>
        </div>

        {/* Meter Types */}
        <div style={{ background: "#ffffff", borderRadius: 16, padding: 22, border: "1px solid #e2e8f0", boxShadow: "0 4px 18px -4px rgba(0,0,0,0.06)" }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", marginBottom: 12 }}>
            <div>
              <div style={{ fontSize: 11, fontWeight: 700, color: "#059669", textTransform: "uppercase", letterSpacing: "0.07em" }}>
                Vending Architecture
              </div>
              <div style={{ fontSize: 28, fontWeight: 900, color: "#0f172a", lineHeight: 1.1, marginTop: 4 }}>
                {prepaidCount} <span style={{ fontSize: 16, color: "#64748b" }}>Prepaid STS</span>
              </div>
              <div style={{ fontSize: 12, color: "#64748b", marginTop: 2 }}>IEC 62055-41 20-digit token compliant</div>
            </div>
            <div style={{ background: "#ecfdf5", borderRadius: 12, padding: "10px 12px", border: "1px solid #a7f3d0" }}>
              <Layers size={22} color="#059669" />
            </div>
          </div>
          <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 8 }}>
            <div style={{ background: "#f8fafc", padding: "8px 12px", borderRadius: 8 }}>
              <div style={{ fontSize: 10, color: "#64748b", fontWeight: 700 }}>PREPAID</div>
              <div style={{ fontSize: 16, fontWeight: 800, color: "#0284c7" }}>{prepaidCount}</div>
            </div>
            <div style={{ background: "#f8fafc", padding: "8px 12px", borderRadius: 8 }}>
              <div style={{ fontSize: 10, color: "#64748b", fontWeight: 700 }}>OTHER / MONIT.</div>
              <div style={{ fontSize: 16, fontWeight: 800, color: "#64748b" }}>{totalMeters - prepaidCount}</div>
            </div>
          </div>
        </div>

        {/* Faulty / Maintenance */}
        <div style={{ background: "#ffffff", borderRadius: 16, padding: 22, border: `1px solid ${faultyCount > 0 ? "#fecaca" : "#e2e8f0"}`, boxShadow: "0 4px 18px -4px rgba(0,0,0,0.06)" }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", marginBottom: 12 }}>
            <div>
              <div style={{ fontSize: 11, fontWeight: 700, color: faultyCount > 0 ? "#dc2626" : "#059669", textTransform: "uppercase", letterSpacing: "0.07em" }}>
                Fleet Fault Status
              </div>
              <div style={{ fontSize: 28, fontWeight: 900, color: faultyCount > 0 ? "#dc2626" : "#0f172a", lineHeight: 1.1, marginTop: 4 }}>
                {faultyCount} <span style={{ fontSize: 16, color: "#64748b" }}>Meters</span>
              </div>
              <div style={{ fontSize: 12, color: "#64748b", marginTop: 2 }}>
                {faultyCount > 0 ? "Hardware requiring technician service" : "Zero hardware alerts reported"}
              </div>
            </div>
            <div style={{ background: faultyCount > 0 ? "#fef2f2" : "#f0fdf4", borderRadius: 12, padding: "10px 12px", border: `1px solid ${faultyCount > 0 ? "#fecaca" : "#a7f3d0"}` }}>
              {faultyCount > 0 ? <Wrench size={22} color="#dc2626" /> : <CheckCircle2 size={22} color="#059669" />}
            </div>
          </div>
          <div style={{ background: faultyCount > 0 ? "#fee2e2" : "#f0fdf4", borderRadius: 8, padding: "8px 12px", fontSize: 12, color: faultyCount > 0 ? "#991b1b" : "#166534", fontWeight: 600 }}>
            {faultyCount > 0 ? "Schedule meter replacement / audit" : "100% Meters operational"}
          </div>
        </div>
      </div>

      {/* ── FILTER & SEARCH BAR ── */}
      <div
        style={{
          background: "#ffffff",
          borderRadius: 14,
          padding: "16px 20px",
          border: "1px solid #e2e8f0",
          boxShadow: "0 2px 10px -2px rgba(0,0,0,0.04)",
          display: "flex",
          gap: 12,
          flexWrap: "wrap",
          alignItems: "center",
          justifyContent: "space-between",
        }}
      >
        <div style={{ display: "flex", gap: 10, alignItems: "center", flexWrap: "wrap", flex: 1 }}>
          <div style={{ position: "relative", flex: 1, minWidth: 260 }}>
            <Search
              size={15}
              style={{ position: "absolute", left: 12, top: "50%", transform: "translateY(-50%)", color: "#94a3b8" }}
            />
            <input
              type="text"
              placeholder="Search by meter #, serial, property, or unit..."
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              style={{
                width: "100%",
                padding: "9px 14px 9px 36px",
                borderRadius: 8,
                border: "1.5px solid #e2e8f0",
                fontSize: 13,
                outline: "none",
                background: "#f8fafc",
                color: "#0f172a",
                boxSizing: "border-box",
              }}
            />
          </div>

          <select
            value={statusFilter}
            onChange={(e) => setStatusFilter(e.target.value)}
            style={{
              padding: "8px 12px",
              borderRadius: 8,
              border: "1.5px solid #e2e8f0",
              fontSize: 13,
              outline: "none",
              background: "#f8fafc",
              color: "#0f172a",
              cursor: "pointer",
            }}
          >
            <option value="">All Statuses ({meters.length})</option>
            <option value="Active">Active</option>
            <option value="Inactive">Inactive</option>
            <option value="Suspended">Suspended</option>
            <option value="Faulty">Faulty</option>
            <option value="Disconnected">Disconnected</option>
            <option value="UnderMaintenance">Under Maintenance</option>
          </select>

          <select
            value={propertyFilter}
            onChange={(e) => setPropertyFilter(e.target.value)}
            style={{
              padding: "8px 12px",
              borderRadius: 8,
              border: "1.5px solid #e2e8f0",
              fontSize: 13,
              outline: "none",
              background: "#f8fafc",
              color: "#0f172a",
              cursor: "pointer",
            }}
          >
            <option value="">All Properties ({properties.length})</option>
            {properties.map((p) => (
              <option key={p.id} value={p.id}>
                {p.propertyName || p.name}
              </option>
            ))}
          </select>

          <button
            onClick={loadMeters}
            style={{
              display: "inline-flex",
              alignItems: "center",
              gap: 6,
              padding: "8px 14px",
              background: "#f8fafc",
              border: "1.5px solid #e2e8f0",
              borderRadius: 8,
              fontSize: 13,
              fontWeight: 600,
              cursor: "pointer",
              color: "#475569",
            }}
          >
            <RefreshCw size={13} /> Refresh
          </button>
        </div>

        <div style={{ fontSize: 13, color: "#64748b", fontWeight: 600 }}>
          Showing <span style={{ color: "#0f172a", fontWeight: 800 }}>{filteredMeters.length}</span> meters
        </div>
      </div>

      {/* Meters Table */}
      <div
        style={{
          background: "#fff",
          borderRadius: 12,
          border: "1px solid #e2e8f0",
          overflow: "hidden",
        }}
      >
        {loading ? (
          <div style={{ padding: 48, textAlign: "center", color: "#64748b" }}>Loading water meters fleet...</div>
        ) : filteredMeters.length === 0 ? (
          <div style={{ padding: 48, textAlign: "center" }}>
            <Gauge size={40} style={{ color: "#cbd5e1", margin: "0 auto 12px" }} />
            <div style={{ fontSize: 16, fontWeight: 600, color: "#334155" }}>No water meters found</div>
            <div style={{ fontSize: 14, color: "#64748b", marginTop: 4 }}>
              Register a meter or clear search filters.
            </div>
          </div>
        ) : (
          <div style={{ overflowX: "auto" }}>
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 14 }}>
              <thead>
                <tr style={{ background: "#f8fafc", borderBottom: "1px solid #e2e8f0", textAlign: "left" }}>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "#475569" }}>Meter #</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "#475569" }}>Serial & Model</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "#475569" }}>Property & Unit</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "#475569" }}>Type & Mode</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "#475569" }}>Status</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "#475569" }}>Last Reading</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "#475569", textAlign: "right" }}>
                    Actions
                  </th>
                </tr>
              </thead>
              <tbody>
                {filteredMeters.map((m) => {
                  const badge = STATUS_CONFIG[m.status] || STATUS_CONFIG.Active;
                  return (
                    <tr
                      key={m.id}
                      style={{
                        borderBottom: "1px solid #f1f5f9",
                        transition: "background 0.15s",
                      }}
                    >
                      <td style={{ padding: "14px 16px" }}>
                        <div style={{ fontWeight: 700, color: "#0f172a" }}>{m.meterNumber}</div>
                        {m.activeQrCodeToken && (
                          <div
                            style={{
                              display: "inline-flex",
                              alignItems: "center",
                              gap: 4,
                              fontSize: 11,
                              color: "#0284c7",
                              marginTop: 2,
                            }}
                          >
                            <QrCode size={11} /> Scan-to-Pay Active
                          </div>
                        )}
                      </td>
                      <td style={{ padding: "14px 16px" }}>
                        <div style={{ color: "#334155", fontWeight: 500 }}>
                          {m.manufacturer || "Generic"} {m.model || ""}
                        </div>
                        <div style={{ fontSize: 12, color: "#94a3b8" }}>SN: {m.serialNumber || "—"}</div>
                      </td>
                      <td style={{ padding: "14px 16px" }}>
                        {m.propertyName ? (
                          <div>
                            <div style={{ fontWeight: 600, color: "#0f172a" }}>{m.propertyName}</div>
                            <div style={{ fontSize: 12, color: "#64748b" }}>
                              {m.buildingName ? `${m.buildingName} · ` : ""}
                              <span style={{ fontWeight: 700, color: "#0284c7" }}>House/Unit {m.unitNumber}</span>
                            </div>
                            {m.effectiveUnitRate != null && (
                              <div style={{ fontSize: 11, color: "#059669", fontWeight: 600 }}>
                                Tariff: KES {m.effectiveUnitRate}/m³
                              </div>
                            )}
                          </div>
                        ) : (
                          <div>
                            <span style={{ color: "#94a3b8", fontStyle: "italic" }}>Unassigned</span>
                            <button
                              type="button"
                              onClick={() => openEditMeter(m)}
                              style={{ display: "block", marginTop: 2, padding: 0, border: "none", background: "none", color: "#0284c7", fontSize: 11, fontWeight: 700, cursor: "pointer" }}
                            >
                              + Add Apartment &amp; House #
                            </button>
                          </div>
                        )}
                      </td>
                      <td style={{ padding: "14px 16px" }}>
                        <div style={{ fontWeight: 600, color: "#334155" }}>{m.type}</div>
                        <div style={{ fontSize: 12, color: "#64748b" }}>{m.integrationType}</div>
                      </td>
                      <td style={{ padding: "14px 16px" }}>
                        <span
                          style={{
                            display: "inline-block",
                            padding: "3px 10px",
                            borderRadius: 12,
                            fontSize: 12,
                            fontWeight: 600,
                            color: badge.color,
                            background: badge.bg,
                            border: `1px solid ${badge.border}`,
                          }}
                        >
                          {badge.label}
                        </span>
                      </td>
                      <td style={{ padding: "14px 16px" }}>
                        <div style={{ fontWeight: 600, color: "#0f172a" }}>
                          {m.lastReading !== undefined && m.lastReading !== null
                            ? `${Number(m.lastReading).toFixed(2)} m³`
                            : "0.00 m³"}
                        </div>
                        <div style={{ fontSize: 11, color: "#94a3b8" }}>
                          {m.lastReadingDate ? new Date(m.lastReadingDate).toLocaleDateString() : "No reading"}
                        </div>
                      </td>
                      <td style={{ padding: "14px 16px", textAlign: "right" }}>
                        <div style={{ display: "flex", justifyContent: "flex-end", gap: 6 }}>
                          <button
                            onClick={() => viewDetails(m.id)}
                            title="View Details"
                            style={{
                              padding: "6px 8px",
                              background: "#f1f5f9",
                              border: "none",
                              borderRadius: 6,
                              cursor: "pointer",
                              color: "#475569",
                            }}
                          >
                            <Eye size={15} />
                          </button>
                          {!isOwner && (
                            <>
                              <button
                                onClick={() => openEditMeter(m)}
                                title="Edit Meter & Apartment / House #"
                                style={{
                                  padding: "6px 8px",
                                  background: "#eef2ff",
                                  border: "1px solid #c7d2fe",
                                  borderRadius: 6,
                                  cursor: "pointer",
                                  color: "#4338ca",
                                }}
                              >
                                <Pencil size={15} />
                              </button>
                              <button
                                onClick={() => {
                                  setActionError("");
                                  setTransferMode(apartments.length > 0 ? "existing" : "custom");
                                  setTransferApartmentId(m.currentApartmentId || "");
                                  setTransferPropertyName(m.propertyName || "");
                                  setTransferBuildingName(m.buildingName || "");
                                  setTransferUnitNumber(m.unitNumber || "");
                                  setShowTransferModal(m);
                                }}
                                title="Transfer / Assign"
                                style={{
                                  padding: "6px 8px",
                                  background: "#f0f9ff",
                                  border: "1px solid #bae6fd",
                                  borderRadius: 6,
                                  cursor: "pointer",
                                  color: "#0284c7",
                                }}
                              >
                                <ArrowRightLeft size={15} />
                              </button>
                              <button
                                onClick={() => openVendModal(m)}
                                title="Vend Water Token"
                                style={{
                                  padding: "6px 10px",
                                  background: "linear-gradient(135deg, #0284c7, #0ea5e9)",
                                  border: "none",
                                  borderRadius: 6,
                                  cursor: "pointer",
                                  color: "#ffffff",
                                  fontSize: 12,
                                  fontWeight: 700,
                                  display: "inline-flex",
                                  alignItems: "center",
                                  gap: 4,
                                }}
                              >
                                <Zap size={13} /> Vend
                              </button>
                              <button
                                onClick={() => openStsContractModal(m.meterNumber)}
                                title="STS Hardware Contract & Sync"
                                style={{
                                  padding: "6px 8px",
                                  background: "#ecfdf5",
                                  border: "1px solid #a7f3d0",
                                  borderRadius: 6,
                                  cursor: "pointer",
                                  color: "#059669",
                                }}
                              >
                                <Zap size={15} />
                              </button>
                              <button
                                onClick={() => {
                                  setActionError("");
                                  setNewStatus(m.status);
                                  setShowStatusModal(m);
                                }}
                                title="Change Status"
                                style={{
                                  padding: "6px 8px",
                                  background: "#fefce8",
                                  border: "1px solid #fde047",
                                  borderRadius: 6,
                                  cursor: "pointer",
                                  color: "#ca8a04",
                                }}
                              >
                                <Wrench size={15} />
                              </button>
                            </>
                          )}
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {/* Modal: Register Meter */}
      {showRegisterModal && (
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
            className="responsive-modal"
            style={{
              background: "#fff",
              borderRadius: 16,
              maxWidth: 580,
              width: "100%",
              maxHeight: "92vh",
              overflowY: "auto",
              boxShadow: "0 20px 25px -5px rgba(0,0,0,0.2)",
            }}
          >
            <div
              style={{
                padding: "20px 24px",
                borderBottom: "1px solid #e2e8f0",
                display: "flex",
                justifyContent: "space-between",
                alignItems: "center",
              }}
            >
              <h2 style={{ fontSize: 18, fontWeight: 700, margin: 0, color: "#0f172a" }}>
                Register Water Meter
              </h2>
              <button
                onClick={() => setShowRegisterModal(false)}
                style={{ background: "none", border: "none", cursor: "pointer", color: "#64748b" }}
              >
                <X size={20} />
              </button>
            </div>

            <form onSubmit={handleRegister} style={{ padding: 24 }}>
              {actionError && (
                <div
                  style={{
                    padding: "10px 14px",
                    background: "#fef2f2",
                    border: "1px solid #fecaca",
                    borderRadius: 8,
                    color: "#dc2626",
                    fontSize: 13,
                    marginBottom: 16,
                  }}
                >
                  {actionError}
                </div>
              )}

              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 14, marginBottom: 14 }}>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "#334155", marginBottom: 6 }}>
                    Meter Number *
                  </label>
                  <input
                    type="text"
                    required
                    placeholder="e.g. WM-10045"
                    value={registerForm.meterNumber}
                    onChange={(e) => setRegisterForm({ ...registerForm, meterNumber: e.target.value })}
                    style={{
                      width: "100%",
                      padding: "9px 12px",
                      borderRadius: 8,
                      border: "1px solid #cbd5e1",
                      fontSize: 14,
                    }}
                  />
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "#334155", marginBottom: 6 }}>
                    Serial Number
                  </label>
                  <input
                    type="text"
                    placeholder="e.g. SN-889123"
                    value={registerForm.serialNumber}
                    onChange={(e) => setRegisterForm({ ...registerForm, serialNumber: e.target.value })}
                    style={{
                      width: "100%",
                      padding: "9px 12px",
                      borderRadius: 8,
                      border: "1px solid #cbd5e1",
                      fontSize: 14,
                    }}
                  />
                </div>
              </div>

              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 14, marginBottom: 14 }}>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "#334155", marginBottom: 6 }}>
                    Manufacturer
                  </label>
                  <input
                    type="text"
                    placeholder="e.g. Chint, Inhemeter"
                    value={registerForm.manufacturer}
                    onChange={(e) => setRegisterForm({ ...registerForm, manufacturer: e.target.value })}
                    style={{
                      width: "100%",
                      padding: "9px 12px",
                      borderRadius: 8,
                      border: "1px solid #cbd5e1",
                      fontSize: 14,
                    }}
                  />
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "#334155", marginBottom: 6 }}>
                    Model
                  </label>
                  <input
                    type="text"
                    placeholder="e.g. DDSY666"
                    value={registerForm.model}
                    onChange={(e) => setRegisterForm({ ...registerForm, model: e.target.value })}
                    style={{
                      width: "100%",
                      padding: "9px 12px",
                      borderRadius: 8,
                      border: "1px solid #cbd5e1",
                      fontSize: 14,
                    }}
                  />
                </div>
              </div>

              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 14, marginBottom: 14 }}>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "#334155", marginBottom: 6 }}>
                    Meter Type
                  </label>
                  <select
                    value={registerForm.type}
                    onChange={(e) => setRegisterForm({ ...registerForm, type: e.target.value as MeterType })}
                    style={{
                      width: "100%",
                      padding: "9px 12px",
                      borderRadius: 8,
                      border: "1px solid #cbd5e1",
                      fontSize: 14,
                      background: "#fff",
                    }}
                  >
                    <option value="Prepaid">Prepaid</option>
                    <option value="Postpaid">Postpaid</option>
                    <option value="MonitoringOnly">Monitoring Only</option>
                  </select>
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "#334155", marginBottom: 6 }}>
                    Integration Type
                  </label>
                  <select
                    value={registerForm.integrationType}
                    onChange={(e) =>
                      setRegisterForm({ ...registerForm, integrationType: e.target.value as MeterIntegrationType })
                    }
                    style={{
                      width: "100%",
                      padding: "9px 12px",
                      borderRadius: 8,
                      border: "1px solid #cbd5e1",
                      fontSize: 14,
                      background: "#fff",
                    }}
                  >
                    <option value="ApiIntegrated">API Integrated (Auto STS Token)</option>
                    <option value="ManualToken">Manual Token Entry</option>
                    <option value="MonitoringOnly">Monitoring Only</option>
                  </select>
                </div>
              </div>

              <div style={{ marginBottom: 14, background: "#f8fafc", border: "1px solid #e2e8f0", borderRadius: 10, padding: 12 }}>
                <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 8, flexWrap: "wrap", gap: 6 }}>
                  <label style={{ fontSize: 13, fontWeight: 700, color: "#0f172a" }}>
                    Apartment &amp; House Number
                  </label>
                  <div style={{ display: "flex", gap: 6 }}>
                    {apartments.length > 0 && (
                      <button
                        type="button"
                        onClick={() => setRegisterForm({ ...registerForm, assignmentMode: "existing" })}
                        style={{
                          padding: "4px 10px",
                          fontSize: 11,
                          fontWeight: 700,
                          borderRadius: 6,
                          border: "1px solid #cbd5e1",
                          cursor: "pointer",
                          background: registerForm.assignmentMode === "existing" ? "#0284c7" : "#fff",
                          color: registerForm.assignmentMode === "existing" ? "#fff" : "#475569",
                        }}
                      >
                        Existing Unit
                      </button>
                    )}
                    <button
                      type="button"
                      onClick={() => setRegisterForm({ ...registerForm, assignmentMode: "custom" })}
                      style={{
                        padding: "4px 10px",
                        fontSize: 11,
                        fontWeight: 700,
                        borderRadius: 6,
                        border: "1px solid #cbd5e1",
                        cursor: "pointer",
                        background: registerForm.assignmentMode === "custom" ? "#0284c7" : "#fff",
                        color: registerForm.assignmentMode === "custom" ? "#fff" : "#475569",
                      }}
                    >
                      Enter Apartment / House #
                    </button>
                    <button
                      type="button"
                      onClick={() => setRegisterForm({ ...registerForm, assignmentMode: "none" })}
                      style={{
                        padding: "4px 10px",
                        fontSize: 11,
                        fontWeight: 700,
                        borderRadius: 6,
                        border: "1px solid #cbd5e1",
                        cursor: "pointer",
                        background: registerForm.assignmentMode === "none" ? "#475569" : "#fff",
                        color: registerForm.assignmentMode === "none" ? "#fff" : "#475569",
                      }}
                    >
                      Assign Later
                    </button>
                  </div>
                </div>

                {registerForm.assignmentMode === "existing" && (
                  <select
                    value={registerForm.apartmentId}
                    onChange={(e) => setRegisterForm({ ...registerForm, apartmentId: e.target.value })}
                    style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13, background: "#fff" }}
                  >
                    <option value="">-- Select Apartment &amp; House Number --</option>
                    {apartments.map((a) => (
                      <option key={a.apartmentId} value={a.apartmentId} disabled={Boolean(a.assignedMeterId)}>
                        {a.propertyName} · {a.buildingName} · House/Unit {a.unitNumber}
                        {a.assignedMeterNumber ? ` (Meter ${a.assignedMeterNumber})` : ""}
                      </option>
                    ))}
                  </select>
                )}

                {registerForm.assignmentMode === "custom" && (
                  <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr 1fr", gap: 8 }}>
                    <input
                      type="text"
                      placeholder="Apartment / Estate Name"
                      value={registerForm.propertyName}
                      onChange={(e) => setRegisterForm({ ...registerForm, propertyName: e.target.value })}
                      style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13, background: "#fff" }}
                    />
                    <input
                      type="text"
                      placeholder="Building / Block (opt.)"
                      value={registerForm.buildingName}
                      onChange={(e) => setRegisterForm({ ...registerForm, buildingName: e.target.value })}
                      style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13, background: "#fff" }}
                    />
                    <input
                      type="text"
                      placeholder="House / Unit # (e.g. A1)"
                      value={registerForm.unitNumber}
                      onChange={(e) => setRegisterForm({ ...registerForm, unitNumber: e.target.value })}
                      style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13, background: "#fff" }}
                    />
                  </div>
                )}

                {registerForm.assignmentMode === "none" && (
                  <p style={{ fontSize: 12, color: "#64748b", margin: 0 }}>
                    You can assign or edit the Apartment &amp; House Number anytime by clicking the Edit button on the meter row.
                  </p>
                )}
              </div>

              {tariffs.length > 0 && (
                <div style={{ marginBottom: 14 }}>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "#334155", marginBottom: 6 }}>
                    Water Tariff Override (optional — defaults to Apartment/Property/Global)
                  </label>
                  <select
                    value={registerForm.tariffId}
                    onChange={(e) => setRegisterForm({ ...registerForm, tariffId: e.target.value })}
                    style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13, background: "#fff" }}
                  >
                    <option value="">Auto-resolve from Apartment / Property / Global Tariff</option>
                    {tariffs.map((t) => (
                      <option key={t.id} value={t.id}>
                        {t.name} ({t.isTiered ? "Tiered" : `KES ${t.unitRate}/m³`})
                      </option>
                    ))}
                  </select>
                </div>
              )}

              <div style={{ marginBottom: 14 }}>
                <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "#334155", marginBottom: 6 }}>
                  Notes / Location Details
                </label>
                <textarea
                  rows={2}
                  placeholder="Installation notes, riser location, etc."
                  value={registerForm.notes}
                  onChange={(e) => setRegisterForm({ ...registerForm, notes: e.target.value })}
                  style={{
                    width: "100%",
                    padding: "9px 12px",
                    borderRadius: 8,
                    border: "1px solid #cbd5e1",
                    fontSize: 14,
                  }}
                />
              </div>

              <div style={{ background: "#f0f9ff", border: "1px solid #bae6fd", borderRadius: 10, padding: 12, marginBottom: 14 }}>
                <label style={{ display: "flex", alignItems: "center", gap: 8, fontSize: 13, fontWeight: 700, color: "#0369a1", cursor: "pointer" }}>
                  <input
                    type="checkbox"
                    checked={registerForm.syncToSts}
                    onChange={(e) => setRegisterForm({ ...registerForm, syncToSts: e.target.checked })}
                  />
                  Also register meter on live STS Hardware API (9094)
                </label>
                {registerForm.syncToSts && (
                  <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10, marginTop: 10 }}>
                    <input
                      type="text"
                      placeholder="Customer Name (e.g. Unit A1)"
                      value={registerForm.stsCustomerName}
                      onChange={(e) => setRegisterForm({ ...registerForm, stsCustomerName: e.target.value })}
                      style={{ width: "100%", padding: "7px 10px", borderRadius: 6, border: "1px solid #cbd5e1", fontSize: 13, background: "#fff" }}
                    />
                    {stsUseTypes.length > 0 ? (
                      <select
                        value={registerForm.stsUseTypeId}
                        onChange={(e) => setRegisterForm({ ...registerForm, stsUseTypeId: e.target.value })}
                        style={{ width: "100%", padding: "7px 10px", borderRadius: 6, border: "1px solid #cbd5e1", fontSize: 13, background: "#fff" }}
                      >
                        {stsUseTypes.map((u) => (
                          <option key={u.id} value={u.id}>
                            {u.name} (KES {u.price}/m³)
                          </option>
                        ))}
                      </select>
                    ) : (
                      <input
                        type="text"
                        placeholder="UseType ID (e.g. RES01)"
                        value={registerForm.stsUseTypeId}
                        onChange={(e) => setRegisterForm({ ...registerForm, stsUseTypeId: e.target.value })}
                        style={{ width: "100%", padding: "7px 10px", borderRadius: 6, border: "1px solid #cbd5e1", fontSize: 13, background: "#fff" }}
                      />
                    )}
                  </div>
                )}
              </div>

              <div style={{ display: "flex", justifyContent: "flex-end", gap: 10, marginTop: 20 }}>
                <button
                  type="button"
                  onClick={() => setShowRegisterModal(false)}
                  style={{
                    padding: "9px 16px",
                    background: "#f1f5f9",
                    border: "none",
                    borderRadius: 8,
                    fontWeight: 600,
                    color: "#475569",
                    cursor: "pointer",
                  }}
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={submitting}
                  style={{
                    padding: "9px 20px",
                    background: "#0284c7",
                    border: "none",
                    borderRadius: 8,
                    fontWeight: 600,
                    color: "#fff",
                    cursor: "pointer",
                    opacity: submitting ? 0.7 : 1,
                  }}
                >
                  {submitting ? "Registering..." : "Register Meter"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Modal: Transfer Meter */}
      {showTransferModal && (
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
              background: "#fff",
              borderRadius: 16,
              maxWidth: 480,
              width: "100%",
              padding: 24,
            }}
          >
            <div style={{ display: "flex", justifyContent: "space-between", marginBottom: 16 }}>
              <h2 style={{ fontSize: 18, fontWeight: 700, margin: 0, color: "#0f172a" }}>
                Transfer / Assign Meter {showTransferModal.meterNumber}
              </h2>
              <button
                onClick={() => setShowTransferModal(null)}
                style={{ background: "none", border: "none", cursor: "pointer", color: "#64748b" }}
              >
                <X size={20} />
              </button>
            </div>

            <p style={{ fontSize: 14, color: "#64748b", margin: "0 0 16px" }}>
              Current assignment:{" "}
              <strong>
                {showTransferModal.propertyName
                  ? `${showTransferModal.propertyName} - Unit ${showTransferModal.unitNumber}`
                  : "Unassigned"}
              </strong>
            </p>

            {actionError && (
              <div
                style={{
                  padding: "10px 14px",
                  background: "#fef2f2",
                  border: "1px solid #fecaca",
                  borderRadius: 8,
                  color: "#dc2626",
                  fontSize: 13,
                  marginBottom: 16,
                }}
              >
                {actionError}
              </div>
            )}

            <form onSubmit={handleTransfer}>
              <div style={{ display: "flex", gap: 6, marginBottom: 12, flexWrap: "wrap" }}>
                {apartments.length > 0 && (
                  <button
                    type="button"
                    onClick={() => setTransferMode("existing")}
                    style={{
                      padding: "6px 12px",
                      fontSize: 12,
                      fontWeight: 700,
                      borderRadius: 6,
                      border: "1px solid #cbd5e1",
                      cursor: "pointer",
                      background: transferMode === "existing" ? "#0284c7" : "#fff",
                      color: transferMode === "existing" ? "#fff" : "#475569",
                    }}
                  >
                    Select Existing House
                  </button>
                )}
                <button
                  type="button"
                  onClick={() => setTransferMode("custom")}
                  style={{
                    padding: "6px 12px",
                    fontSize: 12,
                    fontWeight: 700,
                    borderRadius: 6,
                    border: "1px solid #cbd5e1",
                    cursor: "pointer",
                    background: transferMode === "custom" ? "#0284c7" : "#fff",
                    color: transferMode === "custom" ? "#fff" : "#475569",
                  }}
                >
                  New Apartment / House #
                </button>
                <button
                  type="button"
                  onClick={() => {
                    setTransferMode("unassign");
                    setTransferApartmentId("");
                  }}
                  style={{
                    padding: "6px 12px",
                    fontSize: 12,
                    fontWeight: 700,
                    borderRadius: 6,
                    border: "1px solid #cbd5e1",
                    cursor: "pointer",
                    background: transferMode === "unassign" ? "#dc2626" : "#fff",
                    color: transferMode === "unassign" ? "#fff" : "#475569",
                  }}
                >
                  Unassign
                </button>
              </div>

              {transferMode === "existing" && (
                <div style={{ marginBottom: 16 }}>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "#334155", marginBottom: 6 }}>
                    Target Apartment &amp; House Number
                  </label>
                  <select
                    value={transferApartmentId}
                    onChange={(e) => setTransferApartmentId(e.target.value)}
                    style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 14, background: "#fff" }}
                  >
                    <option value="">-- Choose Apartment &amp; House Number --</option>
                    {apartments.map((a) => (
                      <option
                        key={a.apartmentId}
                        value={a.apartmentId}
                        disabled={Boolean(a.assignedMeterId && a.assignedMeterId !== showTransferModal.id)}
                      >
                        {a.propertyName} · {a.buildingName} · House/Unit {a.unitNumber}
                        {a.assignedMeterNumber ? ` (${a.assignedMeterNumber})` : ""}
                      </option>
                    ))}
                  </select>
                </div>
              )}

              {transferMode === "custom" && (
                <div style={{ display: "grid", gap: 10, marginBottom: 16 }}>
                  <input
                    type="text"
                    placeholder="Apartment / Property Name (e.g. Kilimani Heights)"
                    value={transferPropertyName}
                    onChange={(e) => setTransferPropertyName(e.target.value)}
                    style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 14 }}
                  />
                  <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
                    <input
                      type="text"
                      placeholder="Building / Block (optional)"
                      value={transferBuildingName}
                      onChange={(e) => setTransferBuildingName(e.target.value)}
                      style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 14 }}
                    />
                    <input
                      type="text"
                      required
                      placeholder="House / Unit Number * (e.g. Hse 4)"
                      value={transferUnitNumber}
                      onChange={(e) => setTransferUnitNumber(e.target.value)}
                      style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 14 }}
                    />
                  </div>
                </div>
              )}

              {transferMode === "unassign" && (
                <p style={{ fontSize: 13, color: "#64748b", margin: "0 0 16px" }}>
                  This will unlink meter <strong>{showTransferModal.meterNumber}</strong> from its current house/unit.
                </p>
              )}

              <div style={{ display: "flex", justifyContent: "flex-end", gap: 10 }}>
                <button
                  type="button"
                  onClick={() => setShowTransferModal(null)}
                  style={{
                    padding: "9px 16px",
                    background: "#f1f5f9",
                    border: "none",
                    borderRadius: 8,
                    fontWeight: 600,
                    color: "#475569",
                    cursor: "pointer",
                  }}
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={submitting}
                  style={{
                    padding: "9px 20px",
                    background: transferMode === "unassign" ? "#dc2626" : "#0284c7",
                    border: "none",
                    borderRadius: 8,
                    fontWeight: 600,
                    color: "#fff",
                    cursor: "pointer",
                  }}
                >
                  {submitting ? "Saving..." : transferMode === "unassign" ? "Unassign Meter" : "Assign Meter"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Modal: Change Status */}
      {showStatusModal && (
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
              background: "#fff",
              borderRadius: 16,
              maxWidth: 440,
              width: "100%",
              padding: 24,
            }}
          >
            <div style={{ display: "flex", justifyContent: "space-between", marginBottom: 16 }}>
              <h2 style={{ fontSize: 18, fontWeight: 700, margin: 0, color: "#0f172a" }}>
                Update Status: {showStatusModal.meterNumber}
              </h2>
              <button
                onClick={() => setShowStatusModal(null)}
                style={{ background: "none", border: "none", cursor: "pointer", color: "#64748b" }}
              >
                <X size={20} />
              </button>
            </div>

            {actionError && (
              <div
                style={{
                  padding: "10px 14px",
                  background: "#fef2f2",
                  border: "1px solid #fecaca",
                  borderRadius: 8,
                  color: "#dc2626",
                  fontSize: 13,
                  marginBottom: 16,
                }}
              >
                {actionError}
              </div>
            )}

            <form onSubmit={handleStatusChange}>
              <div style={{ marginBottom: 14 }}>
                <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "#334155", marginBottom: 6 }}>
                  New Meter Status
                </label>
                <select
                  value={newStatus}
                  onChange={(e) => setNewStatus(e.target.value as MeterStatus)}
                  style={{
                    width: "100%",
                    padding: "9px 12px",
                    borderRadius: 8,
                    border: "1px solid #cbd5e1",
                    fontSize: 14,
                    background: "#fff",
                  }}
                >
                  <option value="Active">Active</option>
                  <option value="Inactive">Inactive</option>
                  <option value="Suspended">Suspended</option>
                  <option value="Faulty">Faulty</option>
                  <option value="Disconnected">Disconnected</option>
                  <option value="UnderMaintenance">Under Maintenance</option>
                </select>
              </div>

              <div style={{ marginBottom: 16 }}>
                <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "#334155", marginBottom: 6 }}>
                  Reason / Notes
                </label>
                <textarea
                  rows={2}
                  placeholder="Reason for status change..."
                  value={statusReason}
                  onChange={(e) => setStatusReason(e.target.value)}
                  style={{
                    width: "100%",
                    padding: "9px 12px",
                    borderRadius: 8,
                    border: "1px solid #cbd5e1",
                    fontSize: 14,
                  }}
                />
              </div>

              <div style={{ display: "flex", justifyContent: "flex-end", gap: 10 }}>
                <button
                  type="button"
                  onClick={() => setShowStatusModal(null)}
                  style={{
                    padding: "9px 16px",
                    background: "#f1f5f9",
                    border: "none",
                    borderRadius: 8,
                    fontWeight: 600,
                    color: "#475569",
                    cursor: "pointer",
                  }}
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={submitting}
                  style={{
                    padding: "9px 20px",
                    background: "#0284c7",
                    border: "none",
                    borderRadius: 8,
                    fontWeight: 600,
                    color: "#fff",
                    cursor: "pointer",
                  }}
                >
                  {submitting ? "Saving..." : "Update Status"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Modal: View Details */}
      {showDetailModal && (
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
              background: "#fff",
              borderRadius: 16,
              maxWidth: 600,
              width: "100%",
              maxHeight: "90vh",
              overflowY: "auto",
              padding: 24,
            }}
          >
            <div style={{ display: "flex", justifyContent: "space-between", marginBottom: 16 }}>
              <div>
                <h2 style={{ fontSize: 18, fontWeight: 800, margin: 0, color: "#0f172a" }}>
                  Meter {showDetailModal.meterNumber}
                </h2>
                <div style={{ fontSize: 13, color: "#64748b", marginTop: 2 }}>
                  {showDetailModal.manufacturer} {showDetailModal.model} (SN: {showDetailModal.serialNumber || "N/A"})
                </div>
              </div>
              <button
                onClick={() => setShowDetailModal(null)}
                style={{ background: "none", border: "none", cursor: "pointer", color: "#64748b" }}
              >
                <X size={20} />
              </button>
            </div>

            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 12, marginBottom: 20 }}>
              <div style={{ padding: 12, background: "#f8fafc", borderRadius: 8 }}>
                <div style={{ fontSize: 11, fontWeight: 600, color: "#64748b" }}>Status & Type</div>
                <div style={{ fontSize: 14, fontWeight: 700, color: "#0f172a", marginTop: 2 }}>
                  {showDetailModal.status} · {showDetailModal.type}
                </div>
                <div style={{ fontSize: 12, color: "#64748b" }}>{showDetailModal.integrationType}</div>
              </div>

              <div style={{ padding: 12, background: "#f8fafc", borderRadius: 8 }}>
                <div style={{ fontSize: 11, fontWeight: 600, color: "#64748b" }}>Assigned Apartment &amp; House #</div>
                <div style={{ fontSize: 14, fontWeight: 700, color: "#0f172a", marginTop: 2 }}>
                  {showDetailModal.propertyName || "Unassigned"}
                </div>
                <div style={{ fontSize: 12, color: "#64748b" }}>
                  {showDetailModal.unitNumber
                    ? `${showDetailModal.buildingName ? `${showDetailModal.buildingName} · ` : ""}House/Unit ${showDetailModal.unitNumber}`
                    : "In storage / not assigned"}
                </div>
                {showDetailModal.effectiveUnitRate != null && (
                  <div style={{ fontSize: 12, color: "#059669", fontWeight: 700, marginTop: 4 }}>
                    Tariff: {showDetailModal.tariffName || "Rate"} · KES {showDetailModal.effectiveUnitRate}/m³
                  </div>
                )}
                <button
                  type="button"
                  onClick={() => {
                    const detail = showDetailModal;
                    setShowDetailModal(null);
                    openEditMeter(detail);
                  }}
                  style={{ marginTop: 8, padding: "5px 10px", fontSize: 12, fontWeight: 700, background: "#eef2ff", color: "#4338ca", border: "1px solid #c7d2fe", borderRadius: 6, cursor: "pointer" }}
                >
                  Edit Meter &amp; House Assignment
                </button>
              </div>
            </div>

            {/* Assignment History */}
            <h3 style={{ fontSize: 14, fontWeight: 700, color: "#334155", marginBottom: 8 }}>
              Assignment History
            </h3>
            {showDetailModal.assignmentHistory.length === 0 ? (
              <div style={{ fontSize: 13, color: "#94a3b8", marginBottom: 16 }}>No previous assignments</div>
            ) : (
              <div style={{ border: "1px solid #e2e8f0", borderRadius: 8, overflow: "hidden", marginBottom: 16 }}>
                <table style={{ width: "100%", fontSize: 12, borderCollapse: "collapse" }}>
                  <thead>
                    <tr style={{ background: "#f8fafc", borderBottom: "1px solid #e2e8f0", textAlign: "left" }}>
                      <th style={{ padding: "8px 12px" }}>Unit</th>
                      <th style={{ padding: "8px 12px" }}>Assigned At</th>
                      <th style={{ padding: "8px 12px" }}>Unassigned At</th>
                    </tr>
                  </thead>
                  <tbody>
                    {showDetailModal.assignmentHistory.map((ah) => (
                      <tr key={ah.assignmentId} style={{ borderBottom: "1px solid #f1f5f9" }}>
                        <td style={{ padding: "8px 12px", fontWeight: 600 }}>{ah.unitNumber}</td>
                        <td style={{ padding: "8px 12px" }}>{new Date(ah.assignedAt).toLocaleDateString()}</td>
                        <td style={{ padding: "8px 12px" }}>
                          {ah.unassignedAt ? new Date(ah.unassignedAt).toLocaleDateString() : "Current"}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            {/* Recent Readings */}
            <h3 style={{ fontSize: 14, fontWeight: 700, color: "#334155", marginBottom: 8 }}>
              Recent Meter Readings
            </h3>
            {showDetailModal.recentReadings.length === 0 ? (
              <div style={{ fontSize: 13, color: "#94a3b8" }}>No readings recorded yet</div>
            ) : (
              <div style={{ border: "1px solid #e2e8f0", borderRadius: 8, overflow: "hidden" }}>
                <table style={{ width: "100%", fontSize: 12, borderCollapse: "collapse" }}>
                  <thead>
                    <tr style={{ background: "#f8fafc", borderBottom: "1px solid #e2e8f0", textAlign: "left" }}>
                      <th style={{ padding: "8px 12px" }}>Date</th>
                      <th style={{ padding: "8px 12px" }}>Reading (m³)</th>
                      <th style={{ padding: "8px 12px" }}>Source</th>
                    </tr>
                  </thead>
                  <tbody>
                    {showDetailModal.recentReadings.map((r) => (
                      <tr key={r.readingId} style={{ borderBottom: "1px solid #f1f5f9" }}>
                        <td style={{ padding: "8px 12px" }}>{new Date(r.readAt).toLocaleString()}</td>
                        <td style={{ padding: "8px 12px", fontWeight: 700 }}>
                          {Number(r.readingValue).toFixed(2)} m³
                        </td>
                        <td style={{ padding: "8px 12px" }}>{r.source}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </div>
      )}

      {/* Modal: Direct Meter Vending */}
      {vendModal && (
        <div style={{ position: "fixed", inset: 0, background: "rgba(15,23,42,0.6)", display: "flex", alignItems: "center", justifyContent: "center", zIndex: 1000, padding: 16 }}>
          <div className="responsive-modal" style={{ background: "#fff", borderRadius: 16, maxWidth: 520, width: "100%", padding: 24 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 16, paddingBottom: 12, borderBottom: "1px solid #e2e8f0" }}>
              <div>
                <h2 style={{ fontSize: 18, fontWeight: 800, margin: 0, color: "#0f172a" }}>Vending — {vendModal.meter.meterNumber}</h2>
                <p style={{ fontSize: 12, color: "#64748b", margin: "2px 0 0" }}>
                  {vendModal.meter.propertyName ? `${vendModal.meter.propertyName} · Unit ${vendModal.meter.unitNumber}` : "Direct STS Prepaid Token Vending"}
                </p>
              </div>
              <button onClick={() => setVendModal(null)} style={{ background: "none", border: "none", cursor: "pointer", color: "#64748b" }}>
                <X size={18} />
              </button>
            </div>

            <form onSubmit={handleVendSubmit} style={{ display: "flex", flexDirection: "column", gap: 14 }}>
              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 12 }}>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#475569", marginBottom: 4 }}>Meter Code</label>
                  <input readOnly value={vendModal.meter.meterNumber} style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #e2e8f0", background: "#f8fafc", fontFamily: "monospace", fontSize: 13 }} />
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#475569", marginBottom: 4 }}>Price (KES/m³)</label>
                  <input
                    type="number"
                    step="0.01"
                    value={vendModal.unitPrice}
                    onChange={(e) => {
                      const p = Number(e.target.value) || 0;
                      setVendModal({
                        ...vendModal,
                        unitPrice: p,
                        amountKes: vendModal.vendingType === 1 ? (Number(vendModal.waterUnits || 0) * p).toFixed(2) : vendModal.amountKes,
                      });
                    }}
                    style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }}
                  />
                </div>
              </div>

              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 12 }}>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 700, color: "#0284c7", marginBottom: 4 }}>Water (m³)</label>
                  <input
                    type="number"
                    step="0.001"
                    min="0.001"
                    value={vendModal.waterUnits}
                    onChange={(e) => {
                      const w = e.target.value;
                      setVendModal({
                        ...vendModal,
                        vendingType: 1,
                        waterUnits: w,
                        amountKes: ((Number(w) || 0) * vendModal.unitPrice).toFixed(2),
                      });
                    }}
                    style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1.5px solid #38bdf8", background: "#f0f9ff", fontSize: 14, fontWeight: 700 }}
                  />
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 700, color: "#d97706", marginBottom: 4 }}>Amount (KES)</label>
                  <input
                    type="number"
                    step="0.01"
                    min="1"
                    value={vendModal.amountKes}
                    onChange={(e) => {
                      const a = e.target.value;
                      setVendModal({
                        ...vendModal,
                        vendingType: 0,
                        amountKes: a,
                        waterUnits: vendModal.unitPrice > 0 ? ((Number(a) || 0) / vendModal.unitPrice).toFixed(3) : "0.000",
                      });
                    }}
                    style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1.5px solid #fbbf24", background: "#fffbeb", fontSize: 14, fontWeight: 700 }}
                  />
                </div>
              </div>

              {vendModal.error && (
                <div style={{ padding: "10px 12px", background: "#fef2f2", border: "1px solid #fecaca", borderRadius: 8, color: "#b91c1c", fontSize: 13 }}>
                  {vendModal.error}
                </div>
              )}

              {vendModal.token && (
                <div style={{ padding: 14, background: "#ecfdf5", border: "1.5px solid #6ee7b7", borderRadius: 12 }}>
                  <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 6 }}>
                    <span style={{ fontSize: 11, fontWeight: 800, color: vendModal.mode === "Live" ? "#059669" : "#d97706", textTransform: "uppercase" }}>
                      Generated 20-Digit STS Token ({vendModal.mode || "Placeholder"})
                    </span>
                    <button
                      type="button"
                      onClick={() => {
                        navigator.clipboard.writeText(vendModal.token);
                        setVendModal({ ...vendModal, copied: true });
                      }}
                      style={{ display: "inline-flex", alignItems: "center", gap: 4, padding: "4px 10px", borderRadius: 6, border: "1px solid #6ee7b7", background: "#fff", color: "#059669", fontSize: 11, fontWeight: 700, cursor: "pointer" }}
                    >
                      <Copy size={12} /> {vendModal.copied ? "Copied" : "Copy"}
                    </button>
                  </div>
                  <div style={{ fontFamily: "monospace", fontSize: 20, fontWeight: 900, color: "#064e3b", letterSpacing: "1px" }}>
                    {vendModal.token}
                  </div>
                  <div style={{ marginTop: 8, fontSize: 12 }}>
                    Saved to{" "}
                    <Link href="/dashboard/water/tokens" style={{ color: "#0369a1", fontWeight: 700, textDecoration: "underline" }}>
                      Water Tokens Log →
                    </Link>
                  </div>
                </div>
              )}

              <div style={{ display: "flex", justifyContent: "flex-end", gap: 10, marginTop: 6 }}>
                <button
                  type="button"
                  onClick={() => setVendModal(null)}
                  style={{ padding: "9px 16px", borderRadius: 8, border: "none", background: "#f1f5f9", color: "#475569", fontSize: 13, fontWeight: 600, cursor: "pointer" }}
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={vendModal.loading}
                  style={{ display: "inline-flex", alignItems: "center", gap: 6, padding: "9px 18px", borderRadius: 8, border: "none", background: "linear-gradient(135deg, #0284c7, #0ea5e9)", color: "#fff", fontSize: 13, fontWeight: 700, cursor: vendModal.loading ? "wait" : "pointer" }}
                >
                  <Zap size={14} /> {vendModal.loading ? "Vending..." : "Vending"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Modal: Edit Water Meter */}
      {editModal && (
        <div style={{ position: "fixed", inset: 0, background: "rgba(15, 23, 42, 0.6)", display: "flex", alignItems: "center", justifyContent: "center", zIndex: 1000, padding: 16 }}>
          <div className="responsive-modal" style={{ background: "#fff", borderRadius: 16, maxWidth: 560, width: "100%", maxHeight: "92vh", overflowY: "auto", boxShadow: "0 20px 25px -5px rgba(0,0,0,0.2)" }}>
            <div style={{ padding: "18px 24px", borderBottom: "1px solid #e2e8f0", display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <h2 style={{ fontSize: 18, fontWeight: 700, margin: 0, color: "#0f172a" }}>
                Edit Meter — {editModal.meter.meterNumber}
              </h2>
              <button onClick={() => setEditModal(null)} style={{ background: "none", border: "none", cursor: "pointer", color: "#64748b" }}>
                <X size={20} />
              </button>
            </div>

            <form onSubmit={handleEditSave} style={{ padding: 24 }}>
              {actionError && (
                <div style={{ padding: "10px 14px", background: "#fef2f2", border: "1px solid #fecaca", borderRadius: 8, color: "#dc2626", fontSize: 13, marginBottom: 14 }}>
                  {actionError}
                </div>
              )}

              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 12, marginBottom: 12 }}>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#334155", marginBottom: 4 }}>Meter Number *</label>
                  <input
                    type="text"
                    required
                    value={editModal.meterNumber}
                    onChange={(e) => setEditModal({ ...editModal, meterNumber: e.target.value })}
                    style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }}
                  />
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#334155", marginBottom: 4 }}>Serial Number</label>
                  <input
                    type="text"
                    value={editModal.serialNumber}
                    onChange={(e) => setEditModal({ ...editModal, serialNumber: e.target.value })}
                    style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }}
                  />
                </div>
              </div>

              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 12, marginBottom: 12 }}>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#334155", marginBottom: 4 }}>Manufacturer</label>
                  <input
                    type="text"
                    value={editModal.manufacturer}
                    onChange={(e) => setEditModal({ ...editModal, manufacturer: e.target.value })}
                    style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }}
                  />
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#334155", marginBottom: 4 }}>Model</label>
                  <input
                    type="text"
                    value={editModal.model}
                    onChange={(e) => setEditModal({ ...editModal, model: e.target.value })}
                    style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }}
                  />
                </div>
              </div>

              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 12, marginBottom: 14 }}>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#334155", marginBottom: 4 }}>Meter Type</label>
                  <select
                    value={editModal.type}
                    onChange={(e) => setEditModal({ ...editModal, type: e.target.value as MeterType })}
                    style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13, background: "#fff" }}
                  >
                    <option value="Prepaid">Prepaid</option>
                    <option value="Postpaid">Postpaid</option>
                    <option value="MonitoringOnly">Monitoring Only</option>
                  </select>
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#334155", marginBottom: 4 }}>Integration Type</label>
                  <select
                    value={editModal.integrationType}
                    onChange={(e) => setEditModal({ ...editModal, integrationType: e.target.value as MeterIntegrationType })}
                    style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13, background: "#fff" }}
                  >
                    <option value="ApiIntegrated">API Integrated (Auto STS Token)</option>
                    <option value="ManualToken">Manual Token Entry</option>
                    <option value="MonitoringOnly">Monitoring Only</option>
                  </select>
                </div>
              </div>

              <div style={{ background: "#f8fafc", border: "1px solid #e2e8f0", borderRadius: 10, padding: 12, marginBottom: 14 }}>
                <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 8, flexWrap: "wrap", gap: 6 }}>
                  <label style={{ fontSize: 13, fontWeight: 700, color: "#0f172a" }}>Apartment &amp; House Number</label>
                  <div style={{ display: "flex", gap: 6, flexWrap: "wrap" }}>
                    {apartments.length > 0 && (
                      <button
                        type="button"
                        onClick={() => setEditModal({ ...editModal, assignmentMode: "existing" })}
                        style={{
                          padding: "4px 10px",
                          fontSize: 11,
                          fontWeight: 700,
                          borderRadius: 6,
                          border: "1px solid #cbd5e1",
                          cursor: "pointer",
                          background: editModal.assignmentMode === "existing" ? "#0284c7" : "#fff",
                          color: editModal.assignmentMode === "existing" ? "#fff" : "#475569",
                        }}
                      >
                        Existing Unit
                      </button>
                    )}
                    <button
                      type="button"
                      onClick={() => setEditModal({ ...editModal, assignmentMode: "custom" })}
                      style={{
                        padding: "4px 10px",
                        fontSize: 11,
                        fontWeight: 700,
                        borderRadius: 6,
                        border: "1px solid #cbd5e1",
                        cursor: "pointer",
                        background: editModal.assignmentMode === "custom" ? "#0284c7" : "#fff",
                        color: editModal.assignmentMode === "custom" ? "#fff" : "#475569",
                      }}
                    >
                      Set / Change Apartment &amp; House #
                    </button>
                    {editModal.meter.currentApartmentId && (
                      <button
                        type="button"
                        onClick={() => setEditModal({ ...editModal, assignmentMode: "unassign" })}
                        style={{
                          padding: "4px 10px",
                          fontSize: 11,
                          fontWeight: 700,
                          borderRadius: 6,
                          border: "1px solid #fecaca",
                          cursor: "pointer",
                          background: editModal.assignmentMode === "unassign" ? "#dc2626" : "#fff",
                          color: editModal.assignmentMode === "unassign" ? "#fff" : "#dc2626",
                        }}
                      >
                        Unassign
                      </button>
                    )}
                  </div>
                </div>

                {editModal.assignmentMode === "keep" && (
                  <p style={{ fontSize: 12, color: "#0369a1", margin: 0, fontWeight: 600 }}>
                    Current: {editModal.meter.propertyName} · {editModal.meter.buildingName} · House/Unit {editModal.meter.unitNumber}
                  </p>
                )}

                {editModal.assignmentMode === "existing" && (
                  <select
                    value={editModal.apartmentId}
                    onChange={(e) => setEditModal({ ...editModal, apartmentId: e.target.value })}
                    style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13, background: "#fff" }}
                  >
                    <option value="">-- Select Apartment &amp; House Number --</option>
                    {apartments.map((a) => (
                      <option
                        key={a.apartmentId}
                        value={a.apartmentId}
                        disabled={Boolean(a.assignedMeterId && a.assignedMeterId !== editModal.meter.id)}
                      >
                        {a.propertyName} · {a.buildingName} · House/Unit {a.unitNumber}
                        {a.assignedMeterNumber && a.assignedMeterId !== editModal.meter.id ? ` (${a.assignedMeterNumber})` : ""}
                      </option>
                    ))}
                  </select>
                )}

                {editModal.assignmentMode === "custom" && (
                  <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr 1fr", gap: 8 }}>
                    <input
                      type="text"
                      placeholder="Apartment / Property Name"
                      value={editModal.propertyName}
                      onChange={(e) => setEditModal({ ...editModal, propertyName: e.target.value })}
                      style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13, background: "#fff" }}
                    />
                    <input
                      type="text"
                      placeholder="Building / Block (opt.)"
                      value={editModal.buildingName}
                      onChange={(e) => setEditModal({ ...editModal, buildingName: e.target.value })}
                      style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13, background: "#fff" }}
                    />
                    <input
                      type="text"
                      placeholder="House / Unit #"
                      value={editModal.unitNumber}
                      onChange={(e) => setEditModal({ ...editModal, unitNumber: e.target.value })}
                      style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13, background: "#fff" }}
                    />
                  </div>
                )}

                {editModal.assignmentMode === "unassign" && (
                  <p style={{ fontSize: 12, color: "#dc2626", margin: 0 }}>Meter will be unassigned from its current apartment &amp; house.</p>
                )}
              </div>

              <div style={{ marginBottom: 12 }}>
                <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#334155", marginBottom: 4 }}>
                  Tariff Override (KES / m³)
                </label>
                <select
                  value={editModal.tariffId}
                  onChange={(e) => setEditModal({ ...editModal, tariffId: e.target.value })}
                  style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13, background: "#fff" }}
                >
                  <option value="">Auto-resolve from Apartment / Property / Global Tariff</option>
                  {tariffs.map((t) => (
                    <option key={t.id} value={t.id}>
                      {t.name} ({t.isTiered ? "Tiered" : `KES ${t.unitRate}/m³`})
                    </option>
                  ))}
                </select>
              </div>

              <div style={{ marginBottom: 16 }}>
                <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#334155", marginBottom: 4 }}>Notes</label>
                <textarea
                  rows={2}
                  value={editModal.notes}
                  onChange={(e) => setEditModal({ ...editModal, notes: e.target.value })}
                  style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }}
                />
              </div>

              <div style={{ display: "flex", justifyContent: "flex-end", gap: 10 }}>
                <button
                  type="button"
                  onClick={() => setEditModal(null)}
                  style={{ padding: "9px 16px", background: "#f1f5f9", border: "none", borderRadius: 8, fontWeight: 600, color: "#475569", cursor: "pointer" }}
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={submitting}
                  style={{ padding: "9px 20px", background: "#4338ca", border: "none", borderRadius: 8, fontWeight: 600, color: "#fff", cursor: "pointer" }}
                >
                  {submitting ? "Saving..." : "Save Meter"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Modal: STS Contract Info & Sync */}
      {stsModal && (
        <div style={{ position: "fixed", inset: 0, background: "rgba(15,23,42,0.6)", display: "flex", alignItems: "center", justifyContent: "center", zIndex: 1000, padding: 16 }}>
          <div className="responsive-modal" style={{ background: "#fff", borderRadius: 16, maxWidth: 480, width: "100%", padding: 24 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 14 }}>
              <h2 style={{ fontSize: 17, fontWeight: 800, margin: 0, color: "#0f172a" }}>
                STS Hardware Contract — {stsModal.meterNumber}
              </h2>
              <button onClick={() => setStsModal(null)} style={{ background: "none", border: "none", cursor: "pointer", color: "#64748b" }}>
                <X size={18} />
              </button>
            </div>
            {stsModal.loading ? (
              <div style={{ padding: 24, textAlign: "center", color: "#64748b", fontSize: 13 }}>Querying STS API...</div>
            ) : (
              <>
                {stsModal.syncSuccess && (
                  <div style={{ padding: "10px 12px", background: "#ecfdf5", border: "1px solid #a7f3d0", borderRadius: 8, color: "#059669", fontSize: 13, marginBottom: 12 }}>
                    {stsModal.syncSuccess}
                  </div>
                )}
                {stsModal.error && (
                  <div style={{ padding: "10px 12px", background: "#fef2f2", border: "1px solid #fecaca", borderRadius: 8, color: "#b91c1c", fontSize: 13, marginBottom: 12 }}>
                    {stsModal.error}
                  </div>
                )}
                {stsModal.contract && (
                  <div style={{ background: "#f8fafc", border: "1px solid #e2e8f0", borderRadius: 10, padding: 14, fontSize: 13, marginBottom: 14 }}>
                    <pre style={{ margin: 0, whiteSpace: "pre-wrap", wordBreak: "break-word", fontFamily: "monospace", fontSize: 12, color: "#0f172a" }}>
                      {JSON.stringify(stsModal.contract, null, 2)}
                    </pre>
                  </div>
                )}
                <div style={{ display: "flex", justifyContent: "flex-end", gap: 10 }}>
                  <button
                    type="button"
                    onClick={() => handleSyncToSts(stsModal.meterNumber)}
                    style={{ padding: "9px 14px", borderRadius: 8, border: "none", background: "#0284c7", color: "#fff", fontSize: 13, fontWeight: 700, cursor: "pointer" }}
                  >
                    Register / Sync to STS 9094
                  </button>
                  <button
                    type="button"
                    onClick={() => setStsModal(null)}
                    style={{ padding: "9px 14px", borderRadius: 8, border: "none", background: "#f1f5f9", color: "#475569", fontSize: 13, fontWeight: 600, cursor: "pointer" }}
                  >
                    Close
                  </button>
                </div>
              </>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
