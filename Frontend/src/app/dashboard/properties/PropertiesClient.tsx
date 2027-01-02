"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import type { PropertyDto, BuildingDto, PropertyType } from "@/types/domain";
import Link from "next/link";
import {
  Building2,
  Plus,
  Search,
  Filter,
  Layers,
  ChevronDown,
  ChevronUp,
  MapPin,
  CheckCircle2,
  X,
  ExternalLink,
  UserCheck,
  DoorOpen,
} from "lucide-react";

const TYPE_BADGE: Record<PropertyType, { color: string; bg: string; border: string }> = {
  Residential: { color: "var(--ml-text-primary)", bg: "var(--ml-surface-soft)", border: "var(--ml-input-border)" },
  Commercial: { color: "var(--ml-amber-text)", bg: "var(--ml-cream)", border: "#F2A93B" },
  Mixed: { color: "var(--ml-success)", bg: "var(--ml-success-bg)", border: "var(--ml-success-border)" },
};

function PropertyCard({
  property,
  expanded,
  onToggle,
  onBuildingAdded,
}: {
  property: PropertyDto;
  expanded: boolean;
  onToggle: () => void;
  onBuildingAdded: () => void;
}) {
  const [buildings, setBuildings] = useState<BuildingDto[]>([]);
  const [loadingBuildings, setLoadingBuildings] = useState(false);
  const [isAddingBuilding, setIsAddingBuilding] = useState(false);
  const [newBuildingName, setNewBuildingName] = useState("");
  const [newFloorCount, setNewFloorCount] = useState("4");
  const [creatingBuilding, setCreatingBuilding] = useState(false);
  const [buildingError, setBuildingError] = useState("");

  useEffect(() => {
    if (!expanded) return;
    setLoadingBuildings(true);
    api
      .get<BuildingDto[]>(`/api/v1/properties/${property.id}/buildings`)
      .then(setBuildings)
      .catch(() => setBuildings([]))
      .finally(() => setLoadingBuildings(false));
  }, [expanded, property.id]);

  const handleCreateBuilding = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!newBuildingName.trim()) return;

    setCreatingBuilding(true);
    setBuildingError("");
    try {
      await api.post(`/api/v1/properties/${property.id}/buildings`, {
        propertyId: property.id,
        name: newBuildingName.trim(),
        floorCount: parseInt(newFloorCount, 10) || undefined,
      });

      // Reload buildings
      const updated = await api.get<BuildingDto[]>(`/api/v1/properties/${property.id}/buildings`);
      setBuildings(updated);
      setIsAddingBuilding(false);
      setNewBuildingName("");
      onBuildingAdded();
    } catch (err: unknown) {
      setBuildingError(err instanceof Error ? err.message : "Failed to add building.");
    } finally {
      setCreatingBuilding(false);
    }
  };

  const badge = TYPE_BADGE[property.type] ?? TYPE_BADGE.Residential;

  return (
    <div
      className="glass-card"
      style={{
        background: "var(--ml-surface-card)",
        border: "1px solid var(--ml-border)",
        borderRadius: 16,
        overflow: "hidden",
        borderColor: expanded ? "var(--ml-input-border)" : "var(--ml-border)",
        boxShadow: expanded ? "var(--shadow-card-hover)" : "var(--shadow-card)",
      }}
    >
      {/* Header row */}
      <button
        onClick={onToggle}
        style={{
          width: "100%",
          background: "none",
          border: "none",
          cursor: "pointer",
          padding: "20px 24px",
          textAlign: "left",
          display: "flex",
          alignItems: "center",
          gap: 16,
        }}
      >
        <div
          style={{
            width: 44,
            height: 44,
            borderRadius: 12,
            background: "var(--ml-surface-soft)",
            color: "var(--ml-accent-link)",
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
            fontSize: 22,
            flexShrink: 0,
            border: "1px solid var(--ml-input-border)",
          }}
        >
          <Building2 size={22} />
        </div>

        <div style={{ flex: 1, minWidth: 0 }}>
          <div style={{ display: "flex", alignItems: "center", gap: 10, marginBottom: 4 }}>
            <span
              style={{
                fontFamily: "var(--font-serif), 'Source Serif 4', Georgia, serif",
                fontSize: 16,
                fontWeight: 800,
                color: "var(--ml-text-primary)",
              }}
            >
              {property.name}
            </span>
            <span
              style={{
                fontSize: 11,
                fontWeight: 700,
                padding: "2px 8px",
                borderRadius: 9999,
                background: badge.bg,
                color: badge.color,
                border: `1px solid ${badge.border}`,
              }}
            >
              {property.type}
            </span>
            <span
              style={{
                fontSize: 11,
                fontWeight: 700,
                padding: "2px 8px",
                borderRadius: 9999,
                background: property.isActive ? "var(--ml-success-bg)" : "var(--ml-surface-soft)",
                color: property.isActive ? "var(--ml-success)" : "var(--ml-text-secondary)",
                border: `1px solid ${property.isActive ? "var(--ml-success-border)" : "var(--ml-input-border)"}`,
              }}
            >
              {property.isActive ? "Active" : "Inactive"}
            </span>
          </div>

          <div style={{ fontSize: 13, color: "var(--ml-text-secondary)", display: "flex", alignItems: "center", gap: 6 }}>
            <MapPin size={13} color="var(--ml-text-dim)" />
            <span>{[property.town, property.county].filter(Boolean).join(", ") || "Kenya"}</span>
            <span>•</span>
            <span style={{ fontWeight: 600, color: "var(--ml-text-secondary)" }}>
              {property.buildingCount} registered building{property.buildingCount !== 1 ? "s" : ""}
            </span>
            {property.address && <span>• {property.address}</span>}
          </div>
        </div>

        <div
          style={{
            width: 32,
            height: 32,
            borderRadius: 8,
            background: "var(--ml-surface-soft)",
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
            color: "var(--ml-text-secondary)",
          }}
        >
          {expanded ? <ChevronUp size={18} /> : <ChevronDown size={18} />}
        </div>
      </button>

      {/* Expanded buildings list & management */}
      {expanded && (
        <div
          style={{
            borderTop: "1px solid var(--ml-surface-soft)",
            background: "var(--ml-surface-tint)",
            padding: "20px 24px 24px",
          }}
        >
          <div
            style={{
              display: "flex",
              justifyContent: "space-between",
              alignItems: "center",
              marginBottom: 16,
            }}
          >
            <div style={{ fontSize: 12, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>
              Registered Buildings & Blocks
            </div>

            <button
              onClick={() => setIsAddingBuilding(!isAddingBuilding)}
              className="btn-outline"
              style={{ fontSize: 12, padding: "5px 12px" }}
            >
              <Plus size={14} />
              <span>{isAddingBuilding ? "Cancel" : "Add Building"}</span>
            </button>
          </div>

          {/* Inline Add Building Form */}
          {isAddingBuilding && (
            <form
              onSubmit={handleCreateBuilding}
              style={{
                background: "var(--ml-surface-card)",
                padding: "16px",
                borderRadius: 12,
                border: "1px solid var(--ml-input-border)",
                marginBottom: 16,
                boxShadow: "var(--shadow-sm)",
              }}
            >
              <div style={{ fontSize: 13, fontWeight: 700, color: "var(--ml-text-primary)", marginBottom: 12 }}>
                Add New Building to {property.name}
              </div>

              {buildingError && (
                <div style={{ color: "var(--ml-danger)", fontSize: 12, marginBottom: 10 }}>{buildingError}</div>
              )}

              <div style={{ display: "grid", gridTemplateColumns: "2fr 1fr auto", gap: 10 }}>
                <input
                  type="text"
                  required
                  placeholder="Building / Block name (e.g. Block A)"
                  value={newBuildingName}
                  onChange={(e) => setNewBuildingName(e.target.value)}
                  className="input-base"
                />
                <input
                  type="number"
                  placeholder="Floor count"
                  value={newFloorCount}
                  onChange={(e) => setNewFloorCount(e.target.value)}
                  className="input-base"
                />
                <button type="submit" className="btn-primary" disabled={creatingBuilding}>
                  {creatingBuilding ? "Saving..." : "Save Building"}
                </button>
              </div>
            </form>
          )}

          {loadingBuildings ? (
            <div style={{ fontSize: 13, color: "var(--ml-text-secondary)" }}>Loading buildings...</div>
          ) : buildings.length === 0 ? (
            <div
              style={{
                padding: "24px",
                textAlign: "center",
                background: "var(--ml-surface-card)",
                borderRadius: 10,
                border: "1px dashed var(--ml-input-border)",
                color: "var(--ml-text-secondary)",
              }}
            >
              No buildings registered yet for this property. Click &quot;Add Building&quot; to begin.
            </div>
          ) : (
            <div
              style={{
                display: "grid",
                gridTemplateColumns: "repeat(auto-fill, minmax(220px, 1fr))",
                gap: 12,
              }}
            >
              {buildings.map((b) => (
                <div
                  key={b.id}
                  style={{
                    padding: "14px 16px",
                    borderRadius: 10,
                    background: "var(--ml-surface-card)",
                    border: "1px solid var(--ml-border)",
                    boxShadow: "var(--shadow-sm)",
                  }}
                >
                  <div
                    style={{
                      fontSize: 14,
                      fontWeight: 700,
                      marginBottom: 4,
                      color: "var(--ml-text-primary)",
                    }}
                  >
                    {b.name}
                  </div>
                  <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
                    {b.apartmentCount} rental unit{b.apartmentCount !== 1 ? "s" : ""}
                    {b.floorCount ? ` • ${b.floorCount} floors` : ""}
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>
      )}
    </div>
  );
}

export default function PropertiesClient() {
  const [properties, setProperties] = useState<PropertyDto[]>([]);
  const [ownerGroups, setOwnerGroups] = useState<{ ownerName: string; contractByProp: Record<string, { contractType: string; totalUnits: number; occupied: number }> }[]>([]);
  const [contractByProp, setContractByProp] = useState<Record<string, { contractType: string; ownerName?: string; unitCount: number; occupiedUnits: number }>>({});
  const [groupByOwner, setGroupByOwner] = useState(true);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [expandedId, setExpandedId] = useState<string | null>(null);
  const [search, setSearch] = useState("");
  const [typeFilter, setTypeFilter] = useState<string>("all");

  // Add Property Modal State
  const [isAddOpen, setIsAddOpen] = useState(false);
  const [newPropertyName, setNewPropertyName] = useState("");
  const [newPropertyType, setNewPropertyType] = useState<PropertyType>("Residential");
  const [newTown, setNewTown] = useState("");
  const [newCounty, setNewCounty] = useState("");
  const [newAddress, setNewAddress] = useState("");
  const [isCreating, setIsCreating] = useState(false);
  const [createError, setCreateError] = useState("");

  const loadProperties = () => {
    setLoading(true);
    Promise.all([
      api.get<PropertyDto[]>("/api/v1/properties"),
      api.get<{
        owners: { fullName: string; properties: { propertyId: string; contractType: string; unitCount: number; occupiedUnits: number }[] }[];
        unassignedProperties: { propertyId: string; contractType: string; unitCount: number }[];
      }>("/api/v1/owners/portfolio").catch(() => null),
    ])
      .then(([data, portfolio]) => {
        setProperties(data);
        if (portfolio) {
          const map: Record<string, { contractType: string; ownerName?: string; unitCount: number; occupiedUnits: number }> = {};
          const groups: { ownerName: string; contractByProp: Record<string, { contractType: string; totalUnits: number; occupied: number }> }[] = [];
          for (const o of portfolio.owners || []) {
            const subMap: Record<string, { contractType: string; totalUnits: number; occupied: number }> = {};
            for (const p of o.properties || []) {
              map[p.propertyId] = { contractType: p.contractType, ownerName: o.fullName, unitCount: p.unitCount, occupiedUnits: p.occupiedUnits };
              subMap[p.propertyId] = { contractType: p.contractType, totalUnits: p.unitCount, occupied: p.occupiedUnits };
            }
            if (o.properties?.length) groups.push({ ownerName: o.fullName, contractByProp: subMap });
          }
          if (portfolio.unassignedProperties?.length) {
            const subMap: Record<string, { contractType: string; totalUnits: number; occupied: number }> = {};
            for (const u of portfolio.unassignedProperties) {
              map[u.propertyId] = { contractType: u.contractType, ownerName: "Unassigned Owner", unitCount: u.unitCount, occupiedUnits: 0 };
              subMap[u.propertyId] = { contractType: u.contractType, totalUnits: u.unitCount, occupied: 0 };
            }
            groups.push({ ownerName: "Unassigned Owner", contractByProp: subMap });
          }
          setContractByProp(map);
          setOwnerGroups(groups);
        }
      })
      .catch((e) => setError(e instanceof Error ? e.message : "Failed to load properties."))
      .finally(() => setLoading(false));
  };

  useEffect(() => {
    loadProperties();
  }, []);

  const handleCreateProperty = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!newPropertyName.trim()) return;

    setIsCreating(true);
    setCreateError("");
    try {
      await api.post("/api/v1/properties", {
        name: newPropertyName.trim(),
        type: newPropertyType,
        town: newTown.trim() || undefined,
        county: newCounty.trim() || undefined,
        address: newAddress.trim() || undefined,
      });

      setIsAddOpen(false);
      setNewPropertyName("");
      setNewTown("");
      setNewCounty("");
      setNewAddress("");
      loadProperties();
    } catch (err: unknown) {
      setCreateError(err instanceof Error ? err.message : "Failed to create property.");
    } finally {
      setIsCreating(false);
    }
  };

  const filtered = properties.filter((p) => {
    const matchesSearch =
      p.name.toLowerCase().includes(search.toLowerCase()) ||
      (p.town ?? "").toLowerCase().includes(search.toLowerCase()) ||
      (p.county ?? "").toLowerCase().includes(search.toLowerCase());
    const matchesType = typeFilter === "all" || p.type === typeFilter;
    return matchesSearch && matchesType;
  });

  return (
    <div style={{ padding: "32px 36px 80px", maxWidth: 1440, margin: "0 auto" }}>
      {/* Page Header */}
      <div
        style={{
          display: "flex",
          justifyContent: "space-between",
          alignItems: "flex-start",
          marginBottom: 28,
          flexWrap: "wrap",
          gap: 16,
        }}
      >
        <div>
          <h1
            style={{
              fontFamily: "var(--font-serif), 'Source Serif 4', Georgia, serif",
              fontSize: 28,
              fontWeight: 800,
              letterSpacing: "-0.5px",
              color: "var(--ml-text-primary)",
              marginBottom: 6,
            }}
          >
            Properties & Real Estate Portfolio
          </h1>
          <p style={{ fontSize: 14, color: "var(--ml-text-secondary)", margin: 0 }}>
            Manage registered estates, residential buildings, and rental water billing meters.
          </p>
        </div>

        <div style={{ display: "flex", gap: 8, flexWrap: "wrap", alignItems: "center" }}>
          <Link href="/dashboard/mooveinn" className="btn-outline" style={{ padding: "8px 14px", textDecoration: "none", display: "inline-flex", alignItems: "center", gap: 6 }}>
            <DoorOpen size={15} /> Mooveinn Vacancies
          </Link>
          <button onClick={() => setIsAddOpen(true)} className="btn-primary" style={{ padding: "9px 18px" }}>
            <Plus size={16} />
            <span>Add New Property</span>
          </button>
        </div>
      </div>

      {error && (
        <div
          style={{
            background: "var(--ml-danger-bg)",
            border: "1px solid var(--ml-danger-border)",
            color: "var(--ml-danger)",
            borderRadius: 10,
            padding: "12px 16px",
            fontSize: 13,
            marginBottom: 24,
          }}
        >
          ⚠️ {error}
        </div>
      )}

      {/* Filter and Search Bar */}
      <div
        style={{
          display: "flex",
          alignItems: "center",
          gap: 12,
          marginBottom: 20,
          flexWrap: "wrap",
        }}
      >
        <div style={{ position: "relative", flex: 1, minWidth: 260, maxWidth: 440 }}>
          <Search
            size={16}
            color="var(--ml-text-dim)"
            style={{ position: "absolute", left: 12, top: "50%", transform: "translateY(-50%)" }}
          />
          <input
            type="text"
            placeholder="Search properties by name, town, or county..."
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            className="input-base"
            style={{ paddingLeft: 36 }}
          />
        </div>

        <select
          value={typeFilter}
          onChange={(e) => setTypeFilter(e.target.value)}
          className="input-base"
          style={{ width: "auto" }}
        >
          <option value="all">All Property Types</option>
          <option value="Residential">Residential Only</option>
          <option value="Commercial">Commercial Only</option>
          <option value="Mixed">Mixed Use</option>
        </select>

        <button
          type="button"
          onClick={() => setGroupByOwner((g) => !g)}
          className="btn-outline"
          style={{ padding: "8px 12px", fontSize: 12, display: "inline-flex", alignItems: "center", gap: 6 }}
        >
          <UserCheck size={14} /> {groupByOwner ? "Grouped by Owner ✓" : "Group by Owner"}
        </button>
      </div>

      {/* Summary */}
      {!loading && (
        <div style={{ fontSize: 13, color: "var(--ml-text-secondary)", marginBottom: 16 }}>
          {filtered.length} propert{filtered.length !== 1 ? "ies" : "y"} found
          {search && ` matching "${search}"`}
        </div>
      )}

      {/* Property cards list */}
      {loading ? (
        <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
          {Array.from({ length: 3 }).map((_, i) => (
            <div
              key={i}
              className="glass-card"
              style={{ height: 84, opacity: 0.5, background: "var(--ml-surface-card)" }}
            />
          ))}
        </div>
      ) : filtered.length === 0 ? (
        <div className="glass-card" style={{ padding: "48px 24px", textAlign: "center" }}>
          <div style={{ fontSize: 36, marginBottom: 10 }}>🏘️</div>
          <p style={{ color: "var(--ml-text-secondary)", fontWeight: 700, fontSize: 15, margin: 0 }}>
            {search ? `No properties match "${search}".` : "No properties registered yet."}
          </p>
          <p style={{ color: "var(--ml-text-dim)", fontSize: 13, marginTop: 4 }}>
            Click &quot;Add New Property&quot; to register your first estate or apartment complex.
          </p>
        </div>
      ) : groupByOwner && ownerGroups.length > 0 ? (
        <div style={{ display: "flex", flexDirection: "column", gap: 22 }}>
          {ownerGroups.map((grp) => {
            const grpProps = filtered.filter((p) => grp.contractByProp[p.id]);
            if (grpProps.length === 0) return null;
            return (
              <div key={grp.ownerName} style={{ display: "flex", flexDirection: "column", gap: 10 }}>
                <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", paddingBottom: 4, borderBottom: "1px solid var(--ml-border)" }}>
                  <div style={{ fontSize: 14, fontWeight: 800, color: "var(--ml-text-primary)", display: "flex", alignItems: "center", gap: 7 }}>
                    <UserCheck size={15} color="#F2A93B" /> {grp.ownerName}
                    <span style={{ fontSize: 12, fontWeight: 600, color: "var(--ml-text-secondary)" }}>
                      ({grpProps.length} building{grpProps.length === 1 ? "" : "s"})
                    </span>
                  </div>
                </div>
                {grpProps.map((prop) => {
                  const meta = contractByProp[prop.id];
                  const vacancies = meta ? Math.max(0, meta.unitCount - meta.occupiedUnits) : 0;
                  return (
                    <div key={prop.id} style={{ display: "flex", flexDirection: "column", gap: 6 }}>
                      <div style={{ display: "flex", gap: 8, alignItems: "center", fontSize: 11, paddingLeft: 4 }}>
                        <span style={{ padding: "2px 8px", borderRadius: 999, fontWeight: 700, background: meta?.contractType === "FullControl" ? "#0B2545" : "#FDF0DA", color: meta?.contractType === "FullControl" ? "#F2A93B" : "#9A5A0B" }}>
                          {meta?.contractType === "FullControl" ? "Full Control" : "Collection Only"}
                        </span>
                        {meta && (
                          <span style={{ color: "var(--ml-text-secondary)" }}>
                            {meta.occupiedUnits}/{meta.unitCount} occupied · <strong>{vacancies} vacant</strong>
                          </span>
                        )}
                      </div>
                      <PropertyCard
                        property={prop}
                        expanded={expandedId === prop.id}
                        onToggle={() => setExpandedId(expandedId === prop.id ? null : prop.id)}
                        onBuildingAdded={loadProperties}
                      />
                    </div>
                  );
                })}
              </div>
            );
          })}
        </div>
      ) : (
        <div style={{ display: "flex", flexDirection: "column", gap: 14 }}>
          {filtered.map((prop) => (
            <PropertyCard
              key={prop.id}
              property={prop}
              expanded={expandedId === prop.id}
              onToggle={() => setExpandedId(expandedId === prop.id ? null : prop.id)}
              onBuildingAdded={loadProperties}
            />
          ))}
        </div>
      )}

      {/* Add Property Modal */}
      {isAddOpen && (
        <div
          style={{
            position: "fixed",
            top: 0,
            left: 0,
            right: 0,
            bottom: 0,
            background: "rgba(15, 23, 42, 0.4)",
            backdropFilter: "blur(4px)",
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
            zIndex: 100,
            padding: 20,
          }}
          onClick={() => setIsAddOpen(false)}
        >
          <div
            className="glass-card"
            style={{ width: "100%", maxWidth: 520, padding: "32px", boxShadow: "var(--shadow-dropdown)" }}
            onClick={(e) => e.stopPropagation()}
          >
            <div
              style={{
                display: "flex",
                justifyContent: "space-between",
                alignItems: "center",
                marginBottom: 20,
                borderBottom: "1px solid var(--ml-border)",
                paddingBottom: 16,
              }}
            >
              <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
                <Building2 size={20} color="var(--ml-accent-link)" />
                <h2 style={{ fontSize: 18, fontWeight: 800, color: "var(--ml-text-primary)", margin: 0 }}>
                  Register New Property
                </h2>
              </div>
              <button
                onClick={() => setIsAddOpen(false)}
                style={{
                  background: "var(--ml-surface-soft)",
                  border: "none",
                  borderRadius: 8,
                  width: 30,
                  height: 30,
                  display: "flex",
                  alignItems: "center",
                  justifyContent: "center",
                  cursor: "pointer",
                }}
              >
                <X size={16} color="var(--ml-text-secondary)" />
              </button>
            </div>

            <form onSubmit={handleCreateProperty}>
              {createError && (
                <div style={{ background: "var(--ml-danger-bg)", color: "var(--ml-danger)", padding: "10px", borderRadius: 8, marginBottom: 14 }}>
                  {createError}
                </div>
              )}

              <div style={{ display: "flex", flexDirection: "column", gap: 14 }}>
                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                    Property Name *
                  </label>
                  <input
                    type="text"
                    required
                    placeholder="e.g. Greenwood Gardens"
                    value={newPropertyName}
                    onChange={(e) => setNewPropertyName(e.target.value)}
                    className="input-base"
                  />
                </div>

                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                    Property Type
                  </label>
                  <select
                    value={newPropertyType}
                    onChange={(e) => setNewPropertyType(e.target.value as PropertyType)}
                    className="input-base"
                  >
                    <option value="Residential">Residential</option>
                    <option value="Commercial">Commercial</option>
                    <option value="Mixed">Mixed</option>
                  </select>
                </div>

                <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 12 }}>
                  <div>
                    <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                      Town
                    </label>
                    <input
                      type="text"
                      placeholder="e.g. Mombasa"
                      value={newTown}
                      onChange={(e) => setNewTown(e.target.value)}
                      className="input-base"
                    />
                  </div>
                  <div>
                    <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                      County
                    </label>
                    <input
                      type="text"
                      placeholder="e.g. Mombasa County"
                      value={newCounty}
                      onChange={(e) => setNewCounty(e.target.value)}
                      className="input-base"
                    />
                  </div>
                </div>

                <div>
                  <label style={{ display: "block", fontSize: 13, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 6 }}>
                    Physical Address
                  </label>
                  <input
                    type="text"
                    placeholder="e.g. Links Road, Nyali"
                    value={newAddress}
                    onChange={(e) => setNewAddress(e.target.value)}
                    className="input-base"
                  />
                </div>
              </div>

              <div
                style={{
                  display: "flex",
                  justifyContent: "flex-end",
                  gap: 10,
                  marginTop: 24,
                  borderTop: "1px solid var(--ml-border)",
                  paddingTop: 16,
                }}
              >
                <button type="button" onClick={() => setIsAddOpen(false)} className="btn-secondary" disabled={isCreating}>
                  Cancel
                </button>
                <button type="submit" className="btn-primary" disabled={isCreating}>
                  {isCreating ? "Saving..." : "Create Property"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
