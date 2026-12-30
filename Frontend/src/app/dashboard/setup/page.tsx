"use client";

import { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import {
  CheckCircle2,
  Circle,
  Archive,
  RotateCcw,
  Plus,
  Send,
  Users,
  Building2,
  FileSpreadsheet,
  Clock,
  AlertTriangle,
  Gauge,
  Check,
  X,
} from "lucide-react";
import { api } from "@/lib/api/client";
import UniversalBulkImporter, { type BulkImportType } from "@/components/imports/UniversalBulkImporter";
import PhoneCountryInput from "@/components/ui/PhoneCountryInput";
import { buildFullPhoneNumber } from "@/lib/geo/countries";

interface SetupStep {
  key: string;
  title: string;
  description: string;
  completed: boolean;
  statusLabel: string;
}

interface SetupUnit {
  id: string;
  buildingId: string;
  buildingName: string;
  unitNumber: string;
  floor?: string;
  unitCategory?: string;
  monthlyRent: number;
  depositAmount: number;
  openingArrears: number;
  isOccupied: boolean;
  isArchived: boolean;
  hasActiveTenancy: boolean;
  tenantName?: string;
  assignedMeterNumberPreview?: string;
}

interface TeamRoleItem {
  id: string;
  personName: string;
  phoneNumberE164: string;
  roleName: string;
  roleType: string;
  status: string;
}

interface SelfRegItem {
  id: string;
  inviteToken: string;
  targetPhoneE164: string;
  submittedFullName?: string;
  submittedEmail?: string;
  submittedNationalId?: string;
  suggestedApartmentId?: string;
  suggestedUnitNumber?: string;
  status: string;
}

interface PropertyActivityItem {
  id: string;
  eventType: string;
  title: string;
  details?: string;
  performedBy: string;
  occurredAtUtc: string;
}

interface SetupChecklistData {
  propertyId: string;
  propertyName: string;
  type: string;
  county?: string;
  town?: string;
  physicalAddress?: string;
  verificationLevel: number;
  setupStatus: string;
  isDuplicateFlagged: boolean;
  duplicateFlagReason?: string;
  completionPercent: number;
  completedStepsCount: number;
  totalSteps: number;
  accountUsage: {
    accountId?: string;
    accountCode?: string;
    planType: string;
    activeUnitsCount: number;
    archivedUnitsCount: number;
    unitLimit: number;
    remainingFreeUnits: number;
  };
  portfolioProperties: { id: string; name: string; setupStatus: string; verificationLevel: number }[];
  steps: SetupStep[];
  units: SetupUnit[];
  teamRoles: TeamRoleItem[];
  tenantSelfRegistrations: SelfRegItem[];
  recentActivities: PropertyActivityItem[];
}

export default function SetupChecklistPage() {
  const [selectedPropertyId, setSelectedPropertyId] = useState<string>("");
  const [data, setData] = useState<SetupChecklistData | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [toast, setToast] = useState("");
  const [activeTab, setActiveTab] = useState<"confirm_property" | "units" | "team" | "tenants" | "invoices">("units");
  const [importerType, setImporterType] = useState<BulkImportType>("Tenants");
  const [showArchived, setShowArchived] = useState(false);

  // Confirm property form
  const [propName, setPropName] = useState("");
  const [propType, setPropType] = useState("Residential");
  const [propCounty, setPropCounty] = useState("");
  const [propTown, setPropTown] = useState("");
  const [propAddress, setPropAddress] = useState("");

  // Unit range generator
  const [prefix, setPrefix] = useState("A");
  const [startNum, setStartNum] = useState("101");
  const [rangeCount, setRangeCount] = useState("10");
  const [unitCategory, setUnitCategory] = useState("1 Bedroom");
  const [defaultRent, setDefaultRent] = useState("15000");
  const [defaultDeposit, setDefaultDeposit] = useState("15000");
  const [replaceBlanks, setReplaceBlanks] = useState(true);

  // Team invite
  const [teamName, setTeamName] = useState("");
  const [teamCountry, setTeamCountry] = useState("KE");
  const [teamPhone, setTeamPhone] = useState("");
  const [teamEmail, setTeamEmail] = useState("");
  const [teamTemplate, setTeamTemplate] = useState("Caretaker");

  // Single tenant / self-reg
  const [tenantMethod, setTenantMethod] = useState<"single" | "import" | "selfreg">("single");
  const [singleUnitId, setSingleUnitId] = useState("");
  const [singleName, setSingleName] = useState("");
  const [singleCountry, setSingleCountry] = useState("KE");
  const [singlePhone, setSinglePhone] = useState("");
  const [singleEmail, setSingleEmail] = useState("");
  const [singleIdNum, setSingleIdNum] = useState("");
  const [selfRegCountry, setSelfRegCountry] = useState("KE");
  const [selfRegPhone, setSelfRegPhone] = useState("");
  const [selfRegUnitId, setSelfRegUnitId] = useState("");
  const [busy, setBusy] = useState(false);

  const loadChecklist = useCallback(async (propIdOverride?: string) => {
    setLoading(true);
    setError("");
    try {
      const targetId = propIdOverride ?? selectedPropertyId;
      const url = targetId ? `/api/v1/setup/checklist?propertyId=${encodeURIComponent(targetId)}` : "/api/v1/setup/checklist";
      const res = await api.get<SetupChecklistData | null>(url);
      if (!res) {
        setData(null);
      } else {
        setData(res);
        setSelectedPropertyId(res.propertyId);
        setPropName(res.propertyName);
        setPropType(res.type || "Residential");
        setPropCounty(res.county || "");
        setPropTown(res.town || "");
        setPropAddress(res.physicalAddress || "");
        const firstVacant = res.units.find((u) => !u.isArchived && !u.hasActiveTenancy);
        if (firstVacant && !singleUnitId) setSingleUnitId(firstVacant.id);
      }
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not load setup checklist.");
    } finally {
      setLoading(false);
    }
  }, [selectedPropertyId, singleUnitId]);

  useEffect(() => {
    void loadChecklist();
  }, [loadChecklist]);

  const notify = (msg: string) => {
    setToast(msg);
    setTimeout(() => setToast(""), 5000);
  };

  const handleConfirmProperty = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!data) return;
    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/setup/properties/${data.propertyId}/confirm`, {
        name: propName,
        type: propType,
        county: propCounty || null,
        town: propTown || null,
        physicalAddress: propAddress || null,
      });
      notify("Property details confirmed.");
      await loadChecklist(data.propertyId);
      setActiveTab("units");
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Failed to save property details.");
    } finally {
      setBusy(false);
    }
  };

  const handleGenerateUnits = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!data) return;
    setBusy(true);
    setError("");
    try {
      const res = await api.post<{ createdCount: number }>(`/api/v1/setup/properties/${data.propertyId}/units/generate-range`, {
        prefix,
        startNumber: Number(startNum),
        count: Number(rangeCount),
        unitCategory,
        monthlyRent: Number(defaultRent) || 0,
        depositAmount: Number(defaultDeposit) || 0,
        replaceBlankPlaceholders: replaceBlanks,
      });
      notify(`Created ${res.createdCount} unit(s).`);
      await loadChecklist(data.propertyId);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Failed to generate unit range.");
    } finally {
      setBusy(false);
    }
  };

  const handleArchiveUnit = async (unitId: string, archive: boolean) => {
    if (!data) return;
    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/setup/units/${unitId}/${archive ? "archive" : "unarchive"}`, {});
      notify(archive ? "Unit archived (history preserved)." : "Unit restored from archive.");
      await loadChecklist(data.propertyId);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Unit archive action failed.");
    } finally {
      setBusy(false);
    }
  };

  const handleInviteTeam = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!data) return;
    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/setup/properties/${data.propertyId}/invite-team`, {
        fullName: teamName,
        phoneNumber: buildFullPhoneNumber(teamCountry, teamPhone),
        email: teamEmail || null,
        templateKey: teamTemplate,
        siteOriginUrl: typeof window !== "undefined" ? window.location.origin : null,
      });
      setTeamName("");
      setTeamPhone("");
      setTeamEmail("");
      notify("Team invite sent by SMS.");
      await loadChecklist(data.propertyId);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Could not invite team member.");
    } finally {
      setBusy(false);
    }
  };

  const handleAddSingleTenant = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!data || !singleUnitId) return;
    setBusy(true);
    setError("");
    try {
      await api.post("/api/v1/imports/tenants/single", {
        propertyId: data.propertyId,
        unitId: singleUnitId,
        fullName: singleName,
        phoneNumber: buildFullPhoneNumber(singleCountry, singlePhone),
        email: singleEmail || null,
        nationalId: singleIdNum || null,
        sendWelcomeSms: true,
      });
      setSingleName("");
      setSinglePhone("");
      setSingleEmail("");
      setSingleIdNum("");
      notify("Tenant checked in & welcome SMS sent.");
      await loadChecklist(data.propertyId);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Could not add tenant.");
    } finally {
      setBusy(false);
    }
  };

  const handleSendSelfReg = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!data) return;
    setBusy(true);
    setError("");
    try {
      const res = await api.post<{ inviteUrl: string; smsSent: boolean }>("/api/v1/imports/tenants/self-reg-invite", {
        propertyId: data.propertyId,
        phoneNumber: buildFullPhoneNumber(selfRegCountry, selfRegPhone),
        apartmentId: selfRegUnitId || null,
        siteOriginUrl: typeof window !== "undefined" ? window.location.origin : null,
      });
      setSelfRegPhone("");
      notify(res.smsSent ? "Tenant self-registration SMS dispatched." : `Link generated: ${res.inviteUrl}`);
      await loadChecklist(data.propertyId);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Could not issue invite link.");
    } finally {
      setBusy(false);
    }
  };

  const handleReviewSelfReg = async (requestId: string, approve: boolean) => {
    if (!data) return;
    setBusy(true);
    setError("");
    try {
      if (approve) {
        await api.post(`/api/v1/imports/tenant-self-register/${requestId}/approve`, { sendWelcomeSms: true });
        notify("Self-registered tenant approved.");
      } else {
        await api.post(`/api/v1/imports/tenant-self-register/${requestId}/reject`, { reason: "Declined during setup review" });
        notify("Registration request rejected.");
      }
      await loadChecklist(data.propertyId);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Approval action failed.");
    } finally {
      setBusy(false);
    }
  };

  const handleCompleteInvoices = async () => {
    if (!data) return;
    setBusy(true);
    try {
      await api.post(`/api/v1/setup/properties/${data.propertyId}/complete-first-invoices`, {});
      notify("Property setup marked active!");
      await loadChecklist(data.propertyId);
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
    color: "var(--ml-text-primary)",
    background: "var(--ml-input-bg)",
    minHeight: 40,
  };

  if (loading && !data) {
    return <div style={{ padding: 28, color: "var(--ml-text-secondary)" }}>Loading property setup checklist...</div>;
  }

  if (!data) {
    return (
      <div style={{ padding: 32, maxWidth: 680 }}>
        <h1 className="ml-serif" style={{ fontSize: 28, marginBottom: 8 }}>Property Setup Checklist</h1>
        <p style={{ color: "var(--ml-text-secondary)", marginBottom: 18 }}>
          No property found under your account yet. Add your first building via Get Started Free or Properties Portfolio.
        </p>
        <Link href="/get-started" style={{ padding: "11px 20px", borderRadius: 10, background: "#F2A93B", color: "#0B2545", fontWeight: 700, textDecoration: "none" }}>
          Add Building Now &rarr;
        </Link>
      </div>
    );
  }

  const visibleUnits = data.units.filter((u) => (showArchived ? true : !u.isArchived));

  return (
    <div style={{ padding: "24px 28px 60px", maxWidth: 1240, display: "flex", flexDirection: "column", gap: 20 }}>
      {/* Top Banner */}
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", flexWrap: "wrap", gap: 16 }}>
        <div>
          <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", marginBottom: 4 }}>
            Setup Checklist · Verification Level {data.verificationLevel} · Status: {data.setupStatus}
          </div>
          <h1 className="ml-serif" style={{ fontSize: 28, fontWeight: 700, margin: 0, color: "var(--ml-text-primary)" }}>
            {data.propertyName}
          </h1>
        </div>

        <div style={{ display: "flex", gap: 12, alignItems: "center", flexWrap: "wrap" }}>
          {data.portfolioProperties.length > 1 && (
            <select
              value={data.propertyId}
              onChange={(e) => { setSelectedPropertyId(e.target.value); void loadChecklist(e.target.value); }}
              style={{ ...inputStyle, width: "auto", minWidth: 210 }}
            >
              {data.portfolioProperties.map((p) => (
                <option key={p.id} value={p.id}>{p.name} ({p.setupStatus})</option>
              ))}
            </select>
          )}
          <div style={{ padding: "8px 14px", borderRadius: 10, background: "var(--ml-surface-soft)", border: "1px solid var(--ml-border)", fontSize: 12, fontWeight: 700 }}>
            Free Plan Usage: {data.accountUsage.activeUnitsCount} / {data.accountUsage.planType === "MajiLedgerMeters" ? "Unlimited" : data.accountUsage.unitLimit} units
          </div>
        </div>
      </div>

      {data.isDuplicateFlagged && (
        <div style={{ padding: "12px 16px", borderRadius: 12, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13, display: "flex", alignItems: "center", gap: 10 }}>
          <AlertTriangle size={18} />
          <span><strong>Duplicate Flag:</strong> {data.duplicateFlagReason}</span>
        </div>
      )}

      {toast && (
        <div style={{ padding: "11px 16px", borderRadius: 10, background: "rgba(31,122,77,0.12)", border: "1px solid rgba(31,122,77,0.3)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>
          {toast}
        </div>
      )}

      {error && (
        <div style={{ padding: "11px 16px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>
          {error}
        </div>
      )}

      {/* Progress Bar & 5 Checklist Cards */}
      <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: "20px 22px" }}>
        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 10 }}>
          <span style={{ fontSize: 14, fontWeight: 700, color: "var(--ml-text-primary)" }}>
            Setup Progress: {data.completedStepsCount} of {data.totalSteps} completed ({data.completionPercent}%)
          </span>
        </div>
        <div style={{ height: 8, borderRadius: 999, background: "var(--ml-border)", overflow: "hidden", marginBottom: 18 }}>
          <div style={{ width: `${data.completionPercent}%`, height: "100%", background: "#F2A93B", borderRadius: 999, transition: "width 0.3s ease" }} />
        </div>

        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(195px, 1fr))", gap: 10 }}>
          {data.steps.map((s) => {
            const tabKey = s.key as typeof activeTab;
            const active = activeTab === tabKey;
            return (
              <button
                key={s.key}
                type="button"
                onClick={() => setActiveTab(tabKey)}
                style={{
                  textAlign: "left",
                  padding: "12px 14px",
                  borderRadius: 12,
                  border: active ? "2px solid #F2A93B" : "1px solid var(--ml-border)",
                  background: active ? "rgba(242,169,59,0.08)" : "var(--ml-surface-soft)",
                  cursor: "pointer",
                  display: "flex",
                  flexDirection: "column",
                  gap: 6,
                }}
              >
                <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", width: "100%" }}>
                  {s.completed ? <CheckCircle2 size={17} color="#1F7A4D" /> : <Circle size={17} color="var(--ml-text-dim)" />}
                  <span style={{ fontSize: 11, fontWeight: 700, color: s.completed ? "#1F7A4D" : "var(--ml-amber-text)" }}>{s.statusLabel}</span>
                </div>
                <div style={{ fontSize: 13, fontWeight: 700, color: "var(--ml-text-primary)" }}>{s.title}</div>
                <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", lineHeight: 1.4 }}>{s.description}</div>
              </button>
            );
          })}
        </div>
      </div>

      {/* Main Active Step Workspace */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))", gap: 20, alignItems: "start" }}>
        <div style={{ gridColumn: "span 2" }}>
          {activeTab === "confirm_property" && (
            <form onSubmit={handleConfirmProperty} style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 22, display: "flex", flexDirection: "column", gap: 14 }}>
              <h2 className="ml-serif" style={{ margin: 0, fontSize: 20, display: "flex", alignItems: "center", gap: 8 }}>
                <Building2 size={18} color="#F2A93B" /> Confirm Property Details
              </h2>
              <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(210px, 1fr))", gap: 12 }}>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 600, marginBottom: 4 }}>Property Name</label>
                  <input type="text" required value={propName} onChange={(e) => setPropName(e.target.value)} style={inputStyle} />
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 600, marginBottom: 4 }}>Property Type</label>
                  <select value={propType} onChange={(e) => setPropType(e.target.value)} style={inputStyle}>
                    <option value="Residential">Residential</option>
                    <option value="Mixed">Mixed</option>
                    <option value="Commercial">Commercial</option>
                  </select>
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 600, marginBottom: 4 }}>County</label>
                  <input type="text" value={propCounty} onChange={(e) => setPropCounty(e.target.value)} style={inputStyle} />
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 600, marginBottom: 4 }}>Sub-County / Town</label>
                  <input type="text" value={propTown} onChange={(e) => setPropTown(e.target.value)} style={inputStyle} />
                </div>
              </div>
              <div>
                <label style={{ display: "block", fontSize: 12, fontWeight: 600, marginBottom: 4 }}>Physical Address / Estate</label>
                <input type="text" value={propAddress} onChange={(e) => setPropAddress(e.target.value)} style={inputStyle} />
              </div>
              <button type="submit" disabled={busy} style={{ alignSelf: "flex-start", padding: "10px 18px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
                Save &amp; Confirm Property
              </button>
            </form>
          )}

          {activeTab === "units" && (
            <div style={{ display: "flex", flexDirection: "column", gap: 18 }}>
              {/* Prefix + Range Tool */}
              <form onSubmit={handleGenerateUnits} style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 12 }}>
                <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10 }}>
                  <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Prefix + Range Unit Tool</h2>
                  <div style={{ display: "flex", gap: 8 }}>
                    <button type="button" onClick={() => { setImporterType("Units"); setActiveTab("tenants"); setTenantMethod("import"); }} style={{ padding: "6px 11px", borderRadius: 8, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 12, fontWeight: 600, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
                      <FileSpreadsheet size={13} /> Import Units (.xlsx/.csv)
                    </button>
                    <button type="button" onClick={() => { setImporterType("OpeningArrears"); setActiveTab("tenants"); setTenantMethod("import"); }} style={{ padding: "6px 11px", borderRadius: 8, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 12, fontWeight: 600, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
                      <FileSpreadsheet size={13} /> Import Opening Arrears
                    </button>
                  </div>
                </div>
                <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(125px, 1fr))", gap: 10 }}>
                  <div>
                    <label style={{ fontSize: 11, fontWeight: 600 }}>Prefix</label>
                    <input type="text" value={prefix} onChange={(e) => setPrefix(e.target.value)} placeholder="A / Room " style={inputStyle} />
                  </div>
                  <div>
                    <label style={{ fontSize: 11, fontWeight: 600 }}>Start #</label>
                    <input type="number" value={startNum} onChange={(e) => setStartNum(e.target.value)} style={inputStyle} />
                  </div>
                  <div>
                    <label style={{ fontSize: 11, fontWeight: 600 }}>How many</label>
                    <input type="number" min={1} value={rangeCount} onChange={(e) => setRangeCount(e.target.value)} style={inputStyle} />
                  </div>
                  <div>
                    <label style={{ fontSize: 11, fontWeight: 600 }}>Unit Type</label>
                    <input type="text" value={unitCategory} onChange={(e) => setUnitCategory(e.target.value)} style={inputStyle} />
                  </div>
                  <div>
                    <label style={{ fontSize: 11, fontWeight: 600 }}>Monthly Rent</label>
                    <input type="number" value={defaultRent} onChange={(e) => setDefaultRent(e.target.value)} style={inputStyle} />
                  </div>
                  <div>
                    <label style={{ fontSize: 11, fontWeight: 600 }}>Deposit</label>
                    <input type="number" value={defaultDeposit} onChange={(e) => setDefaultDeposit(e.target.value)} style={inputStyle} />
                  </div>
                </div>
                <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10 }}>
                  <label style={{ display: "inline-flex", alignItems: "center", gap: 7, fontSize: 12, cursor: "pointer" }}>
                    <input type="checkbox" checked={replaceBlanks} onChange={(e) => setReplaceBlanks(e.target.checked)} style={{ accentColor: "#F2A93B" }} />
                    Replace auto-created blank placeholders (&quot;Unit 1..N&quot;)
                  </label>
                  <button type="submit" disabled={busy} style={{ padding: "9px 18px", borderRadius: 9, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 6 }}>
                    <Plus size={14} /> Generate {rangeCount || 0} Units
                  </button>
                </div>
              </form>

              {/* Units Table with Greyed Meter Field & Archive */}
              <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20 }}>
                <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 12, flexWrap: "wrap", gap: 8 }}>
                  <h3 style={{ margin: 0, fontSize: 16, fontWeight: 700 }}>Units ({visibleUnits.length})</h3>
                  <label style={{ display: "inline-flex", alignItems: "center", gap: 6, fontSize: 12, cursor: "pointer" }}>
                    <input type="checkbox" checked={showArchived} onChange={(e) => setShowArchived(e.target.checked)} />
                    Show archived units ({data.accountUsage.archivedUnitsCount})
                  </label>
                </div>
                <div style={{ overflowX: "auto" }}>
                  <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
                    <thead>
                      <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                        <th style={{ padding: "8px 10px" }}>Unit</th>
                        <th style={{ padding: "8px 10px" }}>Type</th>
                        <th style={{ padding: "8px 10px" }}>Rent (KES)</th>
                        <th style={{ padding: "8px 10px" }}>Water Meter</th>
                        <th style={{ padding: "8px 10px" }}>Tenant</th>
                        <th style={{ padding: "8px 10px" }}>Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      {visibleUnits.map((u) => (
                        <tr key={u.id} style={{ borderBottom: "1px solid var(--ml-border)", opacity: u.isArchived ? 0.6 : 1 }}>
                          <td style={{ padding: "9px 10px", fontWeight: 700 }}>{u.unitNumber}</td>
                          <td style={{ padding: "9px 10px" }}>{u.unitCategory || "Standard"}</td>
                          <td style={{ padding: "9px 10px" }}>{u.monthlyRent.toLocaleString()}</td>
                          <td style={{ padding: "9px 10px" }}>
                            {u.assignedMeterNumberPreview ? (
                              <span style={{ display: "inline-flex", alignItems: "center", gap: 4, fontWeight: 700, color: "#1F7A4D" }}>
                                <Gauge size={13} /> {u.assignedMeterNumberPreview}
                              </span>
                            ) : (
                              <span style={{ display: "inline-block", padding: "4px 9px", borderRadius: 6, background: "var(--ml-surface-soft)", color: "var(--ml-text-dim)", border: "1px dashed var(--ml-border)", fontSize: 11 }}>
                                Meter linked at installation
                              </span>
                            )}
                          </td>
                          <td style={{ padding: "9px 10px" }}>{u.tenantName || (u.isArchived ? "Archived" : "Vacant")}</td>
                          <td style={{ padding: "9px 10px" }}>
                            {u.isArchived ? (
                              <button type="button" onClick={() => handleArchiveUnit(u.id, false)} style={{ padding: "5px 9px", borderRadius: 7, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 11, fontWeight: 600, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 4 }}>
                                <RotateCcw size={12} /> Restore
                              </button>
                            ) : (
                              <button
                                type="button"
                                disabled={u.hasActiveTenancy}
                                title={u.hasActiveTenancy ? "Cannot archive unit while occupied" : "Archive unit (keeps history)"}
                                onClick={() => handleArchiveUnit(u.id, true)}
                                style={{ padding: "5px 9px", borderRadius: 7, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 11, fontWeight: 600, cursor: u.hasActiveTenancy ? "not-allowed" : "pointer", opacity: u.hasActiveTenancy ? 0.5 : 1, display: "inline-flex", alignItems: "center", gap: 4 }}
                              >
                                <Archive size={12} /> Archive
                              </button>
                            )}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>
            </div>
          )}

          {activeTab === "team" && (
            <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 22, display: "flex", flexDirection: "column", gap: 16 }}>
              <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10 }}>
                <h2 className="ml-serif" style={{ margin: 0, fontSize: 20, display: "flex", alignItems: "center", gap: 8 }}>
                  <Users size={18} color="#F2A93B" /> Invite Team by SMS
                </h2>
                <Link href="/dashboard/permissions" style={{ fontSize: 12, fontWeight: 700, color: "var(--ml-amber-text)", textDecoration: "underline" }}>
                  Open Full Permission Matrix &amp; Approvals &rarr;
                </Link>
              </div>
              <form onSubmit={handleInviteTeam} style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(200px, 1fr))", gap: 12 }}>
                <div>
                  <label style={{ fontSize: 12, fontWeight: 600 }}>Full Name *</label>
                  <input type="text" required value={teamName} onChange={(e) => setTeamName(e.target.value)} placeholder="e.g. Samuel Kamau" style={inputStyle} />
                </div>
                <PhoneCountryInput
                  id="team-phone"
                  label="Mobile Number (SMS Invite) *"
                  countryIso={teamCountry}
                  nationalNumber={teamPhone}
                  onCountryChange={setTeamCountry}
                  onNumberChange={setTeamPhone}
                />
                <div>
                  <label style={{ fontSize: 12, fontWeight: 600 }}>Role Template</label>
                  <select value={teamTemplate} onChange={(e) => setTeamTemplate(e.target.value)} style={inputStyle}>
                    <option value="Caretaker">Caretaker (readings &amp; water SMS only)</option>
                    <option value="PropertyManager">Property Manager (units, tenants, invoices)</option>
                    <option value="Agency">Managing Agency</option>
                    <option value="Accountant">Accountant (invoices, payments &amp; statements)</option>
                    <option value="Landlord">Co-Owner / Landlord</option>
                  </select>
                </div>
                <div>
                  <label style={{ fontSize: 12, fontWeight: 600 }}>Email (Optional)</label>
                  <input type="email" value={teamEmail} onChange={(e) => setTeamEmail(e.target.value)} style={inputStyle} />
                </div>
                <div style={{ display: "flex", alignItems: "end" }}>
                  <button type="submit" disabled={busy} style={{ padding: "10px 18px", borderRadius: 9, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 6, minHeight: 40 }}>
                    <Send size={14} /> Send SMS Invite
                  </button>
                </div>
              </form>

              <div style={{ borderTop: "1px solid var(--ml-border)", paddingTop: 14 }}>
                <div style={{ fontSize: 13, fontWeight: 700, marginBottom: 8 }}>Current Team Roles ({data.teamRoles.length})</div>
                <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
                  {data.teamRoles.map((tr) => (
                    <div key={tr.id} style={{ display: "flex", justifyContent: "space-between", alignItems: "center", padding: "9px 12px", borderRadius: 10, background: "var(--ml-surface-soft)", fontSize: 13 }}>
                      <div>
                        <strong>{tr.personName}</strong> ({tr.phoneNumberE164})
                      </div>
                      <div style={{ display: "flex", gap: 8, alignItems: "center" }}>
                        <span style={{ fontWeight: 700, color: "var(--ml-amber-text)" }}>{tr.roleName}</span>
                        <span style={{ padding: "2px 8px", borderRadius: 999, fontSize: 11, background: tr.status === "Active" ? "rgba(31,122,77,0.12)" : "#FDF0DA", color: tr.status === "Active" ? "#1F7A4D" : "#9A5A0B", fontWeight: 700 }}>
                          {tr.status}
                        </span>
                      </div>
                    </div>
                  ))}
                </div>
              </div>
            </div>
          )}

          {activeTab === "tenants" && (
            <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 22, display: "flex", flexDirection: "column", gap: 16 }}>
              <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10 }}>
                <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Three Ways to Add Tenants</h2>
                <div style={{ display: "flex", gap: 6, flexWrap: "wrap" }}>
                  {[
                    { id: "single", label: "1. One at a Time" },
                    { id: "import", label: "2. Excel / CSV Importer" },
                    { id: "selfreg", label: "3. SMS Self-Registration" },
                  ].map((m) => (
                    <button
                      key={m.id}
                      type="button"
                      onClick={() => setTenantMethod(m.id as typeof tenantMethod)}
                      style={{
                        padding: "7px 12px",
                        borderRadius: 8,
                        border: tenantMethod === m.id ? "none" : "1px solid var(--ml-input-border)",
                        background: tenantMethod === m.id ? "#0B2545" : "var(--ml-surface-soft)",
                        color: tenantMethod === m.id ? "#FFFFFF" : "var(--ml-text-primary)",
                        fontSize: 12,
                        fontWeight: 700,
                        cursor: "pointer",
                      }}
                    >
                      {m.label}
                    </button>
                  ))}
                </div>
              </div>

              {tenantMethod === "single" && (
                <form onSubmit={handleAddSingleTenant} style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(200px, 1fr))", gap: 12 }}>
                  <div>
                    <label style={{ fontSize: 12, fontWeight: 600 }}>Select Vacant Unit *</label>
                    <select required value={singleUnitId} onChange={(e) => setSingleUnitId(e.target.value)} style={inputStyle}>
                      <option value="">Choose unit...</option>
                      {data.units.filter((u) => !u.isArchived && !u.hasActiveTenancy).map((u) => (
                        <option key={u.id} value={u.id}>{u.unitNumber} (KES {u.monthlyRent.toLocaleString()})</option>
                      ))}
                    </select>
                  </div>
                  <div>
                    <label style={{ fontSize: 12, fontWeight: 600 }}>Tenant Full Name *</label>
                    <input type="text" required value={singleName} onChange={(e) => setSingleName(e.target.value)} placeholder="e.g. Alice Muthoni" style={inputStyle} />
                  </div>
                  <PhoneCountryInput id="single-t-phone" label="Phone Number *" countryIso={singleCountry} nationalNumber={singlePhone} onCountryChange={setSingleCountry} onNumberChange={setSinglePhone} />
                  <div>
                    <label style={{ fontSize: 12, fontWeight: 600 }}>ID Number</label>
                    <input type="text" value={singleIdNum} onChange={(e) => setSingleIdNum(e.target.value)} style={inputStyle} />
                  </div>
                  <div>
                    <label style={{ fontSize: 12, fontWeight: 600 }}>Email (Optional)</label>
                    <input type="email" value={singleEmail} onChange={(e) => setSingleEmail(e.target.value)} style={inputStyle} />
                  </div>
                  <div style={{ display: "flex", alignItems: "end" }}>
                    <button type="submit" disabled={busy} style={{ padding: "10px 18px", borderRadius: 9, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer", minHeight: 40 }}>
                      Add Tenant &amp; Send SMS
                    </button>
                  </div>
                </form>
              )}

              {tenantMethod === "import" && (
                <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
                  <div style={{ display: "flex", gap: 8 }}>
                    {(["Tenants", "Units", "OpeningArrears"] as BulkImportType[]).map((it) => (
                      <button
                        key={it}
                        type="button"
                        onClick={() => setImporterType(it)}
                        style={{
                          padding: "6px 12px",
                          borderRadius: 8,
                          border: "1px solid var(--ml-input-border)",
                          background: importerType === it ? "#FDF0DA" : "transparent",
                          color: importerType === it ? "#9A5A0B" : "var(--ml-text-secondary)",
                          fontSize: 12,
                          fontWeight: 700,
                          cursor: "pointer",
                        }}
                      >
                        {it === "OpeningArrears" ? "Opening Arrears" : it}
                      </button>
                    ))}
                  </div>
                  <UniversalBulkImporter
                    propertyId={data.propertyId}
                    importType={importerType}
                    onCommitted={() => void loadChecklist(data.propertyId)}
                  />
                </div>
              )}

              {tenantMethod === "selfreg" && (
                <div style={{ display: "flex", flexDirection: "column", gap: 14 }}>
                  <form onSubmit={handleSendSelfReg} style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(200px, 1fr))", gap: 12 }}>
                    <PhoneCountryInput id="sr-invite-phone" label="Tenant Phone Number *" countryIso={selfRegCountry} nationalNumber={selfRegPhone} onCountryChange={setSelfRegCountry} onNumberChange={setSelfRegPhone} />
                    <div>
                      <label style={{ fontSize: 12, fontWeight: 600 }}>Suggested Unit (Optional)</label>
                      <select value={selfRegUnitId} onChange={(e) => setSelfRegUnitId(e.target.value)} style={inputStyle}>
                        <option value="">Tenant chooses unit...</option>
                        {data.units.filter((u) => !u.isArchived && !u.hasActiveTenancy).map((u) => (
                          <option key={u.id} value={u.id}>{u.unitNumber}</option>
                        ))}
                      </select>
                    </div>
                    <div style={{ display: "flex", alignItems: "end" }}>
                      <button type="submit" disabled={busy} style={{ padding: "10px 18px", borderRadius: 9, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer", minHeight: 40 }}>
                        Send Self-Reg SMS Link
                      </button>
                    </div>
                  </form>

                  <div>
                    <div style={{ fontSize: 13, fontWeight: 700, marginBottom: 8 }}>Self-Registration Links &amp; Approval Queue</div>
                    {data.tenantSelfRegistrations.length === 0 ? (
                      <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>No SMS self-registration links issued yet.</div>
                    ) : (
                      <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
                        {data.tenantSelfRegistrations.map((req) => (
                          <div key={req.id} style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10, padding: "10px 12px", borderRadius: 10, background: "var(--ml-surface-soft)", fontSize: 12 }}>
                            <div>
                              <strong>{req.submittedFullName || req.targetPhoneE164}</strong> · {req.suggestedUnitNumber || "Any vacant unit"} · Status: <strong>{req.status}</strong>
                            </div>
                            {req.status === "PendingApproval" && (
                              <div style={{ display: "flex", gap: 6 }}>
                                <button type="button" onClick={() => handleReviewSelfReg(req.id, true)} style={{ padding: "5px 10px", borderRadius: 7, border: "none", background: "#1F7A4D", color: "#fff", fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 4 }}>
                                  <Check size={12} /> Approve
                                </button>
                                <button type="button" onClick={() => handleReviewSelfReg(req.id, false)} style={{ padding: "5px 10px", borderRadius: 7, border: "1px solid var(--ml-danger-border)", background: "var(--ml-danger-bg)", color: "var(--ml-danger)", fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 4 }}>
                                  <X size={12} /> Reject
                                </button>
                              </div>
                            )}
                          </div>
                        ))}
                      </div>
                    )}
                  </div>
                </div>
              )}
            </div>
          )}

          {activeTab === "invoices" && (
            <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 22, display: "flex", flexDirection: "column", gap: 14 }}>
              <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Generate First Invoices &amp; Go Live</h2>
              <p style={{ margin: 0, fontSize: 13, color: "var(--ml-text-secondary)", lineHeight: 1.6 }}>
                Once your units and tenants are loaded, generate your first monthly rent invoices in Rent Ledger or mark setup ready so your property transitions to Active status.
              </p>
              <div style={{ display: "flex", gap: 12, flexWrap: "wrap" }}>
                <Link href="/dashboard/rent/charges" style={{ padding: "10px 18px", borderRadius: 10, background: "#0B2545", color: "#FFFFFF", fontWeight: 700, fontSize: 13, textDecoration: "none" }}>
                  Open Rent Invoicing &rarr;
                </Link>
                <button type="button" disabled={busy} onClick={handleCompleteInvoices} style={{ padding: "10px 18px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
                  Mark Setup Complete
                </button>
              </div>
            </div>
          )}
        </div>

        {/* Right Side Panel: Property Activity Feed */}
        <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20 }}>
          <div style={{ fontSize: 14, fontWeight: 700, marginBottom: 12, display: "flex", alignItems: "center", gap: 7, color: "var(--ml-text-primary)" }}>
            <Clock size={15} color="#F2A93B" /> Property Activity Log
          </div>
          {data.recentActivities.length === 0 ? (
            <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>No logged events yet.</div>
          ) : (
            <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
              {data.recentActivities.map((act) => (
                <div key={act.id} style={{ borderLeft: "2px solid #F2A93B", paddingLeft: 10 }}>
                  <div style={{ fontSize: 12, fontWeight: 700, color: "var(--ml-text-primary)" }}>{act.title}</div>
                  {act.details && <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", marginTop: 2 }}>{act.details}</div>}
                  <div style={{ fontSize: 10, color: "var(--ml-text-dim)", marginTop: 2 }}>
                    {act.performedBy} · {new Date(act.occurredAtUtc).toLocaleString()}
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
