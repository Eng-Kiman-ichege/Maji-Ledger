"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import type { TenantPortalDashboardDto } from "@/types/domain";
import { CreditCard, Download, Smartphone, CheckCircle, Clock } from "lucide-react";

export default function TenantRentPage() {
  const [data, setData] = useState<TenantPortalDashboardDto | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    api.get<TenantPortalDashboardDto>("/api/v1/tenant-portal/dashboard")
      .then(setData)
      .finally(() => setLoading(false));
  }, []);

  if (loading) {
    return <div style={{ textAlign: "center", padding: "60px 0", color: "var(--ml-text-secondary)" }}>Loading rent ledger...</div>;
  }

  if (!data) return null;

  return (
    <div style={{ display: "flex", flexDirection: "column", gap: 24 }}>
      <div>
        <h2 style={{ margin: "0 0 6px", fontSize: 20, fontWeight: 700, color: "var(--ml-text-primary)" }}>
          Rent Account & Payment History
        </h2>
        <p style={{ margin: 0, fontSize: 13, color: "var(--ml-text-secondary)" }}>
          Complete record of rent charges, payments received, and current financial standing.
        </p>
      </div>

      {/* Summary Row */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(240px, 1fr))", gap: 16 }}>
        <div style={{ background: "var(--ml-surface-card)", padding: 20, borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", fontWeight: 600 }}>Monthly Agreed Rent</div>
          <div style={{ fontSize: 22, fontWeight: 800, color: "var(--ml-text-primary)", marginTop: 4 }}>
            KES {data.monthlyRent.toLocaleString()}
          </div>
          <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", marginTop: 4 }}>Due by the {data.rentDueDay}th monthly</div>
        </div>

        <div style={{ background: "var(--ml-surface-card)", padding: 20, borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", fontWeight: 600 }}>Total Payments Recorded</div>
          <div style={{ fontSize: 22, fontWeight: 800, color: "var(--ml-success)", marginTop: 4 }}>
            KES {data.totalRentPaid.toLocaleString()}
          </div>
          <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", marginTop: 4 }}>Confirmed ledger receipts</div>
        </div>

        <div style={{ background: "var(--ml-surface-card)", padding: 20, borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", fontWeight: 600 }}>Outstanding Balance</div>
          <div style={{ fontSize: 22, fontWeight: 800, color: data.outstandingBalance > 0 ? "var(--ml-danger-accent)" : "var(--ml-success)", marginTop: 4 }}>
            KES {data.outstandingBalance.toLocaleString()}
          </div>
          <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", marginTop: 4 }}>
            {data.outstandingBalance > 0 ? "Arrears due immediately" : "Account in good standing"}
          </div>
        </div>
      </div>

      {/* Paybill Instructions Box */}
      <div style={{ background: "var(--ml-surface-tint)", border: "1px solid var(--ml-border)", borderRadius: 12, padding: 20 }}>
        <h3 style={{ margin: "0 0 10px", fontSize: 15, fontWeight: 700, color: "var(--ml-text-primary)", display: "flex", alignItems: "center", gap: 8 }}>
          <Smartphone size={18} color="var(--ml-accent-link)" /> How to Pay via M-Pesa Paybill
        </h3>
        <p style={{ margin: "0 0 12px", fontSize: 13, color: "var(--ml-text-secondary)" }}>
          All rent payments should be made using the automated Paybill. Your account will update within seconds of payment.
        </p>
        <div style={{ display: "flex", gap: 24, flexWrap: "wrap", fontSize: 13 }}>
          <div><strong>Business Number:</strong> <span style={{ color: "var(--ml-accent-link)", fontWeight: 700 }}>400200</span></div>
          <div><strong>Account Number:</strong> <span style={{ color: "var(--ml-accent-link)", fontWeight: 700 }}>{data.tenancyReference ?? data.unitNumber ?? "RENT"}</span></div>
        </div>
      </div>

      {/* Payment History Table */}
      <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)", overflow: "hidden" }}>
        <div style={{ padding: "16px 20px", borderBottom: "1px solid var(--ml-surface-soft)" }}>
          <h3 style={{ margin: 0, fontSize: 15, fontWeight: 700, color: "var(--ml-text-primary)" }}>Confirmed Payment History</h3>
        </div>
        {data.recentPayments.length === 0 ? (
          <div style={{ padding: 32, textAlign: "center", color: "var(--ml-text-dim)", fontSize: 13 }}>No payment records found.</div>
        ) : (
          <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 13 }}>
            <thead>
              <tr style={{ background: "var(--ml-surface-tint)", textAlign: "left", color: "var(--ml-text-secondary)", borderBottom: "1px solid var(--ml-border)" }}>
                <th style={{ padding: "10px 16px" }}>Payment Ref</th>
                <th style={{ padding: "10px 16px" }}>Receipt #</th>
                <th style={{ padding: "10px 16px" }}>Date</th>
                <th style={{ padding: "10px 16px" }}>Method</th>
                <th style={{ padding: "10px 16px", textAlign: "right" }}>Amount</th>
              </tr>
            </thead>
            <tbody>
              {data.recentPayments.map((p) => (
                <tr key={p.id} style={{ borderBottom: "1px solid var(--ml-surface-soft)" }}>
                  <td style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-primary)" }}>{p.reference}</td>
                  <td style={{ padding: "12px 16px", color: "var(--ml-text-secondary)" }}>{p.receiptNumber ?? "—"}</td>
                  <td style={{ padding: "12px 16px", color: "var(--ml-text-secondary)" }}>{new Date(p.paidAt).toLocaleDateString()}</td>
                  <td style={{ padding: "12px 16px", color: "var(--ml-text-secondary)" }}>{p.method}</td>
                  <td style={{ padding: "12px 16px", textAlign: "right", fontWeight: 700, color: "var(--ml-success)" }}>
                    KES {p.amount.toLocaleString()}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
    </div>
  );
}
