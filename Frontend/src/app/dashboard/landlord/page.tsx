"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { api } from "@/lib/api/client";
import type { LandlordPortalDashboardDto, LandlordPortalPropertyDto } from "@/types/domain";
import {
  Building2, Users, CreditCard, Wrench, AlertCircle, TrendingUp, TrendingDown,
  ArrowUpRight, Bell, Home, BarChart2, CheckCircle, AlertTriangle, ChevronRight, Droplets,
} from "lucide-react";

function formatKes(n: number) {
  if (n >= 1_000_000) return `KES ${(n / 1_000_000).toFixed(1)}M`;
  if (n >= 1_000) return `KES ${(n / 1_000).toFixed(0)}K`;
  return `KES ${(n || 0).toLocaleString("en-KE", { minimumFractionDigits: 0, maximumFractionDigits: 0 })}`;
}
function formatKesFull(n: number) {
  return `KES ${(n || 0).toLocaleString("en-KE", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
}

/** Minimal SVG bar chart – no external deps */
function MiniBarChart({ values, color = "var(--ml-accent-link)" }: { values: number[]; color?: string }) {
  const max = Math.max(...values, 1);
  const w = 180; const h = 56; const gap = 4;
  const bw = (w - gap * (values.length - 1)) / values.length;
  return (
    <svg width={w} height={h} style={{ display: "block" }}>
      {values.map((v, i) => {
        const bh = Math.max(4, (v / max) * (h - 4));
        return (
          <rect
            key={i}
            x={i * (bw + gap)}
            y={h - bh}
            width={bw}
            height={bh}
            rx={3}
            fill={i === values.length - 1 ? color : `${color}55`}
          />
        );
      })}
    </svg>
  );
}

/** Donut chart */
function DonutChart({ pct, color, size = 80 }: { pct: number; color: string; size?: number }) {
  const r = (size - 12) / 2;
  const circ = 2 * Math.PI * r;
  const fill = Math.min(pct / 100, 1) * circ;
  return (
    <svg width={size} height={size}>
      <circle cx={size / 2} cy={size / 2} r={r} fill="none" stroke="var(--ml-border)" strokeWidth={8} />
      <circle
        cx={size / 2} cy={size / 2} r={r} fill="none"
        stroke={color} strokeWidth={8}
        strokeDasharray={`${fill} ${circ}`}
        strokeLinecap="round"
        transform={`rotate(-90 ${size / 2} ${size / 2})`}
      />
      <text x={size / 2} y={size / 2 + 1} textAnchor="middle" dominantBaseline="middle"
        style={{ fontSize: 13, fontWeight: 800, fill: "var(--ml-text-primary)" }}>
        {pct.toFixed(0)}%
      </text>
    </svg>
  );
}

export default function LandlordDashboardPage() {
  const [dashboard, setDashboard] = useState<LandlordPortalDashboardDto | null>(null);
  const [properties, setProperties] = useState<LandlordPortalPropertyDto[]>([]);
  const [selectedPropertyId, setSelectedPropertyId] = useState<string>("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  const loadDashboardOnly = async (propId?: string) => {
    setLoading(true); setError("");
    try {
      const url = propId && propId !== "all"
        ? `/api/v1/landlord-portal/dashboard?propertyId=${propId}`
        : "/api/v1/landlord-portal/dashboard";
      const dashRes = await api.get<LandlordPortalDashboardDto>(url);
      setDashboard(dashRes);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Failed to load dashboard data");
    } finally { setLoading(false); }
  };

  useEffect(() => {
    let active = true;
    async function init() {
      setLoading(true);
      setError("");
      try {
        const [dashRes, propsRes] = await Promise.all([
          api.get<LandlordPortalDashboardDto>("/api/v1/landlord-portal/dashboard"),
          api.get<LandlordPortalPropertyDto[]>("/api/v1/landlord-portal/properties"),
        ]);
        if (!active) return;
        setDashboard(dashRes);
        setProperties(propsRes || []);
      } catch (err: unknown) {
        if (active) setError(err instanceof Error ? err.message : "Failed to load dashboard data");
      } finally {
        if (active) setLoading(false);
      }
    }
    init();
    return () => { active = false; };
  }, []);

  if (loading && !dashboard) {
    return (
      <div style={{ minHeight: "60vh", display: "flex", alignItems: "center", justifyContent: "center" }}>
        <div style={{ textAlign: "center" }}>
          <div style={{
            width: 56, height: 56, borderRadius: "50%",
            background: "linear-gradient(135deg, #0B2545, #12345C)",
            display: "flex", alignItems: "center", justifyContent: "center",
            margin: "0 auto 16px", animation: "spin 1s linear infinite",
          }}>
            <Building2 size={24} color="white" />
          </div>
          <p style={{ color: "var(--ml-text-secondary)", fontWeight: 600 }}>Loading your portfolio...</p>
        </div>
      </div>
    );
  }

  if (error && !dashboard) {
    return (
      <div style={{ background: "linear-gradient(135deg, var(--ml-danger-bg), var(--ml-danger-bg))", border: "1px solid var(--ml-danger-border)", borderRadius: 16, padding: 32, color: "var(--ml-danger)", textAlign: "center" }}>
        <AlertCircle size={32} style={{ marginBottom: 12, color: "var(--ml-danger-accent)" }} />
        <h3 style={{ fontSize: 18, fontWeight: 800, marginBottom: 8 }}>Unable to Load Portal</h3>
        <p style={{ fontSize: 14, color: "var(--ml-danger)" }}>{error}</p>
      </div>
    );
  }

  const pStats = dashboard?.propertyStats;
  const rStats = dashboard?.rentStats;
  const wStats = dashboard?.waterStats;
  const mStats = dashboard?.maintenanceStats;
  const occupancyRate = pStats?.occupancyRate ?? 0;
  const collectionRate = rStats && rStats.monthlyExpectedRent > 0
    ? (rStats.monthlyCollected / rStats.monthlyExpectedRent) * 100 : 0;

  const rentBars = [
    0,
    0,
    0,
    0,
    0,
    0,
    rStats?.monthlyCollected && rStats?.monthlyExpectedRent
      ? Math.min(100, Math.round((rStats.monthlyCollected / rStats.monthlyExpectedRent) * 100))
      : 0,
  ];

  return (
    <div className="dashboard-page-container" style={{ display: "flex", flexDirection: "column", gap: 24, padding: "28px 32px" }}>

      {/* ── Hero Welcome Banner ── */}
      <div className="responsive-hero" style={{
        background: "linear-gradient(135deg, #071A33 0%, #0B2545 55%, #12345C 100%)",
        borderRadius: 20,
        padding: "28px 32px",
        color: "#ffffff",
        position: "relative",
        overflow: "hidden",
      }}>
        {/* Background decoration */}
        <div style={{ position: "absolute", top: -40, right: -40, width: 200, height: 200, borderRadius: "50%", background: "rgba(255,255,255,0.05)" }} />
        <div style={{ position: "absolute", bottom: -60, right: 80, width: 160, height: 160, borderRadius: "50%", background: "rgba(255,255,255,0.04)" }} />
        <div style={{ position: "absolute", top: 20, right: 160, width: 80, height: 80, borderRadius: "50%", background: "rgba(255,255,255,0.06)" }} />

        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", flexWrap: "wrap", gap: 20, position: "relative", zIndex: 1 }}>
          <div>
            <div style={{ display: "flex", alignItems: "center", gap: 10, marginBottom: 8 }}>
              <div style={{ background: "rgba(255,255,255,0.15)", borderRadius: 10, padding: "6px 12px", fontSize: 11, fontWeight: 700, letterSpacing: "0.08em", textTransform: "uppercase" }}>
                🏢 Property Owner Portal
              </div>
              {(dashboard?.unreadNotifications || 0) > 0 && (
                <Link href="/dashboard/landlord/notifications" style={{
                  background: "#F2A93B", color: "var(--ml-on-amber)",
                  borderRadius: 8, padding: "4px 10px", fontSize: 11, fontWeight: 800,
                  textDecoration: "none", display: "flex", alignItems: "center", gap: 4,
                }}>
                  <Bell size={12} /> {dashboard?.unreadNotifications} New
                </Link>
              )}
            </div>
            <h1 style={{ fontSize: "clamp(22px, 3vw, 32px)", fontWeight: 900, margin: "0 0 6px", letterSpacing: "-0.5px" }}>
              Welcome back, {dashboard?.ownerName || "Landlord"} 👋
            </h1>
            <p style={{ fontSize: 14, color: "rgba(255,255,255,0.7)", margin: 0 }}>
              {new Date().toLocaleDateString("en-KE", { weekday: "long", year: "numeric", month: "long", day: "numeric" })} • Portfolio Executive Overview
            </p>
          </div>

          <div style={{ display: "flex", alignItems: "center", gap: 12, flexWrap: "wrap" }}>
            <select
              value={selectedPropertyId}
              onChange={(e) => { setSelectedPropertyId(e.target.value); loadDashboardOnly(e.target.value); }}
              style={{
                padding: "10px 16px", borderRadius: 10,
                background: "rgba(255,255,255,0.15)", color: "#ffffff",
                border: "1px solid rgba(255,255,255,0.3)", fontSize: 13, fontWeight: 600,
                cursor: "pointer", backdropFilter: "blur(8px)", outline: "none",
              }}
            >
              <option value="" style={{ color: "var(--ml-text-primary)", background: "var(--ml-surface-card)" }}>All Properties</option>
              {properties.map((p) => (
                <option key={p.id} value={p.id} style={{ color: "var(--ml-text-primary)", background: "var(--ml-surface-card)" }}>{p.name}</option>
              ))}
            </select>
          </div>
        </div>

        {/* Quick stat pills */}
        <div className="responsive-stat-strip" style={{ display: "flex", gap: 12, marginTop: 24, flexWrap: "wrap", position: "relative", zIndex: 1 }}>
          {[
            { label: "Properties", value: pStats?.totalProperties || 0, icon: "🏢" },
            { label: "Total Units", value: pStats?.totalApartments || 0, icon: "🚪" },
            { label: "Occupied", value: pStats?.occupiedApartments || 0, icon: "✅" },
            { label: "Vacant", value: pStats?.vacantApartments || 0, icon: "⭕" },
          ].map((s) => (
            <div key={s.label} className="responsive-stat-pill" style={{
              background: "rgba(255,255,255,0.12)", backdropFilter: "blur(8px)",
              borderRadius: 10, padding: "10px 16px",
              border: "1px solid rgba(255,255,255,0.2)",
            }}>
              <div style={{ fontSize: 10, color: "rgba(255,255,255,0.65)", textTransform: "uppercase", letterSpacing: "0.06em", fontWeight: 700 }}>{s.icon} {s.label}</div>
              <div style={{ fontSize: 22, fontWeight: 900, lineHeight: 1.2 }}>{s.value}</div>
            </div>
          ))}
        </div>
      </div>

      {/* ── 4-Card KPI Row ── */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(240px, 1fr))", gap: 18 }}>

        {/* Occupancy Card */}
        <div style={{
          background: "var(--ml-surface-card)", borderRadius: 18, padding: "22px 24px",
          border: "1px solid var(--ml-border)",
          boxShadow: "0 4px 24px -4px rgba(11,37,69,0.12), 0 1px 2px rgba(0,0,0,0.04)",
          display: "flex", flexDirection: "column", gap: 16,
        }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start" }}>
            <div>
              <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-accent-link)", textTransform: "uppercase", letterSpacing: "0.07em" }}>Occupancy Rate</div>
              <div style={{ fontSize: 32, fontWeight: 900, color: "var(--ml-text-primary)", lineHeight: 1.1, marginTop: 4 }}>
                {occupancyRate.toFixed(1)}%
              </div>
              <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 4 }}>
                {pStats?.occupiedApartments || 0} / {pStats?.totalApartments || 0} units filled
              </div>
            </div>
            <DonutChart pct={occupancyRate} color="var(--ml-accent-link)" size={72} />
          </div>
          <div style={{ background: "var(--ml-surface-soft)", borderRadius: 8, height: 6, overflow: "hidden" }}>
            <div style={{ background: "linear-gradient(90deg, #12345C, #12345C)", height: "100%", width: `${Math.min(occupancyRate, 100)}%`, borderRadius: 8, transition: "width 0.8s ease" }} />
          </div>
          <Link href="/dashboard/landlord/apartments" style={{ display: "flex", alignItems: "center", gap: 4, fontSize: 12, fontWeight: 600, color: "var(--ml-accent-link)", textDecoration: "none" }}>
            View all units <ArrowUpRight size={14} />
          </Link>
        </div>

        {/* Rent Collection Card */}
        <div style={{
          background: "var(--ml-surface-card)", borderRadius: 18, padding: "22px 24px",
          border: "1px solid var(--ml-border)",
          boxShadow: "0 4px 24px -4px rgba(16, 185, 129, 0.12), 0 1px 2px rgba(0,0,0,0.04)",
        }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", marginBottom: 12 }}>
            <div>
              <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-success)", textTransform: "uppercase", letterSpacing: "0.07em" }}>Rent Collected</div>
              <div style={{ fontSize: 28, fontWeight: 900, color: "var(--ml-text-primary)", lineHeight: 1.1, marginTop: 4 }}>
                {formatKes(rStats?.monthlyCollected || 0)}
              </div>
              <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 4 }}>
                of {formatKesFull(rStats?.monthlyExpectedRent || 0)} expected
              </div>
            </div>
            <div style={{
              width: 44, height: 44, borderRadius: 12,
              background: "linear-gradient(135deg, #1F7A4D, #1F7A4D)",
              display: "flex", alignItems: "center", justifyContent: "center",
              boxShadow: "0 4px 12px rgba(16, 185, 129, 0.35)",
            }}>
              <TrendingUp size={22} color="white" />
            </div>
          </div>
          <MiniBarChart values={rentBars} color="var(--ml-success)" />
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginTop: 10 }}>
            <span style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>{collectionRate.toFixed(0)}% collection rate</span>
            <Link href="/dashboard/landlord/rent" style={{ fontSize: 12, fontWeight: 600, color: "var(--ml-success)", textDecoration: "none", display: "flex", alignItems: "center", gap: 3 }}>
              Collections <ArrowUpRight size={13} />
            </Link>
          </div>
        </div>

        {/* Arrears Warning Card */}
        <div style={{
          background: (rStats?.totalArrears || 0) > 0
            ? "linear-gradient(135deg, var(--ml-cream), #fff)"
            : "var(--ml-surface-card)",
          borderRadius: 18, padding: "22px 24px",
          border: `1px solid ${(rStats?.totalArrears || 0) > 0 ? "#F2A93B" : "var(--ml-border)"}`,
          boxShadow: "0 4px 24px -4px rgba(249, 115, 22, 0.1), 0 1px 2px rgba(0,0,0,0.04)",
        }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", marginBottom: 12 }}>
            <div>
              <div style={{ fontSize: 11, fontWeight: 700, color: (rStats?.totalArrears || 0) > 0 ? "var(--ml-amber-text)" : "var(--ml-text-secondary)", textTransform: "uppercase", letterSpacing: "0.07em" }}>
                {(rStats?.totalArrears || 0) > 0 ? "⚠ Outstanding Arrears" : "Rent Arrears"}
              </div>
              <div style={{ fontSize: 28, fontWeight: 900, color: (rStats?.totalArrears || 0) > 0 ? "var(--ml-danger-accent)" : "var(--ml-text-primary)", lineHeight: 1.1, marginTop: 4 }}>
                {formatKes(rStats?.totalArrears || 0)}
              </div>
              <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 4 }}>
                {rStats?.tenantsWithArrears || 0} tenants in arrears
              </div>
            </div>
            <div style={{
              width: 44, height: 44, borderRadius: 12,
              background: (rStats?.totalArrears || 0) > 0
                ? "linear-gradient(135deg, var(--ml-danger-accent), #F2A93B)"
                : "linear-gradient(135deg, #1F7A4D, #1F7A4D)",
              display: "flex", alignItems: "center", justifyContent: "center",
              boxShadow: `0 4px 12px ${(rStats?.totalArrears || 0) > 0 ? "rgba(239,68,68,0.35)" : "rgba(34,197,94,0.3)"}`,
            }}>
              {(rStats?.totalArrears || 0) > 0 ? <AlertTriangle size={22} color="white" /> : <CheckCircle size={22} color="white" />}
            </div>
          </div>
          <div style={{ background: (rStats?.totalArrears || 0) > 0 ? "var(--ml-danger-bg)" : "var(--ml-success-bg)", borderRadius: 8, padding: "8px 12px", fontSize: 12, color: (rStats?.totalArrears || 0) > 0 ? "var(--ml-danger)" : "var(--ml-success)", fontWeight: 600 }}>
            {(rStats?.totalArrears || 0) > 0 ? "Action required — send reminders" : "✓ All tenants up to date"}
          </div>
          <Link href="/dashboard/landlord/rent" style={{ display: "flex", alignItems: "center", gap: 4, fontSize: 12, fontWeight: 600, color: "var(--ml-amber-text)", textDecoration: "none", marginTop: 10 }}>
            Manage collections <ArrowUpRight size={13} />
          </Link>
        </div>

        {/* Maintenance Card */}
        <div style={{
          background: "var(--ml-surface-card)", borderRadius: 18, padding: "22px 24px",
          border: "1px solid var(--ml-border)",
          boxShadow: "0 4px 24px -4px rgba(234, 179, 8, 0.1), 0 1px 2px rgba(0,0,0,0.04)",
        }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", marginBottom: 16 }}>
            <div>
              <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-amber-text)", textTransform: "uppercase", letterSpacing: "0.07em" }}>Maintenance Status</div>
              <div style={{ fontSize: 28, fontWeight: 900, color: "var(--ml-text-primary)", lineHeight: 1.1, marginTop: 4 }}>
                {mStats?.openRequests || 0} Open
              </div>
              <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 4 }}>
                {mStats?.criticalRequests || 0} critical priority
              </div>
            </div>
            <div style={{
              width: 44, height: 44, borderRadius: 12,
              background: "linear-gradient(135deg, #9A5A0B, #B4690E)",
              display: "flex", alignItems: "center", justifyContent: "center",
              boxShadow: "0 4px 12px rgba(245, 158, 11, 0.4)",
            }}>
              <Wrench size={22} color="white" />
            </div>
          </div>
          <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr 1fr", gap: 8 }}>
            {[
              { label: "Open", value: mStats?.openRequests || 0, color: "var(--ml-amber-text)" },
              { label: "In Progress", value: mStats?.inProgressRequests || 0, color: "var(--ml-accent-link)" },
              { label: "Done", value: mStats?.completedThisPeriod || 0, color: "var(--ml-success)" },
            ].map(s => (
              <div key={s.label} style={{ background: "var(--ml-surface-tint)", borderRadius: 10, padding: "8px 10px", textAlign: "center" }}>
                <div style={{ fontSize: 20, fontWeight: 900, color: s.color }}>{s.value}</div>
                <div style={{ fontSize: 10, color: "var(--ml-text-secondary)", fontWeight: 600 }}>{s.label}</div>
              </div>
            ))}
          </div>
          <Link href="/dashboard/landlord/maintenance" style={{ display: "flex", alignItems: "center", gap: 4, fontSize: 12, fontWeight: 600, color: "var(--ml-amber-text)", textDecoration: "none", marginTop: 12 }}>
            View tickets <ArrowUpRight size={13} />
          </Link>
        </div>

        {/* Water Usage & Revenue Card */}
        <div style={{
          background: "var(--ml-surface-card)", borderRadius: 18, padding: "22px 24px",
          border: "1px solid var(--ml-border)",
          boxShadow: "0 4px 24px -4px rgba(11,37,69,0.12), 0 1px 2px rgba(0,0,0,0.04)",
          display: "flex", flexDirection: "column", justifyContent: "space-between",
        }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", marginBottom: 14 }}>
            <div>
              <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-accent-link)", textTransform: "uppercase", letterSpacing: "0.07em" }}>Water Usage &amp; Vending</div>
              <div style={{ fontSize: 28, fontWeight: 900, color: "var(--ml-text-primary)", lineHeight: 1.1, marginTop: 4 }}>
                {formatKes(wStats?.waterRevenue || 0)}
              </div>
              <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 4 }}>
                {(wStats?.unitsPurchased || 0).toFixed(1)} m³ vended • {wStats?.activeMeters || 0} active meters
              </div>
            </div>
            <div style={{
              width: 44, height: 44, borderRadius: 12,
              background: "linear-gradient(135deg, #0B2545, #12345C)",
              display: "flex", alignItems: "center", justifyContent: "center",
              boxShadow: "0 4px 12px rgba(11,37,69,0.35)",
            }}>
              <Droplets size={22} color="white" />
            </div>
          </div>
          <Link href="/dashboard/landlord/water" style={{ display: "flex", alignItems: "center", gap: 4, fontSize: 12, fontWeight: 600, color: "var(--ml-accent-link)", textDecoration: "none" }}>
            View meters &amp; usage <ArrowUpRight size={13} />
          </Link>
        </div>
      </div>

      {/* ── Property Portfolio Table + Quick Actions ── */}
      <div style={{ display: "grid", gridTemplateColumns: "1fr 300px", gap: 18, alignItems: "start" }}>

        {/* Properties Table */}
        <div style={{
          background: "var(--ml-surface-card)", borderRadius: 18, border: "1px solid var(--ml-border)",
          boxShadow: "0 4px 20px -4px rgba(0,0,0,0.06)", overflow: "hidden",
        }}>
          <div style={{ padding: "18px 24px", borderBottom: "1px solid var(--ml-surface-soft)", display: "flex", justifyContent: "space-between", alignItems: "center" }}>
            <div>
              <h2 style={{ fontSize: 15, fontWeight: 800, color: "var(--ml-text-primary)", margin: 0 }}>Property Portfolio</h2>
              <p style={{ fontSize: 12, color: "var(--ml-text-secondary)", margin: "2px 0 0" }}>{properties.length} properties under management</p>
            </div>
            <Link href="/dashboard/landlord/properties" style={{
              display: "flex", alignItems: "center", gap: 6,
              padding: "8px 14px", background: "linear-gradient(135deg, #0B2545, #12345C)",
              color: "#ffffff", borderRadius: 10, fontSize: 12, fontWeight: 700, textDecoration: "none",
              boxShadow: "0 4px 12px rgba(11,37,69,0.3)",
            }}>
              View All <ArrowUpRight size={14} />
            </Link>
          </div>

          {properties.length === 0 ? (
            <div style={{ padding: 48, textAlign: "center", color: "var(--ml-text-dim)" }}>
              <Building2 size={40} style={{ margin: "0 auto 12px", opacity: 0.4 }} />
              <p style={{ fontWeight: 600 }}>No properties registered yet.</p>
            </div>
          ) : (
            <div style={{ overflowX: "auto" }}>
              <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 13 }}>
                <thead>
                  <tr style={{ background: "var(--ml-surface-tint)" }}>
                    {["Property", "Units", "Occupancy", "Monthly Rent", "Leases", "Status"].map(h => (
                      <th key={h} style={{ padding: "10px 16px", textAlign: "left", fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase", letterSpacing: "0.05em" }}>{h}</th>
                    ))}
                    <th />
                  </tr>
                </thead>
                <tbody>
                  {properties.map((p, idx) => {
                    const occ = p.apartmentCount > 0 ? (p.occupiedUnits / p.apartmentCount) * 100 : 0;
                    return (
                      <tr key={p.id} style={{ borderTop: "1px solid var(--ml-surface-soft)", background: idx % 2 === 0 ? "var(--ml-surface-card)" : "var(--ml-surface-tint)" }}>
                        <td style={{ padding: "14px 16px" }}>
                          <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
                            <div style={{
                              width: 36, height: 36, borderRadius: 10,
                              background: `linear-gradient(135deg, ${["#0B2545","#12345C","#1F7A4D","#9A5A0B"][idx % 4]}, ${["#12345C","#1E497A","#2E8B57","#B4690E"][idx % 4]})`,
                              display: "flex", alignItems: "center", justifyContent: "center",
                              flexShrink: 0,
                            }}>
                              <Building2 size={16} color="white" />
                            </div>
                            <div>
                              <div style={{ fontWeight: 700, color: "var(--ml-text-primary)" }}>{p.name}</div>
                              <div style={{ fontSize: 11, color: "var(--ml-text-dim)" }}>{p.town || p.county || "Kenya"}</div>
                            </div>
                          </div>
                        </td>
                        <td style={{ padding: "14px 16px", color: "var(--ml-text-secondary)", fontWeight: 600 }}>{p.apartmentCount}</td>
                        <td style={{ padding: "14px 16px" }}>
                          <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
                            <div style={{ background: "var(--ml-surface-soft)", borderRadius: 4, height: 6, width: 60, overflow: "hidden" }}>
                              <div style={{ background: occ >= 80 ? "var(--ml-success)" : occ >= 50 ? "#F2A93B" : "var(--ml-danger-accent)", height: "100%", width: `${occ}%`, borderRadius: 4 }} />
                            </div>
                            <span style={{ fontSize: 12, fontWeight: 700, color: occ >= 80 ? "var(--ml-success)" : occ >= 50 ? "var(--ml-amber-text)" : "var(--ml-danger-accent)" }}>{occ.toFixed(0)}%</span>
                          </div>
                        </td>
                        <td style={{ padding: "14px 16px", fontWeight: 700, color: "var(--ml-text-primary)" }}>{formatKes(p.monthlyExpectedRent)}</td>
                        <td style={{ padding: "14px 16px", color: "var(--ml-success)", fontWeight: 600 }}>{p.activeTenancies}</td>
                        <td style={{ padding: "14px 16px" }}>
                          <span style={{
                            padding: "3px 10px", borderRadius: 20, fontSize: 11, fontWeight: 700,
                            background: p.isActive ? "var(--ml-success-bg)" : "var(--ml-danger-bg)",
                            color: p.isActive ? "var(--ml-success)" : "var(--ml-danger)",
                          }}>{p.isActive ? "Active" : "Inactive"}</span>
                        </td>
                        <td style={{ padding: "14px 12px" }}>
                          <Link href={`/dashboard/landlord/properties/${p.id}`} style={{
                            display: "flex", alignItems: "center", justifyContent: "center",
                            width: 30, height: 30, borderRadius: 8,
                            background: "var(--ml-surface-soft)", color: "var(--ml-accent-link)",
                            textDecoration: "none", transition: "all 0.15s",
                          }}>
                            <ChevronRight size={16} />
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

        {/* Quick Actions Panel */}
        <div style={{ display: "flex", flexDirection: "column", gap: 14 }}>
          <div style={{ background: "var(--ml-surface-card)", borderRadius: 18, border: "1px solid var(--ml-border)", padding: "18px 20px", boxShadow: "0 4px 20px -4px rgba(0,0,0,0.06)" }}>
            <h3 style={{ fontSize: 14, fontWeight: 800, color: "var(--ml-text-primary)", margin: "0 0 14px", display: "flex", alignItems: "center", gap: 8 }}>
              <BarChart2 size={16} color="var(--ml-accent-link)" /> Quick Actions
            </h3>
            <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
              {[
                { href: "/dashboard/landlord/statements", icon: CreditCard, label: "Download Statement", sub: "Monthly P&L PDF", color: "var(--ml-accent-link)", bg: "var(--ml-surface-soft)" },
                { href: "/dashboard/landlord/reports", icon: TrendingUp, label: "Financial Reports", sub: "Income & expenses", color: "var(--ml-success)", bg: "var(--ml-success-bg)" },
                { href: "/dashboard/landlord/maintenance", icon: Wrench, label: "Log Maintenance", sub: "Create repair ticket", color: "var(--ml-amber-text)", bg: "var(--ml-cream)" },
                { href: "/dashboard/landlord/tenants", icon: Users, label: "Manage Tenants", sub: "View all agreements", color: "var(--ml-accent-link)", bg: "var(--ml-surface-soft)" },
                { href: "/dashboard/landlord/notifications", icon: Bell, label: "Notifications", sub: `${dashboard?.unreadNotifications || 0} unread`, color: "var(--ml-amber-text)", bg: "var(--ml-cream)" },
              ].map(({ href, icon: Icon, label, sub, color, bg }) => (
                <Link key={href} href={href} style={{
                  display: "flex", alignItems: "center", gap: 12,
                  padding: "10px 12px", borderRadius: 12,
                  background: bg, border: "none",
                  textDecoration: "none", transition: "transform 0.15s",
                }}>
                  <div style={{ width: 36, height: 36, borderRadius: 10, background: color, display: "flex", alignItems: "center", justifyContent: "center", flexShrink: 0 }}>
                    <Icon size={18} color="white" />
                  </div>
                  <div>
                    <div style={{ fontSize: 13, fontWeight: 700, color: "var(--ml-text-primary)" }}>{label}</div>
                    <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>{sub}</div>
                  </div>
                  <ChevronRight size={14} color="var(--ml-text-dim)" style={{ marginLeft: "auto" }} />
                </Link>
              ))}
            </div>
          </div>

          {/* Summary Financial Widget */}
          <div style={{
            background: "linear-gradient(135deg, #071A33, #0B2545)",
            borderRadius: 18, padding: "20px",
            boxShadow: "0 8px 32px -4px rgba(15,23,42,0.3)",
          }}>
            <div style={{ fontSize: 11, fontWeight: 700, color: "rgba(255,255,255,0.5)", textTransform: "uppercase", letterSpacing: "0.07em", marginBottom: 14 }}>
              💰 Financial Snapshot
            </div>
            {[
              { label: "Rent Expected", value: formatKes(rStats?.monthlyExpectedRent || 0), color: "#F2A93B" },
              { label: "Rent Collected", value: formatKes(rStats?.monthlyCollected || 0), color: "#7FD1A8" },
              { label: "Water Revenue", value: formatKes(wStats?.waterRevenue || 0), color: "#F2A93B" },
              { label: "Rent Outstanding", value: formatKes(rStats?.monthlyOutstanding || 0), color: "#fca5a5" },
            ].map(r => (
              <div key={r.label} style={{ display: "flex", justifyContent: "space-between", alignItems: "center", padding: "8px 0", borderBottom: "1px solid rgba(255,255,255,0.07)" }}>
                <span style={{ fontSize: 12, color: "rgba(255,255,255,0.6)" }}>{r.label}</span>
                <span style={{ fontSize: 13, fontWeight: 800, color: r.color }}>{r.value}</span>
              </div>
            ))}
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", paddingTop: 12 }}>
              <span style={{ fontSize: 13, color: "rgba(255,255,255,0.8)", fontWeight: 700 }}>Net Position</span>
              <span style={{ fontSize: 16, fontWeight: 900, color: "#F2A93B" }}>
                {formatKes((rStats?.monthlyCollected || 0))}
              </span>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
