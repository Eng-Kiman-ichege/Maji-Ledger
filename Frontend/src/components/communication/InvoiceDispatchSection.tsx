"use client";

import { useState } from "react";
import { api } from "@/lib/api/client";
import type { PropertyDto } from "@/types/domain";
import { Eye, MessageSquare, Send, AlertTriangle, ExternalLink } from "lucide-react";

interface PreviewItem {
  tenancyId: string;
  unitNumber: string;
  tenantName: string;
  tenantPhone: string;
  monthlyRentKes: number;
  proratedExpectedKes: number;
  totalArrearsKes: number;
  paymentDetailsConfigured: boolean;
  paymentInstruction: string;
  messagePreview: string;
  whatsAppLink: string;
}

interface PreviewResp {
  propertyId: string;
  propertyName: string;
  billingPeriod: string;
  activeSenderId: string;
  paymentDetailsConfigured: boolean;
  items: PreviewItem[];
}

interface DispatchResp {
  recipientCount: number;
  smsSentCount: number;
  channel: string;
  activeSenderId: string;
  items: { unitNumber: string; tenantName: string; message: string; whatsAppUrl: string }[];
}

export default function InvoiceDispatchSection({ properties }: { properties: PropertyDto[] }) {
  const [propertyId, setPropertyId] = useState(properties[0]?.id || "");
  const [period, setPeriod] = useState(new Date().toISOString().slice(0, 7));
  const [channel, setChannel] = useState<"Sms" | "WhatsApp">("Sms");
  const [preview, setPreview] = useState<PreviewResp | null>(null);
  const [dispatchResult, setDispatchResult] = useState<DispatchResp | null>(null);
  const [bulkMessage, setBulkMessage] = useState("Hi {name}, please note routine building maintenance for unit {unit} this weekend.");
  const [busy, setBusy] = useState(false);
  const [statusMsg, setStatusMsg] = useState("");
  const [errorMsg, setErrorMsg] = useState("");

  const activePropId = propertyId || properties[0]?.id || "";

  const loadPreview = async () => {
    if (!activePropId) return;
    setBusy(true);
    setErrorMsg("");
    try {
      const res = await api.get<PreviewResp>(
        `/api/v1/communication/invoices/preview?propertyId=${activePropId}&billingPeriod=${encodeURIComponent(period)}`
      );
      setPreview(res);
    } catch (e: unknown) {
      setErrorMsg(e instanceof Error ? e.message : "Could not load invoice preview.");
    } finally {
      setBusy(false);
    }
  };

  const sendInvoices = async () => {
    if (!activePropId) return;
    setBusy(true);
    setErrorMsg("");
    setStatusMsg("");
    try {
      const res = await api.post<DispatchResp>("/api/v1/communication/invoices/send", {
        propertyId: activePropId,
        billingPeriod: period,
        channel,
      });
      setDispatchResult(res);
      setStatusMsg(
        channel === "Sms"
          ? `Dispatched ${res.smsSentCount} rent invoice SMS via Sender ID "${res.activeSenderId}".`
          : `Prepared ${res.recipientCount} WhatsApp invoice links ready to send.`
      );
    } catch (e: unknown) {
      setErrorMsg(e instanceof Error ? e.message : "Invoice dispatch failed.");
    } finally {
      setBusy(false);
    }
  };

  const sendArrearsReminders = async () => {
    if (!activePropId) return;
    setBusy(true);
    setErrorMsg("");
    setStatusMsg("");
    try {
      const res = await api.post<DispatchResp>("/api/v1/communication/arrears-reminders/send", {
        propertyId: activePropId,
        minDaysOverdue: 1,
        channel,
      });
      setDispatchResult(res);
      setStatusMsg(
        res.recipientCount === 0
          ? "No overdue balances matched arrears criteria."
          : `Processed ${res.recipientCount} arrears reminders (${res.smsSentCount} SMS sent with EXIT reply option).`
      );
    } catch (e: unknown) {
      setErrorMsg(e instanceof Error ? e.message : "Could not dispatch arrears reminders.");
    } finally {
      setBusy(false);
    }
  };

  const sendBulkNotice = async () => {
    if (!activePropId || !bulkMessage.trim()) return;
    setBusy(true);
    setErrorMsg("");
    setStatusMsg("");
    try {
      const res = await api.post<DispatchResp>("/api/v1/communication/bulk-sms/send", {
        propertyId: activePropId,
        apartmentIds: null,
        messageBody: bulkMessage,
        channel,
      });
      setDispatchResult(res);
      setStatusMsg(`Bulk notice prepared for ${res.recipientCount} occupied units (${res.smsSentCount} SMS sent via ${res.activeSenderId}).`);
    } catch (e: unknown) {
      setErrorMsg(e instanceof Error ? e.message : "Bulk SMS dispatch failed.");
    } finally {
      setBusy(false);
    }
  };

  if (properties.length === 0) return null;

  return (
    <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 18, marginBottom: 22, display: "flex", flexDirection: "column", gap: 14 }}>
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10 }}>
        <div>
          <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)" }}>
            Automated Rent Dispatch &amp; Reminders
          </div>
          <h2 className="ml-serif" style={{ margin: "2px 0", fontSize: 19 }}>Monthly Preview, SMS / WhatsApp &amp; Arrears Reminders</h2>
        </div>

        <div style={{ display: "flex", gap: 8, flexWrap: "wrap", alignItems: "center" }}>
          <select value={activePropId} onChange={(e) => setPropertyId(e.target.value)} style={{ padding: "8px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 13 }}>
            {properties.map((p) => (
              <option key={p.id} value={p.id}>{p.name}</option>
            ))}
          </select>
          <input type="month" value={period} onChange={(e) => setPeriod(e.target.value)} style={{ padding: "7px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 13 }} />
          <select value={channel} onChange={(e) => setChannel(e.target.value as "Sms" | "WhatsApp")} style={{ padding: "8px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 13 }}>
            <option value="Sms">Send via SMS</option>
            <option value="WhatsApp">Send via WhatsApp</option>
          </select>
          <button type="button" disabled={busy} onClick={loadPreview} style={{ padding: "8px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
            <Eye size={13} /> Preview Month
          </button>
          <button type="button" disabled={busy} onClick={sendInvoices} style={{ padding: "8px 12px", borderRadius: 8, border: "none", background: "#F2A93B", color: "#0B2545", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
            <Send size={13} /> Send Invoices
          </button>
          <button type="button" disabled={busy} onClick={sendArrearsReminders} style={{ padding: "8px 12px", borderRadius: 8, border: "none", background: "#0B2545", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
            <AlertTriangle size={13} /> Auto Arrears Reminders
          </button>
        </div>
      </div>

      {statusMsg && <div style={{ padding: "9px 12px", borderRadius: 9, background: "rgba(31,122,77,0.1)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{statusMsg}</div>}
      {errorMsg && <div style={{ padding: "9px 12px", borderRadius: 9, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{errorMsg}</div>}

      {preview && (
        <div style={{ borderTop: "1px solid var(--ml-border)", paddingTop: 12 }}>
          <div style={{ display: "flex", justifyContent: "space-between", fontSize: 12, marginBottom: 8, flexWrap: "wrap", gap: 8 }}>
            <span>Previewing <strong>{preview.propertyName}</strong> · Sender ID: <strong>{preview.activeSenderId}</strong></span>
            {!preview.paymentDetailsConfigured && (
              <span style={{ color: "#9A5A0B", fontWeight: 700 }}>Payment details not yet saved — using &ldquo;Payment details coming soon.&rdquo; fallback</span>
            )}
          </div>
          <div style={{ overflowX: "auto" }}>
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
              <thead>
                <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                  <th style={{ padding: "6px 8px" }}>Unit</th>
                  <th style={{ padding: "6px 8px" }}>Tenant</th>
                  <th style={{ padding: "6px 8px" }}>Expected Rent</th>
                  <th style={{ padding: "6px 8px" }}>Arrears</th>
                  <th style={{ padding: "6px 8px" }}>Payment Instruction / Fallback</th>
                  <th style={{ padding: "6px 8px" }}>WhatsApp</th>
                </tr>
              </thead>
              <tbody>
                {preview.items.map((it) => (
                  <tr key={it.tenancyId} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                    <td style={{ padding: "6px 8px", fontWeight: 700 }}>{it.unitNumber}</td>
                    <td style={{ padding: "6px 8px" }}>{it.tenantName}</td>
                    <td style={{ padding: "6px 8px" }}>KES {it.proratedExpectedKes.toLocaleString()}</td>
                    <td style={{ padding: "6px 8px", color: it.totalArrearsKes > 0 ? "#b91c1c" : "inherit" }}>KES {it.totalArrearsKes.toLocaleString()}</td>
                    <td style={{ padding: "6px 8px" }}>{it.paymentInstruction}</td>
                    <td style={{ padding: "6px 8px" }}>
                      <a href={it.whatsAppLink} target="_blank" rel="noopener noreferrer" style={{ color: "#1F7A4D", fontWeight: 700, textDecoration: "none", display: "inline-flex", alignItems: "center", gap: 3 }}>
                        Open <ExternalLink size={11} />
                      </a>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* Bulk Notice Composer */}
      <div style={{ borderTop: "1px solid var(--ml-border)", paddingTop: 12, display: "flex", gap: 10, alignItems: "center", flexWrap: "wrap" }}>
        <MessageSquare size={16} color="#F2A93B" />
        <input
          value={bulkMessage}
          onChange={(e) => setBulkMessage(e.target.value)}
          placeholder="Bulk tenant SMS notice (automatically appends Moving out? Reply EXIT.)..."
          style={{ flex: 1, minWidth: 240, padding: "8px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 13 }}
        />
        <button type="button" disabled={busy} onClick={sendBulkNotice} style={{ padding: "8px 14px", borderRadius: 8, border: "none", background: "#0B2545", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer" }}>
          Send Bulk Notice (+ EXIT opt)
        </button>
      </div>

      {dispatchResult && dispatchResult.channel === "WhatsApp" && dispatchResult.items.length > 0 && (
        <div style={{ fontSize: 12, display: "flex", flexWrap: "wrap", gap: 8 }}>
          {dispatchResult.items.map((x) => (
            <a key={x.unitNumber} href={x.whatsAppUrl} target="_blank" rel="noopener noreferrer" style={{ padding: "5px 10px", borderRadius: 8, background: "rgba(31,122,77,0.1)", color: "#1F7A4D", fontWeight: 700, textDecoration: "none" }}>
              WhatsApp {x.unitNumber} ({x.tenantName})
            </a>
          ))}
        </div>
      )}
    </div>
  );
}
