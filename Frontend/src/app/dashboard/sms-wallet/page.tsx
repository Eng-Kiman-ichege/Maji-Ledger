"use client";

import { useCallback, useEffect, useState } from "react";
import { Wallet, AlertTriangle, RefreshCw, Calculator, Smartphone, ArrowDownLeft, ArrowUpRight } from "lucide-react";
import { api } from "@/lib/api/client";
import PhoneCountryInput from "@/components/ui/PhoneCountryInput";
import { buildFullPhoneNumber } from "@/lib/geo/countries";
import SenderIdSection from "@/components/communication/SenderIdSection";

interface WalletTx {
  id: string;
  type: "TopUp" | "MessageDebit" | "Refund" | "Bonus";
  amountKes?: number | null;
  balanceAfterKes?: number | null;
  messageCount: number;
  reference: string;
  description: string;
  category: string;
  status: string;
  performedBy: string;
  occurredAtUtc: string;
}

interface SmsWalletOverview {
  walletId: string;
  accountId: string;
  accountName: string;
  canSeeCosts: boolean;
  canTopUp: boolean;
  balanceKes?: number | null;
  unitCostKes?: number | null;
  lowBalanceThresholdKes?: number | null;
  messagesRemaining: number;
  isLowBalance: boolean;
  totalTopUpsKes?: number | null;
  totalMessagesSent: number;
  lastTopUpAtUtc?: string;
  transactions: WalletTx[];
}

interface CostPreview {
  recipientCount: number;
  messagesRemaining: number;
  sufficientBalance: boolean;
  shortfallMessages: number;
  canSeeCosts: boolean;
  unitCostKes?: number | null;
  estimatedCostKes?: number | null;
  statusMessage: string;
}

export default function SmsWalletPage() {
  const [data, setData] = useState<SmsWalletOverview | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [toast, setToast] = useState("");
  const [busy, setBusy] = useState(false);

  // STK Top-Up
  const [amountKes, setAmountKes] = useState("500");
  const [countryIso, setCountryIso] = useState("KE");
  const [phone, setPhone] = useState("");
  const [pendingCheckoutId, setPendingCheckoutId] = useState("");

  // Cost preview calculator
  const [previewCount, setPreviewCount] = useState("24");
  const [preview, setPreview] = useState<CostPreview | null>(null);

  const loadWallet = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const res = await api.get<SmsWalletOverview | null>("/api/v1/sms-wallet/overview");
      setData(res);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not load SMS wallet.");
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void loadWallet();
  }, [loadWallet]);

  const handlePreview = async () => {
    const count = Math.max(1, Number(previewCount) || 1);
    try {
      const res = await api.get<CostPreview>(`/api/v1/sms-wallet/preview?recipients=${count}`);
      setPreview(res);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Preview failed.");
    }
  };

  const handleTopUp = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError("");
    try {
      const res = await api.post<{ checkoutRequestId: string; customerMessage: string }>("/api/v1/sms-wallet/topup/stk-push", {
        amountKes: Number(amountKes),
        phoneNumber: buildFullPhoneNumber(countryIso, phone),
        accountId: data?.accountId,
      });
      setPendingCheckoutId(res.checkoutRequestId);
      setToast(res.customerMessage);
      await loadWallet();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not initiate M-Pesa STK prompt.");
    } finally {
      setBusy(false);
    }
  };

  const handleSyncStk = async () => {
    if (!pendingCheckoutId) return;
    setBusy(true);
    try {
      const updated = await api.post<SmsWalletOverview>(`/api/v1/sms-wallet/topup/${encodeURIComponent(pendingCheckoutId)}/sync`, {});
      setData(updated);
      setToast("Synced M-Pesa top-up status.");
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Sync failed.");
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
    minHeight: 40,
  };

  if (loading && !data) {
    return <div style={{ padding: 28, color: "var(--ml-text-secondary)" }}>Loading SMS wallet...</div>;
  }
  if (!data) {
    return <div style={{ padding: 28 }}>No active account found for SMS wallet.</div>;
  }

  return (
    <div style={{ padding: "24px 28px 60px", maxWidth: 1180, display: "flex", flexDirection: "column", gap: 20 }}>
      <div>
        <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 6 }}>
          <Wallet size={14} /> Pay-As-You-Go Messaging
        </div>
        <h1 className="ml-serif" style={{ fontSize: 28, fontWeight: 700, margin: "4px 0 0" }}>
          {data.accountName} SMS Wallet
        </h1>
      </div>

      {data.isLowBalance && (
        <div style={{ padding: "12px 16px", borderRadius: 12, background: "#FDF0DA", border: "1px solid #F2A93B", color: "#9A5A0B", fontSize: 13, fontWeight: 700, display: "flex", alignItems: "center", gap: 8 }}>
          <AlertTriangle size={18} />
          <span>
            Low SMS alert: {data.messagesRemaining} SMS remaining.
            {data.canTopUp ? " Top up via M-Pesa below so bills, reminders & receipts send cleanly." : " Ask your Owner or Property Manager to top up the SMS wallet."}
          </span>
        </div>
      )}

      {toast && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{toast}</div>}
      {error && <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{error}</div>}

      {/* Summary Cards */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(210px, 1fr))", gap: 14 }}>
        <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 18 }}>
          <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>SMS Remaining</div>
          <div className="ml-serif" style={{ fontSize: 32, fontWeight: 700, color: data.isLowBalance ? "#9A5A0B" : "#1F7A4D" }}>{data.messagesRemaining}</div>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>Available to dispatch</div>
        </div>

        {data.canSeeCosts && (
          <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 18 }}>
            <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>Wallet Balance</div>
            <div className="ml-serif" style={{ fontSize: 32, fontWeight: 700 }}>KES {(data.balanceKes ?? 0).toLocaleString()}</div>
            <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>KES {data.unitCostKes?.toFixed(2)} per SMS</div>
          </div>
        )}

        <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 18 }}>
          <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>Total Messages Sent</div>
          <div className="ml-serif" style={{ fontSize: 32, fontWeight: 700 }}>{data.totalMessagesSent.toLocaleString()}</div>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>Bills, notices &amp; receipts</div>
        </div>
      </div>

      {/* Top Up + Bulk Cost Preview */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 320px), 1fr))", gap: 20 }}>
        {data.canTopUp && (
          <form onSubmit={handleTopUp} style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 12 }}>
            <h2 className="ml-serif" style={{ margin: 0, fontSize: 19, display: "flex", alignItems: "center", gap: 7 }}>
              <Smartphone size={17} color="#F2A93B" /> Top Up via M-Pesa STK Push
            </h2>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Amount (KES)</label>
              <input type="number" min={10} required value={amountKes} onChange={(e) => setAmountKes(e.target.value)} style={inputStyle} />
            </div>
            <PhoneCountryInput id="sms-mpesa-phone" label="M-Pesa Phone Number" countryIso={countryIso} nationalNumber={phone} onCountryChange={setCountryIso} onNumberChange={setPhone} />
            <div style={{ display: "flex", gap: 10, flexWrap: "wrap" }}>
              <button type="submit" disabled={busy} style={{ padding: "10px 18px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
                Send M-Pesa Prompt
              </button>
              {pendingCheckoutId && (
                <button type="button" disabled={busy} onClick={handleSyncStk} style={{ padding: "10px 14px", borderRadius: 10, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
                  <RefreshCw size={13} /> Sync STK Payment
                </button>
              )}
            </div>
          </form>
        )}

        <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 12 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 19, display: "flex", alignItems: "center", gap: 7 }}>
            <Calculator size={17} color="#F2A93B" /> Bulk Send Cost Preview
          </h2>
          <div style={{ display: "flex", gap: 10, alignItems: "center" }}>
            <input type="number" min={1} value={previewCount} onChange={(e) => setPreviewCount(e.target.value)} placeholder="Number of SMS recipients" style={inputStyle} />
            <button type="button" onClick={handlePreview} style={{ padding: "10px 16px", borderRadius: 9, border: "none", background: "#0B2545", color: "#fff", fontSize: 13, fontWeight: 700, cursor: "pointer", whiteSpace: "nowrap" }}>
              Preview
            </button>
          </div>
          {preview && (
            <div style={{ padding: 12, borderRadius: 10, background: preview.sufficientBalance ? "rgba(31,122,77,0.1)" : "#FDF0DA", fontSize: 13 }}>
              <div style={{ fontWeight: 700, color: preview.sufficientBalance ? "#1F7A4D" : "#9A5A0B" }}>{preview.statusMessage}</div>
              {preview.canSeeCosts && preview.estimatedCostKes !== undefined && preview.estimatedCostKes !== null && (
                <div style={{ fontSize: 12, marginTop: 4 }}>
                  Estimated Cost: <strong>KES {preview.estimatedCostKes.toLocaleString()}</strong> (KES {preview.unitCostKes?.toFixed(2)} / SMS)
                </div>
              )}
            </div>
          )}
        </div>
      </div>

      {/* Usage & Top-Up Statement */}
      <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20 }}>
        <h3 className="ml-serif" style={{ margin: "0 0 12px", fontSize: 19 }}>SMS Usage &amp; Top-Up Statement</h3>
        <div style={{ overflowX: "auto" }}>
          <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
            <thead>
              <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                <th style={{ padding: "8px 10px" }}>Date</th>
                <th style={{ padding: "8px 10px" }}>Type</th>
                <th style={{ padding: "8px 10px" }}>Category</th>
                <th style={{ padding: "8px 10px" }}>SMS</th>
                {data.canSeeCosts && <th style={{ padding: "8px 10px" }}>Amount (KES)</th>}
                {data.canSeeCosts && <th style={{ padding: "8px 10px" }}>Balance After</th>}
                <th style={{ padding: "8px 10px" }}>Status</th>
                <th style={{ padding: "8px 10px" }}>Details</th>
              </tr>
            </thead>
            <tbody>
              {data.transactions.length === 0 ? (
                <tr><td colSpan={data.canSeeCosts ? 8 : 6} style={{ padding: 14, color: "var(--ml-text-secondary)" }}>No SMS wallet transactions yet.</td></tr>
              ) : (
                data.transactions.map((t) => (
                  <tr key={t.id} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                    <td style={{ padding: "8px 10px" }}>{new Date(t.occurredAtUtc).toLocaleString()}</td>
                    <td style={{ padding: "8px 10px", fontWeight: 700 }}>
                      {t.type === "TopUp" ? <ArrowDownLeft size={12} style={{ verticalAlign: "middle", color: "#1F7A4D" }} /> : <ArrowUpRight size={12} style={{ verticalAlign: "middle", color: "#9A5A0B" }} />} {t.type}
                    </td>
                    <td style={{ padding: "8px 10px" }}>{t.category}</td>
                    <td style={{ padding: "8px 10px" }}>{t.messageCount || "—"}</td>
                    {data.canSeeCosts && <td style={{ padding: "8px 10px", fontWeight: 700 }}>{t.amountKes?.toFixed(2)}</td>}
                    {data.canSeeCosts && <td style={{ padding: "8px 10px" }}>{t.balanceAfterKes?.toFixed(2)}</td>}
                    <td style={{ padding: "8px 10px" }}>{t.status}</td>
                    <td style={{ padding: "8px 10px" }}>{t.description}</td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Branded Alphanumeric Sender ID Registration & Status */}
      <SenderIdSection accountId={data.accountId} onSenderChanged={loadWallet} />
    </div>
  );
}
