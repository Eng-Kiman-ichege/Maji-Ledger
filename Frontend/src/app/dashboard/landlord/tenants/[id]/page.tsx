"use client";

import { useEffect, useState, use } from "react";
import Link from "next/link";
import { api } from "@/lib/api/client";
import type { TenancyDetailDto } from "@/types/domain";
import { ArrowLeft, User, Phone, Mail, Building2, Calendar, CreditCard, ShieldCheck } from "lucide-react";
import TenancyLeaseDocumentsSection from "@/components/tenancy/TenancyLeaseDocumentsSection";

function formatKes(n: number) {
  return `KES ${(n || 0).toLocaleString("en-KE", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
}

export default function LandlordTenancyDetailPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = use(params);
  const [tenancy, setTenancy] = useState<TenancyDetailDto | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    async function load() {
      try {
        const res = await api.get<TenancyDetailDto>(`/api/v1/tenancies/${id}`);
        setTenancy(res);
      } catch (err) {
        console.error(err);
      } finally {
        setLoading(false);
      }
    }
    load();
  }, [id]);

  if (loading) {
    return <div style={{ padding: 48, textAlign: "center", color: "var(--ml-text-secondary)" }}>Loading tenancy agreement...</div>;
  }

  if (!tenancy) {
    return (
      <div style={{ padding: 24, background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)" }}>
        <p style={{ color: "var(--ml-danger-accent)" }}>Tenancy record not found or access restricted.</p>
        <Link href="/dashboard/landlord/tenants" style={{ color: "var(--ml-accent-link)", fontWeight: 600 }}>
          ← Back to Tenants
        </Link>
      </div>
    );
  }

  return (
    <div style={{ display: "flex", flexDirection: "column", gap: 24 }}>
      <div>
        <Link
          href="/dashboard/landlord/tenants"
          style={{ display: "inline-flex", alignItems: "center", gap: 6, color: "var(--ml-text-secondary)", fontSize: 13, textDecoration: "none", marginBottom: 12 }}
        >
          <ArrowLeft size={16} /> Back to Tenants List
        </Link>
        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", flexWrap: "wrap", gap: 16 }}>
          <div>
            <h1 style={{ fontSize: 22, fontWeight: 800, color: "var(--ml-text-primary)", margin: 0 }}>
              Tenancy: {tenancy.tenancyReference || "Active Agreement"}
            </h1>
            <p style={{ fontSize: 13, color: "var(--ml-text-secondary)", margin: "4px 0 0" }}>
              {tenancy.propertyName} • Unit {tenancy.apartmentUnitNumber}
            </p>
          </div>
          <span style={{ background: "var(--ml-success-bg)", color: "var(--ml-success)", padding: "6px 14px", borderRadius: 20, fontSize: 12, fontWeight: 600 }}>
            Status: {tenancy.status}
          </span>
        </div>
      </div>

      {/* Grid: Tenant Profile & Terms */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 300px), 1fr))", gap: 20 }}>
        {/* Tenant Details */}
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)", padding: 20 }}>
          <div style={{ display: "flex", alignItems: "center", gap: 10, marginBottom: 16 }}>
            <div style={{ width: 36, height: 36, borderRadius: 8, background: "var(--ml-surface-soft)", color: "var(--ml-accent-link)", display: "flex", alignItems: "center", justifyContent: "center" }}>
              <User size={20} />
            </div>
            <h2 style={{ fontSize: 16, fontWeight: 700, margin: 0, color: "var(--ml-text-primary)" }}>Tenant Profile</h2>
          </div>

          <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
            <div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>Full Name</div>
              <div style={{ fontSize: 14, fontWeight: 700, color: "var(--ml-text-primary)" }}>{tenancy.primaryTenantName}</div>
            </div>
            <div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>Phone Number</div>
              <div style={{ fontSize: 14, fontWeight: 600, color: "var(--ml-accent-link)" }}>{tenancy.primaryTenantPhone}</div>
            </div>
            {tenancy.primaryTenantEmail && (
              <div>
                <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>Email Address</div>
                <div style={{ fontSize: 14, color: "var(--ml-text-secondary)" }}>{tenancy.primaryTenantEmail}</div>
              </div>
            )}
          </div>
        </div>

        {/* Financial & Tenancy Terms */}
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)", padding: 20 }}>
          <div style={{ display: "flex", alignItems: "center", gap: 10, marginBottom: 16 }}>
            <div style={{ width: 36, height: 36, borderRadius: 8, background: "var(--ml-success-bg)", color: "var(--ml-success)", display: "flex", alignItems: "center", justifyContent: "center" }}>
              <CreditCard size={20} />
            </div>
            <h2 style={{ fontSize: 16, fontWeight: 700, margin: 0, color: "var(--ml-text-primary)" }}>Lease Terms</h2>
          </div>

          <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 12 }}>
            <div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>Agreed Monthly Rent</div>
              <div style={{ fontSize: 16, fontWeight: 800, color: "var(--ml-text-primary)" }}>{formatKes(tenancy.monthlyRent)}</div>
            </div>
            <div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>Security Deposit</div>
              <div style={{ fontSize: 16, fontWeight: 800, color: "var(--ml-success)" }}>{formatKes(tenancy.securityDeposit)}</div>
            </div>
            <div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>Start Date</div>
              <div style={{ fontSize: 14, fontWeight: 600, color: "var(--ml-text-primary)" }}>
                {new Date(tenancy.startDate).toLocaleDateString()}
              </div>
            </div>
            <div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>Due Day</div>
              <div style={{ fontSize: 14, fontWeight: 600, color: "var(--ml-text-primary)" }}>
                Day {tenancy.rentPaymentDueDay} of month
              </div>
            </div>
          </div>
        </div>
      </div>

      {/* Signed Leases & Agreements */}
      <TenancyLeaseDocumentsSection tenancyId={tenancy.id} />
    </div>
  );
}
