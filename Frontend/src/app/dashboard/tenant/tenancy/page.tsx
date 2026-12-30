"use client";

import { useCallback, useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import type { TenantPortalDashboardDto } from "@/types/domain";
import { FileText, Building2, Calendar, DollarSign, Shield, CheckCircle2, XCircle, DoorOpen } from "lucide-react";
import TenancyLeaseDocumentsSection from "@/components/tenancy/TenancyLeaseDocumentsSection";

interface TenantMoveOutNotice {
  id: string;
  tenancyId: string;
  status: string;
  requestedMoveOutDateUtc: string;
  noticePeriodMet: boolean;
  requiredNoticeDays: number;
  depositHeldKes: number;
  rentArrearsAndProratedKes: number;
  waterArrearsAndFinalKes: number;
  inspectionDeductionsKes: number;
  shortNoticePenaltyKes: number;
  refundAmountKes: number;
  depositDecisionStatus: "Pending" | "Accepted" | "Disputed";
  disputeReason?: string;
  refundMpesaReceipt?: string;
  photoComparisons: {
    roomOrArea: string;
    moveInPhoto?: { photoDataUrl: string };
    moveOutPhoto?: { photoDataUrl: string };
    totalEstimatedRepairKes: number;
  }[];
}

export default function TenantTenancyPage() {
  const [data, setData] = useState<TenantPortalDashboardDto | null>(null);
  const [notice, setNotice] = useState<TenantMoveOutNotice | null>(null);
  const [moveOutDate, setMoveOutDate] = useState(new Date(Date.now() + 31 * 86400_000).toISOString().slice(0, 10));
  const [noticeNotes, setNoticeNotes] = useState("");
  const [disputeReason, setDisputeReason] = useState("");
  const [actionMsg, setActionMsg] = useState("");
  const [busy, setBusy] = useState(false);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  const fetchAll = useCallback(async () => {
    try {
      setLoading(true);
      const [res, mv] = await Promise.all([
        api.get<TenantPortalDashboardDto>("/api/v1/tenant-portal/dashboard"),
        api.get<TenantMoveOutNotice | null>("/api/v1/move-out/my-notice").catch(() => null),
      ]);
      setData(res);
      setNotice(mv);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Failed to load lease information.");
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void fetchAll();
  }, [fetchAll]);

  const handleSubmitNotice = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setActionMsg("");
    try {
      await api.post("/api/v1/move-out/notices", {
        tenancyId: data?.tenancyId || null,
        source: "TenantApp",
        requestedMoveOutDateUtc: new Date(moveOutDate).toISOString(),
        notes: noticeNotes || null,
        requiredNoticeDays: 30,
      });
      setActionMsg("Move-out notice submitted cleanly. Tenancy is now marked NoticeGiven.");
      await fetchAll();
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Could not submit notice.");
    } finally {
      setBusy(false);
    }
  };

  const handleDecision = async (accept: boolean) => {
    if (!notice) return;
    if (!accept && !disputeReason.trim()) {
      setError("Please describe why you dispute the proposed deductions.");
      return;
    }
    setBusy(true);
    setActionMsg("");
    try {
      await api.post(`/api/v1/move-out/notices/${notice.id}/respond`, {
        accept,
        disputeReason: accept ? null : disputeReason.trim(),
      });
      setActionMsg(accept ? "Deposit settlement accepted! Your landlord can now dispatch the M-Pesa refund." : "Dispute logged for review.");
      await fetchAll();
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Could not save response.");
    } finally {
      setBusy(false);
    }
  };

  if (loading) {
    return <div style={{ textAlign: "center", padding: "60px 0", color: "var(--ml-text-secondary)" }}>Loading lease details...</div>;
  }

  if (error || !data) {
    return (
      <div style={{ background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", padding: 20, borderRadius: 12, color: "var(--ml-danger)" }}>
        {error || "No active lease agreement found."}
      </div>
    );
  }

  return (
    <div style={{ display: "flex", flexDirection: "column", gap: 24, maxWidth: 900 }}>
      <div>
        <h2 style={{ margin: "0 0 6px", fontSize: 20, fontWeight: 700, color: "var(--ml-text-primary)" }}>
          Tenancy Agreement & Lease Details
        </h2>
        <p style={{ margin: 0, fontSize: 13, color: "var(--ml-text-secondary)" }}>
          Official terms, registered unit, and occupancy terms for your tenancy.
        </p>
      </div>

      <div
        style={{
          background: "var(--ml-surface-card)",
          borderRadius: 12,
          padding: 24,
          border: "1px solid var(--ml-border)",
          boxShadow: "0 1px 3px rgba(0,0,0,0.03)",
        }}
      >
        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 20, paddingBottom: 16, borderBottom: "1px solid var(--ml-surface-soft)" }}>
          <div style={{ display: "flex", alignItems: "center", gap: 12 }}>
            <div style={{ background: "var(--ml-surface-soft)", color: "var(--ml-accent-link)", padding: 10, borderRadius: 8 }}>
              <Building2 size={24} />
            </div>
            <div>
              <div style={{ fontSize: 18, fontWeight: 700, color: "var(--ml-text-primary)" }}>
                {data.propertyName ?? "Assigned Property"}
              </div>
              <div style={{ fontSize: 13, color: "var(--ml-text-secondary)" }}>
                {data.buildingName ? `${data.buildingName} • ` : ""}Unit {data.unitNumber ?? "N/A"}
              </div>
            </div>
          </div>
          <span
            style={{
              padding: "6px 12px",
              borderRadius: 20,
              fontSize: 12,
              fontWeight: 700,
              background: data.tenancyStatus === "Active" ? "var(--ml-success-bg)" : "var(--ml-surface-soft)",
              color: data.tenancyStatus === "Active" ? "var(--ml-success)" : "var(--ml-text-secondary)",
            }}
          >
            {data.tenancyStatus ?? "Active"}
          </span>
        </div>

        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(220px, 1fr))", gap: 16 }}>
          <div style={{ background: "var(--ml-surface-tint)", padding: 16, borderRadius: 8 }}>
            <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", fontWeight: 600, display: "flex", alignItems: "center", gap: 6 }}>
              <FileText size={14} /> Tenancy Reference
            </div>
            <div style={{ fontSize: 15, fontWeight: 700, color: "var(--ml-text-primary)", marginTop: 4 }}>
              {data.tenancyReference ?? "TEN-REF-CURRENT"}
            </div>
          </div>

          <div style={{ background: "var(--ml-surface-tint)", padding: 16, borderRadius: 8 }}>
            <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", fontWeight: 600, display: "flex", alignItems: "center", gap: 6 }}>
              <DollarSign size={14} /> Monthly Rent
            </div>
            <div style={{ fontSize: 15, fontWeight: 700, color: "var(--ml-text-primary)", marginTop: 4 }}>
              KES {data.monthlyRent.toLocaleString()}
            </div>
          </div>

          <div style={{ background: "var(--ml-surface-tint)", padding: 16, borderRadius: 8 }}>
            <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", fontWeight: 600, display: "flex", alignItems: "center", gap: 6 }}>
              <Calendar size={14} /> Rent Due Day
            </div>
            <div style={{ fontSize: 15, fontWeight: 700, color: "var(--ml-text-primary)", marginTop: 4 }}>
              {data.rentDueDay}th of each month
            </div>
          </div>

          <div style={{ background: "var(--ml-surface-tint)", padding: 16, borderRadius: 8 }}>
            <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", fontWeight: 600, display: "flex", alignItems: "center", gap: 6 }}>
              <Calendar size={14} /> Lease Start Date
            </div>
            <div style={{ fontSize: 15, fontWeight: 700, color: "var(--ml-text-primary)", marginTop: 4 }}>
              {data.startDate ? new Date(data.startDate).toLocaleDateString() : "Indefinite Periodic"}
            </div>
          </div>
        </div>

        <div style={{ marginTop: 24, padding: 16, background: "var(--ml-surface-soft)", borderRadius: 8, border: "1px solid var(--ml-input-border)" }}>
          <div style={{ display: "flex", gap: 10, alignItems: "flex-start" }}>
            <Shield size={18} color="var(--ml-accent-link)" style={{ marginTop: 2, flexShrink: 0 }} />
            <div style={{ fontSize: 13, color: "var(--ml-text-primary)", lineHeight: 1.5 }}>
              <strong>Tenancy Terms & Notice:</strong> Rent is due promptly by the {data.rentDueDay}th of each month. You can submit move-out notice below or by replying <strong>EXIT</strong> to any rent SMS reminder.
            </div>
          </div>
        </div>
      </div>

      {data.tenancyId && <TenancyLeaseDocumentsSection tenancyId={data.tenancyId} readOnly />}

      {/* Move-Out Notice & Deposit Settlement Section */}
      <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, padding: 24, border: "1px solid var(--ml-border)", display: "flex", flexDirection: "column", gap: 14 }}>
        <h3 style={{ margin: 0, fontSize: 18, fontWeight: 700, display: "flex", alignItems: "center", gap: 8 }}>
          <DoorOpen size={18} color="#F2A93B" /> Move-Out Notice &amp; Deposit Settlement
        </h3>

        {actionMsg && <div style={{ padding: 10, borderRadius: 8, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{actionMsg}</div>}

        {!notice ? (
          <form onSubmit={handleSubmitNotice} style={{ display: "flex", gap: 10, flexWrap: "wrap", alignItems: "flex-end" }}>
            <div>
              <label style={{ display: "block", fontSize: 12, fontWeight: 600, marginBottom: 4 }}>Target Move-Out Date</label>
              <input type="date" required value={moveOutDate} onChange={(e) => setMoveOutDate(e.target.value)} style={{ padding: "8px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 13 }} />
            </div>
            <div style={{ flex: 1, minWidth: 200 }}>
              <label style={{ display: "block", fontSize: 12, fontWeight: 600, marginBottom: 4 }}>Notes / Inspection Availability</label>
              <input placeholder="e.g. Keys hand-over Saturday 10 AM" value={noticeNotes} onChange={(e) => setNoticeNotes(e.target.value)} style={{ width: "100%", padding: "8px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 13 }} />
            </div>
            <button type="submit" disabled={busy} style={{ padding: "9px 16px", borderRadius: 9, border: "none", background: "#0B2545", color: "#fff", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
              Give Move-Out Notice
            </button>
          </form>
        ) : (
          <div style={{ display: "flex", flexDirection: "column", gap: 12, fontSize: 13 }}>
            <div>
              Status: <strong>{notice.status}</strong> · Move-Out Date: <strong>{new Date(notice.requestedMoveOutDateUtc).toLocaleDateString()}</strong> ·{" "}
              Notice Period: <strong>{notice.noticePeriodMet ? "Met" : `Short (<${notice.requiredNoticeDays}d)`}</strong>
            </div>

            {notice.photoComparisons.length > 0 && (
              <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(220px, 1fr))", gap: 10 }}>
                {notice.photoComparisons.map((p) => (
                  <div key={p.roomOrArea} style={{ border: "1px solid var(--ml-border)", borderRadius: 8, padding: 8, fontSize: 11 }}>
                    <strong>{p.roomOrArea}</strong>
                    <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 6, marginTop: 4 }}>
                      {p.moveInPhoto && <img src={p.moveInPhoto.photoDataUrl} alt="Move-In" style={{ width: "100%", height: 70, objectFit: "cover", borderRadius: 6 }} />}
                      {p.moveOutPhoto && <img src={p.moveOutPhoto.photoDataUrl} alt="Move-Out" style={{ width: "100%", height: 70, objectFit: "cover", borderRadius: 6 }} />}
                    </div>
                  </div>
                ))}
              </div>
            )}

            {(notice.status === "SettlementProposed" || notice.status === "Disputed" || notice.status === "Settled") && (
              <div style={{ padding: 14, borderRadius: 10, border: "1px solid var(--ml-border)", display: "flex", flexDirection: "column", gap: 6 }}>
                <div>Deposit Held: <strong>KES {notice.depositHeldKes.toLocaleString()}</strong></div>
                <div>Rent/Water/Inspection Deductions: <strong>– KES {(notice.rentArrearsAndProratedKes + notice.waterArrearsAndFinalKes + notice.inspectionDeductionsKes + notice.shortNoticePenaltyKes).toLocaleString()}</strong></div>
                <div style={{ fontSize: 15, fontWeight: 800, color: "#1F7A4D" }}>Proposed M-Pesa Refund: KES {notice.refundAmountKes.toLocaleString()} ({notice.depositDecisionStatus})</div>

                {notice.status === "SettlementProposed" && notice.depositDecisionStatus === "Pending" && (
                  <div style={{ display: "flex", gap: 8, flexWrap: "wrap", marginTop: 6 }}>
                    <button type="button" disabled={busy} onClick={() => handleDecision(true)} style={{ padding: "8px 14px", borderRadius: 8, border: "none", background: "#1F7A4D", color: "#fff", fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
                      <CheckCircle2 size={14} /> Accept Refund Amount
                    </button>
                    <input placeholder="Dispute reason if objecting..." value={disputeReason} onChange={(e) => setDisputeReason(e.target.value)} style={{ flex: 1, minWidth: 180, padding: "7px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 12 }} />
                    <button type="button" disabled={busy} onClick={() => handleDecision(false)} style={{ padding: "8px 14px", borderRadius: 8, border: "1px solid var(--ml-danger-border)", background: "var(--ml-danger-bg)", color: "var(--ml-danger)", fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
                      <XCircle size={14} /> Dispute Deductions
                    </button>
                  </div>
                )}

                {notice.refundMpesaReceipt && (
                  <div style={{ color: "#1F7A4D", fontWeight: 700 }}>Refund Sent! M-Pesa Receipt: {notice.refundMpesaReceipt}</div>
                )}
              </div>
            )}
          </div>
        )}
      </div>
    </div>
  );
}
