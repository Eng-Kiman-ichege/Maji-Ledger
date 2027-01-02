"use client";

import { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import * as XLSX from "xlsx";
import jsPDF from "jspdf";
import autoTable from "jspdf-autotable";
import {
  Wallet,
  CreditCard,
  Receipt,
  Percent,
  Banknote,
  BarChart3,
  FileSpreadsheet,
  FileText,
  CheckCircle2,
  Clock,
  Play,
  Plus,
  ShieldAlert,
  Upload,
  XCircle,
  ExternalLink,
} from "lucide-react";
import { api } from "@/lib/api/client";
import type {
  CommissionLedgerDto,
  MenuContractContextDto,
  PropertyDto,
  RentPaymentDto,
  RentPaymentMethod,
  TenancySummaryDto,
} from "@/types/domain";

interface OverviewDto {
  recentBatches: {
    id: string;
    batchReference: string;
    payoutKind: string;
    totalNetAmountKes: number;
    itemCount: number;
    status: string;
    executedAtUtc: string;
    items: {
      id: string;
      itemType: string;
      recipientName: string;
      destinationType: string;
      destinationAccount: string;
      grossAmountKes: number;
      feesAndDeductionsKes: number;
      netPayoutKes: number;
      description: string;
      status: string;
      providerRef?: string;
      holdOrFailureReason?: string;
    }[];
  }[];
  remittanceStatements: {
    id: string;
    propertyId: string;
    propertyName: string;
    statementReference: string;
    billingPeriod: string;
    grossRentCollectedKes: number;
    grossWaterCollectedKes: number;
    landlordWaterNetShareKes: number;
    managementCommissionPercent: number;
    managementCommissionKes: number;
    approvedExpensesKes: number;
    netRemittanceDueKes: number;
    status: string;
    paymentReference?: string;
    paidAtUtc?: string;
  }[];
  expenses: {
    id: string;
    propertyId: string;
    propertyName: string;
    unitNumber?: string;
    category: string;
    description: string;
    amountKes: number;
    expenseDateUtc: string;
    receiptFileName?: string;
    submittedByName: string;
    submittedByRole: string;
    status: string;
  }[];
  isAccountantReadOnly: boolean;
}

interface ArrearsReportDto {
  totalOutstanding: number;
  tenantCount: number;
  tenants: {
    tenantName: string;
    phoneNumber: string;
    unitNumber: string;
    propertyName: string;
    totalOutstanding: number;
  }[];
}

interface ExportDataset {
  generatedAtUtc: string;
  period: string;
  remittances: OverviewDto["remittanceStatements"];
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
  expenses: OverviewDto["expenses"];
  payoutItems: OverviewDto["recentBatches"][number]["items"];
}

type MoneyTab = "collections" | "expenses" | "commission" | "remittances" | "payouts" | "reports" | "statements";

export default function MoneyPage() {
  const [menuCtx, setMenuCtx] = useState<MenuContractContextDto | null>(null);
  const [properties, setProperties] = useState<PropertyDto[]>([]);
  const [overview, setOverview] = useState<OverviewDto | null>(null);
  const [commissions, setCommissions] = useState<CommissionLedgerDto | null>(null);
  const [rentPayments, setRentPayments] = useState<RentPaymentDto[]>([]);
  const [tenancies, setTenancies] = useState<TenancySummaryDto[]>([]);
  const [arrears, setArrears] = useState<ArrearsReportDto | null>(null);

  const [selectedPropertyId, setSelectedPropertyId] = useState("");
  const [billingPeriod, setBillingPeriod] = useState(new Date().toISOString().slice(0, 7));
  const [tab, setTab] = useState<MoneyTab>("collections");
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [toast, setToast] = useState("");
  const [error, setError] = useState("");

  // Quick Record Rent Payment (Full Control)
  const [payTenancyId, setPayTenancyId] = useState("");
  const [payAmount, setPayAmount] = useState("");
  const [payMethod, setPayMethod] = useState<RentPaymentMethod>("Mpesa");
  const [payRef, setPayRef] = useState("");

  // Expense form with Receipt upload
  const [expPropId, setExpPropId] = useState("");
  const [expCategory, setExpCategory] = useState("Repairs");
  const [expDesc, setExpDesc] = useState("");
  const [expAmount, setExpAmount] = useState("");
  const [expDate, setExpDate] = useState(new Date().toISOString().slice(0, 10));
  const [expReceiptName, setExpReceiptName] = useState("");
  const [expReceiptUrl, setExpReceiptUrl] = useState("");

  // Remittances
  const [markPaidRefs, setMarkPaidRefs] = useState<Record<string, string>>({});

  useEffect(() => {
    const syncTab = () => {
      if (typeof window === "undefined") return;
      const t = new URLSearchParams(window.location.search).get("tab") as MoneyTab | null;
      if (t) setTab(t);
    };
    syncTab();
    window.addEventListener("popstate", syncTab);
    return () => window.removeEventListener("popstate", syncTab);
  }, []);

  const loadAll = useCallback(async (propOverride?: string, periodOverride?: string) => {
    setLoading(true);
    setError("");
    const pid = propOverride ?? selectedPropertyId;
    const per = periodOverride ?? billingPeriod;
    try {
      const [ctx, props, ov, comm, pays, tens, arr] = await Promise.all([
        api.get<MenuContractContextDto>("/api/v1/dashboard/menu-context").catch(() => null),
        api.get<PropertyDto[]>("/api/v1/properties"),
        api.get<OverviewDto>(`/api/v1/finance/payouts/overview${pid ? `?propertyId=${pid}` : ""}`),
        api.get<CommissionLedgerDto>(`/api/v1/finance/payouts/commissions?billingPeriod=${encodeURIComponent(per)}${pid ? `&propertyId=${pid}` : ""}`),
        api.get<RentPaymentDto[]>(`/api/v1/rent/payments${pid ? `?propertyId=${pid}` : ""}`).catch(() => []),
        api.get<TenancySummaryDto[]>("/api/v1/tenancies/active").catch(() => []),
        api.get<ArrearsReportDto>(`/api/v1/rent/reports/arrears${pid ? `?propertyId=${pid}` : ""}`).catch(() => null),
      ]);
      setMenuCtx(ctx);
      setProperties(props || []);
      setOverview(ov);
      setCommissions(comm);
      setRentPayments(pays || []);
      setTenancies(tens || []);
      setArrears(arr);

      const firstFull = ctx?.propertyContracts.find((c) => c.contractType === "FullControl")?.propertyId;
      if (!expPropId && (firstFull || props?.[0]?.id)) {
        setExpPropId(firstFull || props[0].id);
      }
      if (!payTenancyId && tens?.length > 0) {
        setPayTenancyId(tens[0].id);
      }
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not load Money dashboard.");
    } finally {
      setLoading(false);
    }
  }, [selectedPropertyId, billingPeriod, expPropId, payTenancyId]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  const hasFullControl = menuCtx?.hasFullControl ?? false;
  const fullControlProps = menuCtx?.propertyContracts.filter((c) => c.contractType === "FullControl") || [];
  const option2FullProps = fullControlProps.filter((c) => c.rentCollectionOption === "Option2SpaceKcPaybill");
  const isRo = !hasFullControl || (overview?.isAccountantReadOnly ?? false);

  const contractMap = new Map((menuCtx?.propertyContracts || []).map((c) => [c.propertyId, c]));

  const handleRecordPayment = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!payTenancyId || !payAmount) return;
    setBusy(true);
    setError("");
    try {
      await api.post("/api/v1/rent/payments", {
        tenancyId: payTenancyId,
        amount: Number(payAmount),
        paymentMethod: payMethod,
        paymentDate: new Date().toISOString(),
        transactionReference: payRef.trim() || null,
      });
      setPayAmount("");
      setPayRef("");
      setToast("Rent payment recorded & allocated.");
      await loadAll();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to record payment.");
    } finally {
      setBusy(false);
    }
  };

  const handleReceiptFile = (e: React.ChangeEvent<HTMLInputElement>) => {
    const f = e.target.files?.[0];
    if (!f) return;
    setExpReceiptName(f.name);
    const reader = new FileReader();
    reader.onload = () => setExpReceiptUrl(typeof reader.result === "string" ? reader.result : "");
    reader.readAsDataURL(f);
  };

  const handleSubmitExpense = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!expPropId || !expDesc.trim() || !expAmount) return;
    setBusy(true);
    setError("");
    try {
      const res = await api.post<{ status: string }>("/api/v1/finance/payouts/expenses", {
        propertyId: expPropId,
        category: expCategory,
        description: expDesc.trim(),
        amountKes: Number(expAmount),
        expenseDateUtc: new Date(expDate).toISOString(),
        receiptFileName: expReceiptName || null,
        receiptDataUrl: expReceiptUrl || null,
      });
      setExpDesc("");
      setExpAmount("");
      setExpReceiptName("");
      setExpReceiptUrl("");
      setToast(res.status === "PendingApproval" ? "Expense logged — waiting for owner approval above limit." : "Expense logged and approved.");
      await loadAll();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to submit expense.");
    } finally {
      setBusy(false);
    }
  };

  const handleReviewExpense = async (id: string, approve: boolean) => {
    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/finance/payouts/expenses/${id}/review`, { approve });
      setToast(approve ? "Expense approved for remittance deduction." : "Expense rejected.");
      await loadAll();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Review failed.");
    } finally {
      setBusy(false);
    }
  };

  const handleGenerateStatement = async (propId: string) => {
    setBusy(true);
    setError("");
    try {
      const stmt = await api.post<{ statementReference: string; netRemittanceDueKes: number }>("/api/v1/finance/payouts/remittances/generate", {
        propertyId: propId,
        billingPeriod,
      });
      setToast(`Statement ${stmt.statementReference} generated — Net due KES ${stmt.netRemittanceDueKes.toLocaleString()}.`);
      await loadAll();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not generate remittance statement.");
    } finally {
      setBusy(false);
    }
  };

  const handleMarkPaid = async (id: string) => {
    const ref = (markPaidRefs[id] || "").trim();
    if (!ref) {
      setError("Enter the M-Pesa or bank payment reference first.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/finance/payouts/remittances/${id}/mark-paid`, { paymentReference: ref });
      setToast(`Remittance marked paid (${ref}) and statement sent to owner.`);
      await loadAll();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not mark remittance paid.");
    } finally {
      setBusy(false);
    }
  };

  const handleRunPayouts = async () => {
    setBusy(true);
    setError("");
    try {
      const batch = await api.post<{ batchReference: string; itemCount: number; totalNetAmountKes: number }>("/api/v1/finance/payouts/run", {
        propertyId: selectedPropertyId || null,
        includeOption2Collections: true,
        includeCaretakerRewards: true,
      });
      setToast(`Payout batch ${batch.batchReference}: ${batch.itemCount} item(s), KES ${batch.totalNetAmountKes.toLocaleString()} settled.`);
      await loadAll();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not run Option 2 payouts.");
    } finally {
      setBusy(false);
    }
  };

  const handleExportExcel = async () => {
    try {
      const dataset = await api.get<ExportDataset>(
        `/api/v1/finance/payouts/export/dataset?billingPeriod=${encodeURIComponent(billingPeriod)}${selectedPropertyId ? `&propertyId=${selectedPropertyId}` : ""}`
      );
      const wb = XLSX.utils.book_new();
      XLSX.utils.book_append_sheet(wb, XLSX.utils.json_to_sheet(dataset.remittances), "Owner Remittances");
      XLSX.utils.book_append_sheet(wb, XLSX.utils.json_to_sheet(commissions?.entries || []), "Manager Commissions");
      XLSX.utils.book_append_sheet(wb, XLSX.utils.json_to_sheet(dataset.expenses), "Expenses");
      XLSX.utils.book_append_sheet(wb, XLSX.utils.json_to_sheet(arrears?.tenants || []), "Rent Arrears");
      XLSX.utils.book_append_sheet(wb, XLSX.utils.json_to_sheet(dataset.payoutItems), "Payouts");
      XLSX.writeFile(wb, `MajiLedger-Money-Report-${billingPeriod}.xlsx`);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Excel export failed.");
    }
  };

  const handleExportPdf = async () => {
    try {
      const dataset = await api.get<ExportDataset>(
        `/api/v1/finance/payouts/export/dataset?billingPeriod=${encodeURIComponent(billingPeriod)}${selectedPropertyId ? `&propertyId=${selectedPropertyId}` : ""}`
      );
      const doc = new jsPDF({ orientation: "landscape" });
      doc.setFontSize(16);
      doc.text("MajiLedger Financial & Owner Remittance Report", 14, 16);
      doc.setFontSize(10);
      doc.text(`Period: ${billingPeriod} | Generated ${new Date().toLocaleString()}`, 14, 22);
      autoTable(doc, {
        startY: 28,
        head: [["Ref", "Property", "Period", "Rent Collected", "Commission", "Expenses", "Net Due", "Status"]],
        body: dataset.remittances.map((r) => [
          r.statementReference,
          r.propertyName,
          r.billingPeriod,
          `KES ${r.grossRentCollectedKes.toLocaleString()}`,
          `KES ${r.managementCommissionKes.toLocaleString()}`,
          `KES ${r.approvedExpensesKes.toLocaleString()}`,
          `KES ${r.netRemittanceDueKes.toLocaleString()}`,
          r.status,
        ]),
      });
      doc.save(`MajiLedger-Financial-Report-${billingPeriod}.pdf`);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "PDF export failed.");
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
    boxSizing: "border-box",
  };

  const tabsList: { key: MoneyTab; label: string; icon: React.ComponentType<{ size?: number }> }[] = hasFullControl
    ? [
        { key: "collections", label: "1. Rent Collections", icon: CreditCard },
        { key: "expenses", label: "2. Expenses", icon: Receipt },
        { key: "commission", label: "3. Commission", icon: Percent },
        { key: "remittances", label: "4. Remittances to Owners", icon: Banknote },
        { key: "payouts", label: "5. Payouts", icon: Wallet },
        { key: "reports", label: "6. Financial Reports", icon: BarChart3 },
      ]
    : [
        { key: "collections", label: "Rent Collections (View only)", icon: CreditCard },
        { key: "statements", label: "Rent Statements", icon: FileText },
        { key: "reports", label: "Financial Reports", icon: BarChart3 },
      ];

  const activeTab: MoneyTab =
    !hasFullControl && ["expenses", "commission", "remittances", "payouts"].includes(tab)
      ? "collections"
      : tab;

  if (loading && !overview) {
    return <div style={{ padding: 28, color: "var(--ml-text-secondary)" }}>Loading Money ledger &amp; contracts…</div>;
  }

  return (
    <div style={{ padding: "24px 28px 60px", maxWidth: 1280, display: "flex", flexDirection: "column", gap: 20 }}>
      {/* Header */}
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-end", flexWrap: "wrap", gap: 14 }}>
        <div>
          <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 6 }}>
            <Wallet size={14} /> {hasFullControl ? "Full Control Money Flow" : "Collection Only · Paid Straight to Owner"}
          </div>
          <h1 className="ml-serif" style={{ margin: "4px 0 0", fontSize: 28, fontWeight: 700 }}>Money</h1>
        </div>

        <div style={{ display: "flex", gap: 8, flexWrap: "wrap", alignItems: "center" }}>
          <select
            value={selectedPropertyId}
            onChange={(e) => {
              setSelectedPropertyId(e.target.value);
              void loadAll(e.target.value, billingPeriod);
            }}
            style={{ ...inputStyle, width: "auto", minWidth: 190 }}
          >
            <option value="">All Managed Properties</option>
            {properties.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}
          </select>
          <input
            type="month"
            value={billingPeriod}
            onChange={(e) => {
              setBillingPeriod(e.target.value);
              void loadAll(selectedPropertyId, e.target.value);
            }}
            style={{ ...inputStyle, width: "auto" }}
          />
          <button type="button" onClick={handleExportExcel} style={{ padding: "9px 12px", borderRadius: 9, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
            <FileSpreadsheet size={14} color="#1F7A4D" /> Excel
          </button>
          <button type="button" onClick={handleExportPdf} style={{ padding: "9px 12px", borderRadius: 9, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
            <FileText size={14} color="#9A5A0B" /> PDF
          </button>
        </div>
      </div>

      {/* Collection Only Notice Banner */}
      {!hasFullControl && (
        <div style={{ padding: "12px 16px", borderRadius: 12, background: "#FDF0DA", border: "1px solid #F2A93B", color: "#9A5A0B", fontSize: 13, fontWeight: 700, display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10 }}>
          <span style={{ display: "flex", alignItems: "center", gap: 8 }}>
            <ShieldAlert size={17} />
            View Only — Paid straight to owner: your properties are on Collection Only contracts, so rent goes straight to the owner without manager custody.
          </span>
          <Link href="/dashboard/owners" style={{ color: "#0B2545", fontWeight: 800, textDecoration: "underline", fontSize: 12 }}>
            Update Contract Terms →
          </Link>
        </div>
      )}

      {toast && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{toast}</div>}
      {error && <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{error}</div>}

      {/* Ordered Money Tabs */}
      <div style={{ display: "flex", gap: 8, flexWrap: "wrap", borderBottom: "1px solid var(--ml-border)", paddingBottom: 12 }}>
        {tabsList.map((t) => {
          const Icon = t.icon;
          const active = activeTab === t.key;
          return (
            <button
              key={t.key}
              type="button"
              onClick={() => setTab(t.key)}
              style={{
                padding: "8px 14px",
                borderRadius: 9,
                border: active ? "1px solid #F2A93B" : "1px solid var(--ml-border)",
                background: active ? "#FDF0DA" : "var(--ml-surface-card)",
                color: active ? "#0B2545" : "var(--ml-text-secondary)",
                fontSize: 12.5,
                fontWeight: active ? 700 : 600,
                cursor: "pointer",
                display: "inline-flex",
                alignItems: "center",
                gap: 6,
              }}
            >
              <Icon size={14} /> {t.label}
            </button>
          );
        })}
      </div>

      {/* 1. Rent Collections */}
      {activeTab === "collections" && (
        <div style={{ display: "flex", flexDirection: "column", gap: 18 }}>
          {hasFullControl && !isRo && (
            <form onSubmit={handleRecordPayment} style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 18, display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(170px, 1fr))", gap: 10, alignItems: "end" }}>
              <div>
                <label style={{ fontSize: 11, fontWeight: 700 }}>Tenant / Unit</label>
                <select value={payTenancyId} onChange={(e) => setPayTenancyId(e.target.value)} style={inputStyle}>
                  {tenancies.map((t) => (
                    <option key={t.id} value={t.id}>{t.propertyName} · {t.unitNumber} ({t.primaryTenant?.fullName})</option>
                  ))}
                </select>
              </div>
              <div>
                <label style={{ fontSize: 11, fontWeight: 700 }}>Amount (KES)</label>
                <input required type="number" min={1} value={payAmount} onChange={(e) => setPayAmount(e.target.value)} placeholder="e.g. 25000" style={inputStyle} />
              </div>
              <div>
                <label style={{ fontSize: 11, fontWeight: 700 }}>Channel</label>
                <select value={payMethod} onChange={(e) => setPayMethod(e.target.value as RentPaymentMethod)} style={inputStyle}>
                  <option value="Mpesa">M-Pesa</option>
                  <option value="BankTransfer">Bank Transfer</option>
                  <option value="Cash">Cash</option>
                </select>
              </div>
              <div>
                <label style={{ fontSize: 11, fontWeight: 700 }}>M-Pesa / Bank Ref</label>
                <input value={payRef} onChange={(e) => setPayRef(e.target.value)} placeholder="Optional ref" style={inputStyle} />
              </div>
              <button type="submit" disabled={busy} style={{ padding: "10px 14px", borderRadius: 9, border: "none", background: "#0B2545", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer" }}>
                + Record Payment
              </button>
            </form>
          )}

          <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 12, flexWrap: "wrap", gap: 8 }}>
              <div>
                <h2 className="ml-serif" style={{ margin: 0, fontSize: 19 }}>Rent &amp; Unit Matched Collections</h2>
                <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
                  {hasFullControl ? "Rent and water bills paid into managed accounts, matched by unit." : "View only — rent is paid straight to the owner."}
                </div>
              </div>
              <div style={{ display: "flex", gap: 8 }}>
                <Link href="/dashboard/rent/charges" style={{ fontSize: 12, fontWeight: 700, color: "#9A5A0B", textDecoration: "none" }}>
                  Invoices &amp; Charges <ExternalLink size={11} />
                </Link>
                <Link href="/dashboard/payments/setup" style={{ fontSize: 12, fontWeight: 700, color: "#0B2545", textDecoration: "none" }}>
                  M-Pesa Statement Matcher <ExternalLink size={11} />
                </Link>
              </div>
            </div>

            <div style={{ overflowX: "auto" }}>
              <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
                <thead>
                  <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                    <th style={{ padding: 8 }}>Date</th>
                    <th style={{ padding: 8 }}>Property &amp; Unit</th>
                    <th style={{ padding: 8 }}>Tenant</th>
                    <th style={{ padding: 8 }}>Custody / Contract</th>
                    <th style={{ padding: 8 }}>Method / Ref</th>
                    <th style={{ padding: 8 }}>Amount</th>
                  </tr>
                </thead>
                <tbody>
                  {rentPayments.length === 0 ? (
                    <tr><td colSpan={6} style={{ padding: 14, color: "var(--ml-text-secondary)" }}>No rent collections recorded yet.</td></tr>
                  ) : (
                    rentPayments.map((p) => {
                      const c = contractMap.get(p.propertyId);
                      const isCol = !c || c.contractType === "CollectionOnly";
                      return (
                        <tr key={p.id} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                          <td style={{ padding: 8 }}>{new Date(p.paymentDate).toLocaleDateString()}</td>
                          <td style={{ padding: 8 }}>{p.propertyName} · <strong>{p.unitNumber}</strong></td>
                          <td style={{ padding: 8 }}>{p.tenantName}</td>
                          <td style={{ padding: 8 }}>
                            <span style={{ padding: "2px 8px", borderRadius: 999, fontSize: 10, fontWeight: 700, background: isCol ? "#FDF0DA" : "rgba(31,122,77,0.12)", color: isCol ? "#9A5A0B" : "#1F7A4D" }}>
                              {isCol ? "Paid straight to owner" : "Full Control"}
                            </span>
                          </td>
                          <td style={{ padding: 8 }}>{p.paymentMethod} {p.transactionReference ? `(${p.transactionReference})` : ""}</td>
                          <td style={{ padding: 8, fontWeight: 800, color: "#1F7A4D" }}>KES {p.amount.toLocaleString()}</td>
                        </tr>
                      );
                    })
                  )}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}

      {/* 2. Expenses */}
      {activeTab === "expenses" && hasFullControl && overview && (
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))", gap: 20 }}>
          <form onSubmit={handleSubmitExpense} style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20, display: "flex", flexDirection: "column", gap: 12 }}>
            <h2 className="ml-serif" style={{ margin: 0, fontSize: 19, display: "flex", alignItems: "center", gap: 6 }}>
              <Plus size={16} color="#F2A93B" /> Log Building Expense
            </h2>
            <p style={{ margin: 0, fontSize: 12, color: "var(--ml-text-secondary)" }}>
              Repairs, caretaker pay, water, and security. Expenses above the contract&apos;s limit wait for owner approval.
            </p>
            <select value={expPropId} onChange={(e) => setExpPropId(e.target.value)} style={inputStyle}>
              {fullControlProps.map((p) => (
                <option key={p.propertyId} value={p.propertyId}>
                  {p.propertyName} (Limit KES {p.expenseApprovalLimitKes.toLocaleString()})
                </option>
              ))}
            </select>
            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
              <select value={expCategory} onChange={(e) => setExpCategory(e.target.value)} style={inputStyle}>
                <option value="Repairs">Repairs</option>
                <option value="CaretakerPay">Caretaker Pay</option>
                <option value="Water">Water</option>
                <option value="Security">Security</option>
                <option value="Cleaning">Cleaning &amp; Garbage</option>
                <option value="Other">Other</option>
              </select>
              <input required type="number" min={1} placeholder="Amount KES *" value={expAmount} onChange={(e) => setExpAmount(e.target.value)} style={inputStyle} />
            </div>
            <input required placeholder="Expense description *" value={expDesc} onChange={(e) => setExpDesc(e.target.value)} style={inputStyle} />
            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
              <input required type="date" value={expDate} onChange={(e) => setExpDate(e.target.value)} style={inputStyle} />
              <label style={{ padding: "8px 10px", borderRadius: 9, border: "1px dashed var(--ml-input-border)", fontSize: 12, cursor: "pointer", display: "flex", alignItems: "center", gap: 6 }}>
                <Upload size={14} color="#9A5A0B" />
                <span style={{ overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap" }}>{expReceiptName || "Upload receipt"}</span>
                <input type="file" accept="image/*,.pdf" onChange={handleReceiptFile} style={{ display: "none" }} />
              </label>
            </div>
            <button type="submit" disabled={busy || fullControlProps.length === 0} style={{ padding: "10px 14px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
              Submit Expense
            </button>
          </form>

          <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20 }}>
            <h2 className="ml-serif" style={{ margin: "0 0 12px", fontSize: 19 }}>Expenses &amp; Owner Approvals ({overview.expenses.length})</h2>
            <div style={{ display: "flex", flexDirection: "column", gap: 8, maxHeight: 420, overflowY: "auto" }}>
              {overview.expenses.length === 0 ? (
                <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>No building expenses logged yet.</div>
              ) : (
                overview.expenses.map((ex) => (
                  <div key={ex.id} style={{ padding: "10px 12px", borderRadius: 10, border: "1px solid var(--ml-border)", fontSize: 12, display: "flex", justifyContent: "space-between", alignItems: "center", gap: 8 }}>
                    <div>
                      <strong>{ex.category}: {ex.description}</strong>
                      <div style={{ color: "var(--ml-text-secondary)" }}>
                        {ex.propertyName} · KES {ex.amountKes.toLocaleString()} · {ex.receiptFileName ? `Receipt: ${ex.receiptFileName} · ` : ""}
                        <strong>{ex.status}</strong>
                      </div>
                    </div>
                    {ex.status === "PendingApproval" && !isRo && (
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
      )}

      {/* 3. Commission */}
      {activeTab === "commission" && hasFullControl && commissions && (
        <div style={{ display: "flex", flexDirection: "column", gap: 16 }}>
          <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(210px, 1fr))", gap: 14 }}>
            <div style={{ background: "var(--ml-surface-card)", borderRadius: 14, border: "1px solid var(--ml-border)", padding: 18 }}>
              <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>Rent Collected ({commissions.billingPeriod})</div>
              <div className="ml-serif" style={{ fontSize: 28, fontWeight: 700 }}>KES {commissions.totalRentCollectedKes.toLocaleString()}</div>
            </div>
            <div style={{ background: "#FDF0DA", borderRadius: 14, border: "1px solid #F2A93B", padding: 18 }}>
              <div style={{ fontSize: 11, fontWeight: 700, color: "#9A5A0B", textTransform: "uppercase" }}>Manager Commission Earned</div>
              <div className="ml-serif" style={{ fontSize: 28, fontWeight: 700, color: "#0B2545" }}>KES {commissions.totalCommissionEarnedKes.toLocaleString()}</div>
              <div style={{ fontSize: 11, color: "#9A5A0B" }}>Auto-calculated (% of rent or fixed fee)</div>
            </div>
          </div>

          <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20, overflowX: "auto" }}>
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
              <thead>
                <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                  <th style={{ padding: 8 }}>Property / Owner</th>
                  <th style={{ padding: 8 }}>Contract Fee Rule</th>
                  <th style={{ padding: 8 }}>Rent Collected</th>
                  <th style={{ padding: 8 }}>Less Commission</th>
                  <th style={{ padding: 8 }}>Less Expenses</th>
                  <th style={{ padding: 8 }}>Remittance Due</th>
                  <th style={{ padding: 8 }}>Status</th>
                </tr>
              </thead>
              <tbody>
                {commissions.entries.map((c) => (
                  <tr key={c.propertyId} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                    <td style={{ padding: 8 }}><strong>{c.propertyName}</strong><div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>{c.ownerName || "Owner unlinked"}</div></td>
                    <td style={{ padding: 8 }}>
                      {c.contractType === "CollectionOnly"
                        ? "Collection Only (No custody)"
                        : c.commissionModel === "FixedFee"
                          ? `Fixed KES ${c.fixedCommissionAmountKes.toLocaleString()}`
                          : `${c.commissionPercent}% of rent`}
                    </td>
                    <td style={{ padding: 8 }}>KES {c.grossRentCollectedKes.toLocaleString()}</td>
                    <td style={{ padding: 8, fontWeight: 800, color: "#9A5A0B" }}>KES {c.calculatedCommissionKes.toLocaleString()}</td>
                    <td style={{ padding: 8 }}>KES {c.approvedExpensesKes.toLocaleString()}</td>
                    <td style={{ padding: 8, fontWeight: 800, color: "#1F7A4D" }}>KES {c.netRemittanceDueKes.toLocaleString()}</td>
                    <td style={{ padding: 8 }}>{c.remittanceStatus}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* 4. Remittances to Owners */}
      {activeTab === "remittances" && hasFullControl && overview && (
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20, display: "flex", flexDirection: "column", gap: 14 }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10 }}>
            <div>
              <h2 className="ml-serif" style={{ margin: 0, fontSize: 19 }}>Remittances to Owners ({billingPeriod})</h2>
              <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>Rent collected − commission − approved expenses = amount due to owner. Mark paid to send SMS/email statement.</div>
            </div>
            <div style={{ display: "flex", gap: 6, flexWrap: "wrap" }}>
              {fullControlProps.map((p) => (
                <button key={p.propertyId} type="button" disabled={busy} onClick={() => handleGenerateStatement(p.propertyId)} style={{ padding: "8px 12px", borderRadius: 8, border: "none", background: "#0B2545", color: "#fff", fontSize: 11, fontWeight: 700, cursor: "pointer" }}>
                  Generate {p.propertyName} ({billingPeriod})
                </button>
              ))}
            </div>
          </div>

          <div style={{ overflowX: "auto" }}>
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
              <thead>
                <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                  <th style={{ padding: 8 }}>Property / Ref</th>
                  <th style={{ padding: 8 }}>Period</th>
                  <th style={{ padding: 8 }}>Rent Collected</th>
                  <th style={{ padding: 8 }}>Less Commission</th>
                  <th style={{ padding: 8 }}>Less Expenses</th>
                  <th style={{ padding: 8 }}>Amount Due</th>
                  <th style={{ padding: 8 }}>Payment Ref</th>
                </tr>
              </thead>
              <tbody>
                {overview.remittanceStatements.length === 0 ? (
                  <tr><td colSpan={7} style={{ padding: 14, color: "var(--ml-text-secondary)" }}>No owner remittance statements generated yet.</td></tr>
                ) : (
                  overview.remittanceStatements.map((s) => (
                    <tr key={s.id} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                      <td style={{ padding: 8 }}><strong>{s.propertyName}</strong> · {s.statementReference}</td>
                      <td style={{ padding: 8 }}>{s.billingPeriod}</td>
                      <td style={{ padding: 8 }}>KES {s.grossRentCollectedKes.toLocaleString()}</td>
                      <td style={{ padding: 8 }}>KES {s.managementCommissionKes.toLocaleString()}</td>
                      <td style={{ padding: 8 }}>KES {s.approvedExpensesKes.toLocaleString()}</td>
                      <td style={{ padding: 8, fontWeight: 800, color: "#1F7A4D" }}>KES {s.netRemittanceDueKes.toLocaleString()}</td>
                      <td style={{ padding: 8 }}>
                        {s.status === "Paid" ? (
                          <span style={{ color: "#1F7A4D", fontWeight: 700 }}><CheckCircle2 size={12} style={{ verticalAlign: "middle" }} /> Paid ({s.paymentReference})</span>
                        ) : !isRo ? (
                          <div style={{ display: "flex", gap: 4 }}>
                            <input placeholder="M-Pesa / Bank Ref" value={markPaidRefs[s.id] || ""} onChange={(e) => setMarkPaidRefs({ ...markPaidRefs, [s.id]: e.target.value })} style={{ width: 120, padding: "4px 6px", fontSize: 11, borderRadius: 6, border: "1px solid var(--ml-input-border)" }} />
                            <button type="button" onClick={() => handleMarkPaid(s.id)} style={{ padding: "4px 8px", borderRadius: 6, border: "none", background: "#1F7A4D", color: "#fff", fontSize: 11, fontWeight: 700, cursor: "pointer" }}>
                              Mark Paid
                            </button>
                          </div>
                        ) : (
                          <span><Clock size={12} /> {s.status}</span>
                        )}
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* 5. Payouts (Option 2 SpaceKC PayBill) */}
      {activeTab === "payouts" && hasFullControl && overview && (
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20, display: "flex", flexDirection: "column", gap: 14 }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10 }}>
            <div>
              <h2 className="ml-serif" style={{ margin: 0, fontSize: 19 }}>Option 2 Payouts (SpaceKC PayBill → Manager Account)</h2>
              <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
                {option2FullProps.length} Option 2 Full-Control propert{option2FullProps.length === 1 ? "y" : "ies"} active.{" "}
                <Link href="/dashboard/how-you-get-paid" style={{ color: "#9A5A0B", fontWeight: 700 }}>Edit Bank / PayBill Destination →</Link>
              </div>
            </div>
            {!isRo && (
              <button type="button" disabled={busy} onClick={handleRunPayouts} style={{ padding: "9px 14px", borderRadius: 9, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 12, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
                <Play size={13} /> Run Option 2 Payouts
              </button>
            )}
          </div>

          {overview.recentBatches.length === 0 ? (
            <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>No payout batches dispatched yet.</div>
          ) : (
            overview.recentBatches.map((b) => (
              <div key={b.id} style={{ padding: 12, borderRadius: 10, border: "1px solid var(--ml-border)", fontSize: 12 }}>
                <div style={{ display: "flex", justifyContent: "space-between", fontWeight: 700 }}>
                  <span>{b.batchReference} · {b.payoutKind}</span>
                  <span>KES {b.totalNetAmountKes.toLocaleString()} ({new Date(b.executedAtUtc).toLocaleDateString()})</span>
                </div>
                {b.items.map((it) => (
                  <div key={it.id} style={{ fontSize: 11, color: "var(--ml-text-secondary)", marginTop: 4 }}>
                    • {it.recipientName} ({it.destinationType} {it.destinationAccount}): KES {it.netPayoutKes.toLocaleString()} — <strong>{it.status}</strong> {it.providerRef ? `(${it.providerRef})` : ""} {it.holdOrFailureReason || ""}
                  </div>
                ))}
              </div>
            ))
          )}
        </div>
      )}

      {/* Rent Statements (Collection Only View) */}
      {activeTab === "statements" && !hasFullControl && overview && (
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20 }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 12 }}>
            <h2 className="ml-serif" style={{ margin: 0, fontSize: 19 }}>Rent &amp; Owner Statements</h2>
            <Link href="/dashboard/rent/statements" style={{ fontSize: 12, fontWeight: 700, color: "#9A5A0B", textDecoration: "none" }}>
              Open Tenant Statements →
            </Link>
          </div>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
            {overview.remittanceStatements.length} statement{overview.remittanceStatements.length === 1 ? "" : "s"} recorded. Rent goes straight to the owner.
          </div>
        </div>
      )}

      {/* 6. Financial Reports */}
      {activeTab === "reports" && (
        <div style={{ display: "flex", flexDirection: "column", gap: 18 }}>
          <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20, display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 12 }}>
            <div>
              <h2 className="ml-serif" style={{ margin: 0, fontSize: 19 }}>Financial Reports ({billingPeriod})</h2>
              <p style={{ margin: "2px 0 0", fontSize: 12, color: "var(--ml-text-secondary)" }}>
                Owner statements, commission earned, approved expenses, and arrears aging — exportable to PDF &amp; Excel.
              </p>
            </div>
            <div style={{ display: "flex", gap: 8 }}>
              <button type="button" onClick={handleExportExcel} style={{ padding: "9px 14px", borderRadius: 9, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 6 }}>
                <FileSpreadsheet size={14} color="#1F7A4D" /> Download Excel
              </button>
              <button type="button" onClick={handleExportPdf} style={{ padding: "9px 14px", borderRadius: 9, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 6 }}>
                <FileText size={14} color="#9A5A0B" /> Download PDF
              </button>
            </div>
          </div>

          <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(220px, 1fr))", gap: 14 }}>
            <div style={{ background: "var(--ml-surface-card)", borderRadius: 14, border: "1px solid var(--ml-border)", padding: 18 }}>
              <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>Rent Arrears ({arrears?.tenantCount ?? 0} tenants)</div>
              <div className="ml-serif" style={{ fontSize: 26, fontWeight: 700, color: "var(--ml-danger-accent)" }}>KES {(arrears?.totalOutstanding ?? 0).toLocaleString()}</div>
              <Link href="/dashboard/rent/arrears" style={{ fontSize: 12, fontWeight: 700, color: "#9A5A0B", textDecoration: "none" }}>Full Arrears Aging →</Link>
            </div>
            {hasFullControl && (
              <>
                <div style={{ background: "var(--ml-surface-card)", borderRadius: 14, border: "1px solid var(--ml-border)", padding: 18 }}>
                  <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>Commission Earned ({billingPeriod})</div>
                  <div className="ml-serif" style={{ fontSize: 26, fontWeight: 700, color: "#9A5A0B" }}>KES {(commissions?.totalCommissionEarnedKes ?? 0).toLocaleString()}</div>
                </div>
                <div style={{ background: "var(--ml-surface-card)", borderRadius: 14, border: "1px solid var(--ml-border)", padding: 18 }}>
                  <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>Logged Expenses</div>
                  <div className="ml-serif" style={{ fontSize: 26, fontWeight: 700 }}>
                    KES {(overview?.expenses.filter((e) => e.status === "Approved" || e.status === "DeductedInStatement").reduce((s, e) => s + e.amountKes, 0) ?? 0).toLocaleString()}
                  </div>
                </div>
              </>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
