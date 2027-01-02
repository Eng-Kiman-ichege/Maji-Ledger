"use client";

import { useCallback, useEffect, useState } from "react";
import { Wrench, Plus, CheckCircle2, UserCheck, X, DollarSign } from "lucide-react";
import { api } from "@/lib/api/client";
import type {
  MaintenanceCategory,
  MaintenancePriority,
  MaintenanceRequestDto,
  MaintenanceStatus,
  MenuContractContextDto,
  PropertyDto,
} from "@/types/domain";

interface CaretakerOptionDto {
  roleId: string;
  propertyId: string;
  fullName: string;
  phoneNumberE164: string;
  roleName: string;
}

const CATEGORIES: MaintenanceCategory[] = [
  "Plumbing",
  "Electrical",
  "Structural",
  "Painting",
  "Security",
  "Cleaning",
  "Appliance",
  "Landscaping",
  "Other",
];

const PRIORITIES: MaintenancePriority[] = ["Low", "Medium", "High", "Critical"];
const STATUSES: MaintenanceStatus[] = ["Submitted", "Acknowledged", "InProgress", "OnHold", "Completed", "Cancelled"];

export default function RepairsPage() {
  const [requests, setRequests] = useState<MaintenanceRequestDto[]>([]);
  const [properties, setProperties] = useState<PropertyDto[]>([]);
  const [caretakers, setCaretakers] = useState<CaretakerOptionDto[]>([]);
  const [menuCtx, setMenuCtx] = useState<MenuContractContextDto | null>(null);
  const [selectedPropertyId, setSelectedPropertyId] = useState("");
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [toast, setToast] = useState("");
  const [error, setError] = useState("");

  // New Repair Modal
  const [showCreate, setShowCreate] = useState(false);
  const [newPropId, setNewPropId] = useState("");
  const [newCategory, setNewCategory] = useState<MaintenanceCategory>("Plumbing");
  const [newPriority, setNewPriority] = useState<MaintenancePriority>("Medium");
  const [newTitle, setNewTitle] = useState("");
  const [newDesc, setNewDesc] = useState("");
  const [newEstimatedCost, setNewEstimatedCost] = useState("");

  // Update / Assign / Cost Modal
  const [editingReq, setEditingReq] = useState<MaintenanceRequestDto | null>(null);
  const [editStatus, setEditStatus] = useState<MaintenanceStatus>("InProgress");
  const [editAssignedTo, setEditAssignedTo] = useState("");
  const [editActualCost, setEditActualCost] = useState("");
  const [editNotes, setEditNotes] = useState("");

  const loadData = useCallback(async (propFilter?: string) => {
    setLoading(true);
    setError("");
    try {
      const pid = propFilter ?? selectedPropertyId;
      const [reqs, props, ctks, ctx] = await Promise.all([
        api.get<MaintenanceRequestDto[]>(`/api/v1/maintenance${pid ? `?propertyId=${pid}` : ""}`),
        api.get<PropertyDto[]>("/api/v1/properties"),
        api.get<CaretakerOptionDto[]>(`/api/v1/maintenance/caretakers${pid ? `?propertyId=${pid}` : ""}`).catch(() => []),
        api.get<MenuContractContextDto>("/api/v1/dashboard/menu-context").catch(() => null),
      ]);
      setRequests(reqs || []);
      setProperties(props || []);
      setCaretakers(ctks || []);
      setMenuCtx(ctx);
      if (!newPropId && props?.length > 0) setNewPropId(props[0].id);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Could not load repair requests.");
    } finally {
      setLoading(false);
    }
  }, [selectedPropertyId, newPropId]);

  useEffect(() => {
    void loadData();
  }, [loadData]);

  const contractForProp = (propId: string) =>
    menuCtx?.propertyContracts.find((c) => c.propertyId === propId);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!newPropId || !newTitle.trim() || !newDesc.trim()) return;
    setBusy(true);
    setError("");
    try {
      await api.post("/api/v1/maintenance", {
        propertyId: newPropId,
        category: newCategory,
        priority: newPriority,
        title: newTitle.trim(),
        description: newDesc.trim(),
        estimatedCost: newEstimatedCost ? Number(newEstimatedCost) : null,
      });
      setToast("Repair work order created.");
      setShowCreate(false);
      setNewTitle("");
      setNewDesc("");
      setNewEstimatedCost("");
      await loadData();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to create repair request.");
    } finally {
      setBusy(false);
    }
  };

  const handleSaveUpdate = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editingReq) return;
    setBusy(true);
    setError("");
    try {
      await api.patch(`/api/v1/maintenance/${editingReq.id}/status`, {
        status: editStatus,
        notes: editNotes.trim() || null,
        actualCost: editActualCost ? Number(editActualCost) : null,
        assignedTo: editAssignedTo.trim() || null,
      });
      const c = contractForProp(editingReq.propertyId);
      const costNum = Number(editActualCost) || 0;
      setToast(
        costNum > 0
          ? c?.contractType === "FullControl"
            ? `Updated repair & logged KES ${costNum.toLocaleString()} as a Property Expense.`
            : `Updated repair & marked KES ${costNum.toLocaleString()} Passed to Owner (Collection Only).`
          : "Repair ticket updated."
      );
      setEditingReq(null);
      await loadData();
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to update repair.");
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

  return (
    <div style={{ padding: "24px 28px 60px", maxWidth: 1260, display: "flex", flexDirection: "column", gap: 20 }}>
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-end", flexWrap: "wrap", gap: 14 }}>
        <div>
          <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 6 }}>
            <Wrench size={14} /> Repairs &amp; Caretaker Assignment
          </div>
          <h1 className="ml-serif" style={{ margin: "4px 0 0", fontSize: 28, fontWeight: 700 }}>Repairs</h1>
          <p style={{ margin: "4px 0 0", fontSize: 13, color: "var(--ml-text-secondary)" }}>
            On Full Control properties, recorded repair costs become Expenses (above limit waits for owner). On Collection Only, costs are passed directly to the owner.
          </p>
        </div>

        <div style={{ display: "flex", gap: 8, alignItems: "center" }}>
          <select
            value={selectedPropertyId}
            onChange={(e) => {
              setSelectedPropertyId(e.target.value);
              void loadData(e.target.value);
            }}
            style={{ ...inputStyle, width: "auto", minWidth: 190 }}
          >
            <option value="">All Properties</option>
            {properties.map((p) => (
              <option key={p.id} value={p.id}>{p.name}</option>
            ))}
          </select>
          <button type="button" onClick={() => setShowCreate(true)} style={{ padding: "9px 16px", borderRadius: 9, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 6 }}>
            <Plus size={15} /> Log Repair
          </button>
        </div>
      </div>

      {toast && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{toast}</div>}
      {error && <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{error}</div>}

      <div style={{ background: "var(--ml-surface-card)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20 }}>
        {loading ? (
          <div style={{ padding: 24, color: "var(--ml-text-secondary)" }}>Loading repair requests…</div>
        ) : requests.length === 0 ? (
          <div style={{ padding: 32, textAlign: "center", color: "var(--ml-text-secondary)" }}>
            No repair requests logged yet.
          </div>
        ) : (
          <div style={{ overflowX: "auto" }}>
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
              <thead>
                <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                  <th style={{ padding: 8 }}>Issue</th>
                  <th style={{ padding: 8 }}>Building / Unit</th>
                  <th style={{ padding: 8 }}>Assigned Caretaker</th>
                  <th style={{ padding: 8 }}>Repair Cost &amp; Rule</th>
                  <th style={{ padding: 8 }}>Status</th>
                  <th style={{ padding: 8 }}>Action</th>
                </tr>
              </thead>
              <tbody>
                {requests.map((r) => {
                  const cType = r.contractType || contractForProp(r.propertyId)?.contractType || "CollectionOnly";
                  return (
                    <tr key={r.id} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                      <td style={{ padding: 8 }}>
                        <strong>{r.title}</strong>
                        <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>{r.category} · {r.priority}</div>
                      </td>
                      <td style={{ padding: 8 }}>{r.propertyName}{r.unitNumber ? ` · ${r.unitNumber}` : ""}</td>
                      <td style={{ padding: 8 }}>{r.assignedTo ? <><UserCheck size={12} style={{ verticalAlign: "middle" }} /> {r.assignedTo}</> : "Unassigned"}</td>
                      <td style={{ padding: 8 }}>
                        <div style={{ fontWeight: 700 }}>
                          {r.actualCost ? `KES ${r.actualCost.toLocaleString()}` : r.estimatedCost ? `Est. KES ${r.estimatedCost.toLocaleString()}` : "—"}
                        </div>
                        <div style={{ fontSize: 10, fontWeight: 700, color: cType === "FullControl" ? "#1F7A4D" : "#9A5A0B" }}>
                          {cType === "FullControl" ? "Cost becomes Expense" : "Cost passed to owner"}
                        </div>
                      </td>
                      <td style={{ padding: 8 }}>
                        <span style={{ padding: "2px 8px", borderRadius: 999, fontSize: 11, fontWeight: 700, background: r.status === "Completed" ? "rgba(31,122,77,0.12)" : "#FDF0DA", color: r.status === "Completed" ? "#1F7A4D" : "#9A5A0B" }}>
                          {r.status}
                        </span>
                      </td>
                      <td style={{ padding: 8 }}>
                        {r.status !== "Completed" && r.status !== "Cancelled" ? (
                          <button
                            type="button"
                            onClick={() => {
                              setEditingReq(r);
                              setEditStatus(r.status === "Submitted" ? "InProgress" : "Completed");
                              setEditAssignedTo(r.assignedTo || "");
                              setEditActualCost(r.actualCost ? String(r.actualCost) : r.estimatedCost ? String(r.estimatedCost) : "");
                              setEditNotes(r.completionNotes || "");
                            }}
                            style={{ padding: "5px 10px", borderRadius: 7, border: "none", background: "#0B2545", color: "#fff", fontSize: 11, fontWeight: 700, cursor: "pointer" }}
                          >
                            Assign / Record Cost
                          </button>
                        ) : (
                          <span style={{ color: "#1F7A4D", fontSize: 11, fontWeight: 700 }}><CheckCircle2 size={12} style={{ verticalAlign: "middle" }} /> Done</span>
                        )}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {/* Create Repair Modal */}
      {showCreate && (
        <div style={{ position: "fixed", inset: 0, background: "rgba(7,26,51,0.6)", zIndex: 1000, display: "flex", alignItems: "center", justifyContent: "center", padding: 16 }} onClick={() => setShowCreate(false)}>
          <form onSubmit={handleCreate} onClick={(e) => e.stopPropagation()} style={{ background: "var(--ml-surface-card)", borderRadius: 16, width: "100%", maxWidth: 480, padding: 24, display: "flex", flexDirection: "column", gap: 12 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Log Repair Request</h2>
              <button type="button" onClick={() => setShowCreate(false)} style={{ background: "transparent", border: "none", cursor: "pointer" }}><X size={18} /></button>
            </div>
            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Building *</label>
              <select required value={newPropId} onChange={(e) => setNewPropId(e.target.value)} style={inputStyle}>
                {properties.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}
              </select>
            </div>
            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
              <select value={newCategory} onChange={(e) => setNewCategory(e.target.value as MaintenanceCategory)} style={inputStyle}>
                {CATEGORIES.map((c) => <option key={c} value={c}>{c}</option>)}
              </select>
              <select value={newPriority} onChange={(e) => setNewPriority(e.target.value as MaintenancePriority)} style={inputStyle}>
                {PRIORITIES.map((p) => <option key={p} value={p}>{p} Priority</option>)}
              </select>
            </div>
            <input required placeholder="Repair title (e.g. Burst pipe in Unit B4) *" value={newTitle} onChange={(e) => setNewTitle(e.target.value)} style={inputStyle} />
            <textarea required rows={3} placeholder="Description of issue *" value={newDesc} onChange={(e) => setNewDesc(e.target.value)} style={inputStyle} />
            <input type="number" min={0} placeholder="Estimated cost KES (optional)" value={newEstimatedCost} onChange={(e) => setNewEstimatedCost(e.target.value)} style={inputStyle} />
            <button type="submit" disabled={busy} style={{ padding: "10px 16px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
              {busy ? "Saving…" : "Create Work Order"}
            </button>
          </form>
        </div>
      )}

      {/* Update / Assign / Cost Modal */}
      {editingReq && (
        <div style={{ position: "fixed", inset: 0, background: "rgba(7,26,51,0.6)", zIndex: 1000, display: "flex", alignItems: "center", justifyContent: "center", padding: 16 }} onClick={() => setEditingReq(null)}>
          <form onSubmit={handleSaveUpdate} onClick={(e) => e.stopPropagation()} style={{ background: "var(--ml-surface-card)", borderRadius: 16, width: "100%", maxWidth: 480, padding: 24, display: "flex", flexDirection: "column", gap: 12 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <div>
                <h2 className="ml-serif" style={{ margin: 0, fontSize: 20 }}>Assign &amp; Record Cost</h2>
                <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>{editingReq.title} · {editingReq.propertyName}</div>
              </div>
              <button type="button" onClick={() => setEditingReq(null)} style={{ background: "transparent", border: "none", cursor: "pointer" }}><X size={18} /></button>
            </div>

            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Status</label>
              <select value={editStatus} onChange={(e) => setEditStatus(e.target.value as MaintenanceStatus)} style={inputStyle}>
                {STATUSES.filter((s) => s !== "Submitted").map((s) => <option key={s} value={s}>{s}</option>)}
              </select>
            </div>

            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Assign to Caretaker / Technician</label>
              {caretakers.length > 0 && (
                <select value="" onChange={(e) => e.target.value && setEditAssignedTo(e.target.value)} style={{ ...inputStyle, marginBottom: 6 }}>
                  <option value="">Quick-pick from team…</option>
                  {caretakers
                    .filter((c) => c.propertyId === editingReq.propertyId)
                    .map((c) => (
                      <option key={c.roleId} value={`${c.fullName} (${c.roleName})`}>{c.fullName} · {c.roleName}</option>
                    ))}
                </select>
              )}
              <input placeholder="Caretaker or contractor name" value={editAssignedTo} onChange={(e) => setEditAssignedTo(e.target.value)} style={inputStyle} />
            </div>

            <div>
              <label style={{ fontSize: 12, fontWeight: 600, display: "flex", alignItems: "center", gap: 4 }}>
                <DollarSign size={13} /> Actual Repair Cost (KES)
              </label>
              <input type="number" min={0} placeholder="e.g. 4500" value={editActualCost} onChange={(e) => setEditActualCost(e.target.value)} style={inputStyle} />
              <div style={{ fontSize: 11, marginTop: 4, color: contractForProp(editingReq.propertyId)?.contractType === "FullControl" ? "#1F7A4D" : "#9A5A0B", fontWeight: 600 }}>
                {contractForProp(editingReq.propertyId)?.contractType === "FullControl"
                  ? `Full Control: cost automatically creates a Property Expense (above KES ${(contractForProp(editingReq.propertyId)?.expenseApprovalLimitKes ?? 5000).toLocaleString()} requires owner approval).`
                  : "Collection Only: cost will be marked Passed to Owner (not deducted from manager funds)."}
              </div>
            </div>

            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Resolution Notes</label>
              <textarea rows={2} value={editNotes} onChange={(e) => setEditNotes(e.target.value)} style={inputStyle} />
            </div>

            <button type="submit" disabled={busy} style={{ padding: "10px 16px", borderRadius: 10, border: "none", background: "#0B2545", color: "#fff", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
              {busy ? "Saving…" : "Save Repair Update"}
            </button>
          </form>
        </div>
      )}
    </div>
  );
}
