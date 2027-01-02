"use client";

import { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import { Users, Plus, MessageSquare, DoorOpen, FileText, Search, Send, X } from "lucide-react";
import { api } from "@/lib/api/client";
import type { PropertyDto, TenancySummaryDto, TenantDto } from "@/types/domain";
import PhoneCountryInput from "@/components/ui/PhoneCountryInput";
import { buildFullPhoneNumber } from "@/lib/geo/countries";

interface UnitOption {
  id: string;
  propertyId: string;
  buildingName: string;
  unitNumber: string;
  monthlyRent: number;
  isOccupied: boolean;
}

export default function TenantsWorkspacePage() {
  const [tenants, setTenants] = useState<TenantDto[]>([]);
  const [tenancies, setTenancies] = useState<TenancySummaryDto[]>([]);
  const [properties, setProperties] = useState<PropertyDto[]>([]);
  const [units, setUnits] = useState<UnitOption[]>([]);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [toast, setToast] = useState("");
  const [search, setSearch] = useState("");
  const [tab, setTab] = useState<"leases" | "sms">("leases");

  // Modals
  const [showAddTenant, setShowAddTenant] = useState(false);
  const [tFirstName, setTFirstName] = useState("");
  const [tLastName, setTLastName] = useState("");
  const [tCountry, setTCountry] = useState("KE");
  const [tPhone, setTPhone] = useState("");
  const [tEmail, setTEmail] = useState("");
  const [tNationalId, setTNationalId] = useState("");

  const [showNewLease, setShowNewLease] = useState(false);
  const [leaseUnitId, setLeaseUnitId] = useState("");
  const [leaseTenantId, setLeaseTenantId] = useState("");
  const [leaseRent, setLeaseRent] = useState("");
  const [leaseDeposit, setLeaseDeposit] = useState("");
  const [leaseStart, setLeaseStart] = useState(new Date().toISOString().slice(0, 10));

  // SMS sender
  const [smsPropertyId, setSmsPropertyId] = useState("");
  const [smsChannel, setSmsChannel] = useState<"Sms" | "WhatsApp">("Sms");
  const [smsMessage, setSmsMessage] = useState("Hi {name}, quick update from management for unit {unit}: ");
  const [smsSelectedAptIds, setSmsSelectedAptIds] = useState<string[]>([]);
  const [smsResult, setSmsResult] = useState<{ unitNumber: string; tenantName: string; whatsAppUrl: string }[]>([]);

  useEffect(() => {
    const syncTab = () => {
      if (typeof window === "undefined") return;
      const t = new URLSearchParams(window.location.search).get("tab");
      if (t === "sms" || t === "leases") setTab(t);
    };
    syncTab();
    window.addEventListener("popstate", syncTab);
    return () => window.removeEventListener("popstate", syncTab);
  }, []);

  const loadAll = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const [tList, leaseList, propList, unitList] = await Promise.all([
        api.get<TenantDto[]>("/api/v1/tenants"),
        api.get<TenancySummaryDto[]>("/api/v1/tenancies"),
        api.get<PropertyDto[]>("/api/v1/properties"),
        api.get<UnitOption[]>("/api/v1/property-management/units").catch(() => []),
      ]);
      setTenants(tList || []);
      setTenancies(leaseList || []);
      setProperties(propList || []);
      setUnits(unitList || []);
      if (!smsPropertyId && propList?.length > 0) setSmsPropertyId(propList[0].id);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not load tenants & leases.");
    } finally {
      setLoading(false);
    }
  }, [smsPropertyId]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  const handleCreateTenant = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError("");
    try {
      const newId = await api.post<string>("/api/v1/tenants", {
        firstName: tFirstName.trim(),
        lastName: tLastName.trim(),
        phoneNumber: buildFullPhoneNumber(tCountry, tPhone),
        email: tEmail.trim() || null,
        nationalId: tNationalId.trim() || null,
      });
      setToast("Tenant created.");
      setShowAddTenant(false);
      setTFirstName("");
      setTLastName("");
      setTPhone("");
      setTEmail("");
      setTNationalId("");
      setLeaseTenantId(typeof newId === "string" ? newId : "");
      await loadAll();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not create tenant.");
    } finally {
      setBusy(false);
    }
  };

  const handleCreateLease = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!leaseUnitId || !leaseTenantId) return;
    setBusy(true);
    setError("");
    try {
      await api.post("/api/v1/tenancies", {
        unitId: leaseUnitId,
        primaryTenantId: leaseTenantId,
        monthlyRent: Number(leaseRent) || 0,
        securityDeposit: Number(leaseDeposit) || 0,
        startDate: new Date(leaseStart).toISOString(),
        rentPaymentDueDay: 5,
      });
      setToast("Lease created and unit marked occupied.");
      setShowNewLease(false);
      await loadAll();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not create lease.");
    } finally {
      setBusy(false);
    }
  };

  const handleSendSms = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!smsPropertyId || !smsMessage.trim()) return;
    setBusy(true);
    setError("");
    setToast("");
    try {
      const res = await api.post<{ recipientCount: number; smsSentCount: number; activeSenderId: string; items: { unitNumber: string; tenantName: string; whatsAppUrl: string }[] }>(
        "/api/v1/communication/bulk-sms/send",
        {
          propertyId: smsPropertyId,
          apartmentIds: smsSelectedAptIds.length > 0 ? smsSelectedAptIds : null,
          messageBody: smsMessage.trim(),
          channel: smsChannel,
        }
      );
      setSmsResult(res.items || []);
      setToast(
        smsChannel === "Sms"
          ? `Sent SMS to ${res.smsSentCount} of ${res.recipientCount} tenants via ${res.activeSenderId}.`
          : `Prepared ${res.recipientCount} WhatsApp message links.`
      );
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to send SMS.");
    } finally {
      setBusy(false);
    }
  };

  const vacantUnits = units.filter((u) => !u.isOccupied);
  const propActiveTenancies = tenancies.filter((t) => (!smsPropertyId || t.propertyId === smsPropertyId) && (t.status === "Active" || (t.status as string) === "NoticeGiven"));
  const filteredTenancies = tenancies.filter((t) => {
    const q = search.toLowerCase();
    return (
      !q ||
      t.primaryTenant?.fullName?.toLowerCase().includes(q) ||
      t.unitNumber?.toLowerCase().includes(q) ||
      t.propertyName?.toLowerCase().includes(q) ||
      t.primaryTenant?.phoneNumber?.includes(q)
    );
  });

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

  return (
    <div style={{ padding: "24px 28px 60px", maxWidth: 1280, display: "flex", flexDirection: "column", gap: 20 }}>
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-end", flexWrap: "wrap", gap: 14 }}>
        <div>
          <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 6 }}>
            <Users size={14} /> Tenants, Leases &amp; Resident Messaging
          </div>
          <h1 className="ml-serif" style={{ margin: "4px 0 0", fontSize: 28, fontWeight: 700 }}>Tenants</h1>
        </div>

        <div style={{ display: "flex", gap: 8, flexWrap: "wrap" }}>
          <Link href="/dashboard/tenancies/move-out" style={{ padding: "9px 14px", borderRadius: 9, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-card)", color: "var(--ml-text-primary)", textDecoration: "none", fontSize: 12, fontWeight: 700, display: "inline-flex", alignItems: "center", gap: 6 }}>
            <DoorOpen size={14} /> Notice &amp; Move-Out
          </Link>
          <button type="button" onClick={() => setShowAddTenant(true)} style={{ padding: "9px 14px", borderRadius: 9, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
            <Plus size={14} /> Add Tenant
          </button>
          <button type="button" onClick={() => setShowNewLease(true)} style={{ padding: "9px 14px", borderRadius: 9, border: "none", background: "#F2A93B", color: "#0B2545", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
            <FileText size={14} /> Assign Unit / Lease
          </button>
        </div>
      </div>

      {toast && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{toast}</div>}
      {error && <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{error}</div>}

      <div style={{ display: "flex", gap: 8 }}>
        {[
          { key: "leases", label: `Tenants & Leases (${tenancies.length})`, icon: Users },
          { key: "sms", label: "Send an SMS", icon: MessageSquare },
        ].map((t) => {
          const Icon = t.icon;
          const active = tab === t.key;
          return (
            <button
              key={t.key}
              type="button"
              onClick={() => setTab(t.key as typeof tab)}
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
              <Icon size={14} /> {t.label}
            </button>
          );
        })}
      </div>

      {tab === "leases" && (
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20, display: "flex", flexDirection: "column", gap: 14 }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10 }}>
            <div style={{ position: "relative", minWidth: 260, flex: 1, maxWidth: 420 }}>
              <Search size={14} style={{ position: "absolute", left: 10, top: "50%", transform: "translateY(-50%)", color: "var(--ml-text-dim)" }} />
              <input value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Search tenant, phone, unit, or building…" style={{ ...inputStyle, paddingLeft: 32 }} />
            </div>
            <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
              {tenants.length} registered tenant{tenants.length === 1 ? "" : "s"} · {filteredTenancies.length} lease record{filteredTenancies.length === 1 ? "" : "s"}
            </div>
          </div>

          {loading ? (
            <div style={{ padding: 20, color: "var(--ml-text-secondary)" }}>Loading tenants &amp; leases…</div>
          ) : (
            <div style={{ overflowX: "auto" }}>
              <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
                <thead>
                  <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                    <th style={{ padding: 8 }}>Tenant</th>
                    <th style={{ padding: 8 }}>Phone</th>
                    <th style={{ padding: 8 }}>Building &amp; Unit</th>
                    <th style={{ padding: 8 }}>Monthly Rent</th>
                    <th style={{ padding: 8 }}>Deposit</th>
                    <th style={{ padding: 8 }}>Status</th>
                    <th style={{ padding: 8 }}>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {filteredTenancies.length === 0 ? (
                    <tr><td colSpan={7} style={{ padding: 14, color: "var(--ml-text-secondary)" }}>No lease records matched.</td></tr>
                  ) : (
                    filteredTenancies.map((t) => (
                      <tr key={t.id} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                        <td style={{ padding: 8, fontWeight: 700 }}>{t.primaryTenant?.fullName || "Tenant"}</td>
                        <td style={{ padding: 8 }}>{t.primaryTenant?.phoneNumber || "—"}</td>
                        <td style={{ padding: 8 }}>{t.propertyName} · <strong>{t.unitNumber}</strong></td>
                        <td style={{ padding: 8 }}>KES {(t.monthlyRent || 0).toLocaleString()}</td>
                        <td style={{ padding: 8 }}>KES {(t.securityDeposit || 0).toLocaleString()}</td>
                        <td style={{ padding: 8 }}>
                          <span style={{ padding: "2px 8px", borderRadius: 999, fontSize: 11, fontWeight: 700, background: t.status === "Active" ? "rgba(31,122,77,0.12)" : "#FDF0DA", color: t.status === "Active" ? "#1F7A4D" : "#9A5A0B" }}>
                            {t.status}
                          </span>
                        </td>
                        <td style={{ padding: 8, display: "flex", gap: 6 }}>
                          <button
                            type="button"
                            onClick={() => {
                              setSmsPropertyId(t.propertyId);
                              setSmsSelectedAptIds([t.unitId]);
                              setTab("sms");
                            }}
                            style={{ padding: "4px 8px", borderRadius: 6, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 11, fontWeight: 700, cursor: "pointer" }}
                          >
                            SMS
                          </button>
                          <Link href="/dashboard/rent/statements" style={{ padding: "4px 8px", borderRadius: 6, border: "1px solid var(--ml-border)", textDecoration: "none", fontSize: 11, color: "var(--ml-text-primary)" }}>
                            Statement
                          </Link>
                        </td>
                      </tr>
                    ))
                  )}
                </tbody>
              </table>
            </div>
          )}
        </div>
      )}

      {tab === "sms" && (
        <form onSubmit={handleSendSms} style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 22, display: "flex", flexDirection: "column", gap: 14 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Send SMS to Tenants</h2>
          <p style={{ margin: 0, fontSize: 13, color: "var(--ml-text-secondary)" }}>
            Personalize with <code>{"{name}"}</code> and <code>{"{unit}"}</code>. Charged per recipient from your SMS Credit wallet.
          </p>

          <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(220px, 1fr))", gap: 12 }}>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Building</label>
              <select
                value={smsPropertyId}
                onChange={(e) => {
                  setSmsPropertyId(e.target.value);
                  setSmsSelectedAptIds([]);
                }}
                style={inputStyle}
              >
                {properties.map((p) => (
                  <option key={p.id} value={p.id}>{p.name}</option>
                ))}
              </select>
            </div>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Channel</label>
              <select value={smsChannel} onChange={(e) => setSmsChannel(e.target.value as "Sms" | "WhatsApp")} style={inputStyle}>
                <option value="Sms">Send via SMS (MajiLedger Wallet)</option>
                <option value="WhatsApp">Prepare WhatsApp Links</option>
              </select>
            </div>
          </div>

          <div>
            <div style={{ fontSize: 12, fontWeight: 600, marginBottom: 6 }}>
              Recipients ({smsSelectedAptIds.length === 0 ? `All ${propActiveTenancies.length} occupied units in selected building` : `${smsSelectedAptIds.length} selected`})
            </div>
            <div style={{ display: "flex", flexWrap: "wrap", gap: 6 }}>
              {propActiveTenancies.map((t) => {
                const picked = smsSelectedAptIds.includes(t.unitId);
                return (
                  <button
                    key={t.id}
                    type="button"
                    onClick={() =>
                      setSmsSelectedAptIds((prev) =>
                        prev.includes(t.unitId) ? prev.filter((x) => x !== t.unitId) : [...prev, t.unitId]
                      )
                    }
                    style={{
                      padding: "5px 10px",
                      borderRadius: 999,
                      border: picked ? "1.5px solid #F2A93B" : "1px solid var(--ml-border)",
                      background: picked ? "#FDF0DA" : "var(--ml-surface-soft)",
                      color: "#0B2545",
                      fontSize: 11,
                      fontWeight: 600,
                      cursor: "pointer",
                    }}
                  >
                    {t.unitNumber} · {t.primaryTenant?.fullName}
                  </button>
                );
              })}
            </div>
          </div>

          <div>
            <label style={{ fontSize: 12, fontWeight: 600 }}>Message</label>
            <textarea rows={4} required value={smsMessage} onChange={(e) => setSmsMessage(e.target.value)} style={inputStyle} />
          </div>

          <div>
            <button type="submit" disabled={busy || !smsPropertyId} style={{ padding: "10px 18px", borderRadius: 10, border: "none", background: "#0B2545", color: "#fff", fontWeight: 700, fontSize: 13, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 6 }}>
              <Send size={14} /> {busy ? "Sending…" : "Send Message"}
            </button>
          </div>

          {smsChannel === "WhatsApp" && smsResult.length > 0 && (
            <div style={{ display: "flex", flexWrap: "wrap", gap: 8 }}>
              {smsResult.map((r) => (
                <a key={r.unitNumber} href={r.whatsAppUrl} target="_blank" rel="noopener noreferrer" style={{ padding: "6px 10px", borderRadius: 8, background: "rgba(31,122,77,0.1)", color: "#1F7A4D", textDecoration: "none", fontSize: 12, fontWeight: 700 }}>
                  Open WhatsApp · {r.unitNumber} ({r.tenantName})
                </a>
              ))}
            </div>
          )}
        </form>
      )}

      {/* Modal: Add Tenant */}
      {showAddTenant && (
        <div style={{ position: "fixed", inset: 0, background: "rgba(7,26,51,0.6)", zIndex: 1000, display: "flex", alignItems: "center", justifyContent: "center", padding: 16 }} onClick={() => setShowAddTenant(false)}>
          <form onSubmit={handleCreateTenant} onClick={(e) => e.stopPropagation()} style={{ background: "var(--ml-surface-card)", borderRadius: 16, width: "100%", maxWidth: 460, padding: 24, display: "flex", flexDirection: "column", gap: 12 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Add Tenant</h2>
              <button type="button" onClick={() => setShowAddTenant(false)} style={{ background: "transparent", border: "none", cursor: "pointer" }}><X size={18} /></button>
            </div>
            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
              <input required placeholder="First name *" value={tFirstName} onChange={(e) => setTFirstName(e.target.value)} style={inputStyle} />
              <input required placeholder="Last name *" value={tLastName} onChange={(e) => setTLastName(e.target.value)} style={inputStyle} />
            </div>
            <PhoneCountryInput id="new-tenant-phone" label="Phone Number *" countryIso={tCountry} nationalNumber={tPhone} onCountryChange={setTCountry} onNumberChange={setTPhone} />
            <input type="email" placeholder="Email (optional)" value={tEmail} onChange={(e) => setTEmail(e.target.value)} style={inputStyle} />
            <input placeholder="National ID (optional)" value={tNationalId} onChange={(e) => setTNationalId(e.target.value)} style={inputStyle} />
            <button type="submit" disabled={busy} style={{ padding: "10px 16px", borderRadius: 10, border: "none", background: "#0B2545", color: "#fff", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
              {busy ? "Saving…" : "Save Tenant"}
            </button>
          </form>
        </div>
      )}

      {/* Modal: New Lease */}
      {showNewLease && (
        <div style={{ position: "fixed", inset: 0, background: "rgba(7,26,51,0.6)", zIndex: 1000, display: "flex", alignItems: "center", justifyContent: "center", padding: 16 }} onClick={() => setShowNewLease(false)}>
          <form onSubmit={handleCreateLease} onClick={(e) => e.stopPropagation()} style={{ background: "var(--ml-surface-card)", borderRadius: 16, width: "100%", maxWidth: 460, padding: 24, display: "flex", flexDirection: "column", gap: 12 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Assign Unit &amp; Lease</h2>
              <button type="button" onClick={() => setShowNewLease(false)} style={{ background: "transparent", border: "none", cursor: "pointer" }}><X size={18} /></button>
            </div>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Vacant Unit *</label>
              <select
                required
                value={leaseUnitId}
                onChange={(e) => {
                  const uid = e.target.value;
                  setLeaseUnitId(uid);
                  const found = vacantUnits.find((u) => u.id === uid);
                  if (found) {
                    setLeaseRent(String(found.monthlyRent || ""));
                    setLeaseDeposit(String(found.monthlyRent || ""));
                  }
                }}
                style={inputStyle}
              >
                <option value="">Select vacant unit…</option>
                {vacantUnits.map((u) => (
                  <option key={u.id} value={u.id}>{u.buildingName} · {u.unitNumber}</option>
                ))}
              </select>
            </div>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Tenant *</label>
              <select required value={leaseTenantId} onChange={(e) => setLeaseTenantId(e.target.value)} style={inputStyle}>
                <option value="">Select tenant…</option>
                {tenants.map((t) => (
                  <option key={t.id} value={t.id}>{t.fullName} ({t.phoneNumber})</option>
                ))}
              </select>
            </div>
            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
              <div>
                <label style={{ fontSize: 12, fontWeight: 600 }}>Monthly Rent (KES)</label>
                <input required type="number" min={0} value={leaseRent} onChange={(e) => setLeaseRent(e.target.value)} style={inputStyle} />
              </div>
              <div>
                <label style={{ fontSize: 12, fontWeight: 600 }}>Security Deposit (KES)</label>
                <input required type="number" min={0} value={leaseDeposit} onChange={(e) => setLeaseDeposit(e.target.value)} style={inputStyle} />
              </div>
            </div>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Start Date</label>
              <input required type="date" value={leaseStart} onChange={(e) => setLeaseStart(e.target.value)} style={inputStyle} />
            </div>
            <button type="submit" disabled={busy} style={{ padding: "10px 16px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
              {busy ? "Creating Lease…" : "Create Lease"}
            </button>
          </form>
        </div>
      )}
    </div>
  );
}
