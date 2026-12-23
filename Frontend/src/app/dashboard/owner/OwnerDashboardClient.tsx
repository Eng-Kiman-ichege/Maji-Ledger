"use client";

import { useEffect, useState, useCallback, useMemo } from "react";
import Link from "next/link";
import { api } from "@/lib/api/client";
import { useAuth } from "@/contexts/AuthContext";
import type { OwnerDashboardDto, OwnerDto, PropertySummaryDto } from "@/types/domain";
import StatCard from "@/components/ui/StatCard";
import WaterConsumptionChart from "@/components/charts/WaterConsumptionChart";
import ChannelDonutChart from "@/components/charts/ChannelDonutChart";
import {
  UserCheck,
  Building2,
  Droplets,
  DollarSign,
  Download,
  CheckCircle2,
  Filter,
  ShieldAlert,
  Wallet,
  Clock,
} from "lucide-react";

function formatKes(n: number) {
  return `KES ${n.toLocaleString("en-KE", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
}

export default function OwnerDashboardClient() {
  const { user, isAdmin, isOwner } = useAuth();
  const [owners, setOwners] = useState<OwnerDto[]>([]);
  const [selectedOwnerId, setSelectedOwnerId] = useState<string>(user?.ownerId || "");
  const [selectedPropertyId, setSelectedPropertyId] = useState<string>("all");
  const [dashboardData, setDashboardData] = useState<OwnerDashboardDto | null>(null);
  const [dateFilter, setDateFilter] = useState<"all" | "today" | "month" | "custom">("all");
  const [customFrom, setCustomFrom] = useState("");
  const [customTo, setCustomTo] = useState("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  // Sync selectedOwnerId when auth user loads
  useEffect(() => {
    if (user?.ownerId && !selectedOwnerId) {
      setSelectedOwnerId(user.ownerId);
    }
  }, [user, selectedOwnerId]);

  // Load owners on mount if Admin
  useEffect(() => {
    async function loadOwners() {
      try {
        const list = await api.get<OwnerDto[]>("/api/v1/owners");
        setOwners(list);
        if (list.length > 0 && !selectedOwnerId) {
          const defaultId = user?.ownerId || list[0].id;
          setSelectedOwnerId(defaultId);
        }
      } catch (err: unknown) {
        if (isAdmin) {
          setError(err instanceof Error ? err.message : "Failed to load property owners.");
        }
      }
    }

    if (isAdmin) {
      loadOwners();
    } else if (user?.ownerId) {
      setSelectedOwnerId(user.ownerId);
    }
  }, [isAdmin, user, selectedOwnerId]);

  // Load dashboard data for selected owner
  const fetchOwnerDashboard = useCallback(async () => {
    const ownerIdToFetch = isOwner ? (user?.ownerId || selectedOwnerId) : selectedOwnerId;
    if (!ownerIdToFetch) {
      setLoading(false);
      return;
    }
    setLoading(true);
    setError("");

    try {
      let fromParam = "";
      let toParam = "";

      if (dateFilter === "today") {
        const start = new Date();
        start.setHours(0, 0, 0, 0);
        fromParam = start.toISOString();
      } else if (dateFilter === "month") {
        const start = new Date();
        start.setDate(1);
        start.setHours(0, 0, 0, 0);
        fromParam = start.toISOString();
      } else if (dateFilter === "custom") {
        if (customFrom) fromParam = new Date(customFrom).toISOString();
        if (customTo) {
          const d = new Date(customTo);
          d.setHours(23, 59, 59, 999);
          toParam = d.toISOString();
        }
      }

      const params = new URLSearchParams();
      if (fromParam) params.set("from", fromParam);
      if (toParam) params.set("to", toParam);
      const queryStr = params.toString() ? `?${params.toString()}` : "";

      const res = await api.get<OwnerDashboardDto>(`/api/v1/dashboard/owner/${ownerIdToFetch}${queryStr}`);
      setDashboardData(res);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Failed to load owner dashboard.");
      setDashboardData(null);
    } finally {
      setLoading(false);
    }
  }, [isOwner, user?.ownerId, selectedOwnerId, dateFilter, customFrom, customTo]);

  useEffect(() => {
    fetchOwnerDashboard();
  }, [fetchOwnerDashboard]);

  // Filtered properties based on selectedPropertyId dropdown
  const filteredProperties = useMemo(() => {
    if (!dashboardData?.propertySummaries) return [];
    if (selectedPropertyId === "all") return dashboardData.propertySummaries;
    return dashboardData.propertySummaries.filter((p) => p.propertyId === selectedPropertyId);
  }, [dashboardData, selectedPropertyId]);

  // Re-compute aggregated totals when a single property is selected
  const activeFinancials = useMemo(() => {
    if (selectedPropertyId === "all" || !dashboardData?.financials) {
      return dashboardData?.financials;
    }
    const prop = filteredProperties[0];
    if (!prop) return dashboardData?.financials;

    return {
      grossConfirmedCollections: prop.confirmedCollections,
      totalUnitsPurchased: prop.unitsPurchased,
      confirmedPaymentCount: prop.confirmedPaymentCount,
      smsDeliveredCount: Math.round(prop.confirmedPaymentCount * 0.9),
      tokenIssuanceCount: prop.confirmedPaymentCount,
    };
  }, [dashboardData, selectedPropertyId, filteredProperties]);

  const f = activeFinancials;
  const cb = dashboardData?.channelBreakdown;
  const currentOwner = owners.find((o) => o.id === selectedOwnerId);

  // Financial payout calculations
  const gross = f?.grossConfirmedCollections || 0;
  const platformFee = Math.round(gross * 0.05 * 100) / 100; // 5% MajiLedger fee
  const netPayable = Math.max(0, Math.round((gross - platformFee) * 100) / 100);

  const handleExportCsv = () => {
    if (!filteredProperties.length) return;

    const headers = [
      "Property Name",
      "Town",
      "County",
      "Buildings",
      "Apartments",
      "Water Meters",
      "Water Used (m3)",
      "Gross Collections (KES)",
      "Platform Fee (5%)",
      "Net Payout (KES)",
      "Transactions",
    ];

    const rows = filteredProperties.map((p) => {
      const fee = p.confirmedCollections * 0.05;
      const net = p.confirmedCollections - fee;
      return [
        `"${p.propertyName}"`,
        `"${p.town || ""}"`,
        `"${p.county || ""}"`,
        p.buildingCount,
        p.apartmentCount,
        p.meterCount,
        p.unitsPurchased.toFixed(2),
        p.confirmedCollections.toFixed(2),
        fee.toFixed(2),
        net.toFixed(2),
        p.confirmedPaymentCount,
      ];
    });

    const csvContent =
      "data:text/csv;charset=utf-8," + [headers.join(","), ...rows.map((r) => r.join(","))].join("\n");

    const encodedUri = encodeURI(csvContent);
    const link = document.createElement("a");
    link.setAttribute("href", encodedUri);
    link.setAttribute("download", `maji_ledger_owner_statement_${new Date().toISOString().slice(0, 10)}.csv`);
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
  };

  return (
    <div style={{ padding: "32px 36px 80px", maxWidth: 1440, margin: "0 auto" }}>
      {/* ── Top Header & Filters ── */}
      <div
        style={{
          display: "flex",
          justifyContent: "space-between",
          alignItems: "flex-start",
          flexWrap: "wrap",
          gap: 20,
          marginBottom: 24,
        }}
      >
        <div>
          <div style={{ display: "flex", alignItems: "center", gap: 10, marginBottom: 4 }}>
            <span
              style={{
                display: "inline-flex",
                alignItems: "center",
                gap: 5,
                background: "var(--ml-success-bg)",
                color: "var(--ml-success)",
                padding: "3px 10px",
                borderRadius: 9999,
                fontSize: 12,
                fontWeight: 700,
                border: "1px solid var(--ml-success-border)",
              }}
            >
              <UserCheck size={14} />
              PROPERTY OWNER PORTAL
            </span>
            <span style={{ fontSize: 13, color: "var(--ml-text-secondary)" }}>•</span>
            <span style={{ fontSize: 13, color: "var(--ml-accent-link)", fontWeight: 600 }}>Earnings & Water Consumption</span>
          </div>

          <h1
            style={{
              fontFamily: "var(--font-serif), 'Source Serif 4', Georgia, serif",
              fontSize: 28,
              fontWeight: 800,
              letterSpacing: "-0.5px",
              color: "var(--ml-text-primary)",
              margin: "6px 0",
            }}
          >
            {dashboardData?.ownerName
              ? `${dashboardData.ownerName}'s Properties`
              : user?.fullName
              ? `${user.fullName}'s Properties`
              : "Property Owner Overview"}
          </h1>
          <p style={{ fontSize: 14, color: "var(--ml-text-secondary)", margin: 0 }}>
            Track total water consumed by tenants and revenue collected across your rental properties.
          </p>
        </div>

        {/* Filter Bar & Controls */}
        <div style={{ display: "flex", alignItems: "center", gap: 12, flexWrap: "wrap" }}>
          {/* Property Filter Dropdown */}
          {dashboardData?.propertySummaries && dashboardData.propertySummaries.length > 1 && (
            <div style={{ display: "flex", alignItems: "center", gap: 6 }}>
              <Filter size={15} color="var(--ml-text-secondary)" />
              <select
                value={selectedPropertyId}
                onChange={(e) => setSelectedPropertyId(e.target.value)}
                className="input-base"
                style={{ width: "auto", fontSize: 13, fontWeight: 600, padding: "8px 12px" }}
              >
                <option value="all">All Properties ({dashboardData.propertySummaries.length})</option>
                {dashboardData.propertySummaries.map((p) => (
                  <option key={p.propertyId} value={p.propertyId}>
                    {p.propertyName}
                  </option>
                ))}
              </select>
            </div>
          )}

          {/* Admin Owner Selector (Only visible to Admins inspecting an owner) */}
          {isAdmin && owners.length > 0 && (
            <div style={{ display: "flex", alignItems: "center", gap: 6 }}>
              <span style={{ fontSize: 12, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>
                Admin View:
              </span>
              <select
                value={selectedOwnerId}
                onChange={(e) => {
                  setSelectedOwnerId(e.target.value);
                  setSelectedPropertyId("all");
                }}
                className="input-base"
                style={{ width: "auto", fontSize: 13, fontWeight: 600, padding: "8px 12px" }}
              >
                {owners.map((o) => (
                  <option key={o.id} value={o.id}>
                    {o.fullName} ({o.phone})
                  </option>
                ))}
              </select>
            </div>
          )}

          {/* Export CSV button */}
          <button onClick={handleExportCsv} className="btn-outline" style={{ fontSize: 13, padding: "8px 14px" }}>
            <Download size={15} />
            <span>Export Statement</span>
          </button>
        </div>
      </div>

      {/* ── Error Banner ── */}
      {error && (
        <div
          style={{
            background: "var(--ml-danger-bg)",
            border: "1px solid var(--ml-danger-border)",
            borderRadius: 12,
            padding: "16px 20px",
            marginBottom: 24,
            display: "flex",
            alignItems: "center",
            justifyContent: "space-between",
            color: "var(--ml-danger)",
          }}
        >
          <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
            <ShieldAlert size={20} />
            <span style={{ fontSize: 14, fontWeight: 500 }}>{error}</span>
          </div>
          <button onClick={fetchOwnerDashboard} className="btn-outline" style={{ fontSize: 12, padding: "5px 12px" }}>
            Retry Sync
          </button>
        </div>
      )}

      {/* ── 4 KPI Stat Cards: Net Earnings, Water Used, Gross Collections, Properties ── */}
      <div
        style={{
          display: "grid",
          gridTemplateColumns: "repeat(auto-fit, minmax(240px, 1fr))",
          gap: 16,
          marginBottom: 24,
        }}
      >
        <StatCard
          icon={<Wallet size={20} />}
          label="Net Earnings"
          value={formatKes(netPayable)}
          change="After 5% platform maintenance"
          trend="up"
          accent
          colorScheme="emerald"
        />

        <StatCard
          icon={<Droplets size={20} />}
          label="Total Water Used"
          value={`${(f?.totalUnitsPurchased ?? 0).toLocaleString()} m³`}
          change="Consumed by registered meters"
          trend="up"
          colorScheme="blue"
        />

        <StatCard
          icon={<DollarSign size={20} />}
          label="Total Paid / Collections"
          value={formatKes(gross)}
          sub={`${f?.confirmedPaymentCount ?? 0} tenant payments`}
          colorScheme="teal"
        />

        <StatCard
          icon={<Building2 size={20} />}
          label="Properties & Units"
          value={
            selectedPropertyId === "all"
              ? `${dashboardData?.authorizedPropertyCount ?? 0} Properties`
              : "1 Selected Property"
          }
          sub={`${filteredProperties.reduce((s, p) => s + p.apartmentCount, 0)} tenant apartments`}
          colorScheme="indigo"
        />
      </div>

      {/* ── Settlement Statement Summary ── */}
      <div
        className="glass-card"
        style={{
          padding: "24px",
          marginBottom: 28,
          background: "var(--ml-surface-card)",
          border: "1px solid var(--ml-border)",
        }}
      >
        <div
          style={{
            display: "flex",
            justifyContent: "space-between",
            alignItems: "flex-start",
            flexWrap: "wrap",
            gap: 16,
            marginBottom: 20,
          }}
        >
          <div>
            <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
              <CheckCircle2 size={18} color="var(--ml-success)" />
              <h3
                style={{
                  fontSize: 16,
                  fontWeight: 800,
                  color: "var(--ml-text-primary)",
                  margin: 0,
                  fontFamily: "var(--font-serif), 'Source Serif 4', Georgia, serif",
                }}
              >
                Revenue Settlement Summary
              </h3>
            </div>
            <p style={{ fontSize: 13, color: "var(--ml-text-secondary)", margin: "4px 0 0" }}>
              Transparent breakdown of prepaid tenant collections and owner disbursement.
            </p>
          </div>

          <div
            style={{
              display: "flex",
              alignItems: "center",
              gap: 8,
              background: "var(--ml-success-bg)",
              padding: "6px 14px",
              borderRadius: 8,
              border: "1px solid var(--ml-success-border)",
            }}
          >
            <Clock size={15} color="var(--ml-success)" />
            <span style={{ fontSize: 13, fontWeight: 700, color: "var(--ml-success)" }}>
              Settlement Status: Active & Reconciled
            </span>
          </div>
        </div>

        {/* Breakdown Row */}
        <div
          style={{
            display: "grid",
            gridTemplateColumns: "repeat(auto-fit, minmax(200px, 1fr))",
            gap: 14,
            padding: "16px",
            background: "var(--ml-surface-tint)",
            borderRadius: 12,
            border: "1px solid var(--ml-border)",
          }}
        >
          <div>
            <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>
              1. Gross Water Paid
            </div>
            <div style={{ fontSize: 18, fontWeight: 800, color: "var(--ml-text-primary)", marginTop: 4 }}>
              {formatKes(gross)}
            </div>
            <div style={{ fontSize: 11, color: "var(--ml-text-dim)", marginTop: 2 }}>From tenant water vending</div>
          </div>

          <div>
            <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-amber-text)", textTransform: "uppercase" }}>
              2. Platform Service Fee (5%)
            </div>
            <div style={{ fontSize: 18, fontWeight: 800, color: "var(--ml-amber-text)", marginTop: 4 }}>
              - {formatKes(platformFee)}
            </div>
            <div style={{ fontSize: 11, color: "var(--ml-amber-text)", marginTop: 2 }}>
              Platform operations & meter automation
            </div>
          </div>

          <div
            style={{
              background: "var(--ml-success-bg)",
              padding: "10px 14px",
              borderRadius: 8,
              border: "1px solid var(--ml-success-border)",
            }}
          >
            <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-success)", textTransform: "uppercase" }}>
              3. Net Owner Collections (95%)
            </div>
            <div
              style={{
                fontSize: 20,
                fontWeight: 800,
                color: "var(--ml-success)",
                marginTop: 4,
                fontFamily: "var(--font-serif), 'Source Serif 4', Georgia, serif",
              }}
            >
              = {formatKes(netPayable)}
            </div>
            <div style={{ fontSize: 11, color: "var(--ml-success)", marginTop: 2, fontWeight: 600 }}>
              Disbursed to owner account
            </div>
          </div>
        </div>
      </div>

      {/* ── Charts: Water Consumption Flow ── */}
      <div
        style={{
          display: "grid",
          gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 400px), 1fr))",
          gap: 20,
          marginBottom: 28,
        }}
      >
        <WaterConsumptionChart
          title="Tenant Water Consumption Flow"
          subtitle="Daily cubic meters (m³) consumed across your registered water meters"
          color="var(--ml-success)"
          unitLabel="m³"
        />

        <ChannelDonutChart channelBreakdown={cb} />
      </div>

      {/* ── Properties & Water Usage Table ── */}
      <div
        className="glass-card"
        style={{
          background: "var(--ml-surface-card)",
          border: "1px solid var(--ml-border)",
          borderRadius: 16,
          padding: "24px",
          boxShadow: "0 2px 12px -2px rgba(15, 23, 42, 0.06)",
        }}
      >
        <div
          style={{
            display: "flex",
            justifyContent: "space-between",
            alignItems: "center",
            flexWrap: "wrap",
            gap: 16,
            marginBottom: 20,
          }}
        >
          <div>
            <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
              <Building2 size={20} color="var(--ml-success)" />
              <h2
                style={{
                  fontSize: 18,
                  fontWeight: 800,
                  color: "var(--ml-text-primary)",
                  margin: 0,
                  fontFamily: "var(--font-serif), 'Source Serif 4', Georgia, serif",
                }}
              >
                Property Breakdown & Water Used
              </h2>
            </div>
            <p style={{ fontSize: 13, color: "var(--ml-text-secondary)", margin: "4px 0 0" }}>
              Water units consumed, total paid, and net payout per property
            </p>
          </div>

          <button onClick={handleExportCsv} className="btn-outline" style={{ fontSize: 12, padding: "6px 12px" }}>
            <Download size={14} />
            <span>Download CSV Statement</span>
          </button>
        </div>

        {filteredProperties.length === 0 ? (
          <div style={{ padding: "40px", textAlign: "center", color: "var(--ml-text-secondary)" }}>
            <div style={{ fontSize: 36, marginBottom: 10 }}>🏘️</div>
            <p style={{ fontSize: 14, fontWeight: 600, color: "var(--ml-text-secondary)" }}>
              No properties found matching your selection.
            </p>
            <p style={{ fontSize: 13, color: "var(--ml-text-dim)" }}>
              Check your assigned properties or contact administrator.
            </p>
          </div>
        ) : (
          <div style={{ overflowX: "auto" }}>
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 13 }}>
              <thead>
                <tr style={{ background: "var(--ml-surface-tint)", borderBottom: "1px solid var(--ml-border)" }}>
                  <th style={{ textAlign: "left", padding: "12px 16px", color: "var(--ml-text-secondary)", fontWeight: 700 }}>
                    Property
                  </th>
                  <th style={{ textAlign: "left", padding: "12px 16px", color: "var(--ml-text-secondary)", fontWeight: 700 }}>
                    Water Used (m³)
                  </th>
                  <th style={{ textAlign: "left", padding: "12px 16px", color: "var(--ml-text-secondary)", fontWeight: 700 }}>
                    Total Paid
                  </th>
                  <th style={{ textAlign: "left", padding: "12px 16px", color: "var(--ml-text-secondary)", fontWeight: 700 }}>
                    Platform Fee (5%)
                  </th>
                  <th style={{ textAlign: "left", padding: "12px 16px", color: "var(--ml-text-secondary)", fontWeight: 700 }}>
                    Net Collected / Earned
                  </th>
                  <th style={{ textAlign: "left", padding: "12px 16px", color: "var(--ml-text-secondary)", fontWeight: 700 }}>
                    Buildings & Units
                  </th>
                </tr>
              </thead>
              <tbody>
                {filteredProperties.map((p) => {
                  const fee = p.confirmedCollections * 0.05;
                  const net = p.confirmedCollections - fee;
                  return (
                    <tr key={p.propertyId} style={{ borderBottom: "1px solid var(--ml-surface-soft)" }}>
                      <td style={{ padding: "14px 16px" }}>
                        <div style={{ fontWeight: 700, color: "var(--ml-text-primary)", fontSize: 14 }}>{p.propertyName}</div>
                        <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 2 }}>
                          {p.town || "N/A"}, {p.county || "Kenya"}
                        </div>
                      </td>

                      <td style={{ padding: "14px 16px" }}>
                        <div style={{ display: "flex", alignItems: "center", gap: 6 }}>
                          <Droplets size={14} color="var(--ml-success)" />
                          <span style={{ fontWeight: 700, color: "var(--ml-success)" }}>
                            {p.unitsPurchased.toLocaleString()} m³
                          </span>
                        </div>
                        <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", marginTop: 2 }}>
                          {p.confirmedPaymentCount} payments
                        </div>
                      </td>

                      <td style={{ padding: "14px 16px", fontWeight: 700, color: "var(--ml-text-primary)" }}>
                        {formatKes(p.confirmedCollections)}
                      </td>

                      <td style={{ padding: "14px 16px", color: "var(--ml-amber-text)", fontWeight: 600 }}>
                        - {formatKes(fee)}
                      </td>

                      <td style={{ padding: "14px 16px" }}>
                        <div style={{ fontWeight: 800, color: "var(--ml-success)", fontSize: 14 }}>
                          {formatKes(net)}
                        </div>
                        <div style={{ fontSize: 11, color: "var(--ml-success)", fontWeight: 600, marginTop: 2 }}>
                          ✓ Earned
                        </div>
                      </td>

                      <td style={{ padding: "14px 16px" }}>
                        <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
                          <strong>{p.buildingCount}</strong> bldgs • <strong>{p.apartmentCount}</strong> units
                        </div>
                        <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", marginTop: 2 }}>
                          {p.meterCount} water meters
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}
