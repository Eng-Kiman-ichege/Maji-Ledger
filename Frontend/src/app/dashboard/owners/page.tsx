"use client";

import { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import {
  UserCheck,
  UserPlus,
  Briefcase,
  FileText,
  Banknote,
  Building2,
  CheckCircle2,
  Clock,
  ArrowUpRight,
  X,
} from "lucide-react";
import { api } from "@/lib/api/client";
import PhoneCountryInput from "@/components/ui/PhoneCountryInput";
import { buildFullPhoneNumber } from "@/lib/geo/countries";

interface OwnerPropertyContractDto {
  ownershipId: string;
  propertyId: string;
  propertyName: string;
  location?: string;
  unitCount: number;
  occupiedUnits: number;
  contractType: "CollectionOnly" | "FullControl";
  commissionModel: "Percentage" | "FixedFee";
  commissionPercent: number;
  fixedCommissionAmountKes: number;
  remittanceDayOfMonth: number;
  expenseApprovalLimitKes: number;
  contractNotes?: string;
  remittanceStatus: string;
  latestStatementRef?: string;
  latestBillingPeriod?: string;
  latestNetDueKes: number;
  latestPaymentReference?: string;
  latestPaidAtUtc?: string;
}

interface OwnerPortfolioItemDto {
  ownerId: string;
  fullName: string;
  phoneNumber: string;
  email?: string;
  isActive: boolean;
  propertiesCount: number;
  totalRemittedOrDueKes: number;
  overallRemittanceStatus: string;
  properties: OwnerPropertyContractDto[];
}

interface UnassignedOwnerPropertyDto {
  propertyId: string;
  propertyName: string;
  location?: string;
  unitCount: number;
  contractType: "CollectionOnly" | "FullControl";
  commissionModel: "Percentage" | "FixedFee";
  commissionPercent: number;
  fixedCommissionAmountKes: number;
  remittanceDayOfMonth: number;
  expenseApprovalLimitKes: number;
}

interface StatementDto {
  id: string;
  propertyId: string;
  propertyName: string;
  statementReference: string;
  billingPeriod: string;
  grossRentCollectedKes: number;
  landlordWaterNetShareKes: number;
  managementCommissionPercent: number;
  managementCommissionKes: number;
  approvedExpensesKes: number;
  netRemittanceDueKes: number;
  status: string;
  paymentReference?: string;
  paidAtUtc?: string;
}

interface PendingInviteDto {
  referralId: string;
  propertyId: string;
  propertyName: string;
  landlordName: string;
  maskedPhone: string;
  status: string;
  createdAtUtc: string;
}

interface OwnersPortfolioDto {
  hasFullControlContract: boolean;
  owners: OwnerPortfolioItemDto[];
  unassignedProperties: UnassignedOwnerPropertyDto[];
  statementsSent: StatementDto[];
  pendingInvites: PendingInviteDto[];
}

export default function OwnersPage() {
  const [data, setData] = useState<OwnersPortfolioDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [toast, setToast] = useState("");
  const [tab, setTab] = useState<"contracts" | "invite" | "statements" | "remittances">("contracts");

  // Invite owner form
  const [invitePropertyId, setInvitePropertyId] = useState("");
  const [inviteName, setInviteName] = useState("");
  const [inviteCountry, setInviteCountry] = useState("KE");
  const [invitePhone, setInvitePhone] = useState("");
  const [inviteEmail, setInviteEmail] = useState("");

  // Contract modal state
  const [editingProp, setEditingProp] = useState<{
    propertyId: string;
    propertyName: string;
    contractType: "CollectionOnly" | "FullControl";
    commissionModel: "Percentage" | "FixedFee";
    commissionPercent: number;
    fixedCommissionAmountKes: number;
    remittanceDayOfMonth: number;
    expenseApprovalLimitKes: number;
    notes?: string;
  } | null>(null);

  useEffect(() => {
    const syncTab = () => {
      if (typeof window === "undefined") return;
      const params = new URLSearchParams(window.location.search);
      const t = params.get("tab");
      if (t === "invite" || t === "statements" || t === "remittances" || t === "contracts") {
        setTab(t);
      }
    };
    syncTab();
    window.addEventListener("popstate", syncTab);
    return () => window.removeEventListener("popstate", syncTab);
  }, []);

  const loadPortfolio = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const res = await api.get<OwnersPortfolioDto>("/api/v1/owners/portfolio");
      setData(res);
      const allProps = [
        ...res.unassignedProperties.map((p) => p.propertyId),
        ...res.owners.flatMap((o) => o.properties.map((p) => p.propertyId)),
      ];
      if (!invitePropertyId && allProps.length > 0) {
        setInvitePropertyId(allProps[0]);
      }
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not load owners portfolio.");
    } finally {
      setLoading(false);
    }
  }, [invitePropertyId]);

  useEffect(() => {
    void loadPortfolio();
  }, [loadPortfolio]);

  const allPropertyOptions = data
    ? [
        ...data.unassignedProperties.map((p) => ({ id: p.propertyId, name: `${p.propertyName} (No owner linked yet)` })),
        ...data.owners.flatMap((o) =>
          o.properties.map((p) => ({ id: p.propertyId, name: `${p.propertyName} (${o.fullName})` }))
        ),
      ]
    : [];

  const handleSaveContract = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editingProp) return;
    setBusy(true);
    setError("");
    try {
      await api.post("/api/v1/finance/payouts/contracts", {
        propertyId: editingProp.propertyId,
        contractType: editingProp.contractType,
        commissionModel: editingProp.commissionModel,
        commissionPercent: editingProp.commissionModel === "Percentage" ? Number(editingProp.commissionPercent) || 0 : 0,
        fixedCommissionAmountKes:
          editingProp.commissionModel === "FixedFee" ? Number(editingProp.fixedCommissionAmountKes) || 0 : 0,
        remittanceDayOfMonth: Number(editingProp.remittanceDayOfMonth) || 5,
        expenseApprovalLimitKes: Number(editingProp.expenseApprovalLimitKes) || 0,
        notes: editingProp.notes || null,
      });
      setToast(`Updated contract for ${editingProp.propertyName} (${editingProp.contractType === "FullControl" ? "Full Control" : "Collection Only"}).`);
      setEditingProp(null);
      if (typeof window !== "undefined") {
        window.dispatchEvent(new Event("maji:contracts-updated"));
      }
      await loadPortfolio();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to save management contract.");
    } finally {
      setBusy(false);
    }
  };

  const handleInviteOwner = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!invitePropertyId || !inviteName.trim() || !invitePhone.trim()) {
      setError("Select a property and enter the owner's full name and phone number.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      const res = await api.post<{ message: string }>("/api/v1/owners/invite", {
        propertyId: invitePropertyId,
        fullName: inviteName.trim(),
        phoneNumber: buildFullPhoneNumber(inviteCountry, invitePhone),
        email: inviteEmail.trim() || null,
        siteOriginUrl: typeof window !== "undefined" ? window.location.origin : null,
      });
      setToast(res.message);
      setInviteName("");
      setInvitePhone("");
      setInviteEmail("");
      await loadPortfolio();
      setTab("contracts");
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to invite owner.");
    } finally {
      setBusy(false);
    }
  };

  const inputStyle: React.CSSProperties = {
    width: "100%",
    padding: "9px 12px",
    borderRadius: 9,
    border: "1px solid var(--ml-input-border)",
    fontSize: 13,
    background: "var(--ml-input-bg)",
    color: "var(--ml-text-primary)",
    boxSizing: "border-box",
  };

  if (loading && !data) {
    return <div style={{ padding: 28, color: "var(--ml-text-secondary)" }}>Loading owners &amp; management contracts…</div>;
  }

  return (
    <div style={{ padding: "24px 28px 60px", maxWidth: 1280, display: "flex", flexDirection: "column", gap: 20 }}>
      {/* Header */}
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-end", flexWrap: "wrap", gap: 14 }}>
        <div>
          <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 6 }}>
            <UserCheck size={14} /> Owners &amp; Per-Property Contracts
          </div>
          <h1 className="ml-serif" style={{ margin: "4px 0 0", fontSize: 28, fontWeight: 700 }}>
            Owners, Contracts &amp; Remittances
          </h1>
          <p style={{ margin: "4px 0 0", fontSize: 13, color: "var(--ml-text-secondary)" }}>
            Set Collection Only or Full Control per property. The Money, Repairs, and How You Get Paid menus adapt automatically.
          </p>
        </div>

        <button
          type="button"
          onClick={() => setTab("invite")}
          style={{
            padding: "10px 16px",
            borderRadius: 10,
            border: "none",
            background: "#F2A93B",
            color: "#0B2545",
            fontWeight: 700,
            fontSize: 13,
            cursor: "pointer",
            display: "inline-flex",
            alignItems: "center",
            gap: 6,
          }}
        >
          <UserPlus size={15} /> Invite Owner
        </button>
      </div>

      {toast && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{toast}</div>}
      {error && <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{error}</div>}

      {/* Tabs */}
      <div style={{ display: "flex", gap: 8, flexWrap: "wrap", borderBottom: "1px solid var(--ml-border)", paddingBottom: 12 }}>
        {[
          { key: "contracts", label: "Owners & Contracts", icon: Briefcase },
          { key: "invite", label: "Invite Owner", icon: UserPlus },
          { key: "statements", label: `Statements Sent (${data?.statementsSent.length ?? 0})`, icon: FileText },
          ...(data?.hasFullControlContract ? [{ key: "remittances", label: "Remittance Status", icon: Banknote }] : []),
        ].map((item) => {
          const active = tab === item.key;
          const Icon = item.icon;
          return (
            <button
              key={item.key}
              type="button"
              onClick={() => setTab(item.key as typeof tab)}
              style={{
                padding: "8px 14px",
                borderRadius: 9,
                border: active ? "1px solid #F2A93B" : "1px solid var(--ml-border)",
                background: active ? "#FDF0DA" : "var(--ml-surface-card)",
                color: active ? "#0B2545" : "var(--ml-text-secondary)",
                fontSize: 13,
                fontWeight: active ? 700 : 600,
                cursor: "pointer",
                display: "inline-flex",
                alignItems: "center",
                gap: 6,
              }}
            >
              <Icon size={14} /> {item.label}
            </button>
          );
        })}
      </div>

      {/* Tab 1: Owners & Contracts */}
      {tab === "contracts" && data && (
        <div style={{ display: "flex", flexDirection: "column", gap: 18 }}>
          {data.owners.length === 0 && data.unassignedProperties.length === 0 ? (
            <div style={{ padding: 36, textAlign: "center", background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)" }}>
              No managed properties found yet. Create or onboard a building first.
            </div>
          ) : null}

          {data.owners.map((owner) => (
            <div key={owner.ownerId} style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20, display: "flex", flexDirection: "column", gap: 14 }}>
              <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 12 }}>
                <div>
                  <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
                    <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>{owner.fullName}</h2>
                    {data.hasFullControlContract && (
                      <span style={{
                        fontSize: 11,
                        fontWeight: 700,
                        padding: "3px 9px",
                        borderRadius: 999,
                        background: owner.overallRemittanceStatus === "Remittance Due" ? "#FDF0DA" : "rgba(31,122,77,0.12)",
                        color: owner.overallRemittanceStatus === "Remittance Due" ? "#9A5A0B" : "#1F7A4D",
                      }}>
                        {owner.overallRemittanceStatus}
                      </span>
                    )}
                  </div>
                  <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 3 }}>
                    {owner.phoneNumber} {owner.email ? `· ${owner.email}` : ""} · {owner.propertiesCount} propert{owner.propertiesCount === 1 ? "y" : "ies"}
                  </div>
                </div>
                {data.hasFullControlContract && owner.totalRemittedOrDueKes > 0 && (
                  <div style={{ textAlign: "right" }}>
                    <div style={{ fontSize: 10, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>Latest Net Remittance</div>
                    <div className="ml-serif" style={{ fontSize: 20, fontWeight: 700, color: "#1F7A4D" }}>
                      KES {owner.totalRemittedOrDueKes.toLocaleString()}
                    </div>
                  </div>
                )}
              </div>

              <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 310px), 1fr))", gap: 12 }}>
                {owner.properties.map((p) => (
                  <div key={p.propertyId} style={{ padding: 14, borderRadius: 12, border: "1px solid var(--ml-border)", background: "var(--ml-surface-soft)", display: "flex", flexDirection: "column", gap: 8 }}>
                    <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", gap: 8 }}>
                      <div>
                        <div style={{ fontWeight: 700, fontSize: 14, display: "flex", alignItems: "center", gap: 6 }}>
                          <Building2 size={14} color="#F2A93B" /> {p.propertyName}
                        </div>
                        <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>
                          {p.location || "Kenya"} · {p.occupiedUnits}/{p.unitCount} units occupied
                        </div>
                      </div>
                      <span style={{
                        fontSize: 10,
                        fontWeight: 800,
                        padding: "3px 8px",
                        borderRadius: 999,
                        background: p.contractType === "FullControl" ? "#0B2545" : "#FDF0DA",
                        color: p.contractType === "FullControl" ? "#F2A93B" : "#9A5A0B",
                      }}>
                        {p.contractType === "FullControl" ? "Full Control" : "Collection Only"}
                      </span>
                    </div>

                    <div style={{ fontSize: 12, color: "var(--ml-text-primary)", display: "grid", gridTemplateColumns: "1fr 1fr", gap: 6 }}>
                      <div>
                        <span style={{ color: "var(--ml-text-secondary)" }}>Commission: </span>
                        <strong>
                          {p.commissionModel === "FixedFee"
                            ? `KES ${p.fixedCommissionAmountKes.toLocaleString()} fixed`
                            : `${p.commissionPercent}%`}
                        </strong>
                      </div>
                      <div>
                        <span style={{ color: "var(--ml-text-secondary)" }}>Remittance Day: </span>
                        <strong>Day {p.remittanceDayOfMonth}</strong>
                      </div>
                      <div>
                        <span style={{ color: "var(--ml-text-secondary)" }}>Expense Limit: </span>
                        <strong>KES {p.expenseApprovalLimitKes.toLocaleString()}</strong>
                      </div>
                      <div>
                        <span style={{ color: "var(--ml-text-secondary)" }}>Status: </span>
                        <strong style={{ color: p.remittanceStatus === "Paid" ? "#1F7A4D" : "inherit" }}>{p.remittanceStatus}</strong>
                      </div>
                    </div>

                    <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", paddingTop: 6, borderTop: "1px solid var(--ml-border)" }}>
                      <button
                        type="button"
                        onClick={() =>
                          setEditingProp({
                            propertyId: p.propertyId,
                            propertyName: p.propertyName,
                            contractType: p.contractType,
                            commissionModel: p.commissionModel,
                            commissionPercent: p.commissionPercent,
                            fixedCommissionAmountKes: p.fixedCommissionAmountKes,
                            remittanceDayOfMonth: p.remittanceDayOfMonth,
                            expenseApprovalLimitKes: p.expenseApprovalLimitKes,
                            notes: p.contractNotes,
                          })
                        }
                        style={{ padding: "6px 11px", borderRadius: 8, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-card)", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
                      >
                        Edit Contract
                      </button>
                      {p.contractType === "FullControl" ? (
                        <Link href="/dashboard/money?tab=remittances" style={{ fontSize: 12, fontWeight: 700, color: "#9A5A0B", textDecoration: "none", display: "inline-flex", alignItems: "center", gap: 4 }}>
                          Remittances <ArrowUpRight size={13} />
                        </Link>
                      ) : (
                        <span style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>Rent goes straight to owner</span>
                      )}
                    </div>
                  </div>
                ))}
              </div>
            </div>
          ))}

          {/* Unassigned Owner Properties */}
          {data.unassignedProperties.length > 0 && (
            <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20 }}>
              <h3 className="ml-serif" style={{ margin: "0 0 10px", fontSize: 18 }}>
                Properties Without an Owner Assigned ({data.unassignedProperties.length})
              </h3>
              <p style={{ margin: "0 0 14px", fontSize: 12, color: "var(--ml-text-secondary)" }}>
                Set the management contract type now or invite the property owner so statements go straight to them.
              </p>
              <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 300px), 1fr))", gap: 12 }}>
                {data.unassignedProperties.map((p) => (
                  <div key={p.propertyId} style={{ padding: 14, borderRadius: 12, border: "1px solid var(--ml-border)", background: "var(--ml-surface-soft)", display: "flex", flexDirection: "column", gap: 8 }}>
                    <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                      <strong>{p.propertyName}</strong>
                      <span style={{
                        fontSize: 10,
                        fontWeight: 800,
                        padding: "3px 8px",
                        borderRadius: 999,
                        background: p.contractType === "FullControl" ? "#0B2545" : "#FDF0DA",
                        color: p.contractType === "FullControl" ? "#F2A93B" : "#9A5A0B",
                      }}>
                        {p.contractType === "FullControl" ? "Full Control" : "Collection Only"}
                      </span>
                    </div>
                    <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
                      {p.location || "Kenya"} · {p.unitCount} units · Commission{" "}
                      {p.commissionModel === "FixedFee" ? `KES ${p.fixedCommissionAmountKes.toLocaleString()}` : `${p.commissionPercent}%`}
                    </div>
                    <div style={{ display: "flex", gap: 8, marginTop: 4 }}>
                      <button
                        type="button"
                        onClick={() =>
                          setEditingProp({
                            propertyId: p.propertyId,
                            propertyName: p.propertyName,
                            contractType: p.contractType,
                            commissionModel: p.commissionModel,
                            commissionPercent: p.commissionPercent,
                            fixedCommissionAmountKes: p.fixedCommissionAmountKes,
                            remittanceDayOfMonth: p.remittanceDayOfMonth,
                            expenseApprovalLimitKes: p.expenseApprovalLimitKes,
                          })
                        }
                        style={{ padding: "6px 11px", borderRadius: 8, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-card)", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
                      >
                        Set Contract
                      </button>
                      <button
                        type="button"
                        onClick={() => {
                          setInvitePropertyId(p.propertyId);
                          setTab("invite");
                        }}
                        style={{ padding: "6px 11px", borderRadius: 8, border: "none", background: "#F2A93B", color: "#0B2545", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
                      >
                        Link / Invite Owner
                      </button>
                    </div>
                  </div>
                ))}
              </div>
            </div>
          )}
        </div>
      )}

      {/* Tab 2: Invite Owner */}
      {tab === "invite" && (
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))", gap: 20 }}>
          <form onSubmit={handleInviteOwner} style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 22, display: "flex", flexDirection: "column", gap: 14 }}>
            <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Invite &amp; Link Property Owner</h2>
            <p style={{ margin: 0, fontSize: 13, color: "var(--ml-text-secondary)" }}>
              We link the owner to their building and send an SMS invite so they can sign in and view owner statements &amp; contracts.
            </p>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Building / Property *</label>
              <select required value={invitePropertyId} onChange={(e) => setInvitePropertyId(e.target.value)} style={inputStyle}>
                <option value="">Select property…</option>
                {allPropertyOptions.map((o) => (
                  <option key={o.id} value={o.id}>{o.name}</option>
                ))}
              </select>
            </div>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Owner Full Name *</label>
              <input required type="text" placeholder="e.g. Jane Wanjiku" value={inviteName} onChange={(e) => setInviteName(e.target.value)} style={inputStyle} />
            </div>
            <PhoneCountryInput
              id="invite-owner-phone"
              label="Owner Phone (SMS Invite) *"
              countryIso={inviteCountry}
              nationalNumber={invitePhone}
              onCountryChange={setInviteCountry}
              onNumberChange={setInvitePhone}
            />
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Email (Optional)</label>
              <input type="email" placeholder="owner@example.com" value={inviteEmail} onChange={(e) => setInviteEmail(e.target.value)} style={inputStyle} />
            </div>
            <button type="submit" disabled={busy || !invitePropertyId} style={{ padding: "11px 16px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
              {busy ? "Sending Invite…" : "Link Owner & Send SMS Invite"}
            </button>
          </form>

          {data && data.pendingInvites.length > 0 && (
            <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 22 }}>
              <h3 className="ml-serif" style={{ margin: "0 0 12px", fontSize: 18 }}>Pending Handover Invites</h3>
              <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
                {data.pendingInvites.map((inv) => (
                  <div key={inv.referralId} style={{ padding: 12, borderRadius: 10, border: "1px solid var(--ml-border)", fontSize: 12 }}>
                    <strong>{inv.propertyName}</strong> · Owner: {inv.landlordName} ({inv.maskedPhone})
                    <div style={{ color: "#9A5A0B", fontWeight: 700, marginTop: 2 }}>{inv.status}</div>
                  </div>
                ))}
              </div>
            </div>
          )}
        </div>
      )}

      {/* Tab 3: Owner Statements Sent */}
      {tab === "statements" && data && (
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20 }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 14 }}>
            <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Owner Statements Sent</h2>
            <Link href="/dashboard/money?tab=reports" style={{ fontSize: 12, fontWeight: 700, color: "#9A5A0B", textDecoration: "none" }}>
              Open Financial Reports →
            </Link>
          </div>
          <div style={{ overflowX: "auto" }}>
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
              <thead>
                <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                  <th style={{ padding: 8 }}>Ref</th>
                  <th style={{ padding: 8 }}>Property</th>
                  <th style={{ padding: 8 }}>Period</th>
                  <th style={{ padding: 8 }}>Rent Collected</th>
                  <th style={{ padding: 8 }}>Commission</th>
                  <th style={{ padding: 8 }}>Expenses</th>
                  <th style={{ padding: 8 }}>Net Due</th>
                  <th style={{ padding: 8 }}>Status</th>
                </tr>
              </thead>
              <tbody>
                {data.statementsSent.length === 0 ? (
                  <tr><td colSpan={8} style={{ padding: 14, color: "var(--ml-text-secondary)" }}>No owner statements generated yet.</td></tr>
                ) : (
                  data.statementsSent.map((s) => (
                    <tr key={s.id} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                      <td style={{ padding: 8, fontWeight: 700 }}>{s.statementReference}</td>
                      <td style={{ padding: 8 }}>{s.propertyName}</td>
                      <td style={{ padding: 8 }}>{s.billingPeriod}</td>
                      <td style={{ padding: 8 }}>KES {s.grossRentCollectedKes.toLocaleString()}</td>
                      <td style={{ padding: 8 }}>KES {s.managementCommissionKes.toLocaleString()}</td>
                      <td style={{ padding: 8 }}>KES {s.approvedExpensesKes.toLocaleString()}</td>
                      <td style={{ padding: 8, fontWeight: 800, color: "#1F7A4D" }}>KES {s.netRemittanceDueKes.toLocaleString()}</td>
                      <td style={{ padding: 8 }}>
                        {s.status === "Paid" ? (
                          <span style={{ color: "#1F7A4D", fontWeight: 700 }}><CheckCircle2 size={12} style={{ verticalAlign: "middle" }} /> Paid ({s.paymentReference})</span>
                        ) : (
                          <span style={{ color: "#9A5A0B", fontWeight: 700 }}><Clock size={12} style={{ verticalAlign: "middle" }} /> {s.status}</span>
                        )}
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* Tab 4: Remittance Status per Owner (Full Control) */}
      {tab === "remittances" && data && data.hasFullControlContract && (
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20 }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 14 }}>
            <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Remittance Status per Owner</h2>
            <Link href="/dashboard/money?tab=remittances" style={{ padding: "8px 14px", borderRadius: 9, background: "#0B2545", color: "#fff", textDecoration: "none", fontSize: 12, fontWeight: 700 }}>
              Record Owner Remittances →
            </Link>
          </div>
          <div style={{ overflowX: "auto" }}>
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
              <thead>
                <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                  <th style={{ padding: 8 }}>Owner</th>
                  <th style={{ padding: 8 }}>Property</th>
                  <th style={{ padding: 8 }}>Contract</th>
                  <th style={{ padding: 8 }}>Remit Day</th>
                  <th style={{ padding: 8 }}>Latest Period</th>
                  <th style={{ padding: 8 }}>Net Remittance</th>
                  <th style={{ padding: 8 }}>Status / Reference</th>
                </tr>
              </thead>
              <tbody>
                {data.owners.flatMap((o) =>
                  o.properties.map((p) => (
                    <tr key={`${o.ownerId}-${p.propertyId}`} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                      <td style={{ padding: 8, fontWeight: 700 }}>{o.fullName}</td>
                      <td style={{ padding: 8 }}>{p.propertyName}</td>
                      <td style={{ padding: 8 }}>{p.contractType === "FullControl" ? "Full Control" : "Collection Only"}</td>
                      <td style={{ padding: 8 }}>Day {p.remittanceDayOfMonth}</td>
                      <td style={{ padding: 8 }}>{p.latestBillingPeriod || "—"}</td>
                      <td style={{ padding: 8, fontWeight: 700 }}>{p.contractType === "FullControl" ? `KES ${p.latestNetDueKes.toLocaleString()}` : "—"}</td>
                      <td style={{ padding: 8 }}>{p.remittanceStatus}{p.latestPaymentReference ? ` (${p.latestPaymentReference})` : ""}</td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* Edit Contract Modal */}
      {editingProp && (
        <div
          style={{
            position: "fixed",
            inset: 0,
            background: "rgba(7, 26, 51, 0.6)",
            backdropFilter: "blur(4px)",
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
            zIndex: 1000,
            padding: 16,
          }}
          onClick={() => setEditingProp(null)}
        >
          <form
            onSubmit={handleSaveContract}
            onClick={(e) => e.stopPropagation()}
            style={{
              background: "var(--ml-surface-card)",
              borderRadius: 18,
              width: "100%",
              maxWidth: 500,
              padding: 24,
              border: "1px solid var(--ml-border)",
              display: "flex",
              flexDirection: "column",
              gap: 14,
            }}
          >
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <div>
                <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Management Contract</h2>
                <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>{editingProp.propertyName}</div>
              </div>
              <button type="button" onClick={() => setEditingProp(null)} style={{ background: "transparent", border: "none", cursor: "pointer", color: "var(--ml-text-secondary)" }}>
                <X size={18} />
              </button>
            </div>

            <div>
              <label style={{ fontSize: 12, fontWeight: 700, display: "block", marginBottom: 6 }}>Contract Type</label>
              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 8 }}>
                {[
                  {
                    value: "CollectionOnly",
                    title: "Collection Only",
                    desc: "Rent goes straight to owner. Run tenants, water & repairs.",
                  },
                  {
                    value: "FullControl",
                    title: "Full Control",
                    desc: "Rent paid to manager. Pay expenses, take commission & remit.",
                  },
                ].map((opt) => {
                  const sel = editingProp.contractType === opt.value;
                  return (
                    <button
                      key={opt.value}
                      type="button"
                      onClick={() => setEditingProp({ ...editingProp, contractType: opt.value as "CollectionOnly" | "FullControl" })}
                      style={{
                        padding: 10,
                        borderRadius: 10,
                        textAlign: "left",
                        cursor: "pointer",
                        border: sel ? "2px solid #F2A93B" : "1px solid var(--ml-border)",
                        background: sel ? "#FDF0DA" : "var(--ml-surface-soft)",
                        color: "#0B2545",
                      }}
                    >
                      <div style={{ fontSize: 12, fontWeight: 800 }}>{opt.title}</div>
                      <div style={{ fontSize: 11, color: "#3D5573", marginTop: 2 }}>{opt.desc}</div>
                    </button>
                  );
                })}
              </div>
            </div>

            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
              <div>
                <label style={{ fontSize: 12, fontWeight: 600 }}>Commission Model</label>
                <select
                  value={editingProp.commissionModel}
                  onChange={(e) => setEditingProp({ ...editingProp, commissionModel: e.target.value as "Percentage" | "FixedFee" })}
                  style={inputStyle}
                >
                  <option value="Percentage">% of Rent Collected</option>
                  <option value="FixedFee">Fixed Monthly Fee (KES)</option>
                </select>
              </div>
              {editingProp.commissionModel === "Percentage" ? (
                <div>
                  <label style={{ fontSize: 12, fontWeight: 600 }}>Commission (%)</label>
                  <input
                    type="number"
                    step="0.5"
                    min={0}
                    max={50}
                    value={editingProp.commissionPercent}
                    onChange={(e) => setEditingProp({ ...editingProp, commissionPercent: Number(e.target.value) })}
                    style={inputStyle}
                  />
                </div>
              ) : (
                <div>
                  <label style={{ fontSize: 12, fontWeight: 600 }}>Fixed Fee (KES)</label>
                  <input
                    type="number"
                    step="100"
                    min={0}
                    value={editingProp.fixedCommissionAmountKes}
                    onChange={(e) => setEditingProp({ ...editingProp, fixedCommissionAmountKes: Number(e.target.value) })}
                    style={inputStyle}
                  />
                </div>
              )}
            </div>

            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
              <div>
                <label style={{ fontSize: 12, fontWeight: 600 }}>Remittance Day (1-28)</label>
                <input
                  type="number"
                  min={1}
                  max={28}
                  value={editingProp.remittanceDayOfMonth}
                  onChange={(e) => setEditingProp({ ...editingProp, remittanceDayOfMonth: Number(e.target.value) })}
                  style={inputStyle}
                />
              </div>
              <div>
                <label style={{ fontSize: 12, fontWeight: 600 }}>Owner Expense Limit (KES)</label>
                <input
                  type="number"
                  min={0}
                  value={editingProp.expenseApprovalLimitKes}
                  onChange={(e) => setEditingProp({ ...editingProp, expenseApprovalLimitKes: Number(e.target.value) })}
                  style={inputStyle}
                />
              </div>
            </div>

            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Contract Notes</label>
              <input
                value={editingProp.notes || ""}
                onChange={(e) => setEditingProp({ ...editingProp, notes: e.target.value })}
                placeholder="Optional terms or agreement ref"
                style={inputStyle}
              />
            </div>

            <div style={{ display: "flex", justifyContent: "flex-end", gap: 8 }}>
              <button type="button" onClick={() => setEditingProp(null)} style={{ padding: "9px 14px", borderRadius: 9, border: "1px solid var(--ml-border)", background: "transparent", fontSize: 12, cursor: "pointer" }}>
                Cancel
              </button>
              <button type="submit" disabled={busy} style={{ padding: "9px 18px", borderRadius: 9, border: "none", background: "#0B2545", color: "#fff", fontSize: 13, fontWeight: 700, cursor: "pointer" }}>
                {busy ? "Saving…" : "Save Contract"}
              </button>
            </div>
          </form>
        </div>
      )}
    </div>
  );
}
