"use client";

import { useCallback, useEffect, useState } from "react";
import { Shield, Plus, Check, X, Clock, Trash2, UserPlus } from "lucide-react";
import { api } from "@/lib/api/client";
import PhoneCountryInput from "@/components/ui/PhoneCountryInput";
import { buildFullPhoneNumber } from "@/lib/geo/countries";

type AccessLevel = "None" | "View" | "Manage" | "Approve";

interface RightsArea {
  key: string;
  label: string;
  description: string;
}

interface RoleTemplate {
  key: string;
  displayName: string;
  roleType: string;
  description: string;
  defaultLevels: Record<string, AccessLevel>;
}

interface CustomRoleDef {
  id: string;
  accountId: string;
  name: string;
  description?: string;
  matrix: Record<string, AccessLevel>;
}

interface AssignedRole {
  roleId: string;
  propertyId: string;
  propertyName: string;
  personId: string;
  personName: string;
  phoneNumberE164: string;
  roleName: string;
  roleType: string;
  templateKey?: string;
  status: string;
  matrix: Record<string, AccessLevel>;
}

interface ApprovalItem {
  id: string;
  propertyId: string;
  rightsArea: string;
  actionType: string;
  title: string;
  summaryText?: string;
  requestedByName: string;
  status: string;
  reviewedByName?: string;
  reviewedAtUtc?: string;
  reviewNotes?: string;
  createdAtUtc: string;
}

interface ActivityItem {
  id: string;
  eventType: string;
  title: string;
  details?: string;
  performedBy: string;
  occurredAtUtc: string;
}

interface PermissionOverview {
  propertyId: string;
  propertyName: string;
  accountId: string;
  portfolioProperties: { id: string; name: string }[];
  rightsAreas: RightsArea[];
  builtInTemplates: RoleTemplate[];
  customRoles: CustomRoleDef[];
  assignedRoles: AssignedRole[];
  pendingApprovals: ApprovalItem[];
  recentApprovals: ApprovalItem[];
  activityTimeline: ActivityItem[];
}

const LEVELS: AccessLevel[] = ["None", "View", "Manage", "Approve"];

export default function PermissionsPage() {
  const [selectedPropId, setSelectedPropId] = useState("");
  const [data, setData] = useState<PermissionOverview | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [toast, setToast] = useState("");
  const [busy, setBusy] = useState(false);

  // Assign Role Form
  const [editingRoleId, setEditingRoleId] = useState<string | null>(null);
  const [fullName, setFullName] = useState("");
  const [countryIso, setCountryIso] = useState("KE");
  const [phone, setPhone] = useState("");
  const [email, setEmail] = useState("");
  const [selectedTemplate, setSelectedTemplate] = useState("Caretaker");
  const [roleName, setRoleName] = useState("Caretaker");
  const [matrix, setMatrix] = useState<Record<string, AccessLevel>>({});

  // Custom role modal/inline creator
  const [customRoleName, setCustomRoleName] = useState("");
  const [customRoleDesc, setCustomRoleDesc] = useState("");

  // Request approval quick form
  const [reqArea, setReqArea] = useState("RentInvoices");
  const [reqTitle, setReqTitle] = useState("");
  const [reqSummary, setReqSummary] = useState("");

  const loadData = useCallback(async (propOverride?: string) => {
    setLoading(true);
    setError("");
    try {
      const pid = propOverride ?? selectedPropId;
      const res = await api.get<PermissionOverview | null>(
        pid ? `/api/v1/permissions/overview?propertyId=${encodeURIComponent(pid)}` : "/api/v1/permissions/overview"
      );
      setData(res);
      if (res) {
        setSelectedPropId(res.propertyId);
        if (Object.keys(matrix).length === 0 && res.builtInTemplates.length > 0) {
          const tpl = res.builtInTemplates.find((t) => t.key === "Caretaker") || res.builtInTemplates[0];
          setMatrix({ ...tpl.defaultLevels });
          setRoleName(tpl.displayName);
          setSelectedTemplate(tpl.key);
        }
      }
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not load permissions overview.");
    } finally {
      setLoading(false);
    }
  }, [selectedPropId, matrix]);

  useEffect(() => {
    void loadData();
  }, [loadData]);

  const notify = (msg: string) => {
    setToast(msg);
    setTimeout(() => setToast(""), 4500);
  };

  const applyTemplate = (key: string) => {
    setSelectedTemplate(key);
    if (!data) return;
    const builtIn = data.builtInTemplates.find((t) => t.key === key);
    if (builtIn) {
      setRoleName(builtIn.displayName);
      setMatrix({ ...builtIn.defaultLevels });
      return;
    }
    const custom = data.customRoles.find((c) => c.id === key);
    if (custom) {
      setRoleName(custom.name);
      setMatrix({ ...custom.matrix });
    }
  };

  const handleSaveCustomRole = async () => {
    if (!data || !customRoleName.trim()) {
      setError("Enter a name for the custom role template.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      await api.post("/api/v1/permissions/custom-roles", {
        accountId: data.accountId,
        name: customRoleName.trim(),
        description: customRoleDesc.trim() || null,
        matrix,
      });
      setCustomRoleName("");
      setCustomRoleDesc("");
      notify("Custom role template saved for this account.");
      await loadData(data.propertyId);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not create custom role.");
    } finally {
      setBusy(false);
    }
  };

  const handleAssignOrUpdate = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!data) return;
    setBusy(true);
    setError("");
    try {
      const builtIn = data.builtInTemplates.find((t) => t.key === selectedTemplate);
      await api.post("/api/v1/permissions/roles", {
        propertyId: data.propertyId,
        existingRoleId: editingRoleId,
        fullName: fullName.trim() || "Team Member",
        phoneNumber: editingRoleId ? "+254700000000" : buildFullPhoneNumber(countryIso, phone),
        email: email.trim() || null,
        roleName: roleName.trim() || "Custom Role",
        templateKey: builtIn?.key || null,
        roleType: builtIn ? builtIn.roleType : "Custom",
        matrix,
        sendSmsNotification: !editingRoleId,
        siteOriginUrl: typeof window !== "undefined" ? window.location.origin : null,
      });
      setEditingRoleId(null);
      setFullName("");
      setPhone("");
      setEmail("");
      notify(editingRoleId ? "Permissions updated." : "Team role assigned & SMS sent.");
      await loadData(data.propertyId);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to save role assignment.");
    } finally {
      setBusy(false);
    }
  };

  const handleRevoke = async (roleId: string) => {
    if (!data) return;
    setBusy(true);
    try {
      await api.post(`/api/v1/permissions/roles/${roleId}/revoke`, {});
      notify("Role revoked.");
      await loadData(data.propertyId);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not revoke role.");
    } finally {
      setBusy(false);
    }
  };

  const handleSubmitApproval = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!data || !reqTitle.trim()) return;
    setBusy(true);
    try {
      await api.post("/api/v1/permissions/approvals", {
        propertyId: data.propertyId,
        rightsArea: reqArea,
        actionType: "ManualApprovalRequest",
        title: reqTitle.trim(),
        summaryText: reqSummary.trim() || null,
      });
      setReqTitle("");
      setReqSummary("");
      notify("Request added to Needs Approval queue.");
      await loadData(data.propertyId);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not submit approval request.");
    } finally {
      setBusy(false);
    }
  };

  const handleProcessApproval = async (id: string, approve: boolean) => {
    if (!data) return;
    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/permissions/approvals/${id}/process`, {
        approve,
        notes: approve ? "Approved in permissions centre" : "Declined in permissions centre",
      });
      notify(approve ? "Approval granted." : "Request declined.");
      await loadData(data.propertyId);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Insufficient approval rights or action failed.");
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
    return <div style={{ padding: 28, color: "var(--ml-text-secondary)" }}>Loading permission engine...</div>;
  }
  if (!data) {
    return <div style={{ padding: 28 }}>No accessible property found. Create or claim a property first.</div>;
  }

  return (
    <div style={{ padding: "24px 28px 60px", maxWidth: 1260, display: "flex", flexDirection: "column", gap: 20 }}>
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 14 }}>
        <div>
          <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 6 }}>
            <Shield size={14} /> Role &amp; Permission Engine · 7 Rights Areas × 4 Levels
          </div>
          <h1 className="ml-serif" style={{ fontSize: 28, fontWeight: 700, margin: "4px 0 0" }}>
            {data.propertyName} Team &amp; Approvals
          </h1>
        </div>
        {data.portfolioProperties.length > 1 && (
          <select value={data.propertyId} onChange={(e) => { setSelectedPropId(e.target.value); void loadData(e.target.value); }} style={{ ...inputStyle, width: "auto", minWidth: 220 }}>
            {data.portfolioProperties.map((p) => (
              <option key={p.id} value={p.id}>{p.name}</option>
            ))}
          </select>
        )}
      </div>

      {toast && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{toast}</div>}
      {error && <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{error}</div>}

      {/* Matrix Designer & Role Assignment */}
      <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 22, display: "flex", flexDirection: "column", gap: 16 }}>
        <h2 className="ml-serif" style={{ margin: 0, fontSize: 20, display: "flex", alignItems: "center", gap: 8 }}>
          <UserPlus size={18} color="#F2A93B" /> {editingRoleId ? "Edit Assigned Role Matrix" : "Assign Role or Custom Permissions"}
        </h2>

        <form onSubmit={handleAssignOrUpdate} style={{ display: "flex", flexDirection: "column", gap: 14 }}>
          {!editingRoleId && (
            <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(200px, 1fr))", gap: 12 }}>
              <div>
                <label style={{ fontSize: 12, fontWeight: 600 }}>Full Name *</label>
                <input type="text" required value={fullName} onChange={(e) => setFullName(e.target.value)} placeholder="e.g. Samuel Kamau" style={inputStyle} />
              </div>
              <PhoneCountryInput id="perm-phone" label="Phone Number *" countryIso={countryIso} nationalNumber={phone} onCountryChange={setCountryIso} onNumberChange={setPhone} />
              <div>
                <label style={{ fontSize: 12, fontWeight: 600 }}>Email (Optional)</label>
                <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} style={inputStyle} />
              </div>
            </div>
          )}

          <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(220px, 1fr))", gap: 12 }}>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Start from Template or Custom Role</label>
              <select value={selectedTemplate} onChange={(e) => applyTemplate(e.target.value)} style={inputStyle}>
                <optgroup label="Ready-Made Templates">
                  {data.builtInTemplates.map((t) => (
                    <option key={t.key} value={t.key}>{t.displayName}</option>
                  ))}
                </optgroup>
                {data.customRoles.length > 0 && (
                  <optgroup label="Account Custom Roles">
                    {data.customRoles.map((c) => (
                      <option key={c.id} value={c.id}>{c.name}</option>
                    ))}
                  </optgroup>
                )}
              </select>
            </div>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Assigned Role Title</label>
              <input type="text" required value={roleName} onChange={(e) => setRoleName(e.target.value)} style={inputStyle} />
            </div>
          </div>

          {/* 7 Rights Areas × 4 Levels Table */}
          <div style={{ overflowX: "auto", border: "1px solid var(--ml-border)", borderRadius: 12 }}>
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
              <thead>
                <tr style={{ background: "var(--ml-surface-soft)", borderBottom: "1px solid var(--ml-border)", textAlign: "left" }}>
                  <th style={{ padding: "10px 12px" }}>Rights Area</th>
                  {LEVELS.map((lvl) => (
                    <th key={lvl} style={{ padding: "10px 12px", textAlign: "center" }}>{lvl}</th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {data.rightsAreas.map((area) => {
                  const cur = matrix[area.key] || "None";
                  return (
                    <tr key={area.key} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                      <td style={{ padding: "10px 12px" }}>
                        <div style={{ fontWeight: 700, color: "var(--ml-text-primary)" }}>{area.label}</div>
                        <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>{area.description}</div>
                      </td>
                      {LEVELS.map((lvl) => (
                        <td key={lvl} style={{ padding: "10px 12px", textAlign: "center" }}>
                          <input
                            type="radio"
                            name={`area-${area.key}`}
                            checked={cur === lvl}
                            onChange={() => setMatrix((prev) => ({ ...prev, [area.key]: lvl }))}
                            style={{ accentColor: "#F2A93B", width: 16, height: 16, cursor: "pointer" }}
                          />
                        </td>
                      ))}
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>

          <div style={{ display: "flex", justifyContent: "space-between", flexWrap: "wrap", gap: 12, alignItems: "center" }}>
            <div style={{ display: "flex", gap: 8, alignItems: "center", flexWrap: "wrap" }}>
              <input type="text" value={customRoleName} onChange={(e) => setCustomRoleName(e.target.value)} placeholder="Save matrix as custom role name..." style={{ ...inputStyle, width: 220 }} />
              <button type="button" disabled={busy} onClick={handleSaveCustomRole} style={{ padding: "9px 14px", borderRadius: 9, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
                <Plus size={13} /> Save Template
              </button>
            </div>
            <div style={{ display: "flex", gap: 8 }}>
              {editingRoleId && (
                <button type="button" onClick={() => setEditingRoleId(null)} style={{ padding: "9px 14px", borderRadius: 9, border: "1px solid var(--ml-input-border)", background: "transparent", fontSize: 12, fontWeight: 600, cursor: "pointer" }}>
                  Cancel Edit
                </button>
              )}
              <button type="submit" disabled={busy} style={{ padding: "10px 20px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
                {editingRoleId ? "Update Role Rights" : "Assign Role & Send SMS"}
              </button>
            </div>
          </div>
        </form>
      </div>

      {/* Assigned Team Table */}
      <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20 }}>
        <h3 style={{ margin: "0 0 12px", fontSize: 16, fontWeight: 700 }}>Team Members ({data.assignedRoles.length})</h3>
        <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
          {data.assignedRoles.map((r) => (
            <div key={r.roleId} style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10, padding: "11px 14px", borderRadius: 10, background: "var(--ml-surface-soft)", fontSize: 13 }}>
              <div>
                <strong>{r.personName}</strong> · {r.phoneNumberE164} · <span style={{ color: "var(--ml-amber-text)", fontWeight: 700 }}>{r.roleName}</span> ({r.status})
              </div>
              <div style={{ display: "flex", gap: 8 }}>
                <button type="button" onClick={() => { setEditingRoleId(r.roleId); setRoleName(r.roleName); setMatrix({ ...r.matrix }); }} style={{ padding: "5px 10px", borderRadius: 7, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-card)", fontSize: 11, fontWeight: 600, cursor: "pointer" }}>
                  Edit Matrix
                </button>
                <button type="button" onClick={() => handleRevoke(r.roleId)} style={{ padding: "5px 10px", borderRadius: 7, border: "1px solid var(--ml-danger-border)", background: "var(--ml-danger-bg)", color: "var(--ml-danger)", fontSize: 11, fontWeight: 600, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 4 }}>
                  <Trash2 size={12} /> Revoke
                </button>
              </div>
            </div>
          ))}
        </div>
      </div>

      {/* Needs Approval Queue & Property Activity */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))", gap: 20 }}>
        <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20, display: "flex", flexDirection: "column", gap: 12 }}>
          <h3 className="ml-serif" style={{ margin: 0, fontSize: 18 }}>
            Needs Approval Queue ({data.pendingApprovals.length})
          </h3>
          <form onSubmit={handleSubmitApproval} style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 8, paddingBottom: 12, borderBottom: "1px solid var(--ml-border)" }}>
            <select value={reqArea} onChange={(e) => setReqArea(e.target.value)} style={inputStyle}>
              {data.rightsAreas.map((a) => (
                <option key={a.key} value={a.key}>{a.label}</option>
              ))}
            </select>
            <input type="text" required value={reqTitle} onChange={(e) => setReqTitle(e.target.value)} placeholder="Request title (e.g. Waive late fee)" style={inputStyle} />
            <input type="text" value={reqSummary} onChange={(e) => setReqSummary(e.target.value)} placeholder="Details / reason..." style={{ ...inputStyle, gridColumn: "span 2" }} />
            <button type="submit" disabled={busy} style={{ padding: "8px 14px", borderRadius: 8, border: "none", background: "#0B2545", color: "#FFFFFF", fontSize: 12, fontWeight: 700, cursor: "pointer", gridColumn: "span 2" }}>
              Submit Approval Request
            </button>
          </form>

          {data.pendingApprovals.length === 0 ? (
            <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>Nothing waiting for approval.</div>
          ) : (
            data.pendingApprovals.map((app) => (
              <div key={app.id} style={{ padding: "11px 13px", borderRadius: 10, background: "var(--ml-surface-soft)", fontSize: 12, display: "flex", justifyContent: "space-between", alignItems: "center", gap: 10 }}>
                <div>
                  <div style={{ fontWeight: 700 }}>{app.title}</div>
                  <div style={{ color: "var(--ml-text-secondary)" }}>{app.rightsArea} · By {app.requestedByName}</div>
                  {app.summaryText && <div style={{ marginTop: 2 }}>{app.summaryText}</div>}
                </div>
                <div style={{ display: "flex", gap: 6 }}>
                  <button type="button" onClick={() => handleProcessApproval(app.id, true)} style={{ padding: "6px 10px", borderRadius: 7, border: "none", background: "#1F7A4D", color: "#fff", fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 4 }}>
                    <Check size={12} /> Approve
                  </button>
                  <button type="button" onClick={() => handleProcessApproval(app.id, false)} style={{ padding: "6px 10px", borderRadius: 7, border: "1px solid var(--ml-danger-border)", background: "var(--ml-danger-bg)", color: "var(--ml-danger)", fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 4 }}>
                    <X size={12} /> Reject
                  </button>
                </div>
              </div>
            ))
          )}
        </div>

        <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 16, padding: 20 }}>
          <h3 className="ml-serif" style={{ margin: "0 0 12px", fontSize: 18, display: "flex", alignItems: "center", gap: 6 }}>
            <Clock size={16} color="#F2A93B" /> Property Activity Log
          </h3>
          <div style={{ display: "flex", flexDirection: "column", gap: 10, maxHeight: 360, overflowY: "auto" }}>
            {data.activityTimeline.map((a) => (
              <div key={a.id} style={{ borderLeft: "2px solid #F2A93B", paddingLeft: 10, fontSize: 12 }}>
                <div style={{ fontWeight: 700 }}>{a.title}</div>
                {a.details && <div style={{ color: "var(--ml-text-secondary)" }}>{a.details}</div>}
                <div style={{ fontSize: 10, color: "var(--ml-text-dim)" }}>{a.performedBy} · {new Date(a.occurredAtUtc).toLocaleString()}</div>
              </div>
            ))}
          </div>
        </div>
      </div>
    </div>
  );
}
