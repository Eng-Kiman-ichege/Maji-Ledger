"use client";

import { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import {
  Target,
  Plus,
  AlertTriangle,
  Clock,
  Upload,
  Download,
  MapPin,
  Trophy,
  Users,
  FileText,
  CheckCircle2,
  X,
} from "lucide-react";
import { api } from "@/lib/api/client";
import PhoneCountryInput from "@/components/ui/PhoneCountryInput";
import { buildFullPhoneNumber } from "@/lib/geo/countries";
import { KENYA_COUNTIES } from "@/lib/geo/kenyaLocations";

type LeadStage =
  | "New"
  | "Contacted"
  | "VisitBooked"
  | "Surveyed"
  | "LoiSigned"
  | "AgreementSigned"
  | "Installed"
  | "Live"
  | "Lost";

type LeadSource = "Website" | "WhatsApp" | "CaretakerReferral" | "Event" | "AgentVisit" | "PhoneCall";

const STAGES: LeadStage[] = [
  "New",
  "Contacted",
  "VisitBooked",
  "Surveyed",
  "LoiSigned",
  "AgreementSigned",
  "Installed",
  "Live",
  "Lost",
];

const SOURCES: LeadSource[] = [
  "Website",
  "WhatsApp",
  "CaretakerReferral",
  "Event",
  "AgentVisit",
  "PhoneCall",
];

interface SalesLeadItem {
  id: string;
  leadCode: string;
  propertyName: string;
  contactName: string;
  contactPhoneE164: string;
  contactEmail?: string;
  county?: string;
  subCounty?: string;
  area?: string;
  latitude?: number;
  longitude?: number;
  estimatedUnits: number;
  source: LeadSource;
  stage: LeadStage;
  lostReason?: string;
  assignedAgentUserId?: string;
  assignedAgentName?: string;
  firstContactDueUtc: string;
  isOverdueSla: boolean;
  nextFollowUpUtc?: string;
  isFollowUpDue: boolean;
  loiDocumentName?: string;
  agreementDocumentName?: string;
  isCaretakerReferral: boolean;
  notes?: string;
  createdAtUtc: string;
}

interface SalesDashboardData {
  pilotTargetUnits: number;
  totalLeads: number;
  pipelineUnits: number;
  committedUnits: number;
  liveUnits: number;
  pilotProgressPct: number;
  leadToLoiPct: number;
  loiToLivePct: number;
  overdueSlaCount: number;
  followUpsDueCount: number;
  pipelineByStage: { stage: LeadStage; label: string; leadCount: number; totalUnits: number }[];
  leadsBySource: { source: LeadSource; label: string; leadCount: number; totalUnits: number }[];
  leadsByArea: { areaLabel: string; county?: string; leadCount: number; totalUnits: number; avgLatitude?: number; avgLongitude?: number }[];
  followUpsDue: SalesLeadItem[];
  leads: SalesLeadItem[];
  salesTeam: { userId: string; fullName: string; email: string; phoneNumber: string; role: string; countiesCsv: string }[];
  caretakerReferrals: {
    referralId: string;
    propertyName: string;
    caretakerName: string;
    landlordName: string;
    landlordPhoneE164: string;
    status: string;
    rewardAmountKes: number;
  }[];
  leaderboard: {
    agentUserId: string;
    agentName: string;
    role: string;
    totalAssignedLeads: number;
    loiOrBeyondCount: number;
    liveCount: number;
    committedUnits: number;
    liveUnits: number;
    overdueSlaCount: number;
  }[];
}

export default function SalesDashboardPage() {
  const [data, setData] = useState<SalesDashboardData | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [toast, setToast] = useState("");
  const [busy, setBusy] = useState(false);

  // Filters
  const [stageFilter, setStageFilter] = useState<string>("");
  const [sourceFilter, setSourceFilter] = useState<string>("");
  const [search, setSearch] = useState("");

  // New Lead modal
  const [showNewModal, setShowNewModal] = useState(false);
  const [propName, setPropName] = useState("");
  const [contactName, setContactName] = useState("");
  const [countryIso, setCountryIso] = useState("KE");
  const [contactPhone, setContactPhone] = useState("");
  const [estUnits, setEstUnits] = useState("24");
  const [leadSource, setLeadSource] = useState<LeadSource>("AgentVisit");
  const [leadCounty, setLeadCounty] = useState("Nairobi");
  const [leadArea, setLeadArea] = useState("");
  const [leadNotes, setLeadNotes] = useState("");

  // Stage / Doc Drawer for Selected Lead
  const [activeLead, setActiveLead] = useState<SalesLeadItem | null>(null);
  const [nextStage, setNextStage] = useState<LeadStage>("Contacted");
  const [lostReason, setLostReason] = useState("");
  const [nextFollowUp, setNextFollowUp] = useState("");
  const [assigneeId, setAssigneeId] = useState("");
  const [stageNotes, setStageNotes] = useState("");

  // Territory map state
  const [territoryDrafts, setTerritoryDrafts] = useState<Record<string, string>>({});

  const loadDashboard = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const qs = new URLSearchParams();
      if (stageFilter) qs.set("stage", stageFilter);
      if (sourceFilter) qs.set("source", sourceFilter);
      if (search.trim()) qs.set("search", search.trim());
      const url = qs.toString() ? `/api/v1/sales/dashboard?${qs.toString()}` : "/api/v1/sales/dashboard";
      const res = await api.get<SalesDashboardData>(url);
      setData(res);
      const tMap: Record<string, string> = {};
      res.salesTeam.forEach((m) => { tMap[m.userId] = m.countiesCsv || ""; });
      setTerritoryDrafts(tMap);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not load Sales Pipeline dashboard.");
    } finally {
      setLoading(false);
    }
  }, [stageFilter, sourceFilter, search]);

  useEffect(() => {
    void loadDashboard();
  }, [loadDashboard]);

  const notify = (msg: string) => {
    setToast(msg);
    setTimeout(() => setToast(""), 4500);
  };

  const handleCreateLead = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError("");
    try {
      await api.post("/api/v1/sales/leads", {
        propertyName: propName.trim(),
        contactName: contactName.trim(),
        contactPhone: buildFullPhoneNumber(countryIso, contactPhone),
        estimatedUnits: Math.max(1, Number(estUnits) || 1),
        source: leadSource,
        county: leadCounty,
        area: leadArea.trim() || null,
        notes: leadNotes.trim() || null,
      });
      setShowNewModal(false);
      setPropName("");
      setContactName("");
      setContactPhone("");
      setLeadArea("");
      setLeadNotes("");
      notify("Sales lead created & assigned automatically.");
      await loadDashboard();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to create lead.");
    } finally {
      setBusy(false);
    }
  };

  const openLeadEditor = (lead: SalesLeadItem) => {
    setActiveLead(lead);
    setNextStage(lead.stage);
    setLostReason(lead.lostReason || "");
    setNextFollowUp(lead.nextFollowUpUtc ? lead.nextFollowUpUtc.slice(0, 10) : "");
    setAssigneeId(lead.assignedAgentUserId || "");
    setStageNotes(lead.notes || "");
  };

  const handleSaveStage = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!activeLead) return;
    setBusy(true);
    setError("");
    try {
      await api.patch(`/api/v1/sales/leads/${activeLead.id}/stage`, {
        stage: nextStage,
        lostReason: nextStage === "Lost" ? lostReason : null,
        nextFollowUpUtc: nextFollowUp ? new Date(nextFollowUp).toISOString() : null,
        assignedAgentUserId: assigneeId || null,
        notes: stageNotes.trim() || null,
      });
      setActiveLead(null);
      notify("Pipeline stage updated.");
      await loadDashboard();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not update lead stage.");
    } finally {
      setBusy(false);
    }
  };

  const handleDocUpload = async (leadId: string, kind: "LOI" | "Agreement", file: File) => {
    setBusy(true);
    setError("");
    try {
      const reader = new FileReader();
      reader.onload = async () => {
        try {
          await api.post(`/api/v1/sales/leads/${leadId}/documents`, {
            documentKind: kind,
            fileName: file.name,
            dataUrl: String(reader.result || ""),
          });
          notify(`${kind} uploaded.`);
          setActiveLead(null);
          await loadDashboard();
        } catch (err: unknown) {
          setError(err instanceof Error ? err.message : `Failed to upload ${kind}.`);
        } finally {
          setBusy(false);
        }
      };
      reader.readAsDataURL(file);
    } catch {
      setBusy(false);
    }
  };

  const handleDownloadDoc = async (leadId: string, kind: "LOI" | "Agreement") => {
    try {
      const doc = await api.get<{ fileName: string; dataUrl: string }>(`/api/v1/sales/leads/${leadId}/documents/${kind}`);
      const a = document.createElement("a");
      a.href = doc.dataUrl;
      a.download = doc.fileName;
      a.click();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not download document.");
    }
  };

  const handleSaveTerritory = async (userId: string) => {
    setBusy(true);
    try {
      await api.put(`/api/v1/sales/team/${userId}/territory`, { countiesCsv: territoryDrafts[userId] || "" });
      notify("Territory counties updated.");
      await loadDashboard();
    } finally {
      setBusy(false);
    }
  };

  const handleMarkReferralPaid = async (referralId: string) => {
    setBusy(true);
    try {
      await api.post(`/api/v1/sales/referrals/${referralId}/mark-paid`, {});
      notify("Caretaker referral marked paid.");
      await loadDashboard();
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
    minHeight: 40,
  };

  if (loading && !data) {
    return <div style={{ padding: 28, color: "var(--ml-text-secondary)" }}>Loading SpaceKC Sales Pipeline...</div>;
  }

  return (
    <div style={{ padding: "24px 28px 60px", maxWidth: 1320, display: "flex", flexDirection: "column", gap: 20 }}>
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 14 }}>
        <div>
          <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 6 }}>
            <Target size={14} /> SpaceKC Meter Sales &amp; Field Operations
          </div>
          <h1 className="ml-serif" style={{ fontSize: 28, fontWeight: 700, margin: "4px 0 0" }}>
            Sales Pipeline &amp; Pilot Tracker
          </h1>
        </div>
        <div style={{ display: "flex", gap: 10, flexWrap: "wrap" }}>
          <Link href="/dashboard/users" style={{ padding: "10px 15px", borderRadius: 10, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", color: "var(--ml-text-primary)", fontSize: 13, fontWeight: 700, textDecoration: "none", display: "inline-flex", alignItems: "center", gap: 6 }}>
            <Users size={15} /> Manage Sales &amp; Support Roles
          </Link>
          <button
            type="button"
            onClick={() => setShowNewModal(true)}
            style={{ padding: "10px 18px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontSize: 13, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 6 }}
          >
            <Plus size={15} /> Add Meter Lead
          </button>
        </div>
      </div>

      {toast && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{toast}</div>}
      {error && <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{error}</div>}

      {data && (
        <>
          {/* Pilot 400 Meter Gauge */}
          <div style={{ background: "linear-gradient(135deg, #071A33, #0B2545)", color: "#FFFFFF", borderRadius: 18, padding: "22px 24px" }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 12, marginBottom: 10 }}>
              <div>
                <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "#F2A93B" }}>
                  Pilot Target Progress ({data.pilotTargetUnits} Prepaid Meters)
                </div>
                <div className="ml-serif" style={{ fontSize: 28, fontWeight: 700 }}>
                  {data.committedUnits} committed <span style={{ fontSize: 15, color: "#C9D6E5", fontWeight: 400 }}>({data.liveUnits} installed/live · {data.pipelineUnits} in pipeline)</span>
                </div>
              </div>
              <div style={{ fontSize: 26, fontWeight: 800, color: "#F2A93B" }}>{data.pilotProgressPct}%</div>
            </div>
            <div style={{ height: 10, borderRadius: 999, background: "rgba(255,255,255,0.14)", overflow: "hidden" }}>
              <div style={{ width: `${data.pilotProgressPct}%`, height: "100%", background: "#F2A93B", borderRadius: 999 }} />
            </div>
          </div>

          {/* KPI Strip */}
          <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(180px, 1fr))", gap: 14 }}>
            <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 16 }}>
              <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>48h SLA Overdue</div>
              <div className="ml-serif" style={{ fontSize: 28, fontWeight: 700, color: data.overdueSlaCount > 0 ? "var(--ml-danger)" : "#1F7A4D" }}>{data.overdueSlaCount}</div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>Uncontacted past 48 working hrs</div>
            </div>
            <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 16 }}>
              <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>Follow-Ups Due</div>
              <div className="ml-serif" style={{ fontSize: 28, fontWeight: 700 }}>{data.followUpsDueCount}</div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>Today or overdue</div>
            </div>
            <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 16 }}>
              <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>Lead &rarr; LOI Conversion</div>
              <div className="ml-serif" style={{ fontSize: 28, fontWeight: 700, color: "var(--ml-amber-text)" }}>{data.leadToLoiPct}%</div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>{data.totalLeads} total leads</div>
            </div>
            <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 16 }}>
              <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>LOI &rarr; Live Conversion</div>
              <div className="ml-serif" style={{ fontSize: 28, fontWeight: 700, color: "#1F7A4D" }}>{data.loiToLivePct}%</div>
              <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>{data.liveUnits} live meter units</div>
            </div>
          </div>

          {/* Pipeline by Stage Pills */}
          <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(115px, 1fr))", gap: 8 }}>
            {data.pipelineByStage.map((s) => {
              const active = stageFilter === s.stage;
              return (
                <button
                  key={s.stage}
                  type="button"
                  onClick={() => setStageFilter(active ? "" : s.stage)}
                  style={{
                    textAlign: "left",
                    padding: "10px 12px",
                    borderRadius: 12,
                    border: active ? "2px solid #F2A93B" : "1px solid var(--ml-border)",
                    background: active ? "#FDF0DA" : "var(--ml-surface-card)",
                    cursor: "pointer",
                  }}
                >
                  <div style={{ fontSize: 11, fontWeight: 700, color: active ? "#9A5A0B" : "var(--ml-text-secondary)" }}>{s.label}</div>
                  <div style={{ fontSize: 18, fontWeight: 800, color: "var(--ml-text-primary)" }}>{s.leadCount}</div>
                  <div style={{ fontSize: 11, color: "var(--ml-text-dim)" }}>{s.totalUnits} units</div>
                </button>
              );
            })}
          </div>

          {/* Filter & Leads Table */}
          <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10, marginBottom: 14 }}>
              <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Lead Pipeline ({data.leads.length})</h2>
              <div style={{ display: "flex", gap: 8, flexWrap: "wrap" }}>
                <input
                  type="text"
                  value={search}
                  onChange={(e) => setSearch(e.target.value)}
                  placeholder="Search property, contact, county..."
                  style={{ ...inputStyle, width: 220 }}
                />
                <select value={sourceFilter} onChange={(e) => setSourceFilter(e.target.value)} style={{ ...inputStyle, width: "auto" }}>
                  <option value="">All Sources</option>
                  {SOURCES.map((s) => <option key={s} value={s}>{s}</option>)}
                </select>
              </div>
            </div>

            <div style={{ overflowX: "auto" }}>
              <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
                <thead>
                  <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                    <th style={{ padding: "9px 10px" }}>Lead</th>
                    <th style={{ padding: "9px 10px" }}>Contact &amp; Area</th>
                    <th style={{ padding: "9px 10px" }}>Units</th>
                    <th style={{ padding: "9px 10px" }}>Source</th>
                    <th style={{ padding: "9px 10px" }}>Stage</th>
                    <th style={{ padding: "9px 10px" }}>Agent &amp; SLA</th>
                    <th style={{ padding: "9px 10px" }}>Docs</th>
                    <th style={{ padding: "9px 10px" }}>Manage</th>
                  </tr>
                </thead>
                <tbody>
                  {data.leads.map((l) => (
                    <tr key={l.id} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                      <td style={{ padding: "10px 10px" }}>
                        <div style={{ fontWeight: 700 }}>{l.propertyName}</div>
                        <div style={{ fontSize: 11, color: "var(--ml-text-dim)" }}>{l.leadCode}</div>
                      </td>
                      <td style={{ padding: "10px 10px" }}>
                        <div>{l.contactName} · {l.contactPhoneE164}</div>
                        <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>{[l.area, l.county].filter(Boolean).join(", ") || "—"}</div>
                      </td>
                      <td style={{ padding: "10px 10px", fontWeight: 700 }}>{l.estimatedUnits}</td>
                      <td style={{ padding: "10px 10px" }}>{l.source}</td>
                      <td style={{ padding: "10px 10px" }}>
                        <span style={{
                          padding: "3px 9px",
                          borderRadius: 999,
                          fontWeight: 700,
                          fontSize: 11,
                          background: l.stage === "Lost" ? "var(--ml-danger-bg)" : l.stage === "Live" || l.stage === "Installed" ? "rgba(31,122,77,0.12)" : "#FDF0DA",
                          color: l.stage === "Lost" ? "var(--ml-danger)" : l.stage === "Live" || l.stage === "Installed" ? "#1F7A4D" : "#9A5A0B",
                        }}>
                          {l.stage}
                        </span>
                      </td>
                      <td style={{ padding: "10px 10px" }}>
                        <div>{l.assignedAgentName || "Unassigned"}</div>
                        {l.isOverdueSla && (
                          <div style={{ color: "var(--ml-danger)", fontWeight: 700, fontSize: 11, display: "flex", alignItems: "center", gap: 4 }}>
                            <AlertTriangle size={12} /> Overdue 48h SLA
                          </div>
                        )}
                      </td>
                      <td style={{ padding: "10px 10px" }}>
                        <div style={{ display: "flex", gap: 6, flexDirection: "column" }}>
                          {l.loiDocumentName && (
                            <button type="button" onClick={() => handleDownloadDoc(l.id, "LOI")} style={{ background: "none", border: "none", color: "var(--ml-amber-text)", fontWeight: 700, fontSize: 11, cursor: "pointer", textAlign: "left", padding: 0, display: "inline-flex", alignItems: "center", gap: 3 }}>
                              <Download size={11} /> LOI
                            </button>
                          )}
                          {l.agreementDocumentName && (
                            <button type="button" onClick={() => handleDownloadDoc(l.id, "Agreement")} style={{ background: "none", border: "none", color: "#1F7A4D", fontWeight: 700, fontSize: 11, cursor: "pointer", textAlign: "left", padding: 0, display: "inline-flex", alignItems: "center", gap: 3 }}>
                              <Download size={11} /> Agreement
                            </button>
                          )}
                        </div>
                      </td>
                      <td style={{ padding: "10px 10px" }}>
                        <button type="button" onClick={() => openLeadEditor(l)} style={{ padding: "6px 10px", borderRadius: 7, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 11, fontWeight: 700, cursor: "pointer" }}>
                          Update / Docs
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>

          {/* Geo Map, Sources, Referrals & Leaderboard */}
          <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))", gap: 20 }}>
            {/* Leads by Source & Area Pin Map */}
            <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 14 }}>
              <h3 className="ml-serif" style={{ margin: 0, fontSize: 18, display: "flex", alignItems: "center", gap: 7 }}>
                <MapPin size={16} color="#F2A93B" /> Leads by Source &amp; Area Map
              </h3>
              {/* Kenya Geo Scatter Canvas */}
              <div style={{ position: "relative", height: 180, borderRadius: 12, background: "#0B2545", overflow: "hidden", padding: 12 }}>
                <div style={{ fontSize: 10, color: "#9FB3C8", fontWeight: 700, textTransform: "uppercase" }}>
                  Kenya Field Coverage Pins ({data.leadsByArea.length} areas)
                </div>
                {data.leadsByArea.map((a, idx) => {
                  const hasCoords = typeof a.avgLatitude === "number" && typeof a.avgLongitude === "number";
                  const leftPct = hasCoords
                    ? Math.min(92, Math.max(8, ((a.avgLongitude! - 33.8) / (41.9 - 33.8)) * 100))
                    : 15 + ((idx * 19) % 70);
                  const topPct = hasCoords
                    ? Math.min(86, Math.max(18, ((5.0 - a.avgLatitude!) / (5.0 - (-4.7))) * 100))
                    : 26 + ((idx * 23) % 55);
                  return (
                    <div
                      key={a.areaLabel}
                      title={`${a.areaLabel}: ${a.leadCount} leads (${a.totalUnits} units)`}
                      style={{
                        position: "absolute",
                        left: `${leftPct}%`,
                        top: `${topPct}%`,
                        transform: "translate(-50%, -50%)",
                        background: "#F2A93B",
                        color: "#0B2545",
                        fontSize: 10,
                        fontWeight: 800,
                        padding: "3px 7px",
                        borderRadius: 999,
                        whiteSpace: "nowrap",
                        boxShadow: "0 2px 8px rgba(0,0,0,0.4)",
                      }}
                    >
                      {a.areaLabel} ({a.totalUnits})
                    </div>
                  );
                })}
              </div>

              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 8 }}>
                {data.leadsBySource.map((s) => (
                  <div key={s.source} style={{ padding: "8px 10px", borderRadius: 9, background: "var(--ml-surface-soft)", fontSize: 12, display: "flex", justifyContent: "space-between" }}>
                    <span style={{ fontWeight: 600 }}>{s.label}</span>
                    <strong>{s.leadCount} ({s.totalUnits}u)</strong>
                  </div>
                ))}
              </div>
            </div>

            {/* Agent Leaderboard & Territories */}
            <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 14 }}>
              <h3 className="ml-serif" style={{ margin: 0, fontSize: 18, display: "flex", alignItems: "center", gap: 7 }}>
                <Trophy size={16} color="#F2A93B" /> Agent Leaderboard &amp; Territory Routing
              </h3>
              <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
                {data.leaderboard.map((ag, i) => (
                  <div key={ag.agentUserId} style={{ display: "flex", justifyContent: "space-between", alignItems: "center", padding: "9px 12px", borderRadius: 10, background: "var(--ml-surface-soft)", fontSize: 12 }}>
                    <div>
                      <strong>#{i + 1} {ag.agentName}</strong> ({ag.role})
                    </div>
                    <div style={{ display: "flex", gap: 10 }}>
                      <span>{ag.totalAssignedLeads} leads</span>
                      <span style={{ color: "var(--ml-amber-text)", fontWeight: 700 }}>{ag.committedUnits} LOI+</span>
                      <span style={{ color: "#1F7A4D", fontWeight: 700 }}>{ag.liveUnits} live</span>
                    </div>
                  </div>
                ))}
              </div>

              <div style={{ borderTop: "1px solid var(--ml-border)", paddingTop: 12 }}>
                <div style={{ fontSize: 12, fontWeight: 700, marginBottom: 8 }}>Area Assignment (Counties CSV for auto-routing)</div>
                <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
                  {data.salesTeam.filter((m) => ["SalesAgent", "SalesLead", "FieldAgent"].includes(m.role)).map((m) => (
                    <div key={m.userId} style={{ display: "flex", gap: 8, alignItems: "center" }}>
                      <span style={{ fontSize: 12, fontWeight: 600, minWidth: 130 }}>{m.fullName}</span>
                      <input
                        type="text"
                        value={territoryDrafts[m.userId] || ""}
                        onChange={(e) => setTerritoryDrafts((prev) => ({ ...prev, [m.userId]: e.target.value }))}
                        placeholder="e.g. Nairobi, Kiambu"
                        style={{ ...inputStyle, flex: 1 }}
                      />
                      <button type="button" onClick={() => handleSaveTerritory(m.userId)} style={{ padding: "8px 12px", borderRadius: 8, border: "none", background: "#0B2545", color: "#fff", fontSize: 11, fontWeight: 700, cursor: "pointer" }}>
                        Save
                      </button>
                    </div>
                  ))}
                </div>
              </div>
            </div>
          </div>

          {/* Caretaker Referrals & Follow-Ups Due */}
          <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))", gap: 20 }}>
            <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20 }}>
              <h3 className="ml-serif" style={{ margin: "0 0 12px", fontSize: 18 }}>
                Caretaker Referrals ({data.caretakerReferrals.length})
              </h3>
              {data.caretakerReferrals.length === 0 ? (
                <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>No caretaker referrals recorded yet.</div>
              ) : (
                <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
                  {data.caretakerReferrals.map((r) => (
                    <div key={r.referralId} style={{ display: "flex", justifyContent: "space-between", alignItems: "center", gap: 8, padding: "9px 12px", borderRadius: 10, background: "var(--ml-surface-soft)", fontSize: 12 }}>
                      <div>
                        <strong>{r.propertyName}</strong> · Caretaker: {r.caretakerName} &rarr; Owner: {r.landlordName}
                        <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>Reward: KES {r.rewardAmountKes.toLocaleString()} · {r.status}</div>
                      </div>
                      {r.status === "RewardDue" && (
                        <button type="button" disabled={busy} onClick={() => handleMarkReferralPaid(r.referralId)} style={{ padding: "6px 10px", borderRadius: 7, border: "none", background: "#1F7A4D", color: "#fff", fontSize: 11, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 4 }}>
                          <CheckCircle2 size={12} /> Mark Paid
                        </button>
                      )}
                    </div>
                  ))}
                </div>
              )}
            </div>

            <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20 }}>
              <h3 className="ml-serif" style={{ margin: "0 0 12px", fontSize: 18, display: "flex", alignItems: "center", gap: 6 }}>
                <Clock size={16} color="#F2A93B" /> Follow-Ups Due ({data.followUpsDue.length})
              </h3>
              {data.followUpsDue.length === 0 ? (
                <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>All leads are within SLA.</div>
              ) : (
                <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
                  {data.followUpsDue.map((f) => (
                    <div key={f.id} style={{ display: "flex", justifyContent: "space-between", alignItems: "center", padding: "9px 12px", borderRadius: 10, background: "var(--ml-surface-soft)", fontSize: 12 }}>
                      <div>
                        <strong>{f.propertyName}</strong> ({f.estimatedUnits}u) · {f.contactName}
                        <div style={{ fontSize: 11, color: f.isOverdueSla ? "var(--ml-danger)" : "var(--ml-amber-text)", fontWeight: 600 }}>
                          {f.isOverdueSla ? "48h SLA Missed" : `Follow-up ${f.nextFollowUpUtc?.slice(0, 10) || "Due"}`}
                        </div>
                      </div>
                      <button type="button" onClick={() => openLeadEditor(f)} style={{ padding: "5px 10px", borderRadius: 7, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-card)", fontSize: 11, fontWeight: 600, cursor: "pointer" }}>
                        Follow up
                      </button>
                    </div>
                  ))}
                </div>
              )}
            </div>
          </div>
        </>
      )}

      {/* New Lead Modal */}
      {showNewModal && (
        <div style={{ position: "fixed", inset: 0, background: "rgba(7,26,51,0.65)", zIndex: 60, display: "flex", alignItems: "center", justifyContent: "center", padding: 20 }}>
          <form onSubmit={handleCreateLead} style={{ width: "100%", maxWidth: 520, background: "var(--ml-surface-card)", borderRadius: 18, padding: 24, display: "flex", flexDirection: "column", gap: 12 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <h3 className="ml-serif" style={{ margin: 0, fontSize: 22 }}>Add Meter Sales Lead</h3>
              <button type="button" onClick={() => setShowNewModal(false)} style={{ background: "none", border: "none", cursor: "pointer" }}><X size={18} /></button>
            </div>
            <input type="text" required value={propName} onChange={(e) => setPropName(e.target.value)} placeholder="Property Name *" style={inputStyle} />
            <input type="text" required value={contactName} onChange={(e) => setContactName(e.target.value)} placeholder="Contact Name *" style={inputStyle} />
            <PhoneCountryInput id="lead-phone" label="Phone Number *" countryIso={countryIso} nationalNumber={contactPhone} onCountryChange={setCountryIso} onNumberChange={setContactPhone} />
            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
              <input type="number" min={1} required value={estUnits} onChange={(e) => setEstUnits(e.target.value)} placeholder="Estimated Meters *" style={inputStyle} />
              <select value={leadSource} onChange={(e) => setLeadSource(e.target.value as LeadSource)} style={inputStyle}>
                {SOURCES.map((s) => <option key={s} value={s}>{s}</option>)}
              </select>
            </div>
            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
              <select value={leadCounty} onChange={(e) => setLeadCounty(e.target.value)} style={inputStyle}>
                {KENYA_COUNTIES.map((c) => <option key={c.name} value={c.name}>{c.name}</option>)}
              </select>
              <input type="text" value={leadArea} onChange={(e) => setLeadArea(e.target.value)} placeholder="Area / Estate" style={inputStyle} />
            </div>
            <input type="text" value={leadNotes} onChange={(e) => setLeadNotes(e.target.value)} placeholder="Notes..." style={inputStyle} />
            <button type="submit" disabled={busy} style={{ padding: "11px 18px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
              Save Lead (Auto-Assign by Area)
            </button>
          </form>
        </div>
      )}

      {/* Stage & Documents Modal */}
      {activeLead && (
        <div style={{ position: "fixed", inset: 0, background: "rgba(7,26,51,0.65)", zIndex: 60, display: "flex", alignItems: "center", justifyContent: "center", padding: 20 }}>
          <form onSubmit={handleSaveStage} style={{ width: "100%", maxWidth: 540, background: "var(--ml-surface-card)", borderRadius: 18, padding: 24, display: "flex", flexDirection: "column", gap: 12 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <h3 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>{activeLead.propertyName} ({activeLead.leadCode})</h3>
              <button type="button" onClick={() => setActiveLead(null)} style={{ background: "none", border: "none", cursor: "pointer" }}><X size={18} /></button>
            </div>
            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
              <div>
                <label style={{ fontSize: 11, fontWeight: 600 }}>Pipeline Stage</label>
                <select value={nextStage} onChange={(e) => setNextStage(e.target.value as LeadStage)} style={inputStyle}>
                  {STAGES.map((s) => <option key={s} value={s}>{s}</option>)}
                </select>
              </div>
              <div>
                <label style={{ fontSize: 11, fontWeight: 600 }}>Assigned Agent</label>
                <select value={assigneeId} onChange={(e) => setAssigneeId(e.target.value)} style={inputStyle}>
                  <option value="">Unassigned</option>
                  {data?.salesTeam.map((m) => <option key={m.userId} value={m.userId}>{m.fullName} ({m.role})</option>)}
                </select>
              </div>
            </div>
            {nextStage === "Lost" && (
              <input type="text" required value={lostReason} onChange={(e) => setLostReason(e.target.value)} placeholder="Lost reason (required) *" style={inputStyle} />
            )}
            <div>
              <label style={{ fontSize: 11, fontWeight: 600 }}>Next Follow-Up Date</label>
              <input type="date" value={nextFollowUp} onChange={(e) => setNextFollowUp(e.target.value)} style={inputStyle} />
            </div>
            <input type="text" value={stageNotes} onChange={(e) => setStageNotes(e.target.value)} placeholder="Activity notes..." style={inputStyle} />

            {/* LOI & Agreement File Uploads */}
            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10, padding: 12, borderRadius: 10, background: "var(--ml-surface-soft)" }}>
              <label style={{ fontSize: 12, fontWeight: 600, cursor: "pointer", display: "flex", alignItems: "center", gap: 6 }}>
                <Upload size={14} /> Upload Signed LOI
                <input type="file" accept=".pdf,.png,.jpg,.jpeg" style={{ display: "none" }} onChange={(e) => e.target.files?.[0] && void handleDocUpload(activeLead.id, "LOI", e.target.files[0])} />
              </label>
              <label style={{ fontSize: 12, fontWeight: 600, cursor: "pointer", display: "flex", alignItems: "center", gap: 6 }}>
                <FileText size={14} /> Upload Agreement
                <input type="file" accept=".pdf,.png,.jpg,.jpeg" style={{ display: "none" }} onChange={(e) => e.target.files?.[0] && void handleDocUpload(activeLead.id, "Agreement", e.target.files[0])} />
              </label>
            </div>

            <button type="submit" disabled={busy} style={{ padding: "11px 18px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
              Save Stage Update
            </button>
          </form>
        </div>
      )}
    </div>
  );
}
