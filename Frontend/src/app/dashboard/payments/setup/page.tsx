"use client";

import { useCallback, useEffect, useState } from "react";
import * as XLSX from "xlsx";
import {
  Building2,
  CheckCircle2,
  Clock,
  CreditCard,
  Droplets,
  Lock,
  Percent,
  Upload,
} from "lucide-react";
import { api } from "@/lib/api/client";
import { useAuth } from "@/contexts/AuthContext";

interface PaymentSettingDto {
  id: string;
  propertyId: string;
  propertyName: string;
  rentCollectionOption: "Option1OwnPaybillOrTill" | "Option2SpaceKcPaybill";
  isConfigured: boolean;
  ownShortCode?: string;
  ownShortCodeIsTill: boolean;
  ownAccountReferencePrefix?: string;
  spaceKcPaybillNumber: string;
  useUnitLabelAsDefaultAccountNumber: boolean;
  payoutSchedule: "Weekly" | "BiWeekly" | "Monthly";
  payoutDayOfMonth: number;
  payoutDestinationType: string;
  payoutDestinationAccount?: string;
  payoutDestinationName?: string;
  isPayoutHeld: boolean;
  payoutHoldUntilUtc?: string;
  waterCommissionModel: "Percentage" | "FixedFee";
  waterCommissionRateValue: number;
  meterAgreementReference?: string;
  sampleUnitPaymentInstruction: string;
}

interface CommissionEntry {
  id: string;
  propertyName: string;
  unitNumber: string;
  providerRef: string;
  grossAmountKes: number;
  commissionModel: string;
  commissionRateValue: number;
  spaceKcCommissionKes: number;
  landlordNetShareKes: number;
  settlementStatus: string;
  occurredAtUtc: string;
}

interface StatementItem {
  id: string;
  providerReceipt: string;
  paidAtUtc: string;
  amountKes: number;
  accountReference?: string;
  payerPhone?: string;
  payerName?: string;
  matchStatus: string;
  matchedUnitLabel?: string;
}

interface OverviewResponse {
  setting: PaymentSettingDto;
  portfolioProperties: { id: string; name: string }[];
  waterCommissions: {
    totalGrossWaterKes: number;
    totalSpaceKcCommissionKes: number;
    totalLandlordNetShareKes: number;
    transactionCount: number;
    entries: CommissionEntry[];
  };
  statementImports: StatementItem[];
}

export default function PropertyPaymentSetupPage() {
  const { isAdmin, user } = useAuth();
  const canEditCommission = isAdmin || user?.role === "FinanceOfficer" || user?.role === "SalesLead";

  const [selectedPropId, setSelectedPropId] = useState("");
  const [data, setData] = useState<OverviewResponse | null>(null);
  const [units, setUnits] = useState<{ id: string; unitNumber: string }[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [toast, setToast] = useState("");
  const [busy, setBusy] = useState(false);

  // Payment setup form
  const [option, setOption] = useState<"Option1OwnPaybillOrTill" | "Option2SpaceKcPaybill">("Option2SpaceKcPaybill");
  const [ownShortCode, setOwnShortCode] = useState("");
  const [ownIsTill, setOwnIsTill] = useState(false);
  const [ownPrefix, setOwnPrefix] = useState("");
  const [useUnitLabel, setUseUnitLabel] = useState(true);
  const [payoutSchedule, setPayoutSchedule] = useState<"Weekly" | "BiWeekly" | "Monthly">("Monthly");
  const [payoutDay, setPayoutDay] = useState("5");
  const [destType, setDestType] = useState("Mpesa");
  const [destAccount, setDestAccount] = useState("");
  const [destName, setDestName] = useState("");

  // Commission agreement form
  const [commModel, setCommModel] = useState<"Percentage" | "FixedFee">("Percentage");
  const [commRate, setCommRate] = useState("10");
  const [agreementRef, setAgreementRef] = useState("");

  // Quick manual notification matcher / CSV upload
  const [manualMatchUnitByItem, setManualMatchUnitByItem] = useState<Record<string, string>>({});

  const loadOverview = useCallback(async (propOverride?: string) => {
    setLoading(true);
    setError("");
    try {
      const pid = propOverride ?? selectedPropId;
      const res = await api.get<OverviewResponse | null>(
        pid ? `/api/v1/property-payments/overview?propertyId=${encodeURIComponent(pid)}` : "/api/v1/property-payments/overview"
      );
      setData(res);
      if (res) {
        const s = res.setting;
        setSelectedPropId(s.propertyId);
        setOption(s.rentCollectionOption);
        setOwnShortCode(s.ownShortCode || "");
        setOwnIsTill(s.ownShortCodeIsTill);
        setOwnPrefix(s.ownAccountReferencePrefix || "");
        setUseUnitLabel(s.useUnitLabelAsDefaultAccountNumber);
        setPayoutSchedule(s.payoutSchedule);
        setPayoutDay(String(s.payoutDayOfMonth));
        setDestType(s.payoutDestinationType || "Mpesa");
        setDestAccount(s.payoutDestinationAccount || "");
        setDestName(s.payoutDestinationName || "");
        setCommModel(s.waterCommissionModel);
        setCommRate(String(s.waterCommissionRateValue));
        setAgreementRef(s.meterAgreementReference || "");

        const checklist = await api.get<{ units: { id: string; unitNumber: string; isArchived: boolean }[] } | null>(
          `/api/v1/setup/checklist?propertyId=${encodeURIComponent(s.propertyId)}`
        ).catch(() => null);
        if (checklist?.units) {
          setUnits(checklist.units.filter((u) => !u.isArchived));
        }
      }
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not load property payment setup.");
    } finally {
      setLoading(false);
    }
  }, [selectedPropId]);

  useEffect(() => {
    void loadOverview();
  }, [loadOverview]);

  const notify = (msg: string) => {
    setToast(msg);
    setTimeout(() => setToast(""), 5000);
  };

  const handleSaveSetup = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!data) return;
    setBusy(true);
    setError("");
    try {
      await api.put(`/api/v1/property-payments/properties/${data.setting.propertyId}/setup`, {
        rentCollectionOption: option,
        ownShortCode: ownShortCode.trim() || null,
        ownShortCodeIsTill: ownIsTill,
        ownAccountReferencePrefix: ownPrefix.trim() || null,
        useUnitLabelAsDefaultAccountNumber: useUnitLabel,
        payoutSchedule,
        payoutDayOfMonth: Number(payoutDay) || 5,
        payoutDestinationType: destType,
        payoutDestinationAccount: destAccount.trim() || null,
        payoutDestinationName: destName.trim() || null,
      });
      notify("Property payment setup saved.");
      await loadOverview(data.setting.propertyId);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to save payment setup.");
    } finally {
      setBusy(false);
    }
  };

  const handleSaveCommission = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!data) return;
    setBusy(true);
    setError("");
    try {
      await api.put(`/api/v1/property-payments/properties/${data.setting.propertyId}/water-commission`, {
        model: commModel,
        rateValue: Number(commRate) || 0,
        meterAgreementReference: agreementRef.trim() || null,
      });
      notify("Water commission agreement saved.");
      await loadOverview(data.setting.propertyId);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not save commission agreement.");
    } finally {
      setBusy(false);
    }
  };

  const handleStatementUpload = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file || !data) return;
    setBusy(true);
    setError("");
    try {
      const buf = await file.arrayBuffer();
      const wb = XLSX.read(buf, { type: "array" });
      const ws = wb.Sheets[wb.SheetNames[0]];
      const rawRows = XLSX.utils.sheet_to_json<Record<string, unknown>>(ws, { defval: "" });

      const rows = rawRows.map((r) => {
        const receipt = String(r["Receipt No."] || r["Receipt"] || r["ProviderReceipt"] || r["TransID"] || "").trim();
        const paidIn = Number(r["Paid In"] || r["Amount"] || r["AmountKes"] || 0);
        const ref = String(r["A/C No."] || r["BillRefNumber"] || r["AccountReference"] || r["Details"] || "").trim();
        const phone = String(r["MSISDN"] || r["Phone"] || r["PayerPhone"] || "").trim();
        const name = String(r["Other Party Info"] || r["PayerName"] || r["Name"] || "").trim();
        const dtRaw = String(r["Completion Time"] || r["Date"] || r["PaidAtUtc"] || "").trim();
        const dt = dtRaw && !Number.isNaN(Date.parse(dtRaw)) ? new Date(dtRaw).toISOString() : new Date().toISOString();
        return {
          providerReceipt: receipt,
          paidAtUtc: dt,
          amountKes: Number.isFinite(paidIn) ? paidIn : 0,
          accountReference: ref || null,
          payerPhone: phone || null,
          payerName: name || null,
        };
      }).filter((x) => x.providerReceipt && x.amountKes > 0);

      if (rows.length === 0) {
        setError("No valid M-Pesa rows detected (need Receipt + Amount > 0).");
        return;
      }

      await api.post(`/api/v1/property-payments/properties/${data.setting.propertyId}/statement-upload`, { rows });
      notify(`Uploaded & processed ${rows.length} M-Pesa statement rows.`);
      await loadOverview(data.setting.propertyId);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "M-Pesa statement upload failed.");
    } finally {
      setBusy(false);
    }
  };

  const handleManualMatch = async (itemId: string) => {
    const unitId = manualMatchUnitByItem[itemId];
    if (!unitId) return;
    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/property-payments/statement-items/${itemId}/match`, { apartmentId: unitId });
      notify("M-Pesa payment matched & SMS receipt dispatched.");
      if (data) await loadOverview(data.setting.propertyId);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Manual unit match failed.");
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
    return <div style={{ padding: 28, color: "var(--ml-text-secondary)" }}>Loading payment &amp; commission settings...</div>;
  }
  if (!data) {
    return <div style={{ padding: 28 }}>No accessible property found.</div>;
  }

  const s = data.setting;
  const wc = data.waterCommissions;

  return (
    <div style={{ padding: "24px 28px 60px", maxWidth: 1260, display: "flex", flexDirection: "column", gap: 20 }}>
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 12 }}>
        <div>
          <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 6 }}>
            <CreditCard size={14} /> Collection Setup · SpaceKC Water Routing &amp; Commissions
          </div>
          <h1 className="ml-serif" style={{ fontSize: 28, fontWeight: 700, margin: "4px 0 0" }}>
            {s.propertyName} — Payment Options &amp; Water Splits
          </h1>
        </div>

        {data.portfolioProperties.length > 1 && (
          <select value={s.propertyId} onChange={(e) => { setSelectedPropId(e.target.value); void loadOverview(e.target.value); }} style={{ ...inputStyle, width: "auto" }}>
            {data.portfolioProperties.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}
          </select>
        )}
      </div>

      {s.isPayoutHeld && s.payoutHoldUntilUtc && (
        <div style={{ padding: "12px 16px", borderRadius: 12, background: "#FDF0DA", border: "1px solid #F2A93B", color: "#9A5A0B", fontSize: 13, fontWeight: 700, display: "flex", alignItems: "center", gap: 8 }}>
          <Lock size={17} />
          <span>48-Hour Security Hold Active: Payout account was recently changed. Scheduled payouts resume after {new Date(s.payoutHoldUntilUtc).toLocaleString()}.</span>
        </div>
      )}

      {toast && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{toast}</div>}
      {error && <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{error}</div>}

      {/* Top Setup Cards */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))", gap: 20 }}>
        {/* Rent Collection Setup (Option 1 vs Option 2) */}
        <form onSubmit={handleSaveSetup} style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 12 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 20, display: "flex", alignItems: "center", gap: 7 }}>
            <Building2 size={17} color="#F2A93B" /> Rent Collection Option
          </h2>

          <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
            <button
              type="button"
              onClick={() => setOption("Option2SpaceKcPaybill")}
              style={{
                padding: 12,
                borderRadius: 12,
                textAlign: "left",
                cursor: "pointer",
                border: option === "Option2SpaceKcPaybill" ? "2px solid #F2A93B" : "1px solid var(--ml-border)",
                background: option === "Option2SpaceKcPaybill" ? "#FDF0DA" : "var(--ml-surface-soft)",
              }}
            >
              <div style={{ fontSize: 12, fontWeight: 800, color: "#0B2545" }}>Option 2: SpaceKC PayBill</div>
              <div style={{ fontSize: 11, color: "#3D5573", marginTop: 2 }}>Auto-matched by unit label · Scheduled payouts</div>
            </button>
            <button
              type="button"
              onClick={() => setOption("Option1OwnPaybillOrTill")}
              style={{
                padding: 12,
                borderRadius: 12,
                textAlign: "left",
                cursor: "pointer",
                border: option === "Option1OwnPaybillOrTill" ? "2px solid #F2A93B" : "1px solid var(--ml-border)",
                background: option === "Option1OwnPaybillOrTill" ? "#FDF0DA" : "var(--ml-surface-soft)",
              }}
            >
              <div style={{ fontSize: 12, fontWeight: 800, color: "#0B2545" }}>Option 1: Own PayBill / Till</div>
              <div style={{ fontSize: 11, color: "#3D5573", marginTop: 2 }}>Money lands directly · Statement upload matching</div>
            </button>
          </div>

          {option === "Option1OwnPaybillOrTill" ? (
            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
              <div>
                <label style={{ fontSize: 11, fontWeight: 600 }}>Your PayBill / Till Number *</label>
                <input type="text" required value={ownShortCode} onChange={(e) => setOwnShortCode(e.target.value)} placeholder="e.g. 522522" style={inputStyle} />
              </div>
              <div>
                <label style={{ fontSize: 11, fontWeight: 600 }}>Account Prefix (Optional)</label>
                <input type="text" value={ownPrefix} onChange={(e) => setOwnPrefix(e.target.value)} placeholder="e.g. SUN" style={inputStyle} />
              </div>
              <label style={{ gridColumn: "span 2", display: "flex", alignItems: "center", gap: 7, fontSize: 12, cursor: "pointer" }}>
                <input type="checkbox" checked={ownIsTill} onChange={(e) => setOwnIsTill(e.target.checked)} />
                This is a Buy Goods Till (no separate account number prompt)
              </label>
            </div>
          ) : (
            <div style={{ padding: 12, borderRadius: 10, background: "var(--ml-surface-soft)", fontSize: 12 }}>
              <div><strong>SpaceKC PayBill:</strong> {s.spaceKcPaybillNumber}</div>
              <label style={{ display: "flex", alignItems: "center", gap: 7, marginTop: 6, cursor: "pointer" }}>
                <input type="checkbox" checked={useUnitLabel} onChange={(e) => setUseUnitLabel(e.target.checked)} />
                Use unit label as default account number (e.g. <code>A101</code>)
              </label>
            </div>
          )}

          <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
            <div>
              <label style={{ fontSize: 11, fontWeight: 600 }}>Payout Schedule</label>
              <select value={payoutSchedule} onChange={(e) => setPayoutSchedule(e.target.value as typeof payoutSchedule)} style={inputStyle}>
                <option value="Weekly">Weekly</option>
                <option value="BiWeekly">Bi-Weekly</option>
                <option value="Monthly">Monthly</option>
              </select>
            </div>
            <div>
              <label style={{ fontSize: 11, fontWeight: 600 }}>Payout Day (1-28)</label>
              <input type="number" min={1} max={28} value={payoutDay} onChange={(e) => setPayoutDay(e.target.value)} style={inputStyle} />
            </div>
            <div>
              <label style={{ fontSize: 11, fontWeight: 600 }}>Payout Channel</label>
              <select value={destType} onChange={(e) => setDestType(e.target.value)} style={inputStyle}>
                <option value="Mpesa">M-Pesa Mobile / Till</option>
                <option value="Bank">Bank EFT</option>
              </select>
            </div>
            <div>
              <label style={{ fontSize: 11, fontWeight: 600 }}>Payout Destination Account/Phone</label>
              <input type="text" value={destAccount} onChange={(e) => setDestAccount(e.target.value)} placeholder="+2547... or Bank A/C" style={inputStyle} />
            </div>
          </div>
          <input type="text" value={destName} onChange={(e) => setDestName(e.target.value)} placeholder="Account / Beneficiary Name" style={inputStyle} />

          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", background: "var(--ml-surface-soft)", padding: "8px 11px", borderRadius: 8 }}>
            <strong>Preview on invoices:</strong> {s.sampleUnitPaymentInstruction}
          </div>

          <button type="submit" disabled={busy} style={{ padding: "10px 18px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
            Save Payment Setup
          </button>
        </form>

        {/* Water Routing (SpaceKC PayBill Always) & Commission Engine */}
        <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 14 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 20, display: "flex", alignItems: "center", gap: 7 }}>
            <Droplets size={17} color="#F2A93B" /> Water Top-Ups &amp; Commission Engine
          </h2>
          <div style={{ padding: 12, borderRadius: 10, background: "rgba(11,37,69,0.06)", fontSize: 12, lineHeight: 1.5 }}>
            All prepaid water top-ups route exclusively through <strong>SpaceKC PayBill ({s.spaceKcPaybillNumber})</strong> and match by unit or meter number with automatic tenant receipts and commission splitting before payout.
          </div>

          <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr 1fr", gap: 10 }}>
            <div style={{ padding: 12, borderRadius: 10, background: "var(--ml-surface-soft)" }}>
              <div style={{ fontSize: 10, fontWeight: 700, color: "var(--ml-text-secondary)" }}>GROSS WATER</div>
              <div className="ml-serif" style={{ fontSize: 20, fontWeight: 700 }}>KES {wc.totalGrossWaterKes.toLocaleString()}</div>
            </div>
            <div style={{ padding: 12, borderRadius: 10, background: "#FDF0DA" }}>
              <div style={{ fontSize: 10, fontWeight: 700, color: "#9A5A0B" }}>SPACEKC CUT</div>
              <div className="ml-serif" style={{ fontSize: 20, fontWeight: 700, color: "#9A5A0B" }}>KES {wc.totalSpaceKcCommissionKes.toLocaleString()}</div>
            </div>
            <div style={{ padding: 12, borderRadius: 10, background: "rgba(31,122,77,0.12)" }}>
              <div style={{ fontSize: 10, fontWeight: 700, color: "#1F7A4D" }}>LANDLORD SHARE</div>
              <div className="ml-serif" style={{ fontSize: 20, fontWeight: 700, color: "#1F7A4D" }}>KES {wc.totalLandlordNetShareKes.toLocaleString()}</div>
            </div>
          </div>

          <form onSubmit={handleSaveCommission} style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10, borderTop: "1px solid var(--ml-border)", paddingTop: 12 }}>
            <div>
              <label style={{ fontSize: 11, fontWeight: 600 }}>Commission Model</label>
              <select disabled={!canEditCommission} value={commModel} onChange={(e) => setCommModel(e.target.value as typeof commModel)} style={inputStyle}>
                <option value="Percentage">Percentage (%)</option>
                <option value="FixedFee">Fixed Fee per Top-Up (KES)</option>
              </select>
            </div>
            <div>
              <label style={{ fontSize: 11, fontWeight: 600 }}>Rate ({commModel === "Percentage" ? "%" : "KES"})</label>
              <input type="number" step="0.5" min={0} disabled={!canEditCommission} value={commRate} onChange={(e) => setCommRate(e.target.value)} style={inputStyle} />
            </div>
            <div style={{ gridColumn: "span 2" }}>
              <label style={{ fontSize: 11, fontWeight: 600 }}>Meter Agreement Reference</label>
              <input type="text" disabled={!canEditCommission} value={agreementRef} onChange={(e) => setAgreementRef(e.target.value)} placeholder="AGR-2026-001" style={inputStyle} />
            </div>
            {canEditCommission && (
              <button type="submit" disabled={busy} style={{ gridColumn: "span 2", padding: "9px 16px", borderRadius: 9, border: "none", background: "#0B2545", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", justifyContent: "center", gap: 6 }}>
                <Percent size={14} /> Update Meter Agreement Commission Rate
              </button>
            )}
          </form>
        </div>
      </div>

      {/* Option 1 M-Pesa Statement Upload & Manual Matching Queue */}
      <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 14 }}>
        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10 }}>
          <div>
            <h3 className="ml-serif" style={{ margin: 0, fontSize: 19 }}>Option 1 M-Pesa Statement Upload &amp; Unit Matching</h3>
            <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>Upload Safaricom PayBill/Till .csv or .xlsx statement exports to auto-match receipts by unit label or tenant phone.</div>
          </div>
          <label style={{ padding: "9px 16px", borderRadius: 9, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 12, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 6 }}>
            <Upload size={14} /> Upload M-Pesa Statement (.csv / .xlsx)
            <input type="file" accept=".csv,.xlsx,.xls" onChange={handleStatementUpload} style={{ display: "none" }} />
          </label>
        </div>

        <div style={{ overflowX: "auto" }}>
          <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
            <thead>
              <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                <th style={{ padding: "8px 10px" }}>Receipt</th>
                <th style={{ padding: "8px 10px" }}>Date</th>
                <th style={{ padding: "8px 10px" }}>Amount</th>
                <th style={{ padding: "8px 10px" }}>Account Ref / Payer</th>
                <th style={{ padding: "8px 10px" }}>Match Status</th>
                <th style={{ padding: "8px 10px" }}>Action</th>
              </tr>
            </thead>
            <tbody>
              {data.statementImports.length === 0 ? (
                <tr><td colSpan={6} style={{ padding: 14, color: "var(--ml-text-secondary)" }}>No statement rows uploaded for this property yet.</td></tr>
              ) : (
                data.statementImports.map((item) => (
                  <tr key={item.id} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                    <td style={{ padding: "8px 10px", fontWeight: 700 }}>{item.providerReceipt}</td>
                    <td style={{ padding: "8px 10px" }}>{new Date(item.paidAtUtc).toLocaleDateString()}</td>
                    <td style={{ padding: "8px 10px", fontWeight: 700 }}>KES {item.amountKes.toLocaleString()}</td>
                    <td style={{ padding: "8px 10px" }}>{item.accountReference || "—"} · {item.payerPhone || item.payerName || "—"}</td>
                    <td style={{ padding: "8px 10px", fontWeight: 700, color: item.matchStatus === "Matched" ? "#1F7A4D" : item.matchStatus === "Duplicate" ? "var(--ml-text-dim)" : "#9A5A0B" }}>
                      {item.matchStatus} {item.matchedUnitLabel ? `(${item.matchedUnitLabel})` : ""}
                    </td>
                    <td style={{ padding: "8px 10px" }}>
                      {item.matchStatus === "Unmatched" && (
                        <div style={{ display: "flex", gap: 6 }}>
                          <select
                            value={manualMatchUnitByItem[item.id] || ""}
                            onChange={(e) => setManualMatchUnitByItem((prev) => ({ ...prev, [item.id]: e.target.value }))}
                            style={{ padding: "5px 8px", borderRadius: 6, border: "1px solid var(--ml-input-border)", fontSize: 11 }}
                          >
                            <option value="">Select unit...</option>
                            {units.map((u) => <option key={u.id} value={u.id}>{u.unitNumber}</option>)}
                          </select>
                          <button type="button" onClick={() => void handleManualMatch(item.id)} style={{ padding: "5px 10px", borderRadius: 6, border: "none", background: "#1F7A4D", color: "#fff", fontSize: 11, fontWeight: 700, cursor: "pointer" }}>
                            Match
                          </button>
                        </div>
                      )}
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Commission Split Ledger */}
      <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20 }}>
        <h3 className="ml-serif" style={{ margin: "0 0 12px", fontSize: 19, display: "flex", alignItems: "center", gap: 6 }}>
          <CheckCircle2 size={16} color="#1F7A4D" /> Water Top-Up Commission Ledger ({wc.entries.length})
        </h3>
        <div style={{ overflowX: "auto" }}>
          <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
            <thead>
              <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                <th style={{ padding: "8px 10px" }}>Date</th>
                <th style={{ padding: "8px 10px" }}>Unit</th>
                <th style={{ padding: "8px 10px" }}>Ref</th>
                <th style={{ padding: "8px 10px" }}>Gross Paid</th>
                <th style={{ padding: "8px 10px" }}>SpaceKC Cut</th>
                <th style={{ padding: "8px 10px" }}>Landlord Net</th>
                <th style={{ padding: "8px 10px" }}>Settlement</th>
              </tr>
            </thead>
            <tbody>
              {wc.entries.length === 0 ? (
                <tr><td colSpan={7} style={{ padding: 14, color: "var(--ml-text-secondary)" }}>No water top-up commission entries recorded yet.</td></tr>
              ) : (
                wc.entries.map((c) => (
                  <tr key={c.id} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                    <td style={{ padding: "8px 10px" }}>{new Date(c.occurredAtUtc).toLocaleString()}</td>
                    <td style={{ padding: "8px 10px", fontWeight: 700 }}>{c.unitNumber}</td>
                    <td style={{ padding: "8px 10px" }}>{c.providerRef}</td>
                    <td style={{ padding: "8px 10px" }}>KES {c.grossAmountKes.toLocaleString()}</td>
                    <td style={{ padding: "8px 10px", color: "#9A5A0B", fontWeight: 700 }}>KES {c.spaceKcCommissionKes.toLocaleString()}</td>
                    <td style={{ padding: "8px 10px", color: "#1F7A4D", fontWeight: 700 }}>KES {c.landlordNetShareKes.toLocaleString()}</td>
                    <td style={{ padding: "8px 10px" }}><Clock size={12} style={{ verticalAlign: "middle", marginRight: 4 }} />{c.settlementStatus}</td>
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
