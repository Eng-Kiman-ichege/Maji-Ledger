"use client";

import { useEffect, useState } from "react";
import { useAuth } from "@/contexts/AuthContext";
import { api } from "@/lib/api/client";
import type { LandlordPortalPropertyDto, LandlordDetailDto } from "@/types/domain";
import { User, Phone, Mail, Building2, ShieldCheck, CheckCircle2 } from "lucide-react";

export default function LandlordProfilePage() {
  const { user } = useAuth();
  const [properties, setProperties] = useState<LandlordPortalPropertyDto[]>([]);
  const [landlordDetail, setLandlordDetail] = useState<LandlordDetailDto | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    async function load() {
      try {
        const props = await api.get<LandlordPortalPropertyDto[]>("/api/v1/landlord-portal/properties");
        setProperties(props);

        if (user?.ownerId) {
          const detail = await api.get<LandlordDetailDto>(`/api/v1/landlords/${user.ownerId}`).catch(() => null);
          setLandlordDetail(detail);
        }
      } catch (err) {
        console.error(err);
      } finally {
        setLoading(false);
      }
    }
    load();
  }, [user]);

  return (
    <div style={{ display: "flex", flexDirection: "column", gap: 24, maxWidth: 840, margin: "0 auto", width: "100%" }}>
      <div>
        <h1 style={{ fontSize: 22, fontWeight: 800, color: "var(--ml-text-primary)", margin: 0 }}>Landlord Account Profile</h1>
        <p style={{ fontSize: 13, color: "var(--ml-text-secondary)", margin: "4px 0 0" }}>
          Manage your landlord credentials, personal information, and assigned portfolio properties.
        </p>
      </div>

      {/* Grid: Account details & assigned properties */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 300px), 1fr))", gap: 20 }}>
        {/* Profile Card */}
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)", padding: 24 }}>
          <div style={{ display: "flex", alignItems: "center", gap: 12, marginBottom: 20 }}>
            <div
              style={{
                width: 48,
                height: 48,
                borderRadius: "50%",
                background: "var(--ml-surface-soft)",
                color: "var(--ml-accent-link)",
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
                fontWeight: 800,
                fontSize: 18,
              }}
            >
              {user?.fullName?.slice(0, 2).toUpperCase() || "LD"}
            </div>
            <div>
              <h2 style={{ fontSize: 16, fontWeight: 700, margin: 0, color: "var(--ml-text-primary)" }}>{user?.fullName || "Landlord User"}</h2>
              <span style={{ fontSize: 12, color: "var(--ml-success)", fontWeight: 600, display: "flex", alignItems: "center", gap: 4 }}>
                <CheckCircle2 size={12} /> Verified Landlord
              </span>
            </div>
          </div>

          <div style={{ display: "flex", flexDirection: "column", gap: 14 }}>
            <div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", textTransform: "uppercase", fontWeight: 600 }}>Login Email</div>
              <div style={{ fontSize: 14, fontWeight: 600, color: "var(--ml-text-primary)", marginTop: 2 }}>{user?.email || "—"}</div>
            </div>

            <div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", textTransform: "uppercase", fontWeight: 600 }}>Contact Phone</div>
              <div style={{ fontSize: 14, fontWeight: 600, color: "var(--ml-accent-link)", marginTop: 2 }}>{user?.phoneNumber || "—"}</div>
            </div>

            {landlordDetail?.nationalId && (
              <div>
                <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", textTransform: "uppercase", fontWeight: 600 }}>National ID / Passport</div>
                <div style={{ fontSize: 14, color: "var(--ml-text-secondary)", marginTop: 2 }}>{landlordDetail.nationalId}</div>
              </div>
            )}

            {landlordDetail?.kraPin && (
              <div>
                <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", textTransform: "uppercase", fontWeight: 600 }}>KRA PIN</div>
                <div style={{ fontSize: 14, color: "var(--ml-text-secondary)", marginTop: 2 }}>{landlordDetail.kraPin}</div>
              </div>
            )}

            <div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", textTransform: "uppercase", fontWeight: 600 }}>Account Role</div>
              <div style={{ fontSize: 13, fontWeight: 600, color: "var(--ml-accent-link)", marginTop: 2 }}>
                Property Owner / Landlord (Stage 8 Scoped)
              </div>
            </div>
          </div>
        </div>

        {/* Assigned Properties Card */}
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)", padding: 24 }}>
          <div style={{ display: "flex", alignItems: "center", gap: 10, marginBottom: 16 }}>
            <Building2 size={20} color="var(--ml-accent-link)" />
            <h2 style={{ fontSize: 16, fontWeight: 700, margin: 0, color: "var(--ml-text-primary)" }}>Authorized Portfolio Scope</h2>
          </div>

          <p style={{ fontSize: 12, color: "var(--ml-text-secondary)", margin: "0 0 16px" }}>
            Data and financial visibility is strictly partitioned to your authorized properties below:
          </p>

          {loading ? (
            <div style={{ fontSize: 13, color: "var(--ml-text-secondary)" }}>Loading properties...</div>
          ) : properties.length === 0 ? (
            <div style={{ fontSize: 13, color: "var(--ml-text-secondary)" }}>No properties currently linked.</div>
          ) : (
            <div style={{ display: "flex", flexDirection: "column", gap: 10 }}>
              {properties.map((p) => (
                <div
                  key={p.id}
                  style={{
                    padding: 12,
                    borderRadius: 8,
                    background: "var(--ml-surface-tint)",
                    border: "1px solid var(--ml-surface-soft)",
                    display: "flex",
                    justifyContent: "space-between",
                    alignItems: "center",
                  }}
                >
                  <div>
                    <div style={{ fontWeight: 700, fontSize: 13, color: "var(--ml-text-primary)" }}>{p.name}</div>
                    <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>
                      {[p.town, p.county].filter(Boolean).join(", ") || "Active"}
                    </div>
                  </div>
                  <span style={{ fontSize: 12, fontWeight: 700, color: "var(--ml-accent-link)", background: "var(--ml-surface-soft)", padding: "4px 8px", borderRadius: 6 }}>
                    {p.apartmentCount} Units
                  </span>
                </div>
              ))}
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
