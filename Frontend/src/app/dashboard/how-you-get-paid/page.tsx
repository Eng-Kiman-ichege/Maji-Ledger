"use client";

import { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import { Landmark, Lock, CheckCircle2, Clock, ShieldAlert } from "lucide-react";
import { api } from "@/lib/api/client";
import type { ManagerPayoutProfileDto } from "@/types/domain";

export default function HowYouGetPaidPage() {
  const [data, setData] = useState<ManagerPayoutProfileDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [toast, setToast] = useState("");
  const [error, setError] = useState("");
  const [tab, setTab] = useState<"account" | "schedule" | "history">("account");

  const [payoutMethod, setPayoutMethod] = useState<"Bank" | "PayBill" | "Mpesa">("Bank");
  const [bankName, setBankName] = useState("");
  const [accountNumber, setAccountNumber] = useState("");
  const [accountReference, setAccountReference] = useState("");
  const [beneficiaryName, setBeneficiaryName] = useState("");
  const [payoutSchedule, setPayoutSchedule] = useState<"Weekly" | "BiWeekly" | "Monthly">("Monthly");
  const [payoutDay, setPayoutDay] = useState("5");

  useEffect(() => {
    const syncTab = () => {
      if (typeof window === "undefined") return;
      const t = new URLSearchParams(window.location.search).get("tab");
      if (t === "schedule" || t === "history" || t === "account") setTab(t);
    };
    syncTab();
    window.addEventListener("popstate", syncTab);
    return () => window.removeEventListener("popstate", syncTab);
  }, []);

  const loadProfile = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const res = await api.get<ManagerPayoutProfileDto>("/api/v1/finance/payouts/how-you-get-paid");
      setData(res);
      setPayoutMethod((res.payoutMethod as "Bank" | "PayBill" | "Mpesa") || "Bank");
      setBankName(res.bankName || "");
      setAccountNumber(res.accountNumber || "");
      setAccountReference(res.accountReference || "");
      setBeneficiaryName(res.beneficiaryName || "");
      setPayoutSchedule(res.payoutSchedule || "Monthly");
      setPayoutDay(String(res.payoutDayOfMonth || 5));
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not load payout settings.");
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void loadProfile();
  }, [loadProfile]);

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError("");
    setToast("");
    try {
      const updated = await api.put<ManagerPayoutProfileDto>("/api/v1/finance/payouts/how-you-get-paid", {
        payoutMethod,
        bankName: payoutMethod === "Bank" ? bankName.trim() || null : null,
        accountNumber: accountNumber.trim(),
        accountReference: accountReference.trim() || null,
        beneficiaryName: beneficiaryName.trim() || null,
        payoutSchedule,
        payoutDayOfMonth: Number(payoutDay) || 5,
      });
      setData(updated);
      setToast("Manager payout account and schedule saved.");
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to save payout details.");
    } finally {
      setBusy(false);
    }
  };

  const inputStyle: React.CSSProperties = {
    width: "100%",
    padding: "10px 12px",
    borderRadius: 9,
    border: "1px solid var(--ml-input-border)",
    fontSize: 13,
    background: "var(--ml-input-bg)",
    color: "var(--ml-text-primary)",
    boxSizing: "border-box",
  };

  if (loading && !data) {
    return <div style={{ padding: 28, color: "var(--ml-text-secondary)" }}>Loading manager payout profile…</div>;
  }

  if (data && !data.hasFullControlContract) {
    return (
      <div style={{ padding: "32px 28px", maxWidth: 820 }}>
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 28, display: "flex", flexDirection: "column", gap: 12 }}>
          <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 6 }}>
            <ShieldAlert size={14} /> Collection Only Contracts
          </div>
          <h1 className="ml-serif" style={{ margin: 0, fontSize: 26 }}>How You Get Paid is Hidden</h1>
          <p style={{ margin: 0, fontSize: 14, color: "var(--ml-text-secondary)", lineHeight: 1.6 }}>
            All {data.collectionOnlyPropertyCount} of your properties are currently on <strong>Collection Only</strong> contracts, meaning rent is paid straight to the owner. Switch a property to <strong>Full Control</strong> in Owners to unlock manager payout destinations and payout history.
          </p>
          <div>
            <Link href="/dashboard/owners" style={{ display: "inline-block", padding: "10px 16px", borderRadius: 10, background: "#0B2545", color: "#fff", textDecoration: "none", fontSize: 13, fontWeight: 700 }}>
              Manage Contracts in Owners →
            </Link>
          </div>
        </div>
      </div>
    );
  }

  return (
    <div style={{ padding: "24px 28px 60px", maxWidth: 1160, display: "flex", flexDirection: "column", gap: 20 }}>
      <div>
        <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 6 }}>
          <Landmark size={14} /> Full Control · Manager Settlement
        </div>
        <h1 className="ml-serif" style={{ margin: "4px 0 0", fontSize: 28, fontWeight: 700 }}>How You Get Paid</h1>
        <p style={{ margin: "4px 0 0", fontSize: 13, color: "var(--ml-text-secondary)" }}>
          Configure your agency or manager bank account or PayBill, settlement schedule, and inspect payout history for SpaceKC Option 2 collections.
        </p>
      </div>

      {data?.isPayoutHeld && data.payoutHoldUntilUtc && (
        <div style={{ padding: "12px 16px", borderRadius: 12, background: "#FDF0DA", border: "1px solid #F2A93B", color: "#9A5A0B", fontSize: 13, fontWeight: 700, display: "flex", alignItems: "center", gap: 8 }}>
          <Lock size={16} />
          48-Hour Security Hold: Payout destination was updated recently. Automatic transfers resume after {new Date(data.payoutHoldUntilUtc).toLocaleString()}.
        </div>
      )}

      {toast && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{toast}</div>}
      {error && <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{error}</div>}

      <div style={{ display: "flex", gap: 8, flexWrap: "wrap" }}>
        {[
          { key: "account", label: "Bank Account or PayBill" },
          { key: "schedule", label: "Payout Schedule" },
          { key: "history", label: `Payout History (${data?.payoutHistory.length ?? 0})` },
        ].map((t) => (
          <button
            key={t.key}
            type="button"
            onClick={() => setTab(t.key as typeof tab)}
            style={{
              padding: "8px 14px",
              borderRadius: 9,
              border: tab === t.key ? "1px solid #F2A93B" : "1px solid var(--ml-border)",
              background: tab === t.key ? "#FDF0DA" : "var(--ml-surface-card)",
              color: tab === t.key ? "#0B2545" : "var(--ml-text-secondary)",
              fontWeight: tab === t.key ? 700 : 600,
              fontSize: 13,
              cursor: "pointer",
            }}
          >
            {t.label}
          </button>
        ))}
      </div>

      {(tab === "account" || tab === "schedule") && (
        <form onSubmit={handleSave} style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 22, display: "flex", flexDirection: "column", gap: 14, maxWidth: 680 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>
            {tab === "account" ? "Manager Bank Account or PayBill" : "Payout Cadence & Schedule"}
          </h2>

          <div style={{ display: "grid", gridTemplateColumns: "repeat(3, 1fr)", gap: 10 }}>
            {[
              { value: "Bank", label: "Bank Account (EFT)" },
              { value: "PayBill", label: "M-Pesa PayBill" },
              { value: "Mpesa", label: "M-Pesa Phone / Till" },
            ].map((m) => (
              <button
                key={m.value}
                type="button"
                onClick={() => setPayoutMethod(m.value as typeof payoutMethod)}
                style={{
                  padding: "10px 12px",
                  borderRadius: 10,
                  cursor: "pointer",
                  border: payoutMethod === m.value ? "2px solid #F2A93B" : "1px solid var(--ml-border)",
                  background: payoutMethod === m.value ? "#FDF0DA" : "var(--ml-surface-soft)",
                  color: "#0B2545",
                  fontWeight: 700,
                  fontSize: 12,
                }}
              >
                {m.label}
              </button>
            ))}
          </div>

          {payoutMethod === "Bank" && (
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Bank Name *</label>
              <input required type="text" value={bankName} onChange={(e) => setBankName(e.target.value)} placeholder="e.g. KCB Bank / Equity Bank / Co-operative Bank" style={inputStyle} />
            </div>
          )}

          <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 12 }}>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>
                {payoutMethod === "Bank" ? "Account Number *" : payoutMethod === "PayBill" ? "PayBill Business Number *" : "M-Pesa Phone / Till *"}
              </label>
              <input required type="text" value={accountNumber} onChange={(e) => setAccountNumber(e.target.value)} placeholder={payoutMethod === "PayBill" ? "e.g. 522522" : "Account number"} style={inputStyle} />
            </div>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>
                {payoutMethod === "PayBill" ? "PayBill Account Number / Ref" : "Branch / Reference (Optional)"}
              </label>
              <input type="text" value={accountReference} onChange={(e) => setAccountReference(e.target.value)} placeholder="Optional reference" style={inputStyle} />
            </div>
          </div>

          <div>
            <label style={{ fontSize: 12, fontWeight: 600 }}>Account / Business Beneficiary Name</label>
            <input type="text" value={beneficiaryName} onChange={(e) => setBeneficiaryName(e.target.value)} placeholder="e.g. Sunrise Property Agents Ltd" style={inputStyle} />
          </div>

          <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 12, borderTop: "1px solid var(--ml-border)", paddingTop: 12 }}>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Payout Schedule</label>
              <select value={payoutSchedule} onChange={(e) => setPayoutSchedule(e.target.value as typeof payoutSchedule)} style={inputStyle}>
                <option value="Weekly">Weekly</option>
                <option value="BiWeekly">Bi-Weekly</option>
                <option value="Monthly">Monthly</option>
              </select>
            </div>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Settlement Day (1-28)</label>
              <input type="number" min={1} max={28} value={payoutDay} onChange={(e) => setPayoutDay(e.target.value)} style={inputStyle} />
            </div>
          </div>

          <div>
            <button type="submit" disabled={busy} style={{ padding: "10px 20px", borderRadius: 10, border: "none", background: "#0B2545", color: "#fff", fontSize: 13, fontWeight: 700, cursor: "pointer" }}>
              {busy ? "Saving…" : "Save Payout Details"}
            </button>
          </div>
        </form>
      )}

      {/* Payout History */}
      <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20 }}>
        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 12 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Payout History</h2>
          <Link href="/dashboard/money?tab=payouts" style={{ fontSize: 12, fontWeight: 700, color: "#9A5A0B", textDecoration: "none" }}>
            Open Option 2 Payouts Console →
          </Link>
        </div>
        <div style={{ overflowX: "auto" }}>
          <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
            <thead>
              <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                <th style={{ padding: 8 }}>Date</th>
                <th style={{ padding: 8 }}>Recipient / Channel</th>
                <th style={{ padding: 8 }}>Description</th>
                <th style={{ padding: 8 }}>Gross</th>
                <th style={{ padding: 8 }}>Fees</th>
                <th style={{ padding: 8 }}>Net Paid</th>
                <th style={{ padding: 8 }}>Status / Ref</th>
              </tr>
            </thead>
            <tbody>
              {!data || data.payoutHistory.length === 0 ? (
                <tr><td colSpan={7} style={{ padding: 14, color: "var(--ml-text-secondary)" }}>No payout transfers recorded yet.</td></tr>
              ) : (
                data.payoutHistory.map((item) => (
                  <tr key={item.id} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                    <td style={{ padding: 8 }}>{item.processedAtUtc ? new Date(item.processedAtUtc).toLocaleDateString() : "—"}</td>
                    <td style={{ padding: 8 }}><strong>{item.recipientName}</strong> · {item.destinationType} ({item.destinationAccount})</td>
                    <td style={{ padding: 8 }}>{item.description}</td>
                    <td style={{ padding: 8 }}>KES {item.grossAmountKes.toLocaleString()}</td>
                    <td style={{ padding: 8 }}>KES {item.feesAndDeductionsKes.toLocaleString()}</td>
                    <td style={{ padding: 8, fontWeight: 800, color: "#1F7A4D" }}>KES {item.netPayoutKes.toLocaleString()}</td>
                    <td style={{ padding: 8 }}>
                      {item.status === "Paid" ? (
                        <span style={{ color: "#1F7A4D", fontWeight: 700 }}><CheckCircle2 size={12} style={{ verticalAlign: "middle" }} /> {item.providerRef || "Paid"}</span>
                      ) : (
                        <span style={{ color: "#9A5A0B", fontWeight: 700 }}><Clock size={12} style={{ verticalAlign: "middle" }} /> {item.status} {item.holdOrFailureReason ? `(${item.holdOrFailureReason})` : ""}</span>
                      )}
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
