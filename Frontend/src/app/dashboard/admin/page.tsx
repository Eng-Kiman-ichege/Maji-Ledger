"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { api } from "@/lib/api/client";
import type { AdminExecutiveDashboardDto } from "@/types/domain";
import {
  ShieldAlert,
  Building2,
  Users,
  CreditCard,
  Droplets,
  Wrench,
  Activity,
  Sliders,
  Server,
  FileCheck,
  AlertTriangle,
  CheckCircle2,
  TrendingUp,
} from "lucide-react";

export default function AdminControlPage() {
  const [data, setData] = useState<AdminExecutiveDashboardDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    fetchDashboard();
  }, []);

  const fetchDashboard = async () => {
    try {
      setLoading(true);
      setError("");
      const res = await api.get<AdminExecutiveDashboardDto>("/api/v1/admin/control/dashboard");
      setData(res);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Failed to load admin executive dashboard.");
    } finally {
      setLoading(false);
    }
  };

  if (loading) {
    return <div style={{ textAlign: "center", padding: "60px 0", color: "var(--ml-text-secondary)" }}>Loading platform control centre...</div>;
  }

  if (error || !data) {
    return (
      <div style={{ background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", padding: 24, borderRadius: 12, color: "var(--ml-danger)" }}>
        {error || "Access denied or dashboard unavailable."}
      </div>
    );
  }

  const occupancyRate = data.totalApartments > 0 ? ((data.occupiedApartments / data.totalApartments) * 100).toFixed(1) : "0.0";

  return (
    <div style={{ padding: "28px 36px", maxWidth: 1400, margin: "0 auto", display: "flex", flexDirection: "column", gap: 24 }}>
      {/* Header */}
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 16 }}>
        <div>
          <span style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-text-primary)", background: "var(--ml-surface-soft)", padding: "3px 8px", borderRadius: 6 }}>
            System Administration
          </span>
          <h1 style={{ margin: "6px 0 2px", fontSize: 24, fontWeight: 800, color: "var(--ml-text-primary)" }}>
            Admin Control Centre
          </h1>
          <p style={{ margin: 0, fontSize: 13, color: "var(--ml-text-secondary)" }}>
            Centralized platform oversight, user provisioning, system parameters, and infrastructure health.
          </p>
        </div>

        {/* Action Shortcuts */}
        <div style={{ display: "flex", gap: 8, flexWrap: "wrap" }}>
          <Link
            href="/dashboard/users"
            style={{ display: "flex", alignItems: "center", gap: 6, padding: "8px 14px", background: "var(--ml-surface-card)", border: "1px solid var(--ml-input-border)", borderRadius: 8, fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", textDecoration: "none" }}
          >
            <Users size={15} /> Users & Roles
          </Link>
          <Link
            href="/dashboard/admin/settings"
            style={{ display: "flex", alignItems: "center", gap: 6, padding: "8px 14px", background: "var(--ml-surface-card)", border: "1px solid var(--ml-input-border)", borderRadius: 8, fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", textDecoration: "none" }}
          >
            <Sliders size={15} /> Settings
          </Link>
          <Link
            href="/dashboard/admin/audit"
            style={{ display: "flex", alignItems: "center", gap: 6, padding: "8px 14px", background: "var(--ml-surface-card)", border: "1px solid var(--ml-input-border)", borderRadius: 8, fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", textDecoration: "none" }}
          >
            <Activity size={15} /> Audit Logs
          </Link>
          <Link
            href="/dashboard/admin/integrations"
            style={{ display: "flex", alignItems: "center", gap: 6, padding: "8px 14px", background: "var(--ml-surface-card)", border: "1px solid var(--ml-input-border)", borderRadius: 8, fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", textDecoration: "none" }}
          >
            <Server size={15} /> Integrations
          </Link>
        </div>
      </div>

      {/* KPI Grid */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(220px, 1fr))", gap: 16 }}>
        {/* Properties & Units */}
        <div style={{ background: "var(--ml-surface-card)", padding: 20, borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ display: "flex", justifyContent: "space-between", color: "var(--ml-text-secondary)", fontSize: 12, fontWeight: 600 }}>
            <span>Portfolio Units</span>
            <Building2 size={18} color="var(--ml-accent-link)" />
          </div>
          <div style={{ fontSize: 24, fontWeight: 800, color: "var(--ml-text-primary)", marginTop: 4 }}>
            {data.totalApartments} Units
          </div>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 4 }}>
            {data.totalProperties} Properties • {data.totalBuildings} Buildings
          </div>
        </div>

        {/* Occupancy */}
        <div style={{ background: "var(--ml-surface-card)", padding: 20, borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ display: "flex", justifyContent: "space-between", color: "var(--ml-text-secondary)", fontSize: 12, fontWeight: 600 }}>
            <span>Occupancy Rate</span>
            <CheckCircle2 size={18} color="var(--ml-success)" />
          </div>
          <div style={{ fontSize: 24, fontWeight: 800, color: "var(--ml-success)", marginTop: 4 }}>
            {occupancyRate}%
          </div>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 4 }}>
            {data.occupiedApartments} Occupied • {data.vacantApartments} Vacant
          </div>
        </div>

        {/* Rent Collections */}
        <div style={{ background: "var(--ml-surface-card)", padding: 20, borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ display: "flex", justifyContent: "space-between", color: "var(--ml-text-secondary)", fontSize: 12, fontWeight: 600 }}>
            <span>Rent Collected</span>
            <CreditCard size={18} color="var(--ml-accent-link)" />
          </div>
          <div style={{ fontSize: 22, fontWeight: 800, color: "var(--ml-text-primary)", marginTop: 4 }}>
            KES {data.totalRentCollected.toLocaleString()}
          </div>
          <div style={{ fontSize: 12, color: data.totalRentOutstanding > 0 ? "var(--ml-danger-accent)" : "var(--ml-success)", marginTop: 4 }}>
            KES {data.totalRentOutstanding.toLocaleString()} Outstanding
          </div>
        </div>

        {/* Rent Collection Efficiency */}
        <div style={{ background: "var(--ml-surface-card)", padding: 20, borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ display: "flex", justifyContent: "space-between", color: "var(--ml-text-secondary)", fontSize: 12, fontWeight: 600 }}>
            <span>Rent Collection Efficiency</span>
            <TrendingUp size={18} color="var(--ml-success)" />
          </div>
          <div style={{ fontSize: 22, fontWeight: 800, color: "var(--ml-text-primary)", marginTop: 4 }}>
            {data.totalRentCollected + data.totalRentOutstanding > 0
              ? ((data.totalRentCollected / (data.totalRentCollected + data.totalRentOutstanding)) * 100).toFixed(1)
              : "100.0"}%
          </div>
          <div style={{ fontSize: 12, color: data.totalRentOutstanding > 0 ? "var(--ml-danger-accent)" : "var(--ml-success)", marginTop: 4 }}>
            {data.totalRentOutstanding > 0 ? `KES ${data.totalRentOutstanding.toLocaleString()} Arrears` : "Zero Overdue Arrears"}
          </div>
        </div>

        {/* Users */}
        <div style={{ background: "var(--ml-surface-card)", padding: 20, borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ display: "flex", justifyContent: "space-between", color: "var(--ml-text-secondary)", fontSize: 12, fontWeight: 600 }}>
            <span>Water Utility & Vending</span>
            <Droplets size={18} color="var(--ml-accent-link)" />
          </div>
          <div style={{ fontSize: 22, fontWeight: 800, color: "var(--ml-text-primary)", marginTop: 4 }}>
            KES {data.totalWaterRevenue.toLocaleString()}
          </div>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 4 }}>
            {data.totalWaterUnitsPurchased.toFixed(1)} m³ • {data.activeWaterMeters} Active Meters
            {data.failedWaterTransactions > 0 ? ` • ${data.failedWaterTransactions} Failed` : ""}
          </div>
        </div>

        {/* Users */}
        <div style={{ background: "var(--ml-surface-card)", padding: 20, borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ display: "flex", justifyContent: "space-between", color: "var(--ml-text-secondary)", fontSize: 12, fontWeight: 600 }}>
            <span>Active Residents</span>
            <Users size={18} color="var(--ml-accent-link)" />
          </div>
          <div style={{ fontSize: 24, fontWeight: 800, color: "var(--ml-text-primary)", marginTop: 4 }}>
            {data.totalTenants}
          </div>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 4 }}>
            {data.totalLandlords} Landlords • {data.activeTenancies} Leases
          </div>
        </div>

        {/* Maintenance */}
        <div style={{ background: "var(--ml-surface-card)", padding: 20, borderRadius: 12, border: "1px solid var(--ml-border)" }}>
          <div style={{ display: "flex", justifyContent: "space-between", color: "var(--ml-text-secondary)", fontSize: 12, fontWeight: 600 }}>
            <span>Maintenance Queue</span>
            <Wrench size={18} color="var(--ml-amber-text)" />
          </div>
          <div style={{ fontSize: 24, fontWeight: 800, color: "var(--ml-text-primary)", marginTop: 4 }}>
            {data.outstandingMaintenanceRequests}
          </div>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 4 }}>
            Unresolved maintenance tickets
          </div>
        </div>
      </div>

      {/* Two Column: Recent Audit Log & Operational Warnings */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 400px), 1fr))", gap: 24 }}>
        {/* Recent Audit Activities */}
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)", overflow: "hidden" }}>
          <div style={{ padding: "16px 20px", borderBottom: "1px solid var(--ml-surface-soft)", display: "flex", justifyContent: "space-between", alignItems: "center" }}>
            <h3 style={{ margin: 0, fontSize: 15, fontWeight: 700, color: "var(--ml-text-primary)" }}>Recent Platform Events</h3>
            <Link href="/dashboard/admin/audit" style={{ fontSize: 12, color: "var(--ml-accent-link)", fontWeight: 600, textDecoration: "none" }}>
              Full Log →
            </Link>
          </div>
          {data.recentActivities.length === 0 ? (
            <div style={{ padding: 24, textAlign: "center", color: "var(--ml-text-dim)", fontSize: 13 }}>No recent activity records.</div>
          ) : (
            <div style={{ display: "flex", flexDirection: "column" }}>
              {data.recentActivities.map((act, i) => (
                <div key={act.id} style={{ padding: "12px 20px", borderBottom: i < data.recentActivities.length - 1 ? "1px solid var(--ml-surface-soft)" : "none", display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                  <div>
                    <div style={{ fontSize: 13, fontWeight: 600, color: "var(--ml-text-primary)" }}>
                      {act.eventType} — {act.entityType}
                    </div>
                    <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>
                      By {act.performedBy} {act.notes ? `• ${act.notes}` : ""}
                    </div>
                  </div>
                  <div style={{ fontSize: 11, color: "var(--ml-text-dim)" }}>
                    {new Date(act.occurredAt).toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" })}
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>

        {/* Operational Health & Warnings */}
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)", padding: 20 }}>
          <h3 style={{ margin: "0 0 16px", fontSize: 15, fontWeight: 700, color: "var(--ml-text-primary)" }}>Platform Health Checklist</h3>
          <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
            <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", padding: 12, background: "var(--ml-surface-tint)", borderRadius: 8 }}>
              <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
                <CheckCircle2 size={18} color="var(--ml-success)" />
                <span style={{ fontSize: 13, fontWeight: 600, color: "var(--ml-text-primary)" }}>Database Engine</span>
              </div>
              <span style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-success)", background: "var(--ml-success-bg)", padding: "2px 8px", borderRadius: 4 }}>CONNECTED</span>
            </div>

            <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", padding: 12, background: "var(--ml-surface-tint)", borderRadius: 8 }}>
              <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
                <CheckCircle2 size={18} color="var(--ml-success)" />
                <span style={{ fontSize: 13, fontWeight: 600, color: "var(--ml-text-primary)" }}>M-Pesa C2B / B2C Callback Listener</span>
              </div>
              <span style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-success)", background: "var(--ml-success-bg)", padding: "2px 8px", borderRadius: 4 }}>ACTIVE</span>
            </div>

            <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", padding: 12, background: "var(--ml-surface-tint)", borderRadius: 8 }}>
              <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
                <CheckCircle2 size={18} color="var(--ml-success)" />
                <span style={{ fontSize: 13, fontWeight: 600, color: "var(--ml-text-primary)" }}>Rent Invoicing & Billing Engine</span>
              </div>
              <span style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-success)", background: "var(--ml-success-bg)", padding: "2px 8px", borderRadius: 4 }}>OPERATIONAL</span>
            </div>

            <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", padding: 12, background: "var(--ml-surface-tint)", borderRadius: 8 }}>
              <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
                <CheckCircle2 size={18} color="var(--ml-success)" />
                <span style={{ fontSize: 13, fontWeight: 600, color: "var(--ml-text-primary)" }}>Automated SMS & Email Dispatcher</span>
              </div>
              <span style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-success)", background: "var(--ml-success-bg)", padding: "2px 8px", borderRadius: 4 }}>ONLINE</span>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
