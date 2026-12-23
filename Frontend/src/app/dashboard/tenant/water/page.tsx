"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { api } from "@/lib/api/client";
import type { TenantPortalDashboardDto } from "@/types/domain";
import { Droplets, Copy, Check, QrCode, Zap, ExternalLink } from "lucide-react";

export default function TenantWaterPage() {
  const [data, setData] = useState<TenantPortalDashboardDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [copiedToken, setCopiedToken] = useState<string | null>(null);

  useEffect(() => {
    api.get<TenantPortalDashboardDto>("/api/v1/tenant-portal/dashboard")
      .then(setData)
      .finally(() => setLoading(false));
  }, []);

  const copyToClipboard = (token: string) => {
    navigator.clipboard.writeText(token);
    setCopiedToken(token);
    setTimeout(() => setCopiedToken(null), 2500);
  };

  if (loading) {
    return <div style={{ textAlign: "center", padding: "60px 0", color: "var(--ml-text-secondary)" }}>Loading water meters & tokens...</div>;
  }

  if (!data) return null;

  return (
    <div style={{ display: "flex", flexDirection: "column", gap: 24 }}>
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 12 }}>
        <div>
          <h2 style={{ margin: "0 0 6px", fontSize: 20, fontWeight: 700, color: "var(--ml-text-primary)" }}>
            Prepaid Water & STS Tokens
          </h2>
          <p style={{ margin: 0, fontSize: 13, color: "var(--ml-text-secondary)" }}>
            Track your prepaid meter, generate STS recharge tokens, and monitor water purchases.
          </p>
        </div>
        <Link
          href="/dashboard/tenant/water"
          style={{
            display: "flex",
            alignItems: "center",
            gap: 8,
            padding: "9px 16px",
            background: "var(--ml-panel-cta-bg)",
            color: "#ffffff",
            borderRadius: 8,
            fontSize: 13,
            fontWeight: 600,
            textDecoration: "none",
          }}
        >
          <Zap size={16} /> Purchase Water via Mobile <ExternalLink size={14} />
        </Link>
      </div>

      {/* Meter Card */}
      <div
        style={{
          background: "linear-gradient(135deg, #0B2545 0%, #0B2545 100%)",
          borderRadius: 14,
          padding: 24,
          color: "#ffffff",
          display: "flex",
          justifyContent: "space-between",
          alignItems: "center",
          flexWrap: "wrap",
          gap: 16,
        }}
      >
        <div>
          <span style={{ fontSize: 11, fontWeight: 700, letterSpacing: "0.08em", color: "#F2A93B", textTransform: "uppercase" }}>
            Assigned Prepaid Water Meter
          </span>
          <div style={{ fontSize: 26, fontWeight: 800, marginTop: 4, letterSpacing: "0.04em" }}>
            {data.waterMeterNumber ?? "No Meter Assigned"}
          </div>
          <div style={{ fontSize: 13, color: "#C9D6E5", marginTop: 4 }}>
            Standard STS Compliant Prepaid Meter • Unit {data.unitNumber ?? "N/A"}
          </div>
        </div>

        <div style={{ textAlign: "right" }}>
          <div style={{ fontSize: 12, color: "#C9D6E5" }}>Purchased to Date</div>
          <div style={{ fontSize: 20, fontWeight: 700, color: "#ffffff" }}>
            {data.recentWaterPurchases.reduce((acc, wp) => acc + wp.unitsPurchased, 0).toFixed(2)} m³
          </div>
        </div>
      </div>

      {/* Token History */}
      <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)", overflow: "hidden" }}>
        <div style={{ padding: "16px 20px", borderBottom: "1px solid var(--ml-surface-soft)" }}>
          <h3 style={{ margin: 0, fontSize: 15, fontWeight: 700, color: "var(--ml-text-primary)" }}>
            STS 20-Digit Recharge Token History
          </h3>
        </div>

        {data.recentWaterPurchases.length === 0 ? (
          <div style={{ padding: 32, textAlign: "center", color: "var(--ml-text-dim)", fontSize: 13 }}>
            No water token purchases found.
          </div>
        ) : (
          <div style={{ display: "flex", flexDirection: "column" }}>
            {data.recentWaterPurchases.map((wp, i) => (
              <div
                key={wp.id}
                style={{
                  display: "flex",
                  justifyContent: "space-between",
                  alignItems: "center",
                  padding: "16px 20px",
                  borderBottom: i < data.recentWaterPurchases.length - 1 ? "1px solid var(--ml-surface-soft)" : "none",
                  flexWrap: "wrap",
                  gap: 12,
                }}
              >
                <div>
                  <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
                    <span style={{ fontWeight: 700, fontSize: 14, color: "var(--ml-text-primary)" }}>
                      {wp.unitsPurchased.toFixed(2)} m³ ({wp.unitsPurchased * 1000} Litres)
                    </span>
                    <span style={{ fontSize: 11, background: "var(--ml-surface-soft)", padding: "2px 8px", borderRadius: 4, color: "var(--ml-text-secondary)" }}>
                      {wp.reference}
                    </span>
                  </div>
                  <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 4 }}>
                    {new Date(wp.date).toLocaleString()} • KES {wp.amount.toLocaleString()}
                  </div>
                </div>

                {wp.tokenValue ? (
                  <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
                    <div
                      style={{
                        background: "var(--ml-surface-soft)",
                        padding: "8px 14px",
                        borderRadius: 8,
                        border: "1px solid var(--ml-input-border)",
                        fontFamily: "monospace",
                        fontSize: 14,
                        fontWeight: 700,
                        letterSpacing: "0.08em",
                        color: "var(--ml-text-primary)",
                      }}
                    >
                      {wp.tokenValue}
                    </div>
                    <button
                      onClick={() => copyToClipboard(wp.tokenValue!)}
                      style={{
                        background: copiedToken === wp.tokenValue ? "var(--ml-success)" : "var(--ml-panel-cta-bg)",
                        color: "#ffffff",
                        border: "none",
                        borderRadius: 6,
                        padding: "8px 12px",
                        fontSize: 12,
                        fontWeight: 600,
                        cursor: "pointer",
                        display: "flex",
                        alignItems: "center",
                        gap: 6,
                      }}
                    >
                      {copiedToken === wp.tokenValue ? (
                        <>
                          <Check size={14} /> Copied
                        </>
                      ) : (
                        <>
                          <Copy size={14} /> Copy Token
                        </>
                      )}
                    </button>
                  </div>
                ) : (
                  <span style={{ fontSize: 12, color: "var(--ml-text-dim)" }}>Token pending issuance</span>
                )}
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
}
