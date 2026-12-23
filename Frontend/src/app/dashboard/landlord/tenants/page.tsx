"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { api } from "@/lib/api/client";
import type { LandlordPortalPropertyDto, TenancySummaryDto } from "@/types/domain";
import {
  Users,
  Search,
  Phone,
  Mail,
  Building2,
  CheckCircle2,
  ArrowRight,
  ShieldCheck,
  Calendar,
  CreditCard,
  FileText,
  UserCheck,
} from "lucide-react";

function formatKes(n: number) {
  if (n >= 1_000_000) return `KES ${(n / 1_000_000).toFixed(1)}M`;
  if (n >= 1_000) return `KES ${(n / 1_000).toFixed(0)}K`;
  return `KES ${(n || 0).toLocaleString("en-KE", { minimumFractionDigits: 0, maximumFractionDigits: 0 })}`;
}

function formatKesFull(n: number) {
  return `KES ${(n || 0).toLocaleString("en-KE", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
}

export default function LandlordTenantsPage() {
  const [properties, setProperties] = useState<LandlordPortalPropertyDto[]>([]);
  const [selectedPropertyId, setSelectedPropertyId] = useState<string>("");
  const [tenancies, setTenancies] = useState<TenancySummaryDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [search, setSearch] = useState("");

  useEffect(() => {
    api.get<LandlordPortalPropertyDto[]>("/api/v1/landlord-portal/properties")
      .then((props) => setProperties(props || []))
      .catch(() => {});
  }, []);

  useEffect(() => {
    let active = true;
    async function load() {
      setLoading(true);
      try {
        const url = selectedPropertyId
          ? `/api/v1/tenancies?propertyId=${selectedPropertyId}`
          : "/api/v1/tenancies";
        const res = await api.get<TenancySummaryDto[]>(url);
        if (active) setTenancies(res || []);
      } catch (err) {
        console.error(err);
      } finally {
        if (active) setLoading(false);
      }
    }
    load();
    return () => { active = false; };
  }, [selectedPropertyId]);

  const filtered = tenancies.filter((t) => {
    const s = search.toLowerCase();
    const tenantName = t.primaryTenant?.fullName || "";
    const tenantPhone = t.primaryTenant?.phoneNumber || "";
    return (
      tenantName.toLowerCase().includes(s) ||
      tenantPhone.includes(s) ||
      (t.unitNumber && t.unitNumber.toLowerCase().includes(s)) ||
      (t.propertyName && t.propertyName.toLowerCase().includes(s)) ||
      (t.tenancyReference && t.tenancyReference.toLowerCase().includes(s))
    );
  });

  const totalTenancies = tenancies.length;
  const activeTenancies = tenancies.filter((t) => t.status === "Active").length;
  const totalMonthlyLeased = tenancies.reduce((acc, t) => acc + (t.monthlyRent || 0), 0);
  const totalDeposits = tenancies.reduce((acc, t) => acc + (t.securityDeposit || 0), 0);

  return (
    <div style={{ display: "flex", flexDirection: "column", gap: 24, paddingBottom: 40 }}>
      {/* ── HERO BANNER ── */}
      <div
        style={{
          background: "linear-gradient(135deg, #071A33 0%, #0B2545 55%, #12345C 100%)",
          borderRadius: 20,
          padding: "32px 36px",
          position: "relative",
          overflow: "hidden",
          color: "#ffffff",
          boxShadow: "0 10px 30px -10px rgba(67, 56, 202, 0.4)",
        }}
      >
        <div style={{ position: "absolute", right: -50, top: -50, width: 220, height: 220, borderRadius: "50%", background: "rgba(255,255,255,0.06)", pointerEvents: "none" }} />
        <div style={{ position: "absolute", right: 80, bottom: -60, width: 160, height: 160, borderRadius: "50%", background: "rgba(255,255,255,0.08)", pointerEvents: "none" }} />

        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", flexWrap: "wrap", gap: 16, position: "relative" }}>
          <div>
            <div style={{ display: "flex", alignItems: "center", gap: 10, marginBottom: 8 }}>
              <div style={{ background: "rgba(255,255,255,0.15)", borderRadius: 8, padding: "5px 12px", fontSize: 11, fontWeight: 700, letterSpacing: "0.08em", textTransform: "uppercase" }}>
                🏢 PropertyLedger
              </div>
              <div style={{ background: "rgba(242,169,59,0.22)", borderRadius: 6, padding: "4px 10px", fontSize: 11, fontWeight: 800, border: "1px solid rgba(255,255,255,0.2)" }}>
                Tenancy & Leases
              </div>
            </div>
            <h1 style={{ fontSize: "clamp(22px, 3vw, 30px)", fontWeight: 900, margin: "0 0 6px", letterSpacing: "-0.5px" }}>
              Tenants & Lease Registry
            </h1>
            <p style={{ fontSize: 14, color: "rgba(255,255,255,0.75)", margin: 0 }}>
              Resident contact directories, lease agreements, security deposits, and tenancy status tracking.
            </p>
          </div>

          <div style={{ display: "flex", gap: 10 }}>
            <Link
              href="/dashboard/landlord/rent"
              style={{
                display: "inline-flex",
                alignItems: "center",
                gap: 6,
                padding: "10px 16px",
                background: "rgba(255,255,255,0.15)",
                border: "1px solid rgba(255,255,255,0.3)",
                borderRadius: 10,
                color: "#ffffff",
                fontSize: 13,
                fontWeight: 700,
                textDecoration: "none",
                backdropFilter: "blur(8px)",
              }}
            >
              <CreditCard size={15} /> Rent Collections
            </Link>
          </div>
        </div>

        {/* Quick stat pills */}
        <div style={{ display: "flex", gap: 14, marginTop: 24, flexWrap: "wrap", position: "relative" }}>
          {[
            { label: "Total Leases", value: totalTenancies, icon: "👥" },
            { label: "Active Leases", value: activeTenancies, icon: "✅" },
            { label: "Monthly Leased Value", value: formatKes(totalMonthlyLeased), icon: "💰" },
            { label: "Security Deposits Held", value: formatKes(totalDeposits), icon: "🛡️" },
          ].map((s) => (
            <div
              key={s.label}
              style={{
                background: "rgba(255,255,255,0.1)",
                backdropFilter: "blur(8px)",
                border: "1px solid rgba(255,255,255,0.15)",
                borderRadius: 12,
                padding: "8px 16px",
                display: "flex",
                flexDirection: "column",
                gap: 2,
                minWidth: 120,
              }}
            >
              <span style={{ fontSize: 9, fontWeight: 700, letterSpacing: "0.08em", textTransform: "uppercase", color: "rgba(255,255,255,0.6)" }}>
                {s.icon} {s.label}
              </span>
              <span style={{ fontSize: 20, fontWeight: 900, lineHeight: 1.2 }}>{s.value}</span>
            </div>
          ))}
        </div>
      </div>

      {/* ── FILTER & SEARCH BAR ── */}
      <div
        style={{
          background: "var(--ml-surface-card)",
          borderRadius: 14,
          padding: "16px 20px",
          border: "1px solid var(--ml-border)",
          boxShadow: "0 2px 10px -2px rgba(0,0,0,0.04)",
          display: "flex",
          justifyContent: "space-between",
          alignItems: "center",
          flexWrap: "wrap",
          gap: 14,
        }}
      >
        <div style={{ display: "flex", gap: 10, alignItems: "center", flexWrap: "wrap", flex: 1 }}>
          <div style={{ position: "relative", minWidth: 280, flex: 1 }}>
            <Search size={15} color="var(--ml-text-dim)" style={{ position: "absolute", left: 12, top: "50%", transform: "translateY(-50%)" }} />
            <input
              type="text"
              placeholder="Search by tenant name, phone, unit number, reference..."
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              style={{
                width: "100%",
                padding: "9px 14px 9px 36px",
                borderRadius: 8,
                border: "1.5px solid var(--ml-border)",
                fontSize: 13,
                outline: "none",
                background: "var(--ml-surface-tint)",
                color: "var(--ml-text-primary)",
                boxSizing: "border-box",
              }}
            />
          </div>

          <div style={{ display: "flex", alignItems: "center", gap: 6 }}>
            <Building2 size={15} color="var(--ml-accent-link)" />
            <select
              value={selectedPropertyId}
              onChange={(e) => setSelectedPropertyId(e.target.value)}
              style={{
                padding: "8px 12px",
                borderRadius: 8,
                border: "1.5px solid var(--ml-border)",
                fontSize: 13,
                background: "var(--ml-surface-tint)",
                color: "var(--ml-text-primary)",
                outline: "none",
                cursor: "pointer",
              }}
            >
              <option value="">All Properties ({properties.length})</option>
              {properties.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.name}
                </option>
              ))}
            </select>
          </div>
        </div>

        <div style={{ fontSize: 13, color: "var(--ml-text-secondary)", fontWeight: 600 }}>
          Showing <span style={{ color: "var(--ml-text-primary)", fontWeight: 800 }}>{filtered.length}</span> tenancies
        </div>
      </div>

      {/* ── TENANTS TABLE ── */}
      {loading ? (
        <div style={{ padding: 60, textAlign: "center", background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)" }}>
          <div style={{ width: 44, height: 44, borderRadius: "50%", border: "3px solid var(--ml-surface-soft)", borderTopColor: "var(--ml-accent-link)", animation: "spin 0.8s linear infinite", margin: "0 auto 14px" }} />
          <p style={{ color: "var(--ml-accent-link)", fontWeight: 700, margin: 0 }}>Loading tenant records...</p>
          <style>{`@keyframes spin{to{transform:rotate(360deg)}}`}</style>
        </div>
      ) : filtered.length === 0 ? (
        <div style={{ padding: 60, textAlign: "center", background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)" }}>
          <div style={{ width: 64, height: 64, borderRadius: 16, background: "var(--ml-surface-soft)", display: "flex", alignItems: "center", justifyContent: "center", margin: "0 auto 16px" }}>
            <Users size={32} color="var(--ml-accent-link)" />
          </div>
          <h3 style={{ fontSize: 18, fontWeight: 800, color: "var(--ml-text-primary)", marginBottom: 6 }}>No Tenancies Found</h3>
          <p style={{ fontSize: 13, color: "var(--ml-text-secondary)", maxWidth: 420, margin: "0 auto" }}>
            No tenants match the current search or property filter.
          </p>
        </div>
      ) : (
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", overflow: "hidden", boxShadow: "0 4px 20px -4px rgba(0,0,0,0.05)" }}>
          <table style={{ width: "100%", borderCollapse: "collapse", textAlign: "left", fontSize: 13 }}>
            <thead>
              <tr style={{ background: "var(--ml-surface-tint)", borderBottom: "1.5px solid var(--ml-border)" }}>
                <th style={{ padding: "14px 18px", fontSize: 11, fontWeight: 800, color: "var(--ml-text-secondary)", textTransform: "uppercase", letterSpacing: "0.06em" }}>
                  Tenant Information
                </th>
                <th style={{ padding: "14px 18px", fontSize: 11, fontWeight: 800, color: "var(--ml-text-secondary)", textTransform: "uppercase", letterSpacing: "0.06em" }}>
                  Unit & Property
                </th>
                <th style={{ padding: "14px 18px", fontSize: 11, fontWeight: 800, color: "var(--ml-text-secondary)", textTransform: "uppercase", letterSpacing: "0.06em" }}>
                  Contact Numbers
                </th>
                <th style={{ padding: "14px 18px", fontSize: 11, fontWeight: 800, color: "var(--ml-text-secondary)", textTransform: "uppercase", letterSpacing: "0.06em" }}>
                  Agreed Rent
                </th>
                <th style={{ padding: "14px 18px", fontSize: 11, fontWeight: 800, color: "var(--ml-text-secondary)", textTransform: "uppercase", letterSpacing: "0.06em" }}>
                  Lease Timeline
                </th>
                <th style={{ padding: "14px 18px", fontSize: 11, fontWeight: 800, color: "var(--ml-text-secondary)", textTransform: "uppercase", letterSpacing: "0.06em" }}>
                  Status
                </th>
                <th style={{ padding: "14px 18px", fontSize: 11, fontWeight: 800, color: "var(--ml-text-secondary)", textTransform: "uppercase", letterSpacing: "0.06em" }}>
                  Action
                </th>
              </tr>
            </thead>
            <tbody>
              {filtered.map((t, idx) => {
                const colors = ["#2563EB", "#3B82F6", "#1F7A4D", "#9A5A0B", "#F2A93B"];
                const col = colors[idx % colors.length];
                const tenantInitial = (t.primaryTenant?.fullName || "T")[0].toUpperCase();

                return (
                  <tr
                    key={t.id}
                    style={{ borderBottom: "1px solid var(--ml-surface-soft)", transition: "background 0.15s ease" }}
                    onMouseEnter={(e) => (e.currentTarget.style.background = "var(--ml-surface-tint)")}
                    onMouseLeave={(e) => (e.currentTarget.style.background = "transparent")}
                  >
                    <td style={{ padding: "14px 18px" }}>
                      <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
                        <div
                          style={{
                            width: 38,
                            height: 38,
                            borderRadius: "50%",
                            background: `${col}15`,
                            border: `1.5px solid ${col}35`,
                            display: "flex",
                            alignItems: "center",
                            justifyContent: "center",
                            fontWeight: 800,
                            fontSize: 14,
                            color: col,
                            flexShrink: 0,
                          }}
                        >
                          {tenantInitial}
                        </div>
                        <div>
                          <div style={{ fontWeight: 800, color: "var(--ml-text-primary)", fontSize: 14 }}>
                            {t.primaryTenant?.fullName || "Tenant"}
                          </div>
                          <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", fontFamily: "monospace" }}>
                            Ref: {t.tenancyReference || "N/A"}
                          </div>
                        </div>
                      </div>
                    </td>
                    <td style={{ padding: "14px 18px" }}>
                      <div style={{ fontWeight: 700, color: "var(--ml-text-primary)" }}>Unit {t.unitNumber}</div>
                      <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
                        {t.propertyName} • {t.buildingName || "Main Block"}
                      </div>
                    </td>
                    <td style={{ padding: "14px 18px" }}>
                      <div style={{ display: "flex", alignItems: "center", gap: 6, fontSize: 13, color: "var(--ml-text-secondary)", fontWeight: 600 }}>
                        <Phone size={13} color="var(--ml-accent-link)" />
                        <span>{t.primaryTenant?.phoneNumber || "—"}</span>
                      </div>
                      {t.primaryTenant?.email && (
                        <div style={{ display: "flex", alignItems: "center", gap: 6, fontSize: 11, color: "var(--ml-text-secondary)", marginTop: 2 }}>
                          <Mail size={11} color="var(--ml-text-dim)" />
                          <span>{t.primaryTenant.email}</span>
                        </div>
                      )}
                    </td>
                    <td style={{ padding: "14px 18px" }}>
                      <div style={{ fontWeight: 800, color: "var(--ml-text-primary)", fontSize: 14 }}>
                        {formatKesFull(t.monthlyRent)}
                      </div>
                      <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>
                        Dep: {formatKes(t.securityDeposit)}
                      </div>
                    </td>
                    <td style={{ padding: "14px 18px" }}>
                      <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", fontWeight: 600 }}>
                        {new Date(t.startDate).toLocaleDateString("en-KE", { month: "short", day: "numeric", year: "numeric" })}
                      </div>
                      <div style={{ fontSize: 11, color: "var(--ml-text-dim)" }}>
                        {t.expectedEndDate ? `Until ${new Date(t.expectedEndDate).toLocaleDateString("en-KE", { month: "short", day: "numeric", year: "numeric" })}` : "Ongoing month-to-month"}
                      </div>
                    </td>
                    <td style={{ padding: "14px 18px" }}>
                      <span
                        style={{
                          display: "inline-flex",
                          alignItems: "center",
                          gap: 4,
                          background: t.status === "Active" ? "var(--ml-success-bg)" : "var(--ml-surface-tint)",
                          color: t.status === "Active" ? "var(--ml-success)" : "var(--ml-text-secondary)",
                          padding: "4px 10px",
                          borderRadius: 20,
                          fontSize: 12,
                          fontWeight: 700,
                          border: t.status === "Active" ? "1px solid var(--ml-success-border)" : "1px solid var(--ml-border)",
                        }}
                      >
                        <CheckCircle2 size={11} /> {t.status}
                      </span>
                    </td>
                    <td style={{ padding: "14px 18px" }}>
                      <Link
                        href={`/dashboard/landlord/tenants/${t.id}`}
                        style={{
                          display: "inline-flex",
                          alignItems: "center",
                          gap: 5,
                          padding: "6px 12px",
                          borderRadius: 8,
                          background: "var(--ml-surface-soft)",
                          color: "var(--ml-text-primary)",
                          fontSize: 12,
                          fontWeight: 700,
                          textDecoration: "none",
                          border: "1px solid var(--ml-input-border)",
                        }}
                      >
                        <span>Details</span>
                        <ArrowRight size={12} />
                      </Link>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
