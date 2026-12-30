"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import * as XLSX from "xlsx";
import jsPDF from "jspdf";
import autoTable from "jspdf-autotable";
import {
  Camera,
  Check,
  Download,
  Droplets,
  FileSpreadsheet,
  FileText,
  Image as ImageIcon,
  Keyboard,
  Send,
  AlertTriangle,
  X,
} from "lucide-react";
import { api } from "@/lib/api/client";

interface RegisterUnit {
  apartmentId: string;
  unitNumber: string;
  tenantName?: string;
  tenantPhoneE164?: string;
  activeTenancyId?: string;
  lastReading?: number;
  hasPrepaidMeter: boolean;
  prepaidMeterNumber?: string;
}

interface ReadingRow {
  id: string;
  apartmentId: string;
  unitNumber: string;
  tenantName?: string;
  tenantPhoneE164?: string;
  previousReading: number;
  currentReading: number;
  consumptionCubicMeters: number;
  ratePerCubicMeterKes: number;
  calculatedCostKes: number;
  readingTakenAtUtc: string;
  entryMethod: string;
  hasPhoto: boolean;
  recordedByName: string;
  linkedRentChargeId?: string;
  smsBillSent: boolean;
}

interface RegisterOverview {
  propertyId: string;
  propertyName: string;
  accountId: string;
  setupStatus: string;
  ratePerCubicMeterKes: number;
  canEditRate: boolean;
  canSendSmsBills: boolean;
  canSeeSmsCosts: boolean;
  smsMessagesRemaining: number;
  smsUnitCostKes?: number | null;
  portfolioProperties: { id: string; name: string; setupStatus: string }[];
  units: RegisterUnit[];
  readings: ReadingRow[];
}

export default function ManualWaterRegisterPage() {
  const [selectedPropId, setSelectedPropId] = useState("");
  const [data, setData] = useState<RegisterOverview | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [toast, setToast] = useState("");
  const [busy, setBusy] = useState(false);

  // Rate editor (hidden/read-only for Caretakers)
  const [rateDraft, setRateDraft] = useState("150");

  // Meter Scan / Reading Form
  const [unitId, setUnitId] = useState("");
  const [entryMethod, setEntryMethod] = useState<"CameraScan" | "ManualTyped">("CameraScan");
  const [readingValue, setReadingValue] = useState("");
  const [notes, setNotes] = useState("");
  const [photoDataUrl, setPhotoDataUrl] = useState("");
  const [photoTimestamp, setPhotoTimestamp] = useState("");
  const [cameraActive, setCameraActive] = useState(false);
  const [photoPreviewUrl, setPhotoPreviewUrl] = useState("");

  const videoRef = useRef<HTMLVideoElement | null>(null);
  const streamRef = useRef<MediaStream | null>(null);

  const loadRegister = useCallback(async (propOverride?: string) => {
    setLoading(true);
    setError("");
    try {
      const pid = propOverride ?? selectedPropId;
      const url = pid ? `/api/v1/water/manual-register?propertyId=${encodeURIComponent(pid)}` : "/api/v1/water/manual-register";
      const res = await api.get<RegisterOverview | null>(url);
      setData(res);
      if (res) {
        setSelectedPropId(res.propertyId);
        setRateDraft(String(res.ratePerCubicMeterKes));
        const manualUnits = res.units.filter((u) => !u.hasPrepaidMeter);
        if (manualUnits.length > 0 && !unitId) setUnitId(manualUnits[0].apartmentId);
      }
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not load manual meter register.");
    } finally {
      setLoading(false);
    }
  }, [selectedPropId, unitId]);

  useEffect(() => {
    void loadRegister();
    return () => {
      streamRef.current?.getTracks().forEach((t) => t.stop());
    };
  }, [loadRegister]);

  const stopCamera = () => {
    streamRef.current?.getTracks().forEach((t) => t.stop());
    streamRef.current = null;
    setCameraActive(false);
  };

  const startCamera = async () => {
    setError("");
    try {
      const stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: "environment" } });
      streamRef.current = stream;
      setCameraActive(true);
      setTimeout(() => {
        if (videoRef.current) {
          videoRef.current.srcObject = stream;
          void videoRef.current.play();
        }
      }, 60);
    } catch {
      setError("Camera access unavailable in this browser. Upload a meter photo or switch to Typed Entry.");
    }
  };

  const captureFromCamera = () => {
    if (!videoRef.current) return;
    const canvas = document.createElement("canvas");
    canvas.width = 640;
    canvas.height = 420;
    const ctx = canvas.getContext("2d");
    if (!ctx) return;
    ctx.drawImage(videoRef.current, 0, 0, canvas.width, canvas.height);
    const dataUrl = canvas.toDataURL("image/jpeg", 0.78);
    setPhotoDataUrl(dataUrl);
    setPhotoTimestamp(new Date().toISOString());
    setEntryMethod("CameraScan");
    stopCamera();
  };

  const handlePhotoUpload = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => {
      setPhotoDataUrl(String(reader.result || ""));
      setPhotoTimestamp(new Date().toISOString());
      setEntryMethod("CameraScan");
    };
    reader.readAsDataURL(file);
  };

  const selectedUnit = data?.units.find((u) => u.apartmentId === unitId) || null;
  const previousNum = selectedUnit?.lastReading ?? 0;

  const handleSaveRate = async () => {
    if (!data) return;
    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/water/manual-register/properties/${data.propertyId}/rate`, {
        ratePerCubicMeterKes: Number(rateDraft),
      });
      setToast("Water rate updated.");
      await loadRegister(data.propertyId);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not update water rate.");
    } finally {
      setBusy(false);
    }
  };

  const handleSubmitReading = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!data || !unitId) return;
    const val = Number(readingValue);
    if (!Number.isFinite(val) || val < previousNum) {
      setError(`Today's reading (${readingValue}) cannot be lower than the last reading (${previousNum}).`);
      return;
    }

    setBusy(true);
    setError("");
    try {
      await api.post("/api/v1/water/manual-register/readings", {
        propertyId: data.propertyId,
        apartmentId: unitId,
        currentReading: val,
        entryMethod,
        photoDataUrl: photoDataUrl || null,
        photoCapturedAtUtc: photoTimestamp || null,
        notes: notes.trim() || null,
      });
      setReadingValue("");
      setPhotoDataUrl("");
      setPhotoTimestamp("");
      setNotes("");
      setToast("Meter reading saved & carried to tenant invoice.");
      await loadRegister(data.propertyId);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not record meter reading.");
    } finally {
      setBusy(false);
    }
  };

  const handleSendBills = async () => {
    if (!data) return;
    const pendingIds = data.readings.filter((r) => !r.smsBillSent && r.tenantPhoneE164).map((r) => r.id);
    if (pendingIds.length === 0) {
      setError("No unsent readings with an active tenant phone number.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      const res = await api.post<{ sentCount: number; messagesRemaining: number; message: string }>(
        "/api/v1/water/manual-register/send-sms-bills",
        { propertyId: data.propertyId, readingIds: pendingIds }
      );
      setToast(res.message);
      await loadRegister(data.propertyId);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "SMS send blocked due to insufficient SMS wallet balance.");
    } finally {
      setBusy(false);
    }
  };

  const handleExportExcel = () => {
    if (!data) return;
    const rows = data.readings.map((r) => ({
      Date: new Date(r.readingTakenAtUtc).toLocaleDateString(),
      Unit: r.unitNumber,
      Tenant: r.tenantName || "Vacant",
      PreviousReading: r.previousReading,
      TodaysReading: r.currentReading,
      Consumption_m3: r.consumptionCubicMeters,
      Rate_KES: r.ratePerCubicMeterKes,
      Cost_KES: r.calculatedCostKes,
      RecordedBy: r.recordedByName,
      SmsSent: r.smsBillSent ? "Yes" : "Pending",
    }));
    const ws = XLSX.utils.json_to_sheet(rows);
    const wb = XLSX.utils.book_new();
    XLSX.utils.book_append_sheet(wb, ws, "MeterRegister");
    XLSX.writeFile(wb, `${data.propertyName.replace(/\s+/g, "_")}_Water_Register.xlsx`);
  };

  const handleExportPdf = () => {
    if (!data) return;
    const doc = new jsPDF();
    doc.setFontSize(14);
    doc.text(`${data.propertyName} — Manual Water Meter Register`, 14, 16);
    doc.setFontSize(10);
    doc.text(`Rate: KES ${data.ratePerCubicMeterKes.toFixed(2)}/m3 · Generated ${new Date().toLocaleString()}`, 14, 23);

    autoTable(doc, {
      startY: 28,
      head: [["Date", "Unit", "Tenant", "Prev", "Today", "Used (m3)", "Cost (KES)", "SMS"]],
      body: data.readings.map((r) => [
        new Date(r.readingTakenAtUtc).toLocaleDateString(),
        r.unitNumber,
        r.tenantName || "Vacant",
        r.previousReading.toFixed(2),
        r.currentReading.toFixed(2),
        r.consumptionCubicMeters.toFixed(2),
        r.calculatedCostKes.toFixed(2),
        r.smsBillSent ? "Sent" : "Pending",
      ]),
    });
    doc.save(`${data.propertyName.replace(/\s+/g, "_")}_Water_Register.pdf`);
  };

  const viewPhoto = async (readingId: string) => {
    try {
      const res = await api.get<{ photoDataUrl: string }>(`/api/v1/water/manual-register/${readingId}/photo`);
      setPhotoPreviewUrl(res.photoDataUrl);
    } catch {
      setError("Could not load meter photo.");
    }
  };

  const inputStyle: React.CSSProperties = {
    width: "100%",
    padding: "9px 12px",
    borderRadius: 9,
    border: "1px solid var(--ml-input-border)",
    fontSize: 13,
    background: "var(--ml-input-bg)",
    color: "var(--ml-text-primary)",
    minHeight: 42,
  };

  if (loading && !data) {
    return <div style={{ padding: 28, color: "var(--ml-text-secondary)" }}>Loading manual water meter register...</div>;
  }
  if (!data) {
    return <div style={{ padding: 28 }}>No accessible property found for meter readings.</div>;
  }

  const manualUnits = data.units.filter((u) => !u.hasPrepaidMeter);
  const prepaidUnits = data.units.filter((u) => u.hasPrepaidMeter);
  const pendingSmsCount = data.readings.filter((r) => !r.smsBillSent && r.tenantPhoneE164).length;

  return (
    <div style={{ padding: "24px 28px 60px", maxWidth: 1260, display: "flex", flexDirection: "column", gap: 20 }}>
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", flexWrap: "wrap", gap: 14 }}>
        <div>
          <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 6 }}>
            <Droplets size={14} /> Manual Water Register · {data.setupStatus}
          </div>
          <h1 className="ml-serif" style={{ fontSize: 28, fontWeight: 700, margin: "4px 0 0" }}>
            {data.propertyName} — Scan &amp; Record Meters
          </h1>
        </div>

        <div style={{ display: "flex", gap: 10, alignItems: "center", flexWrap: "wrap" }}>
          {data.portfolioProperties.length > 1 && (
            <select value={data.propertyId} onChange={(e) => { setSelectedPropId(e.target.value); void loadRegister(e.target.value); }} style={{ ...inputStyle, width: "auto" }}>
              {data.portfolioProperties.map((p) => <option key={p.id} value={p.id}>{p.name} ({p.setupStatus})</option>)}
            </select>
          )}

          {/* Caretakers see ONLY remaining SMS count, NEVER wallet cost */}
          <div style={{ padding: "8px 14px", borderRadius: 10, background: data.smsMessagesRemaining < pendingSmsCount ? "#FDF0DA" : "var(--ml-surface-soft)", border: "1px solid var(--ml-border)", fontSize: 12, fontWeight: 700, color: data.smsMessagesRemaining < pendingSmsCount ? "#9A5A0B" : "var(--ml-text-primary)" }}>
            SMS Remaining: {data.smsMessagesRemaining}
          </div>
        </div>
      </div>

      {data.setupStatus === "PendingOwnerApproval" && (
        <div style={{ padding: "11px 16px", borderRadius: 12, background: "#FDF0DA", color: "#9A5A0B", fontSize: 13, fontWeight: 600 }}>
          Pending property mode: Caretakers can record readings, download PDF/Excel registers, and send bills while waiting for owner handover.
        </div>
      )}

      {toast && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{toast}</div>}
      {error && (
        <div style={{ padding: "11px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13, display: "flex", alignItems: "center", gap: 8 }}>
          <AlertTriangle size={16} /> {error}
        </div>
      )}

      {/* Top Controls: Rate Setter (Landlord/Agent only) + Camera Scan Entry */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))", gap: 20 }}>
        <form onSubmit={handleSubmitReading} style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 14 }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 8 }}>
            <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Scan or Type Today&apos;s Reading</h2>
            <div style={{ display: "flex", gap: 6 }}>
              <button type="button" onClick={() => setEntryMethod("CameraScan")} style={{ padding: "6px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", background: entryMethod === "CameraScan" ? "#0B2545" : "transparent", color: entryMethod === "CameraScan" ? "#fff" : "var(--ml-text-primary)", fontSize: 11, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 4 }}>
                <Camera size={12} /> Scan / Photo
              </button>
              <button type="button" onClick={() => setEntryMethod("ManualTyped")} style={{ padding: "6px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", background: entryMethod === "ManualTyped" ? "#0B2545" : "transparent", color: entryMethod === "ManualTyped" ? "#fff" : "var(--ml-text-primary)", fontSize: 11, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 4 }}>
                <Keyboard size={12} /> Type Reading
              </button>
            </div>
          </div>

          <div>
            <label style={{ fontSize: 12, fontWeight: 600 }}>Select House / Unit *</label>
            <select required value={unitId} onChange={(e) => setUnitId(e.target.value)} style={inputStyle}>
              <option value="">Choose manual-meter unit...</option>
              {manualUnits.map((u) => (
                <option key={u.apartmentId} value={u.apartmentId}>
                  {u.unitNumber} {u.tenantName ? `(${u.tenantName})` : "(Vacant)"} · Last: {(u.lastReading ?? 0).toFixed(2)} m³
                </option>
              ))}
            </select>
            {prepaidUnits.length > 0 && (
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", marginTop: 4 }}>
                {prepaidUnits.length} unit(s) have MajiLedger prepaid meters and need no manual scanning.
              </div>
            )}
          </div>

          {entryMethod === "CameraScan" && (
            <div style={{ padding: 12, borderRadius: 12, background: "var(--ml-surface-soft)", border: "1px dashed var(--ml-input-border)", display: "flex", flexDirection: "column", gap: 10 }}>
              <div style={{ display: "flex", gap: 8, flexWrap: "wrap" }}>
                <button type="button" onClick={cameraActive ? captureFromCamera : startCamera} style={{ padding: "8px 14px", borderRadius: 8, border: "none", background: "#0B2545", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 6 }}>
                  <Camera size={14} /> {cameraActive ? "Capture Meter Photo" : "Open Meter Camera"}
                </button>
                <label style={{ padding: "8px 14px", borderRadius: 8, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-card)", fontSize: 12, fontWeight: 600, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
                  Upload / Phone Camera
                  <input type="file" accept="image/*" capture="environment" onChange={handlePhotoUpload} style={{ display: "none" }} />
                </label>
              </div>
              {cameraActive && <video ref={videoRef} playsInline muted style={{ width: "100%", maxHeight: 220, borderRadius: 10, background: "#000" }} />}
              {photoDataUrl && (
                <div style={{ fontSize: 11, color: "#1F7A4D", fontWeight: 700 }}>
                  &check; Meter photo captured at {new Date(photoTimestamp).toLocaleTimeString()}
                </div>
              )}
            </div>
          )}

          <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Previous Reading</label>
              <input type="text" readOnly value={`${previousNum.toFixed(2)} m³`} style={{ ...inputStyle, opacity: 0.75 }} />
            </div>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Today&apos;s Reading (m³) *</label>
              <input
                type="number"
                step="0.01"
                min={previousNum}
                required
                value={readingValue}
                onChange={(e) => setReadingValue(e.target.value)}
                placeholder={`>= ${previousNum}`}
                style={inputStyle}
              />
            </div>
          </div>

          <input type="text" value={notes} onChange={(e) => setNotes(e.target.value)} placeholder="Optional notes..." style={inputStyle} />

          <button type="submit" disabled={busy || !unitId} style={{ padding: "11px 18px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 14, cursor: "pointer", display: "inline-flex", alignItems: "center", justifyContent: "center", gap: 6 }}>
            <Check size={16} /> Confirm &amp; Save Reading
          </button>
        </form>

        {/* Rate & Actions Card */}
        <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 14 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Register Exports &amp; Water SMS Bills</h2>
          <div style={{ padding: 14, borderRadius: 12, background: "var(--ml-surface-soft)" }}>
            <div style={{ fontSize: 12, fontWeight: 700, marginBottom: 6 }}>Property Rate per m³: KES {data.ratePerCubicMeterKes.toFixed(2)}</div>
            {data.canEditRate && (
              <div style={{ display: "flex", gap: 8 }}>
                <input type="number" step="1" min={0} value={rateDraft} onChange={(e) => setRateDraft(e.target.value)} style={inputStyle} />
                <button type="button" disabled={busy} onClick={handleSaveRate} style={{ padding: "8px 14px", borderRadius: 9, border: "none", background: "#0B2545", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer", whiteSpace: "nowrap" }}>
                  Set Rate
                </button>
              </div>
            )}
          </div>

          <div style={{ display: "flex", flexDirection: "column", gap: 10 }}>
            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
              <button type="button" onClick={handleExportPdf} style={{ padding: "10px 14px", borderRadius: 10, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 13, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", justifyContent: "center", gap: 6 }}>
                <FileText size={15} /> Download PDF
              </button>
              <button type="button" onClick={handleExportExcel} style={{ padding: "10px 14px", borderRadius: 10, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 13, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", justifyContent: "center", gap: 6 }}>
                <FileSpreadsheet size={15} /> Download Excel
              </button>
            </div>

            {data.canSendSmsBills && (
              <button
                type="button"
                disabled={busy || pendingSmsCount === 0}
                onClick={handleSendBills}
                style={{ padding: "12px 18px", borderRadius: 10, border: "none", background: "#0B2545", color: "#FFFFFF", fontSize: 13, fontWeight: 700, cursor: pendingSmsCount === 0 ? "not-allowed" : "pointer", opacity: pendingSmsCount === 0 ? 0.6 : 1, display: "inline-flex", alignItems: "center", justifyContent: "center", gap: 8 }}
              >
                <Send size={15} /> Send {pendingSmsCount} Pending Water Bills by SMS
              </button>
            )}
            <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
              All bills check SMS wallet capacity first. If SMS remaining is lower than bills due, sending is blocked so zero partial sends happen.
            </div>
          </div>
        </div>
      </div>

      {/* Register Table */}
      <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20 }}>
        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 12 }}>
          <h3 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Meter Register ({data.readings.length})</h3>
        </div>
        <div style={{ overflowX: "auto" }}>
          <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
            <thead>
              <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                <th style={{ padding: "8px 10px" }}>Date / Time</th>
                <th style={{ padding: "8px 10px" }}>Unit &amp; Tenant</th>
                <th style={{ padding: "8px 10px" }}>Previous</th>
                <th style={{ padding: "8px 10px" }}>Today</th>
                <th style={{ padding: "8px 10px" }}>Used (m³)</th>
                <th style={{ padding: "8px 10px" }}>Cost (KES)</th>
                <th style={{ padding: "8px 10px" }}>Proof</th>
                <th style={{ padding: "8px 10px" }}>SMS Bill</th>
              </tr>
            </thead>
            <tbody>
              {data.readings.length === 0 ? (
                <tr><td colSpan={8} style={{ padding: 14, color: "var(--ml-text-secondary)" }}>No manual meter readings recorded yet.</td></tr>
              ) : (
                data.readings.map((r) => (
                  <tr key={r.id} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                    <td style={{ padding: "9px 10px" }}>{new Date(r.readingTakenAtUtc).toLocaleString()}</td>
                    <td style={{ padding: "9px 10px" }}>
                      <strong>{r.unitNumber}</strong>
                      <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>{r.tenantName || "Vacant"}</div>
                    </td>
                    <td style={{ padding: "9px 10px" }}>{r.previousReading.toFixed(2)}</td>
                    <td style={{ padding: "9px 10px", fontWeight: 700 }}>{r.currentReading.toFixed(2)}</td>
                    <td style={{ padding: "9px 10px", fontWeight: 700 }}>{r.consumptionCubicMeters.toFixed(2)}</td>
                    <td style={{ padding: "9px 10px", fontWeight: 700 }}>KES {r.calculatedCostKes.toLocaleString()}</td>
                    <td style={{ padding: "9px 10px" }}>
                      {r.hasPhoto ? (
                        <button type="button" onClick={() => void viewPhoto(r.id)} style={{ background: "none", border: "none", color: "var(--ml-amber-text)", fontWeight: 700, cursor: "pointer", fontSize: 11, display: "inline-flex", alignItems: "center", gap: 4 }}>
                          <ImageIcon size={12} /> Photo
                        </button>
                      ) : r.entryMethod}
                    </td>
                    <td style={{ padding: "9px 10px", fontWeight: 700, color: r.smsBillSent ? "#1F7A4D" : "var(--ml-text-dim)" }}>
                      {r.smsBillSent ? "Sent" : "Pending"}
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Photo Preview Modal */}
      {photoPreviewUrl && (
        <div style={{ position: "fixed", inset: 0, background: "rgba(7,26,51,0.75)", zIndex: 70, display: "flex", alignItems: "center", justifyContent: "center", padding: 20 }}>
          <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, padding: 18, maxWidth: 520, width: "100%" }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 10 }}>
              <strong>Meter Photo Proof</strong>
              <button type="button" onClick={() => setPhotoPreviewUrl("")} style={{ background: "none", border: "none", cursor: "pointer" }}><X size={18} /></button>
            </div>
            {/* eslint-disable-next-line @next/next/no-img-element */}
            <img src={photoPreviewUrl} alt="Meter reading proof" style={{ width: "100%", borderRadius: 10 }} />
          </div>
        </div>
      )}
    </div>
  );
}
