"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { api } from "@/lib/api/client";
import type { LandlordPortalPropertyDto } from "@/types/domain";
import {
  Building2,
  ArrowUpRight,
  Search,
  CheckCircle2,
  XCircle,
  MapPin,
  TrendingUp,
  Layers,
  Users,
  CreditCard,
  Plus,
} from "lucide-react";

function formatKes(n: number) {
  if (n >= 1_000_000) return `KES ${(n / 1_000_000).toFixed(1)}M`;
  if (n >= 1_000) return `KES ${(n / 1_000).toFixed(0)}K`;
  return `KES ${(n || 0).toLocaleString("en-KE", { minimumFractionDigits: 0, maximumFractionDigits: 0 })}`;
}

function formatKesFull(n: number) {
  return `KES ${(n || 0).toLocaleString("en-KE", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
}

export default function LandlordPropertiesPage() {
  const [properties, setProperties] = useState<LandlordPortalPropertyDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [search, setSearch] = useState("");

  useEffect(() => {
    async function load() {
      try {
        const res = await api.get<LandlordPortalPropertyDto[]>("/api/v1/landlord-portal/properties");
        setProperties(res || []);
      } catch (err) {
        console.error(err);
      } finally {
        setLoading(false);
      }
    }
    load();
  }, []);

  const filtered = properties.filter(
    (p) =>
      p.name.toLowerCase().includes(search.toLowerCase()) ||
      (p.town && p.town.toLowerCase().includes(search.toLowerCase())) ||
      (p.county && p.county.toLowerCase().includes(search.toLowerCase()))
  );

  const totalProperties = properties.length;
  const totalUnits = properties.reduce((acc, p) => acc + (p.apartmentCount || 0), 0);
  const totalOccupied = properties.reduce((acc, p) => acc + (p.occupiedUnits || 0), 0);
  const totalRentRoll = properties.reduce((acc, p) => acc + (p.monthlyExpectedRent || 0), 0);
  const overallOccupancyPct = totalUnits > 0 ? Math.round((totalOccupied / totalUnits) * 100) : 0;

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
                Portfolio
              </div>
            </div>
            <h1 style={{ fontSize: "clamp(22px, 3vw, 30px)", fontWeight: 900, margin: "0 0 6px", letterSpacing: "-0.5px" }}>
              My Properties Portfolio
            </h1>
            <p style={{ fontSize: 14, color: "rgba(255,255,255,0.75)", margin: 0 }}>
              Full portfolio visibility across all assigned real estate properties, buildings, and active leases.
            </p>
          </div>

          <div style={{ display: "flex", gap: 10 }}>
            <Link
              href="/dashboard/landlord/apartments"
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
              <Layers size={15} /> All Units & Apartments
            </Link>
          </div>
        </div>

        {/* Quick stat pills */}
        <div style={{ display: "flex", gap: 14, marginTop: 24, flexWrap: "wrap", position: "relative" }}>
          {[
            { label: "Assigned Properties", value: totalProperties, icon: "🏢" },
            { label: "Total Units", value: totalUnits, icon: "🏠" },
            { label: "Occupied", value: totalOccupied, icon: "✅" },
            { label: "Occupancy Rate", value: `${overallOccupancyPct}%`, icon: "📈" },
            { label: "Monthly Rent Roll", value: formatKes(totalRentRoll), icon: "💰" },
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

      {/* ── SEARCH & STATS BAR ── */}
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
        <div style={{ position: "relative", minWidth: 280, flex: 1 }}>
          <Search size={15} color="var(--ml-text-dim)" style={{ position: "absolute", left: 12, top: "50%", transform: "translateY(-50%)" }} />
          <input
            type="text"
            placeholder="Search properties by name, town, or county..."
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

        <div style={{ fontSize: 13, color: "var(--ml-text-secondary)", fontWeight: 600 }}>
          Showing <span style={{ color: "var(--ml-text-primary)", fontWeight: 800 }}>{filtered.length}</span> properties in portfolio
        </div>
      </div>

      {/* ── PROPERTY CARDS GRID ── */}
      {loading ? (
        <div style={{ padding: 60, textAlign: "center", background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)" }}>
          <div style={{ width: 44, height: 44, borderRadius: "50%", border: "3px solid var(--ml-surface-soft)", borderTopColor: "var(--ml-accent-link)", animation: "spin 0.8s linear infinite", margin: "0 auto 14px" }} />
          <p style={{ color: "var(--ml-accent-link)", fontWeight: 700, margin: 0 }}>Loading properties...</p>
          <style>{`@keyframes spin{to{transform:rotate(360deg)}}`}</style>
        </div>
      ) : filtered.length === 0 ? (
        <div style={{ padding: 60, textAlign: "center", background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)" }}>
          <div style={{ width: 64, height: 64, borderRadius: 16, background: "var(--ml-surface-soft)", display: "flex", alignItems: "center", justifyContent: "center", margin: "0 auto 16px" }}>
            <Building2 size={32} color="var(--ml-accent-link)" />
          </div>
          <h3 style={{ fontSize: 18, fontWeight: 800, color: "var(--ml-text-primary)", marginBottom: 6 }}>No Properties Found</h3>
          <p style={{ fontSize: 13, color: "var(--ml-text-secondary)", maxWidth: 420, margin: "0 auto" }}>
            No properties match your search term or are assigned to your landlord profile.
          </p>
        </div>
      ) : (
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fill, minmax(min(100%, 320px), 1fr))", gap: 22 }}>
          {filtered.map((p, idx) => {
            const occupancyRate = p.apartmentCount > 0 ? Math.round((p.occupiedUnits / p.apartmentCount) * 100) : 0;
            const colors = [
              { grad: "__PROTECT_1__", iconBg: "#EEF3F8", iconColor: "#2563EB" },
              { grad: "__PROTECT_2__", iconBg: "#EEF3F8", iconColor: "#3B82F6" },
              { grad: "__PROTECT_3__", iconBg: "#E7F5EE", iconColor: "#1F7A4D" },
              { grad: "__PROTECT_4__", iconBg: "#FDF0DA", iconColor: "#9A5A0B" },
            ];
            const theme = colors[idx % colors.length];

            return (
              <div
                key={p.id}
                style={{
                  background: "var(--ml-surface-card)",
                  borderRadius: 16,
                  border: "1px solid var(--ml-border)",
                  overflow: "hidden",
                  boxShadow: "0 4px 20px -4px rgba(0,0,0,0.06)",
                  display: "flex",
                  flexDirection: "column",
                  justifyContent: "space-between",
                  transition: "transform 0.2s ease, box-shadow 0.2s ease",
                }}
              >
                <div>
                  {/* Top card banner */}
                  <div
                    style={{
                      padding: "20px 22px",
                      borderBottom: "1px solid var(--ml-surface-soft)",
                      display: "flex",
                      justifyContent: "space-between",
                      alignItems: "flex-start",
                    }}
                  >
                    <div style={{ display: "flex", alignItems: "center", gap: 12 }}>
                      <div
                        style={{
                          width: 44,
                          height: 44,
                          borderRadius: 12,
                          background: theme.iconBg,
                          display: "flex",
                          alignItems: "center",
                          justifyContent: "center",
                          color: theme.iconColor,
                          flexShrink: 0,
                        }}
                      >
                        <Building2 size={22} />
                      </div>
                      <div>
                        <h2 style={{ fontSize: 17, fontWeight: 800, color: "var(--ml-text-primary)", margin: 0 }}>{p.name}</h2>
                        <div style={{ display: "flex", alignItems: "center", gap: 4, fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 3 }}>
                          <MapPin size={12} color="var(--ml-text-dim)" />
                          <span>{[p.address, p.town, p.county].filter(Boolean).join(", ") || "Location unassigned"}</span>
                        </div>
                      </div>
                    </div>

                    {p.isActive ? (
                      <span
                        style={{
                          display: "inline-flex",
                          alignItems: "center",
                          gap: 4,
                          fontSize: 11,
                          fontWeight: 700,
                          color: "var(--ml-success)",
                          background: "var(--ml-success-bg)",
                          padding: "4px 8px",
                          borderRadius: 6,
                          border: "1px solid var(--ml-success-border)",
                        }}
                      >
                        <CheckCircle2 size={11} /> Active
                      </span>
                    ) : (
                      <span
                        style={{
                          display: "inline-flex",
                          alignItems: "center",
                          gap: 4,
                          fontSize: 11,
                          fontWeight: 700,
                          color: "var(--ml-danger-accent)",
                          background: "var(--ml-danger-bg)",
                          padding: "4px 8px",
                          borderRadius: 6,
                          border: "1px solid var(--ml-danger-border)",
                        }}
                      >
                        <XCircle size={11} /> Inactive
                      </span>
                    )}
                  </div>

                  {/* Metrics Grid */}
                  <div style={{ padding: "18px 22px" }}>
                    {/* Occupancy bar */}
                    <div style={{ marginBottom: 16 }}>
                      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 6 }}>
                        <span style={{ fontSize: 12, fontWeight: 700, color: "var(--ml-text-secondary)" }}>Occupancy Rate</span>
                        <span style={{ fontSize: 13, fontWeight: 800, color: occupancyRate >= 80 ? "var(--ml-success)" : occupancyRate >= 50 ? "var(--ml-amber-text)" : "var(--ml-danger-accent)" }}>
                          {occupancyRate}% ({p.occupiedUnits}/{p.apartmentCount} units)
                        </span>
                      </div>
                      <div style={{ background: "var(--ml-surface-soft)", borderRadius: 8, height: 7, overflow: "hidden" }}>
                        <div
                          style={{
                            width: `${occupancyRate}%`,
                            height: "100%",
                            background: occupancyRate >= 80 ? "var(--ml-success)" : occupancyRate >= 50 ? "#F2A93B" : "var(--ml-danger-accent)",
                            borderRadius: 8,
                          }}
                        />
                      </div>
                    </div>

                    <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
                      <div style={{ background: "var(--ml-surface-tint)", padding: "10px 14px", borderRadius: 10, border: "1px solid var(--ml-surface-soft)" }}>
                        <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", fontWeight: 600 }}>Buildings / Units</div>
                        <div style={{ fontSize: 14, fontWeight: 800, color: "var(--ml-text-primary)", marginTop: 2 }}>
                          {p.buildingCount} Blks · {p.apartmentCount} Units
                        </div>
                      </div>

                      <div style={{ background: "var(--ml-surface-tint)", padding: "10px 14px", borderRadius: 10, border: "1px solid var(--ml-surface-soft)" }}>
                        <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", fontWeight: 600 }}>Monthly Expected</div>
                        <div style={{ fontSize: 14, fontWeight: 800, color: "var(--ml-success)", marginTop: 2 }}>
                          {formatKes(p.monthlyExpectedRent)}
                        </div>
                      </div>

                      <div style={{ background: "var(--ml-surface-tint)", padding: "10px 14px", borderRadius: 10, border: "1px solid var(--ml-surface-soft)" }}>
                        <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", fontWeight: 600 }}>Active Leases</div>
                        <div style={{ fontSize: 14, fontWeight: 800, color: "var(--ml-text-primary)", marginTop: 2 }}>
                          {p.activeTenancies} Tenants
                        </div>
                      </div>

                      <div style={{ background: "var(--ml-surface-tint)", padding: "10px 14px", borderRadius: 10, border: "1px solid var(--ml-surface-soft)" }}>
                        <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", fontWeight: 600 }}>Vacant Available</div>
                        <div style={{ fontSize: 14, fontWeight: 800, color: p.vacantUnits > 0 ? "var(--ml-amber-text)" : "var(--ml-success)", marginTop: 2 }}>
                          {p.vacantUnits} Units Free
                        </div>
                      </div>
                    </div>
                  </div>
                </div>

                {/* Footer action button */}
                <div style={{ padding: "14px 22px 20px" }}>
                  <Link
                    href={`/dashboard/landlord/properties/${p.id}`}
                    style={{
                      display: "flex",
                      alignItems: "center",
                      justifyContent: "center",
                      gap: 6,
                      padding: "11px 18px",
                      borderRadius: 10,
                      background: "linear-gradient(135deg, #0B2545 0%, #12345C 100%)",
                      color: "#ffffff",
                      fontSize: 13,
                      fontWeight: 700,
                      textDecoration: "none",
                      boxShadow: "0 4px 14px rgba(11,37,69,0.25)",
                    }}
                  >
                    Manage Property Portfolio <ArrowUpRight size={15} />
                  </Link>
                </div>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}
