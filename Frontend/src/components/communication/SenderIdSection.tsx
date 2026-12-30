"use client";

import { useCallback, useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import PhoneCountryInput from "@/components/ui/PhoneCountryInput";
import { buildFullPhoneNumber } from "@/lib/geo/countries";
import { CheckCircle2, FileCheck2, Send, ShieldCheck, Smartphone, Tag, XCircle } from "lucide-react";

interface SenderIdApp {
  id: string;
  accountId: string;
  accountName: string;
  requestedSenderId: string;
  organizationName: string;
  purposeSummary?: string;
  certificateFileName: string;
  registrationFeeKes: number;
  feeCheckoutRequestId?: string;
  feeMpesaReceipt?: string;
  feePaidAtUtc?: string;
  status: "PendingFee" | "UnderReview" | "SubmittedToCarrier" | "Approved" | "Rejected";
  rejectionReason?: string;
  approvedAtUtc?: string;
  createdAt: string;
}

interface SenderIdOverview {
  accountId: string;
  accountName: string;
  activeSenderId: string;
  usingDefaultSpaceKcSenderId: boolean;
  defaultRegistrationFeeKes: number;
  canReviewApplications: boolean;
  applications: SenderIdApp[];
}

export default function SenderIdSection({
  accountId,
  onSenderChanged,
}: {
  accountId: string;
  onSenderChanged?: () => void;
}) {
  const [overview, setOverview] = useState<SenderIdOverview | null>(null);
  const [requestedId, setRequestedId] = useState("");
  const [orgName, setOrgName] = useState("");
  const [purpose, setPurpose] = useState("Rent invoices, water receipts & tenant notices");
  const [certFileName, setCertFileName] = useState("");
  const [certContentType, setCertContentType] = useState("application/pdf");
  const [certDataUrl, setCertDataUrl] = useState("");
  const [busy, setBusy] = useState(false);
  const [msg, setMsg] = useState("");
  const [err, setErr] = useState("");
  const [payCountry, setPayCountry] = useState("KE");
  const [payPhone, setPayPhone] = useState("");

  const load = useCallback(async () => {
    try {
      const res = await api.get<SenderIdOverview | null>(`/api/v1/communication/sender-id/overview?accountId=${accountId}`);
      setOverview(res);
    } catch {
      /* handled softly */
    }
  }, [accountId]);

  useEffect(() => {
    void load();
  }, [load]);

  const handleFile = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    setCertFileName(file.name);
    setCertContentType(file.type || "application/pdf");
    const reader = new FileReader();
    reader.onload = () => {
      if (typeof reader.result === "string") setCertDataUrl(reader.result);
    };
    reader.readAsDataURL(file);
  };

  const submitApp = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!certDataUrl) {
      setErr("Upload your Certificate of Incorporation or Trademark Registration document.");
      return;
    }
    setBusy(true);
    setErr("");
    setMsg("");
    try {
      await api.post("/api/v1/communication/sender-id/apply", {
        accountId,
        requestedSenderId: requestedId.trim(),
        organizationName: orgName.trim(),
        certificateFileName: certFileName,
        certificateContentType: certContentType,
        certificateDataUrlOrBase64: certDataUrl,
        purposeSummary: purpose,
      });
      setMsg("Sender ID application created. Pay the M-Pesa carrier registration fee to submit for review.");
      setRequestedId("");
      setCertFileName("");
      setCertDataUrl("");
      await load();
    } catch (ex: unknown) {
      setErr(ex instanceof Error ? ex.message : "Could not submit Sender ID application.");
    } finally {
      setBusy(false);
    }
  };

  const initiateFee = async (appId: string) => {
    const fullPhone = buildFullPhoneNumber(payCountry, payPhone);
    if (!payPhone.trim()) {
      setErr("Enter the M-Pesa phone number to pay the Sender ID registration fee.");
      return;
    }
    setBusy(true);
    setErr("");
    try {
      await api.post(`/api/v1/communication/sender-id/${appId}/pay-fee`, { phoneNumber: fullPhone });
      setMsg("M-Pesa prompt initiated. Confirm receipt once payment completes.");
      await load();
    } catch (ex: unknown) {
      setErr(ex instanceof Error ? ex.message : "Could not initiate M-Pesa prompt.");
    } finally {
      setBusy(false);
    }
  };

  const confirmFee = async (appId: string) => {
    setBusy(true);
    setErr("");
    try {
      await api.post(`/api/v1/communication/sender-id/${appId}/confirm-fee`, {});
      setMsg("Fee confirmed — application moved to carrier review.");
      await load();
    } catch (ex: unknown) {
      setErr(ex instanceof Error ? ex.message : "Could not confirm registration fee.");
    } finally {
      setBusy(false);
    }
  };

  const reviewApp = async (appId: string, decision: "SubmittedToCarrier" | "Approved" | "Rejected") => {
    setBusy(true);
    setErr("");
    try {
      await api.post(`/api/v1/communication/sender-id/${appId}/review`, { decision });
      setMsg(
        decision === "Approved"
          ? "Sender ID approved — this account automatically switched to its custom Sender ID!"
          : `Application marked ${decision}.`
      );
      await load();
      onSenderChanged?.();
    } catch (ex: unknown) {
      setErr(ex instanceof Error ? ex.message : "Review failed.");
    } finally {
      setBusy(false);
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
  };

  if (!overview) return null;

  return (
    <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 16 }}>
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 12 }}>
        <div>
          <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 5 }}>
            <Tag size={13} /> Branded SMS Sender ID
          </div>
          <h2 className="ml-serif" style={{ margin: "3px 0 2px", fontSize: 20 }}>
            Sender ID Configuration
          </h2>
          <p style={{ margin: 0, fontSize: 13, color: "var(--ml-text-secondary)" }}>
            Messages use the shared <strong>SpaceKc</strong> Sender ID by default, or switch automatically once your own branded Sender ID is approved.
          </p>
        </div>

        <div style={{
          padding: "8px 14px",
          borderRadius: 999,
          background: overview.usingDefaultSpaceKcSenderId ? "#FDF0DA" : "rgba(31,122,77,0.12)",
          color: overview.usingDefaultSpaceKcSenderId ? "#9A5A0B" : "#1F7A4D",
          fontWeight: 800,
          fontSize: 13,
          display: "inline-flex",
          alignItems: "center",
          gap: 6,
        }}>
          <CheckCircle2 size={14} /> Active Sender ID: {overview.activeSenderId}
        </div>
      </div>

      {msg && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.1)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{msg}</div>}
      {err && <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{err}</div>}

      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 300px), 1fr))", gap: 18 }}>
        <form onSubmit={submitApp} style={{ display: "flex", flexDirection: "column", gap: 10, border: "1px solid var(--ml-border)", borderRadius: 12, padding: 14 }}>
          <div style={{ fontSize: 14, fontWeight: 700, display: "flex", alignItems: "center", gap: 6 }}>
            <FileCheck2 size={15} color="#F2A93B" /> Apply for Custom Sender ID (KES {overview.defaultRegistrationFeeKes.toLocaleString()})
          </div>
          <div>
            <label style={{ fontSize: 12, fontWeight: 600 }}>Requested Sender ID (3–11 alphanumeric chars) *</label>
            <input required maxLength={11} value={requestedId} onChange={(e) => setRequestedId(e.target.value.toUpperCase())} placeholder="e.g. SUNRISEAPT" style={inputStyle} />
          </div>
          <div>
            <label style={{ fontSize: 12, fontWeight: 600 }}>Registered Business / Trademark Name *</label>
            <input required value={orgName} onChange={(e) => setOrgName(e.target.value)} placeholder="e.g. Sunrise Properties Ltd" style={inputStyle} />
          </div>
          <div>
            <label style={{ fontSize: 12, fontWeight: 600 }}>Certificate of Incorporation or Trademark (PDF / Image) *</label>
            <input type="file" accept=".pdf,.png,.jpg,.jpeg" onChange={handleFile} style={{ ...inputStyle, padding: 6 }} />
            {certFileName && <div style={{ fontSize: 11, color: "#1F7A4D", marginTop: 3 }}>Attached: {certFileName}</div>}
          </div>
          <div>
            <label style={{ fontSize: 12, fontWeight: 600 }}>Use Case Description</label>
            <input value={purpose} onChange={(e) => setPurpose(e.target.value)} style={inputStyle} />
          </div>
          <button type="submit" disabled={busy} style={{ padding: "10px 14px", borderRadius: 9, border: "none", background: "#0B2545", color: "#fff", fontSize: 13, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", justifyContent: "center", gap: 6 }}>
            <Send size={13} /> Submit Application
          </button>
        </form>

        <div style={{ display: "flex", flexDirection: "column", gap: 10 }}>
          <PhoneCountryInput
            id="sender-fee-phone"
            label="M-Pesa Number for Carrier Fee Payment"
            countryIso={payCountry}
            nationalNumber={payPhone}
            onCountryChange={setPayCountry}
            onNumberChange={setPayPhone}
          />
          <div style={{ fontSize: 13, fontWeight: 700, marginTop: 4 }}>Applications &amp; Status Tracking</div>
          {overview.applications.length === 0 ? (
            <div style={{ padding: 14, borderRadius: 10, border: "1px dashed var(--ml-border)", fontSize: 12, color: "var(--ml-text-secondary)" }}>
              No custom Sender ID applications yet. Your messages currently use the shared <strong>SpaceKc</strong> Sender ID.
            </div>
          ) : (
            overview.applications.map((a) => (
              <div key={a.id} style={{ border: "1px solid var(--ml-border)", borderRadius: 12, padding: 12, fontSize: 12, display: "flex", flexDirection: "column", gap: 6 }}>
                <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", gap: 8 }}>
                  <strong>{a.requestedSenderId} · {a.organizationName}</strong>
                  <span style={{ padding: "2px 8px", borderRadius: 999, background: a.status === "Approved" ? "rgba(31,122,77,0.12)" : "#FDF0DA", color: a.status === "Approved" ? "#1F7A4D" : "#9A5A0B", fontWeight: 700 }}>
                    {a.status}
                  </span>
                </div>
                <div style={{ color: "var(--ml-text-secondary)" }}>
                  Doc: {a.certificateFileName} · Fee: KES {a.registrationFeeKes.toLocaleString()} {a.feeMpesaReceipt ? `(Paid ${a.feeMpesaReceipt})` : "(Unpaid)"}
                </div>
                <div style={{ display: "flex", gap: 6, flexWrap: "wrap", marginTop: 4 }}>
                  {a.status === "PendingFee" && (
                    <>
                      <button type="button" disabled={busy} onClick={() => initiateFee(a.id)} style={{ padding: "5px 10px", borderRadius: 7, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 4 }}>
                        <Smartphone size={12} /> Pay Fee M-Pesa
                      </button>
                      <button type="button" disabled={busy} onClick={() => confirmFee(a.id)} style={{ padding: "5px 10px", borderRadius: 7, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontWeight: 600, cursor: "pointer" }}>
                        Confirm Fee Paid
                      </button>
                    </>
                  )}
                  {overview.canReviewApplications && a.feePaidAtUtc && a.status !== "Approved" && (
                    <>
                      <button type="button" disabled={busy} onClick={() => reviewApp(a.id, "SubmittedToCarrier")} style={{ padding: "5px 10px", borderRadius: 7, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontWeight: 600, cursor: "pointer" }}>
                        Submit to Carrier
                      </button>
                      <button type="button" disabled={busy} onClick={() => reviewApp(a.id, "Approved")} style={{ padding: "5px 10px", borderRadius: 7, border: "none", background: "#1F7A4D", color: "#fff", fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 4 }}>
                        <ShieldCheck size={12} /> Approve &amp; Auto-Switch
                      </button>
                      <button type="button" disabled={busy} onClick={() => reviewApp(a.id, "Rejected")} style={{ padding: "5px 10px", borderRadius: 7, border: "1px solid var(--ml-danger-border)", background: "var(--ml-danger-bg)", color: "var(--ml-danger)", fontWeight: 600, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 4 }}>
                        <XCircle size={12} /> Reject
                      </button>
                    </>
                  )}
                </div>
              </div>
            ))
          )}
        </div>
      </div>
    </div>
  );
}
