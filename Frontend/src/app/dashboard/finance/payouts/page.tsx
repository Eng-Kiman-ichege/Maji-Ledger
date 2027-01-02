"use client";

import { useCallback, useEffect, useState } from "react";
import * as XLSX from "xlsx";
import jsPDF from "jspdf";
import autoTable from "jspdf-autotable";
import { api } from "@/lib/api/client";
import type { PropertyDto } from "@/types/domain";
import {
  Banknote,
  Briefcase,
  CheckCircle2,
  Clock,
  FileSpreadsheet,
  FileText,
  Play,
  Receipt,
  ShieldAlert,
  XCircle,
} from "lucide-react";

interface ContractDto {
  id: string;
  propertyId: string;
  propertyName: string;
  contractType: "CollectionOnly" | "FullControl";
  commissionModel?: "Percentage" | "FixedFee";
  commissionPercent: number;
  fixedCommissionAmountKes?: number;
  remittanceDayOfMonth: number;
  expenseApprovalLimitKes: number;
  contractFileName?: string;
  notes?: string;
}

interface ExpenseDto {
  id: string;
  propertyId: string;
  propertyName: string;
  unitNumber?: string;
  category: string;
  description: string;
  amountKes: number;
  expenseDateUtc: string;
  submittedByName: string;
  submittedByRole: string;
  status: "PendingApproval" | "Approved" | "Rejected" | "DeductedInStatement";
  approvedBy?: string;
}

interface RemittanceDto {
  id: string;
  propertyId: string;
  propertyName: string;
  statementReference: string;
  billingPeriod: string;
  grossRentCollectedKes: number;
  grossWaterCollectedKes: number;
  spaceKcWaterCommissionKes: number;
  landlordWaterNetShareKes: number;
  managementCommissionPercent: number;
  managementCommissionKes: number;
  approvedExpensesKes: number;
  netRemittanceDueKes: number;
  status: string;
  paymentReference?: string;
  paidAtUtc?: string;
}

interface PayoutItemDto {
  id: string;
  itemType: string;
  recipientName: string;
  destinationType: string;
  destinationAccount: string;
  grossAmountKes: number;
  feesAndDeductionsKes: number;
  netPayoutKes: number;
  description: string;
  status: "Scheduled" | "Processing" | "Paid" | "Held48h" | "Failed";
  providerRef?: string;
  holdOrFailureReason?: string;
}

interface PayoutBatchDto {
  id: string;
  batchReference: string;
  payoutKind: string;
  totalNetAmountKes: number;
  itemCount: number;
  status: string;
  executedAtUtc: string;
  executedBy: string;
  items: PayoutItemDto[];
}

interface CaretakerRewardDto {
  referralId: string;
  propertyName: string;
  landlordName: string;
  rewardAmountKes: number;
  status: string;
}

interface OverviewDto {
  recentBatches: PayoutBatchDto[];
  caretakerRewardsDue: CaretakerRewardDto[];
  remittanceStatements: RemittanceDto[];
  expenses: ExpenseDto[];
  contracts: ContractDto[];
  isAccountantReadOnly: boolean;
}

interface ExportDataset {
  generatedAtUtc: string;
  period: string;
  remittances: RemittanceDto[];
  waterCommissions: {
    propertyName: string;
    unitNumber: string;
    providerRef: string;
    grossAmountKes: number;
    spaceKcCommissionKes: number;
    landlordNetShareKes: number;
    settlementStatus: string;
    occurredAtUtc: string;
  }[];
  expenses: ExpenseDto[];
  payoutItems: PayoutItemDto[];
}

export default function FinancePayoutsContractsPage() {
  const [properties, setProperties] = useState<PropertyDto[]>([]);
  const [selectedPropertyId, setSelectedPropertyId] = useState("");
  const [data, setData] = useState<OverviewDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [toast, setToast] = useState("");
  const [error, setError] = useState("");

  // Contract state
  const [contractType, setContractType] = useState<"CollectionOnly" | "FullControl">("CollectionOnly");
  const [commissionModel, setCommissionModel] = useState<"Percentage" | "FixedFee">("Percentage");
  const [commissionPct, setCommissionPct] = useState("10");
  const [fixedCommissionKes, setFixedCommissionKes] = useState("0");
  const [remitDay, setRemitDay] = useState("5");
  const [expenseLimit, setExpenseLimit] = useState("5000");
  const [contractNotes, setContractNotes] = useState("");

  // Remittance generator state
  const [remitPeriod, setRemitPeriod] = useState(new Date().toISOString().slice(0, 7));
  const [markPaidRefs, setMarkPaidRefs] = useState<Record<string, string>>({});

  // Expense form state
  const [expCategory, setExpCategory] = useState("Plumbing");
  const [expDesc, setExpDesc] = useState("");
  const [expAmount, setExpAmount] = useState("");
  const [expDate, setExpDate] = useState(new Date().toISOString().slice(0, 10));

  const loadData = useCallback(async (propId?: string) => {
    setLoading(true);
    setError("");
    try {
      const [props, ov] = await Promise.all([
        api.get<PropertyDto[]>("/api/v1/properties"),
        api.get<OverviewDto>(`/api/v1/finance/payouts/overview${propId ? `?propertyId=${propId}` : ""}`),
      ]);
      setProperties(props || []);
      setData(ov);

      const targetPropId = propId || props?.[0]?.id || "";
      if (targetPropId && !propId) setSelectedPropertyId(targetPropId);

      const matchContract = ov.contracts.find((c) => c.propertyId === targetPropId);
      if (matchContract) {
        setContractType(matchContract.contractType);
        setCommissionModel(matchContract.commissionModel || "Percentage");
        setCommissionPct(String(matchContract.commissionPercent));
        setFixedCommissionKes(String(matchContract.fixedCommissionAmountKes ?? 0));
        setRemitDay(String(matchContract.remittanceDayOfMonth));
        setExpenseLimit(String(matchContract.expenseApprovalLimitKes));
        setContractNotes(matchContract.notes || "");
      }
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not load finance & payout overview.");
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void loadData();
  }, [loadData]);

  const activePropId = selectedPropertyId || properties[0]?.id || "";

  const handleSaveContract = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!activePropId) return;
    setBusy(true);
    setError("");
    try {
      await api.post("/api/v1/finance/payouts/contracts", {
        propertyId: activePropId,
        contractType,
        commissionModel,
        commissionPercent: commissionModel === "Percentage" ? Number(commissionPct) || 0 : 0,
        fixedCommissionAmountKes: commissionModel === "FixedFee" ? Number(fixedCommissionKes) || 0 : 0,
        remittanceDayOfMonth: Number(remitDay) || 5,
        expenseApprovalLimitKes: Number(expenseLimit) || 0,
        notes: contractNotes || null,
      });
      if (typeof window !== "undefined") {
        window.dispatchEvent(new Event("maji:contracts-updated"));
      }
      setToast("Management contract saved.");
      await loadData(activePropId);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to save contract.");
    } finally {
      setBusy(false);
    }
  };

  const handleGenerateStatement = async () => {
    if (!activePropId) return;
    setBusy(true);
    setError("");
    try {
      const stmt = await api.post<RemittanceDto>("/api/v1/finance/payouts/remittances/generate", {
        propertyId: activePropId,
        billingPeriod: remitPeriod,
      });
      setToast(`Generated statement ${stmt.statementReference} — Net KES ${stmt.netRemittanceDueKes.toLocaleString()}.`);
      await loadData(activePropId);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not generate remittance statement.");
    } finally {
      setBusy(false);
    }
  };

  const handleMarkPaid = async (id: string) => {
    const ref = (markPaidRefs[id] || "").trim();
    if (!ref) {
      setError("Enter M-Pesa / Bank settlement reference first.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/finance/payouts/remittances/${id}/mark-paid`, { paymentReference: ref });
      setToast(`Remittance marked paid (${ref}).`);
      await loadData(activePropId);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to mark statement paid.");
    } finally {
      setBusy(false);
    }
  };

  const handleRunPayouts = async () => {
    setBusy(true);
    setError("");
    try {
      const batch = await api.post<PayoutBatchDto>("/api/v1/finance/payouts/run", {
        propertyId: selectedPropertyId || null,
        includeOption2Collections: true,
        includeCaretakerRewards: true,
      });
      setToast(`Executed payout batch ${batch.batchReference}: ${batch.itemCount} item(s), KES ${batch.totalNetAmountKes.toLocaleString()} paid.`);
      await loadData(selectedPropertyId || undefined);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Scheduled payout execution failed.");
    } finally {
      setBusy(false);
    }
  };

  const handleSubmitExpense = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!activePropId) return;
    setBusy(true);
    setError("");
    try {
      const res = await api.post<ExpenseDto>("/api/v1/finance/payouts/expenses", {
        propertyId: activePropId,
        category: expCategory,
        description: expDesc.trim(),
        amountKes: Number(expAmount),
        expenseDateUtc: new Date(expDate).toISOString(),
      });
      setExpDesc("");
      setExpAmount("");
      setToast(`Expense logged (${res.status === "PendingApproval" ? "Awaiting Owner/Manager Approval" : "Approved"}).`);
      await loadData(activePropId);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to log expense.");
    } finally {
      setBusy(false);
    }
  };

  const handleReviewExpense = async (id: string, approve: boolean) => {
    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/finance/payouts/expenses/${id}/review`, { approve });
      setToast(approve ? "Expense approved for statement deduction." : "Expense rejected.");
      await loadData(activePropId);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Review failed.");
    } finally {
      setBusy(false);
    }
  };

  const handleExportExcel = async () => {
    try {
      const dataset = await api.get<ExportDataset>(
        `/api/v1/finance/payouts/export/dataset${selectedPropertyId ? `?propertyId=${selectedPropertyId}` : ""}`
      );
      const wb = XLSX.utils.book_new();
      XLSX.utils.book_append_sheet(wb, XLSX.utils.json_to_sheet(dataset.remittances), "Owner Remittances");
      XLSX.utils.book_append_sheet(wb, XLSX.utils.json_to_sheet(dataset.waterCommissions), "Water Commissions");
      XLSX.utils.book_append_sheet(wb, XLSX.utils.json_to_sheet(dataset.expenses), "Expenses");
      XLSX.utils.book_append_sheet(wb, XLSX.utils.json_to_sheet(dataset.payoutItems), "Payout Items");
      XLSX.writeFile(wb, `MajiLedger-Accounting-Export-${new Date().toISOString().slice(0, 10)}.xlsx`);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Excel export failed.");
    }
  };

  const handleExportPdf = async () => {
    try {
      const dataset = await api.get<ExportDataset>(
        `/api/v1/finance/payouts/export/dataset${selectedPropertyId ? `?propertyId=${selectedPropertyId}` : ""}`
      );
      const doc = new jsPDF({ orientation: "landscape" });
      doc.setFontSize(16);
      doc.text("MajiLedger Owner Remittance & Accounting Statement", 14, 16);
      doc.setFontSize(10);
      doc.text(`Generated ${new Date().toLocaleString()} | SpaceKC Financial Audit Pack`, 14, 22);

      autoTable(doc, {
        startY: 28,
        head: [["Ref", "Property", "Period", "Rent Gross", "Water Net", "Mgmt Fee", "Expenses", "Net Due", "Status"]],
        body: dataset.remittances.map((r) => [
          r.statementReference,
          r.propertyName,
          r.billingPeriod,
          `KES ${r.grossRentCollectedKes.toLocaleString()}`,
          `KES ${r.landlordWaterNetShareKes.toLocaleString()}`,
          `KES ${r.managementCommissionKes.toLocaleString()}`,
          `KES ${r.approvedExpensesKes.toLocaleString()}`,
          `KES ${r.netRemittanceDueKes.toLocaleString()}`,
          r.status,
        ]),
      });

      doc.save(`MajiLedger-Remittance-Pack-${new Date().toISOString().slice(0, 10)}.pdf`);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "PDF export failed.");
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
    return <div style={{ padding: 28, color: "var(--ml-text-secondary)" }}>Loading payouts, contracts &amp; remittances...</div>;
  }
  if (!data) return null;

  const isRo = data.isAccountantReadOnly;

  return (
    <div style={{ padding: "24px 28px 60px", maxWidth: 1240, display: "flex", flexDirection: "column", gap: 22 }}>
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-end", flexWrap: "wrap", gap: 14 }}>
        <div>
          <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 6 }}>
            <Banknote size={14} /> Remittances, Contracts &amp; Scheduled Payouts
          </div>
          <h1 className="ml-serif" style={{ margin: "4px 0 0", fontSize: 28, fontWeight: 700 }}>
            Payouts, Remittances &amp; Expenses
          </h1>
        </div>

        <div style={{ display: "flex", gap: 8, flexWrap: "wrap", alignItems: "center" }}>
          <select
            value={selectedPropertyId}
            onChange={(e) => {
              setSelectedPropertyId(e.target.value);
              void loadData(e.target.value || undefined);
            }}
            style={{ ...inputStyle, width: "auto", minWidth: 200 }}
          >
            <option value="">All Accessible Properties</option>
            {properties.map((p) => (
              <option key={p.id} value={p.id}>{p.name}</option>
            ))}
          </select>

          <button type="button" onClick={handleExportExcel} style={{ padding: "9px 14px", borderRadius: 9, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
            <FileSpreadsheet size={14} color="#1F7A4D" /> Export Excel
          </button>
          <button type="button" onClick={handleExportPdf} style={{ padding: "9px 14px", borderRadius: 9, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
            <FileText size={14} color="#9A5A0B" /> Export PDF
          </button>
        </div>
      </div>

      {isRo && (
        <div style={{ padding: "11px 16px", borderRadius: 11, background: "#FDF0DA", border: "1px solid #F2A93B", color: "#9A5A0B", fontSize: 13, fontWeight: 700, display: "flex", alignItems: "center", gap: 8 }}>
          <ShieldAlert size={17} /> Accountant Read-Only Mode: Excel &amp; PDF exports enabled; write actions disabled.
        </div>
      )}

      {toast && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{toast}</div>}
      {error && <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{error}</div>}

      {/* Scheduled Payouts & Caretaker Rewards */}
      <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 14 }}>
        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10 }}>
          <div>
            <h2 className="ml-serif" style={{ margin: 0, fontSize: 19 }}>Option 2 Scheduled Payouts &amp; Caretaker Referral Rewards</h2>
            <p style={{ margin: "2px 0 0", fontSize: 12, color: "var(--ml-text-secondary)" }}>
              Dispatches Option 2 rent/water net proceeds (respecting 48h payout locks) and settles activated Caretaker Referral rewards.
            </p>
          </div>
          {!isRo && (
            <button type="button" disabled={busy} onClick={handleRunPayouts} style={{ padding: "10px 16px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 6 }}>
              <Play size={14} /> Run Scheduled Payouts
            </button>
          )}
        </div>

        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 300px), 1fr))", gap: 16 }}>
          <div>
            <div style={{ fontSize: 12, fontWeight: 700, marginBottom: 8 }}>Caretaker Referral Rewards ({data.caretakerRewardsDue.length})</div>
            {data.caretakerRewardsDue.length === 0 ? (
              <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>No due or paid referral rewards yet.</div>
            ) : (
              data.caretakerRewardsDue.map((r) => (
                <div key={r.referralId} style={{ padding: "8px 10px", borderRadius: 9, border: "1px solid var(--ml-border)", fontSize: 12, display: "flex", justifyContent: "space-between", marginBottom: 6 }}>
                  <span><strong>{r.propertyName}</strong> · KES {r.rewardAmountKes.toLocaleString()}</span>
                  <span style={{ fontWeight: 700, color: r.status === "RewardPaid" ? "#1F7A4D" : "#9A5A0B" }}>{r.status}</span>
                </div>
              ))
            )}
          </div>
          <div>
            <div style={{ fontSize: 12, fontWeight: 700, marginBottom: 8 }}>Recent Payout Batches</div>
            {data.recentBatches.length === 0 ? (
              <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>No payout batches executed yet.</div>
            ) : (
              data.recentBatches.slice(0, 5).map((b) => (
                <div key={b.id} style={{ padding: "8px 10px", borderRadius: 9, border: "1px solid var(--ml-border)", fontSize: 12, marginBottom: 6 }}>
                  <div style={{ display: "flex", justifyContent: "space-between", fontWeight: 700 }}>
                    <span>{b.batchReference} ({b.payoutKind})</span>
                    <span>KES {b.totalNetAmountKes.toLocaleString()}</span>
                  </div>
                  {b.items.map((it) => (
                    <div key={it.id} style={{ fontSize: 11, color: "var(--ml-text-secondary)", marginTop: 3 }}>
                      • {it.recipientName}: KES {it.netPayoutKes.toLocaleString()} — <strong>{it.status}</strong> {it.holdOrFailureReason ? `(${it.holdOrFailureReason})` : it.providerRef ? `(${it.providerRef})` : ""}
                    </div>
                  ))}
                </div>
              ))
            )}
          </div>
        </div>
      </div>

      {/* Remittance Statements */}
      <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 14 }}>
        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 19 }}>Monthly Owner Remittance Statements</h2>
          {!isRo && (
            <div style={{ display: "flex", gap: 8, alignItems: "center" }}>
              <input type="month" value={remitPeriod} onChange={(e) => setRemitPeriod(e.target.value)} style={{ ...inputStyle, width: "auto" }} />
              <button type="button" disabled={busy || !activePropId} onClick={handleGenerateStatement} style={{ padding: "9px 14px", borderRadius: 9, border: "none", background: "#0B2545", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer" }}>
                Generate Statement
              </button>
            </div>
          )}
        </div>

        <div style={{ overflowX: "auto" }}>
          <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
            <thead>
              <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                <th style={{ padding: "8px 8px" }}>Ref</th>
                <th style={{ padding: "8px 8px" }}>Property</th>
                <th style={{ padding: "8px 8px" }}>Period</th>
                <th style={{ padding: "8px 8px" }}>Rent Gross</th>
                <th style={{ padding: "8px 8px" }}>Water Net</th>
                <th style={{ padding: "8px 8px" }}>Mgmt Fee</th>
                <th style={{ padding: "8px 8px" }}>Expenses</th>
                <th style={{ padding: "8px 8px" }}>Net to Owner</th>
                <th style={{ padding: "8px 8px" }}>Settlement</th>
              </tr>
            </thead>
            <tbody>
              {data.remittanceStatements.length === 0 ? (
                <tr><td colSpan={9} style={{ padding: 12, color: "var(--ml-text-secondary)" }}>No owner remittance statements generated yet.</td></tr>
              ) : (
                data.remittanceStatements.map((s) => (
                  <tr key={s.id} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                    <td style={{ padding: "8px 8px", fontWeight: 700 }}>{s.statementReference}</td>
                    <td style={{ padding: "8px 8px" }}>{s.propertyName}</td>
                    <td style={{ padding: "8px 8px" }}>{s.billingPeriod}</td>
                    <td style={{ padding: "8px 8px" }}>KES {s.grossRentCollectedKes.toLocaleString()}</td>
                    <td style={{ padding: "8px 8px" }}>KES {s.landlordWaterNetShareKes.toLocaleString()}</td>
                    <td style={{ padding: "8px 8px" }}>KES {s.managementCommissionKes.toLocaleString()} ({s.managementCommissionPercent}%)</td>
                    <td style={{ padding: "8px 8px" }}>KES {s.approvedExpensesKes.toLocaleString()}</td>
                    <td style={{ padding: "8px 8px", fontWeight: 800, color: "#1F7A4D" }}>KES {s.netRemittanceDueKes.toLocaleString()}</td>
                    <td style={{ padding: "8px 8px" }}>
                      {s.status === "Paid" ? (
                        <span style={{ color: "#1F7A4D", fontWeight: 700 }}><CheckCircle2 size={12} style={{ verticalAlign: "middle" }} /> Paid ({s.paymentReference})</span>
                      ) : !isRo ? (
                        <div style={{ display: "flex", gap: 4 }}>
                          <input
                            placeholder="Ref"
                            value={markPaidRefs[s.id] || ""}
                            onChange={(e) => setMarkPaidRefs({ ...markPaidRefs, [s.id]: e.target.value })}
                            style={{ width: 95, padding: "4px 6px", fontSize: 11, borderRadius: 6, border: "1px solid var(--ml-input-border)" }}
                          />
                          <button type="button" onClick={() => handleMarkPaid(s.id)} style={{ padding: "4px 8px", borderRadius: 6, border: "none", background: "#1F7A4D", color: "#fff", fontSize: 11, fontWeight: 700, cursor: "pointer" }}>
                            Mark Paid
                          </button>
                        </div>
                      ) : <span><Clock size={12} /> {s.status}</span>}
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Management Contracts + Expenses */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))", gap: 20 }}>
        <form onSubmit={handleSaveContract} style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 10 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 18, display: "flex", alignItems: "center", gap: 6 }}>
            <Briefcase size={16} color="#F2A93B" /> Management Contract Terms
          </h2>
          <div>
            <label style={{ fontSize: 12, fontWeight: 600 }}>Mandate Type</label>
            <select disabled={isRo} value={contractType} onChange={(e) => setContractType(e.target.value as "CollectionOnly" | "FullControl")} style={inputStyle}>
              <option value="CollectionOnly">Collection Only (rent + water only)</option>
              <option value="FullControl">Full Control (repairs + expenses + tenant management)</option>
            </select>
          </div>
          <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Commission Model</label>
              <select disabled={isRo} value={commissionModel} onChange={(e) => setCommissionModel(e.target.value as "Percentage" | "FixedFee")} style={inputStyle}>
                <option value="Percentage">% of Rent Collected</option>
                <option value="FixedFee">Fixed Fee (KES)</option>
              </select>
            </div>
            {commissionModel === "Percentage" ? (
              <div>
                <label style={{ fontSize: 12, fontWeight: 600 }}>Commission (%)</label>
                <input disabled={isRo} type="number" step="0.5" min={0} max={50} value={commissionPct} onChange={(e) => setCommissionPct(e.target.value)} style={inputStyle} />
              </div>
            ) : (
              <div>
                <label style={{ fontSize: 12, fontWeight: 600 }}>Fixed Fee (KES)</label>
                <input disabled={isRo} type="number" step="100" min={0} value={fixedCommissionKes} onChange={(e) => setFixedCommissionKes(e.target.value)} style={inputStyle} />
              </div>
            )}
          </div>
          <div>
            <label style={{ fontSize: 12, fontWeight: 600 }}>Remittance Day (1-28)</label>
            <input disabled={isRo} type="number" min={1} max={28} value={remitDay} onChange={(e) => setRemitDay(e.target.value)} style={inputStyle} />
          </div>
          <div>
            <label style={{ fontSize: 12, fontWeight: 600 }}>Auto-Approve Expense Cap (KES)</label>
            <input disabled={isRo} type="number" min={0} value={expenseLimit} onChange={(e) => setExpenseLimit(e.target.value)} style={inputStyle} />
          </div>
          <div>
            <label style={{ fontSize: 12, fontWeight: 600 }}>Contract Notes</label>
            <input disabled={isRo} value={contractNotes} onChange={(e) => setContractNotes(e.target.value)} style={inputStyle} />
          </div>
          {!isRo && (
            <button type="submit" disabled={busy || !activePropId} style={{ padding: "10px 14px", borderRadius: 9, border: "none", background: "#0B2545", color: "#fff", fontSize: 13, fontWeight: 700, cursor: "pointer" }}>
              Save Management Contract
            </button>
          )}
        </form>

        <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 12 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 18, display: "flex", alignItems: "center", gap: 6 }}>
            <Receipt size={16} color="#F2A93B" /> Property Expenses &amp; Approvals
          </h2>
          {!isRo && (
            <form onSubmit={handleSubmitExpense} style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 8 }}>
              <select value={expCategory} onChange={(e) => setExpCategory(e.target.value)} style={inputStyle}>
                <option value="Plumbing">Plumbing</option>
                <option value="Electrical">Electrical</option>
                <option value="Repairs">General Repairs</option>
                <option value="Security">Security</option>
                <option value="Cleaning">Cleaning &amp; Garbage</option>
              </select>
              <input type="number" required min={1} placeholder="Amount KES" value={expAmount} onChange={(e) => setExpAmount(e.target.value)} style={inputStyle} />
              <input required placeholder="Expense description" value={expDesc} onChange={(e) => setExpDesc(e.target.value)} style={{ ...inputStyle, gridColumn: "1 / -1" }} />
              <input type="date" required value={expDate} onChange={(e) => setExpDate(e.target.value)} style={inputStyle} />
              <button type="submit" disabled={busy || !activePropId} style={{ padding: "8px 12px", borderRadius: 9, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
                Log Expense
              </button>
            </form>
          )}
          <div style={{ maxHeight: 240, overflowY: "auto", display: "flex", flexDirection: "column", gap: 8 }}>
            {data.expenses.length === 0 ? (
              <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>No expenses logged yet.</div>
            ) : (
              data.expenses.map((ex) => (
                <div key={ex.id} style={{ padding: "8px 10px", borderRadius: 9, border: "1px solid var(--ml-border)", fontSize: 12, display: "flex", justifyContent: "space-between", alignItems: "center", gap: 8 }}>
                  <div>
                    <strong>{ex.category}: {ex.description}</strong>
                    <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>
                      KES {ex.amountKes.toLocaleString()} · by {ex.submittedByName} ({ex.submittedByRole}) · <strong>{ex.status}</strong>
                    </div>
                  </div>
                  {!isRo && ex.status === "PendingApproval" && (
                    <div style={{ display: "flex", gap: 5 }}>
                      <button type="button" onClick={() => handleReviewExpense(ex.id, true)} style={{ padding: "4px 8px", borderRadius: 6, border: "none", background: "#1F7A4D", color: "#fff", fontSize: 11, fontWeight: 700, cursor: "pointer" }}>
                        Approve
                      </button>
                      <button type="button" onClick={() => handleReviewExpense(ex.id, false)} style={{ padding: "4px 8px", borderRadius: 6, border: "1px solid var(--ml-danger-border)", background: "var(--ml-danger-bg)", color: "var(--ml-danger)", fontSize: 11, fontWeight: 700, cursor: "pointer" }}>
                        <XCircle size={11} />
                      </button>
                    </div>
                  )}
                </div>
              ))
            )}
          </div>
        </div>
      </div>
    </div>
  );
}
