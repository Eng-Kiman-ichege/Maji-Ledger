"use client";

import { useCallback, useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import type { PropertyDto } from "@/types/domain";
import PhoneCountryInput from "@/components/ui/PhoneCountryInput";
import { buildFullPhoneNumber } from "@/lib/geo/countries";
import {
  Camera,
  CheckCircle2,
  DoorOpen,
  Image as ImageIcon,
  Plus,
  Send,
  Smartphone,
  XCircle,
} from "lucide-react";

interface InspectionPhoto {
  id: string;
  stage: string;
  roomOrArea: string;
  photoDataUrl: string;
  conditionRating: string;
  estimatedRepairCostKes: number;
  caption?: string;
}

interface PhotoPair {
  roomOrArea: string;
  moveInPhoto?: InspectionPhoto;
  moveOutPhoto?: InspectionPhoto;
  totalEstimatedRepairKes: number;
}

interface DeductionItem {
  category: string;
  description: string;
  amountKes: number;
}

interface MoveOutNoticeItem {
  id: string;
  tenancyId: string;
  propertyId: string;
  propertyName: string;
  unitNumber: string;
  tenantName: string;
  tenantPhone: string;
  primarySource: string;
  sourcesSeen: string[];
  noticeGivenAtUtc: string;
  requestedMoveOutDateUtc: string;
  requiredNoticeDays: number;
  noticePeriodMet: boolean;
  shortNoticePenaltyKes: number;
  status: string;
  notes?: string;
  depositHeldKes: number;
  rentArrearsAndProratedKes: number;
  waterArrearsAndFinalKes: number;
  inspectionDeductionsKes: number;
  refundAmountKes: number;
  depositDecisionStatus: "Pending" | "Accepted" | "Disputed";
  disputeReason?: string;
  refundMpesaPhone?: string;
  refundMpesaReceipt?: string;
  deductionItems: DeductionItem[];
  photoComparisons: PhotoPair[];
}

interface EligibleTenancy {
  tenancyId: string;
  propertyId: string;
  propertyName: string;
  unitNumber: string;
  tenantName: string;
  tenantPhone: string;
  monthlyRentKes: number;
  securityDepositKes: number;
}

interface WorkbenchDto {
  notices: MoveOutNoticeItem[];
  eligibleTenancies: EligibleTenancy[];
}

export default function MoveOutWorkbenchPage() {
  const [properties, setProperties] = useState<PropertyDto[]>([]);
  const [selectedPropertyId, setSelectedPropertyId] = useState("");
  const [data, setData] = useState<WorkbenchDto | null>(null);
  const [activeNoticeId, setActiveNoticeId] = useState<string>("");
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [toast, setToast] = useState("");
  const [error, setError] = useState("");

  // Log notice form
  const [noticeTenancyId, setNoticeTenancyId] = useState("");
  const [noticeSource, setNoticeSource] = useState<"LandlordLogged" | "CaretakerLogged" | "WhatsApp" | "SmsExit" | "TenantApp">("LandlordLogged");
  const [moveOutDate, setMoveOutDate] = useState(new Date(Date.now() + 31 * 86400_000).toISOString().slice(0, 10));
  const [noticeNotes, setNoticeNotes] = useState("");

  // Photo inspection form
  const [photoStage, setPhotoStage] = useState<"MoveIn" | "MoveOut">("MoveOut");
  const [roomName, setRoomName] = useState("Living Room");
  const [condition, setCondition] = useState("Good");
  const [repairCost, setRepairCost] = useState("0");
  const [photoCaption, setPhotoCaption] = useState("");
  const [photoDataUrl, setPhotoDataUrl] = useState("");

  // Propose settlement extras
  const [shortPenalty, setShortPenalty] = useState("0");
  const [extraDedDesc, setExtraDedDesc] = useState("");
  const [extraDedAmt, setExtraDedAmt] = useState("");

  // M-Pesa Refund form
  const [refundCountry, setRefundCountry] = useState("KE");
  const [refundPhone, setRefundPhone] = useState("");

  const load = useCallback(async (propId?: string) => {
    setLoading(true);
    setError("");
    try {
      const [props, wb] = await Promise.all([
        api.get<PropertyDto[]>("/api/v1/properties"),
        api.get<WorkbenchDto>(`/api/v1/move-out/workbench${propId ? `?propertyId=${propId}` : ""}`),
      ]);
      setProperties(props || []);
      setData(wb);
      if (wb.notices.length > 0) {
        setActiveNoticeId((prev) => prev || wb.notices[0].id);
      }
      if (wb.eligibleTenancies.length > 0) {
        setNoticeTenancyId((prev) => prev || wb.eligibleTenancies[0].tenancyId);
      }
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not load move-out workbench.");
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void load();
  }, [load]);

  const activeNotice = data?.notices.find((n) => n.id === activeNoticeId) || data?.notices[0] || null;

  const daysUntilMoveOut = Math.round((new Date(moveOutDate).getTime() - Date.now()) / 86400_000);

  const handleLogNotice = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!noticeTenancyId) return;
    setBusy(true);
    setError("");
    try {
      const created = await api.post<MoveOutNoticeItem>("/api/v1/move-out/notices", {
        tenancyId: noticeTenancyId,
        source: noticeSource,
        requestedMoveOutDateUtc: new Date(moveOutDate).toISOString(),
        notes: noticeNotes || null,
        requiredNoticeDays: 30,
      });
      setActiveNoticeId(created.id);
      setNoticeNotes("");
      setToast(`Move-out notice recorded for ${created.unitNumber} via ${noticeSource}. Tenancy marked NoticeGiven.`);
      await load(selectedPropertyId || undefined);
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Could not log notice.");
    } finally {
      setBusy(false);
    }
  };

  const handlePhotoFile = (e: React.ChangeEvent<HTMLInputElement>) => {
    const f = e.target.files?.[0];
    if (!f) return;
    const reader = new FileReader();
    reader.onload = () => {
      if (typeof reader.result === "string") setPhotoDataUrl(reader.result);
    };
    reader.readAsDataURL(f);
  };

  const handleUploadPhoto = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!activeNotice) return;
    if (!photoDataUrl) {
      setError("Capture or choose a photo first.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      await api.post("/api/v1/move-out/inspection-photos", {
        tenancyId: activeNotice.tenancyId,
        stage: photoStage,
        roomOrArea: roomName,
        photoDataUrl,
        conditionRating: condition,
        estimatedRepairCostKes: Number(repairCost) || 0,
        caption: photoCaption || null,
      });
      setPhotoDataUrl("");
      setPhotoCaption("");
      setRepairCost("0");
      setToast(`Uploaded ${photoStage} inspection photo for ${roomName}.`);
      await load(selectedPropertyId || undefined);
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Photo upload failed.");
    } finally {
      setBusy(false);
    }
  };

  const handleProposeSettlement = async () => {
    if (!activeNotice) return;
    setBusy(true);
    setError("");
    try {
      const extraDeductions = extraDedDesc.trim() && Number(extraDedAmt) > 0
        ? [{ category: "OtherDeduction", description: extraDedDesc.trim(), amountKes: Number(extraDedAmt) }]
        : null;

      await api.post(`/api/v1/move-out/notices/${activeNotice.id}/propose-settlement`, {
        shortNoticePenaltyKes: Number(shortPenalty) || 0,
        extraDeductions,
        autoIncludeProratedRent: true,
      });
      setExtraDedDesc("");
      setExtraDedAmt("");
      setToast("Deposit settlement proposed & tenant notified by SMS to Accept or Dispute.");
      await load(selectedPropertyId || undefined);
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Could not calculate settlement.");
    } finally {
      setBusy(false);
    }
  };

  const handleRefundMpesa = async () => {
    if (!activeNotice) return;
    const phoneToUse = refundPhone.trim()
      ? buildFullPhoneNumber(refundCountry, refundPhone)
      : activeNotice.tenantPhone;

    setBusy(true);
    setError("");
    try {
      const res = await api.post<MoveOutNoticeItem>(`/api/v1/move-out/notices/${activeNotice.id}/refund-mpesa`, {
        refundMpesaPhone: phoneToUse,
      });
      setToast(`Refund KES ${res.refundAmountKes.toLocaleString()} sent to ${res.refundMpesaPhone} (${res.refundMpesaReceipt}). Unit is now Vacant.`);
      await load(selectedPropertyId || undefined);
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Deposit refund failed (ensure tenant accepted & 2FA Step-Up is unlocked if enabled).");
    } finally {
      setBusy(false);
    }
  };

  const inputStyle: React.CSSProperties = {
    width: "100%",
    padding: "9px 11px",
    borderRadius: 9,
    border: "1px solid var(--ml-input-border)",
    fontSize: 13,
    background: "var(--ml-input-bg)",
    color: "var(--ml-text-primary)",
  };

  if (loading && !data) {
    return <div style={{ padding: 28, color: "var(--ml-text-secondary)" }}>Loading move-out workbench...</div>;
  }

  return (
    <div style={{ padding: "24px 28px 60px", maxWidth: 1240, display: "flex", flexDirection: "column", gap: 22 }}>
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-end", flexWrap: "wrap", gap: 12 }}>
        <div>
          <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 6 }}>
            <DoorOpen size={14} /> Tenancy Lifecycle &amp; Deposit Settlement
          </div>
          <h1 className="ml-serif" style={{ margin: "4px 0 0", fontSize: 28, fontWeight: 700 }}>
            Notice, Move-Out Inspection &amp; M-Pesa Refund
          </h1>
        </div>

        <select
          value={selectedPropertyId}
          onChange={(e) => {
            setSelectedPropertyId(e.target.value);
            void load(e.target.value || undefined);
          }}
          style={{ ...inputStyle, width: "auto", minWidth: 200 }}
        >
          <option value="">All Properties</option>
          {properties.map((p) => (
            <option key={p.id} value={p.id}>{p.name}</option>
          ))}
        </select>
      </div>

      {toast && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{toast}</div>}
      {error && <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{error}</div>}

      {/* Top Grid: Log Notice (5 Sources) + Canonical Notices List */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))", gap: 20 }}>
        <form onSubmit={handleLogNotice} style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 10 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 18, display: "flex", alignItems: "center", gap: 6 }}>
            <Plus size={16} color="#F2A93B" /> Log Move-Out Notice (All 5 Channels Converge)
          </h2>
          <p style={{ margin: 0, fontSize: 12, color: "var(--ml-text-secondary)" }}>
            Tenant App, SMS EXIT, WhatsApp, Landlord &amp; Caretaker notices update the single canonical notice record per tenancy.
          </p>
          <div>
            <label style={{ fontSize: 12, fontWeight: 600 }}>Tenancy *</label>
            <select value={noticeTenancyId} onChange={(e) => setNoticeTenancyId(e.target.value)} style={inputStyle}>
              <option value="">-- Select tenancy --</option>
              {[...(data?.eligibleTenancies || []), ...(data?.notices.map((n) => ({
                tenancyId: n.tenancyId, unitNumber: n.unitNumber, tenantName: n.tenantName, propertyName: n.propertyName,
              })) || [])].map((t) => (
                <option key={t.tenancyId} value={t.tenancyId}>
                  {t.unitNumber} · {t.tenantName} ({t.propertyName})
                </option>
              ))}
            </select>
          </div>
          <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Channel Source</label>
              <select value={noticeSource} onChange={(e) => setNoticeSource(e.target.value as typeof noticeSource)} style={inputStyle}>
                <option value="LandlordLogged">Landlord Logged</option>
                <option value="CaretakerLogged">Caretaker Logged</option>
                <option value="WhatsApp">WhatsApp</option>
                <option value="SmsExit">SMS EXIT Reply</option>
                <option value="TenantApp">Tenant App</option>
              </select>
            </div>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Target Move-Out Date</label>
              <input type="date" required value={moveOutDate} onChange={(e) => setMoveOutDate(e.target.value)} style={inputStyle} />
            </div>
          </div>
          <div style={{ padding: "8px 10px", borderRadius: 8, background: daysUntilMoveOut >= 30 ? "rgba(31,122,77,0.1)" : "#FDF0DA", color: daysUntilMoveOut >= 30 ? "#1F7A4D" : "#9A5A0B", fontSize: 12, fontWeight: 700 }}>
            Notice-Period Check: {daysUntilMoveOut} day(s) notice {daysUntilMoveOut >= 30 ? "— Meets 30-day rule" : "— Short notice (< 30 days)"}
          </div>
          <input placeholder="Optional notes / hand-over time" value={noticeNotes} onChange={(e) => setNoticeNotes(e.target.value)} style={inputStyle} />
          <button type="submit" disabled={busy || !noticeTenancyId} style={{ padding: "10px 14px", borderRadius: 9, border: "none", background: "#0B2545", color: "#fff", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
            Record Notice &amp; Set &ldquo;NoticeGiven&rdquo;
          </button>
        </form>

        <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 10 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 18 }}>Canonical Move-Out Notices ({data?.notices.length || 0})</h2>
          {(!data || data.notices.length === 0) ? (
            <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>No active move-out notices yet.</div>
          ) : (
            <div style={{ maxHeight: 290, overflowY: "auto", display: "flex", flexDirection: "column", gap: 8 }}>
              {data.notices.map((n) => {
                const selected = activeNotice?.id === n.id;
                return (
                  <button
                    key={n.id}
                    type="button"
                    onClick={() => setActiveNoticeId(n.id)}
                    style={{
                      textAlign: "left",
                      padding: "10px 12px",
                      borderRadius: 10,
                      border: selected ? "2px solid #F2A93B" : "1px solid var(--ml-border)",
                      background: selected ? "#FDF0DA" : "var(--ml-surface-tint)",
                      color: "#0B2545",
                      cursor: "pointer",
                      display: "flex",
                      justifyContent: "space-between",
                      alignItems: "center",
                      gap: 8,
                    }}
                  >
                    <div>
                      <strong style={{ fontSize: 13 }}>{n.unitNumber} · {n.tenantName}</strong>
                      <div style={{ fontSize: 11, color: "#3D5573" }}>
                        Channels: {n.sourcesSeen.join(", ")} · Move-Out {new Date(n.requestedMoveOutDateUtc).toLocaleDateString()}
                      </div>
                    </div>
                    <span style={{ padding: "3px 9px", borderRadius: 999, background: "#0B2545", color: "#fff", fontSize: 11, fontWeight: 700 }}>
                      {n.status}
                    </span>
                  </button>
                );
              })}
            </div>
          )}
        </div>
      </div>

      {/* Selected Notice Workbench: Photo Comparison + Deductions + M-Pesa Refund */}
      {activeNotice && (
        <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 18 }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10, borderBottom: "1px solid var(--ml-border)", paddingBottom: 12 }}>
            <div>
              <h2 className="ml-serif" style={{ margin: 0, fontSize: 21 }}>
                {activeNotice.propertyName} — Unit {activeNotice.unitNumber} ({activeNotice.tenantName})
              </h2>
              <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
                Notice Period: <strong>{activeNotice.noticePeriodMet ? "Met" : "Short Notice"}</strong> ·
                Tenant Decision: <strong>{activeNotice.depositDecisionStatus}</strong>
                {activeNotice.disputeReason ? ` (${activeNotice.disputeReason})` : ""}
              </div>
            </div>
            <div style={{ textAlign: "right", fontSize: 13 }}>
              Deposit Held: <strong>KES {activeNotice.depositHeldKes.toLocaleString()}</strong> ·{" "}
              <span style={{ color: "#1F7A4D", fontWeight: 800 }}>Net Refund: KES {activeNotice.refundAmountKes.toLocaleString()}</span>
            </div>
          </div>

          <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))", gap: 20 }}>
            {/* Photo Upload + Side-by-Side MoveIn vs MoveOut Comparison */}
            <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
              <h3 className="ml-serif" style={{ margin: 0, fontSize: 17, display: "flex", alignItems: "center", gap: 6 }}>
                <Camera size={16} color="#F2A93B" /> Move-In vs Move-Out Photo Inspection
              </h3>

              <form onSubmit={handleUploadPhoto} style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 8, padding: 12, borderRadius: 12, border: "1px solid var(--ml-border)" }}>
                <select value={photoStage} onChange={(e) => setPhotoStage(e.target.value as "MoveIn" | "MoveOut")} style={inputStyle}>
                  <option value="MoveIn">Move-In Baseline Photo</option>
                  <option value="MoveOut">Move-Out Exit Photo</option>
                </select>
                <input required placeholder="Room / Fixture (e.g. Kitchen Sink)" value={roomName} onChange={(e) => setRoomName(e.target.value)} style={inputStyle} />
                <select value={condition} onChange={(e) => setCondition(e.target.value)} style={inputStyle}>
                  <option value="Good">Condition: Good</option>
                  <option value="WearAndTear">Normal Wear &amp; Tear</option>
                  <option value="Damaged">Damaged (Charge Repair)</option>
                </select>
                <input type="number" min={0} placeholder="Repair Cost KES" value={repairCost} onChange={(e) => setRepairCost(e.target.value)} style={inputStyle} />
                <input type="file" accept="image/*" capture="environment" onChange={handlePhotoFile} style={{ ...inputStyle, padding: 6 }} />
                <input placeholder="Photo caption" value={photoCaption} onChange={(e) => setPhotoCaption(e.target.value)} style={inputStyle} />
                <button type="submit" disabled={busy || !photoDataUrl} style={{ gridColumn: "1 / -1", padding: "8px 12px", borderRadius: 8, border: "none", background: "#0B2545", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer" }}>
                  Upload Inspection Photo
                </button>
              </form>

              {activeNotice.photoComparisons.length === 0 ? (
                <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>No inspection photos uploaded for this tenancy yet.</div>
              ) : (
                activeNotice.photoComparisons.map((pair) => (
                  <div key={pair.roomOrArea} style={{ border: "1px solid var(--ml-border)", borderRadius: 12, padding: 10 }}>
                    <div style={{ display: "flex", justifyContent: "space-between", fontSize: 12, fontWeight: 700, marginBottom: 8 }}>
                      <span><ImageIcon size={12} style={{ verticalAlign: "middle" }} /> {pair.roomOrArea}</span>
                      {pair.totalEstimatedRepairKes > 0 && (
                        <span style={{ color: "#b91c1c" }}>Repair Est: KES {pair.totalEstimatedRepairKes.toLocaleString()}</span>
                      )}
                    </div>
                    <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 8 }}>
                      <div style={{ fontSize: 11 }}>
                        <div style={{ fontWeight: 700, marginBottom: 4 }}>Move-In</div>
                        {pair.moveInPhoto ? (
                          <img src={pair.moveInPhoto.photoDataUrl} alt="Move-In" style={{ width: "100%", height: 110, objectFit: "cover", borderRadius: 8 }} />
                        ) : <div style={{ height: 110, borderRadius: 8, border: "1px dashed var(--ml-border)", display: "flex", alignItems: "center", justifyContent: "center", color: "var(--ml-text-secondary)" }}>No baseline</div>}
                      </div>
                      <div style={{ fontSize: 11 }}>
                        <div style={{ fontWeight: 700, marginBottom: 4 }}>Move-Out</div>
                        {pair.moveOutPhoto ? (
                          <img src={pair.moveOutPhoto.photoDataUrl} alt="Move-Out" style={{ width: "100%", height: 110, objectFit: "cover", borderRadius: 8 }} />
                        ) : <div style={{ height: 110, borderRadius: 8, border: "1px dashed var(--ml-border)", display: "flex", alignItems: "center", justifyContent: "center", color: "var(--ml-text-secondary)" }}>Pending walk-through</div>}
                      </div>
                    </div>
                  </div>
                ))
              )}
            </div>

            {/* Deposit Deductions + Propose Settlement + M-Pesa Refund */}
            <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
              <h3 className="ml-serif" style={{ margin: 0, fontSize: 17 }}>Itemized Deposit Deductions &amp; M-Pesa Refund</h3>
              <div style={{ border: "1px solid var(--ml-border)", borderRadius: 12, padding: 14, fontSize: 12, display: "flex", flexDirection: "column", gap: 8 }}>
                <div style={{ display: "flex", justifyContent: "space-between" }}>
                  <span>Security Deposit Held:</span><strong>KES {activeNotice.depositHeldKes.toLocaleString()}</strong>
                </div>
                <div style={{ display: "flex", justifyContent: "space-between" }}>
                  <span>Rent Arrears + Pro-Rated Final:</span><strong>– KES {activeNotice.rentArrearsAndProratedKes.toLocaleString()}</strong>
                </div>
                <div style={{ display: "flex", justifyContent: "space-between" }}>
                  <span>Unbilled Water Balance:</span><strong>– KES {activeNotice.waterArrearsAndFinalKes.toLocaleString()}</strong>
                </div>
                <div style={{ display: "flex", justifyContent: "space-between" }}>
                  <span>Inspection &amp; Cleaning Deductions:</span><strong>– KES {activeNotice.inspectionDeductionsKes.toLocaleString()}</strong>
                </div>
                <div style={{ display: "flex", justifyContent: "space-between" }}>
                  <span>Short Notice Fee:</span><strong>– KES {activeNotice.shortNoticePenaltyKes.toLocaleString()}</strong>
                </div>
                <div style={{ display: "flex", justifyContent: "space-between", borderTop: "1px solid var(--ml-border)", paddingTop: 8, fontSize: 15, fontWeight: 800, color: "#1F7A4D" }}>
                  <span>Refundable Deposit Balance:</span><span>KES {activeNotice.refundAmountKes.toLocaleString()}</span>
                </div>
              </div>

              {activeNotice.status !== "Settled" && (
                <>
                  <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 8 }}>
                    <input type="number" min={0} placeholder="Short-notice fee KES" value={shortPenalty} onChange={(e) => setShortPenalty(e.target.value)} style={inputStyle} />
                    <input placeholder="Extra deduction description" value={extraDedDesc} onChange={(e) => setExtraDedDesc(e.target.value)} style={inputStyle} />
                    <input type="number" min={0} placeholder="Extra deduction KES" value={extraDedAmt} onChange={(e) => setExtraDedAmt(e.target.value)} style={inputStyle} />
                    <button type="button" disabled={busy} onClick={handleProposeSettlement} style={{ padding: "8px 12px", borderRadius: 8, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 12, cursor: "pointer", display: "inline-flex", alignItems: "center", justifyContent: "center", gap: 5 }}>
                      <Send size={13} /> Propose &amp; Notify Tenant
                    </button>
                  </div>

                  {activeNotice.depositDecisionStatus === "Disputed" && (
                    <div style={{ padding: 10, borderRadius: 8, background: "var(--ml-danger-bg)", color: "var(--ml-danger)", fontSize: 12, fontWeight: 700, display: "flex", alignItems: "center", gap: 6 }}>
                      <XCircle size={14} /> Disputed by tenant: {activeNotice.disputeReason}. Adjust deductions &amp; re-propose above before refunding.
                    </div>
                  )}

                  {activeNotice.depositDecisionStatus === "Accepted" && (
                    <div style={{ padding: 10, borderRadius: 8, background: "rgba(31,122,77,0.1)", color: "#1F7A4D", fontSize: 12, fontWeight: 700, display: "flex", alignItems: "center", gap: 6 }}>
                      <CheckCircle2 size={14} /> Tenant accepted settlement! Ready to refund KES {activeNotice.refundAmountKes.toLocaleString()} to M-Pesa.
                    </div>
                  )}

                  <PhoneCountryInput
                    id="refund-mpesa-phone"
                    label={`Refund M-Pesa Number (blank uses ${activeNotice.tenantPhone})`}
                    countryIso={refundCountry}
                    nationalNumber={refundPhone}
                    onCountryChange={setRefundCountry}
                    onNumberChange={setRefundPhone}
                  />
                  <button
                    type="button"
                    disabled={busy || activeNotice.depositDecisionStatus === "Disputed"}
                    onClick={handleRefundMpesa}
                    style={{
                      padding: "10px 14px",
                      borderRadius: 9,
                      border: "none",
                      background: activeNotice.depositDecisionStatus === "Disputed" ? "#9FB3C8" : "#1F7A4D",
                      color: "#fff",
                      fontWeight: 700,
                      fontSize: 13,
                      cursor: activeNotice.depositDecisionStatus === "Disputed" ? "not-allowed" : "pointer",
                      display: "inline-flex",
                      alignItems: "center",
                      justifyContent: "center",
                      gap: 6,
                    }}
                  >
                    <Smartphone size={14} /> Dispatch M-Pesa Deposit Refund &amp; Close Tenancy
                  </button>
                </>
              )}

              {activeNotice.status === "Settled" && (
                <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
                  <div style={{ padding: 12, borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 700 }}>
                    Settled &amp; Closed! M-Pesa Refund {activeNotice.refundMpesaReceipt} sent to {activeNotice.refundMpesaPhone}.
                  </div>
                  <div style={{ padding: 12, borderRadius: 10, background: "#FDF0DA", border: "1px solid #F2A93B", display: "flex", justifyContent: "space-between", alignItems: "center", gap: 10, flexWrap: "wrap" }}>
                    <span style={{ fontSize: 13, fontWeight: 700, color: "#9A5A0B" }}>
                      Unit {activeNotice.unitNumber} is now vacant — list it on Mooveinn?
                    </span>
                    <a
                      href={`/dashboard/mooveinn`}
                      style={{ padding: "7px 12px", borderRadius: 8, background: "#0B2545", color: "#fff", fontSize: 12, fontWeight: 700, textDecoration: "none" }}
                    >
                      List it on Mooveinn →
                    </a>
                  </div>
                </div>
              )}
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
