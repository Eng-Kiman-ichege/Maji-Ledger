"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import {
  Tag,
  Plus,
  Pencil,
  Trash2,
  RefreshCw,
  AlertCircle,
  X,
  CheckCircle2,
} from "lucide-react";

interface StsUseTypeItem {
  ID?: string;
  id?: string;
  Name?: string;
  name?: string;
  MeterType?: number;
  meterType?: number;
  Price?: number;
  price?: number;
  Vat?: number;
  vat?: number;
}

export default function StsUseTypesPanel() {
  const [items, setItems] = useState<StsUseTypeItem[]>([]);
  const [stsLive, setStsLive] = useState(false);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");
  const [successMsg, setSuccessMsg] = useState("");

  const [showAdd, setShowAdd] = useState(false);
  const [editing, setEditing] = useState<StsUseTypeItem | null>(null);
  const [form, setForm] = useState({ useTypeId: "", useTypeName: "", price: "150", vat: "0" });
  const [submitting, setSubmitting] = useState(false);

  const loadUseTypes = async () => {
    setLoading(true);
    setError("");
    try {
      const status = await api.get<{ enabled: boolean; mode: string }>("/api/v1/tokens/sts/status");
      setStsLive(status.enabled);
      if (!status.enabled) {
        setItems([]);
        return;
      }
      const res = await api.get<{ Code?: number; code?: number; Data?: StsUseTypeItem[]; data?: StsUseTypeItem[] }>(
        "/api/v1/tokens/sts/use-types"
      );
      const list = res?.Data || res?.data || (Array.isArray(res) ? res : []);
      setItems(list);
    } catch (err: any) {
      setError(err?.message || "Failed to load STS Use Types");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    loadUseTypes();
  }, []);

  const handleAdd = async (e: React.FormEvent) => {
    e.preventDefault();
    setSubmitting(true);
    setError("");
    setSuccessMsg("");
    try {
      await api.post("/api/v1/tokens/sts/use-types", {
        useTypeId: form.useTypeId.trim(),
        useTypeName: form.useTypeName.trim(),
        price: Number(form.price),
        vat: Number(form.vat || 0),
      });
      setShowAdd(false);
      setForm({ useTypeId: "", useTypeName: "", price: "150", vat: "0" });
      setSuccessMsg("STS Use Type added successfully.");
      await loadUseTypes();
    } catch (err: any) {
      setError(err?.message || "Failed to add STS Use Type");
    } finally {
      setSubmitting(false);
    }
  };

  const handleUpdate = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editing) return;
    setSubmitting(true);
    setError("");
    setSuccessMsg("");
    try {
      const id = editing.ID || editing.id || form.useTypeId;
      await api.put("/api/v1/tokens/sts/use-types", {
        useTypeId: id,
        price: Number(form.price),
        vat: Number(form.vat || 0),
      });
      setEditing(null);
      setSuccessMsg(`Updated STS Use Type ${id}.`);
      await loadUseTypes();
    } catch (err: any) {
      setError(err?.message || "Failed to update STS Use Type");
    } finally {
      setSubmitting(false);
    }
  };

  const handleDelete = async (id: string) => {
    setError("");
    setSuccessMsg("");
    try {
      await api.delete(`/api/v1/tokens/sts/use-types/${encodeURIComponent(id)}`);
      setSuccessMsg(`Deleted STS Use Type ${id}.`);
      await loadUseTypes();
    } catch (err: any) {
      setError(err?.message || "Failed to delete STS Use Type");
    }
  };

  return (
    <div
      style={{
        background: "#ffffff",
        borderRadius: 18,
        border: "1px solid #bae6fd",
        boxShadow: "0 6px 20px -6px rgba(2, 132, 199, 0.12)",
        padding: 24,
        marginTop: 24,
      }}
    >
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 12, marginBottom: 16 }}>
        <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
          <div style={{ width: 36, height: 36, borderRadius: 10, background: "linear-gradient(135deg, #0284c7, #0ea5e9)", display: "flex", alignItems: "center", justifyContent: "center", color: "#fff" }}>
            <Tag size={17} />
          </div>
          <div>
            <h2 style={{ fontSize: 16, fontWeight: 800, color: "#0f172a", margin: 0 }}>
              STS Platform Use Types (Live Hardware Tariffs)
            </h2>
            <p style={{ fontSize: 12, color: "#64748b", margin: "2px 0 0" }}>
              Synced directly with the STS Water API (`/api/UseType/*`)
            </p>
          </div>
        </div>

        <div style={{ display: "flex", gap: 8, alignItems: "center" }}>
          <button
            type="button"
            onClick={loadUseTypes}
            style={{ display: "inline-flex", alignItems: "center", gap: 6, padding: "8px 12px", borderRadius: 8, border: "1px solid #cbd5e1", background: "#f8fafc", color: "#334155", fontSize: 12, fontWeight: 600, cursor: "pointer" }}
          >
            <RefreshCw size={13} /> Refresh
          </button>
          {stsLive && (
            <button
              type="button"
              onClick={() => {
                setForm({ useTypeId: "", useTypeName: "", price: "150", vat: "0" });
                setShowAdd(true);
              }}
              style={{ display: "inline-flex", alignItems: "center", gap: 6, padding: "8px 14px", borderRadius: 8, border: "none", background: "linear-gradient(135deg, #0284c7, #0ea5e9)", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
            >
              <Plus size={14} /> Add STS Use Type
            </button>
          )}
        </div>
      </div>

      {error && (
        <div style={{ display: "flex", alignItems: "center", gap: 8, padding: "10px 14px", background: "#fef2f2", border: "1px solid #fecaca", borderRadius: 8, color: "#b91c1c", fontSize: 13, marginBottom: 12 }}>
          <AlertCircle size={15} /> {error}
        </div>
      )}
      {successMsg && (
        <div style={{ display: "flex", alignItems: "center", gap: 8, padding: "10px 14px", background: "#ecfdf5", border: "1px solid #a7f3d0", borderRadius: 8, color: "#059669", fontSize: 13, marginBottom: 12 }}>
          <CheckCircle2 size={15} /> {successMsg}
        </div>
      )}

      {!stsLive ? (
        <div style={{ padding: 20, background: "#f8fafc", borderRadius: 12, border: "1px dashed #cbd5e1", fontSize: 13, color: "#64748b", textAlign: "center" }}>
          Enable <code>StsVending:Enabled = true</code> with your STS credentials in User Secrets to view and manage live STS Use Types from Maji Ledger.
        </div>
      ) : loading ? (
        <div style={{ padding: 24, textAlign: "center", color: "#64748b", fontSize: 13 }}>Loading STS Use Types...</div>
      ) : items.length === 0 ? (
        <div style={{ padding: 24, textAlign: "center", color: "#64748b", fontSize: 13 }}>No STS Use Types found. Add one above.</div>
      ) : (
        <div style={{ overflowX: "auto" }}>
          <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 13 }}>
            <thead>
              <tr style={{ background: "#f8fafc", borderBottom: "1px solid #e2e8f0" }}>
                <th style={{ padding: "10px 14px", textAlign: "left", fontWeight: 700, color: "#475569" }}>Use Type ID</th>
                <th style={{ padding: "10px 14px", textAlign: "left", fontWeight: 700, color: "#475569" }}>Name</th>
                <th style={{ padding: "10px 14px", textAlign: "right", fontWeight: 700, color: "#475569" }}>Price (KES/m³)</th>
                <th style={{ padding: "10px 14px", textAlign: "right", fontWeight: 700, color: "#475569" }}>VAT (%)</th>
                <th style={{ padding: "10px 14px", textAlign: "right", fontWeight: 700, color: "#475569" }}>Actions</th>
              </tr>
            </thead>
            <tbody>
              {items.map((item, idx) => {
                const id = item.ID || item.id || String(idx);
                const name = item.Name || item.name || id;
                const price = item.Price ?? item.price ?? 0;
                const vat = item.Vat ?? item.vat ?? 0;
                return (
                  <tr key={id} style={{ borderBottom: "1px solid #f1f5f9" }}>
                    <td style={{ padding: "12px 14px", fontFamily: "monospace", fontWeight: 700, color: "#0284c7" }}>{id}</td>
                    <td style={{ padding: "12px 14px", fontWeight: 600, color: "#0f172a" }}>{name}</td>
                    <td style={{ padding: "12px 14px", textAlign: "right", fontWeight: 700, color: "#0f172a" }}>KES {Number(price).toFixed(2)}</td>
                    <td style={{ padding: "12px 14px", textAlign: "right", color: "#64748b" }}>{Number(vat).toFixed(2)}%</td>
                    <td style={{ padding: "12px 14px", textAlign: "right" }}>
                      <div style={{ display: "inline-flex", gap: 6 }}>
                        <button
                          type="button"
                          onClick={() => {
                            setEditing(item);
                            setForm({ useTypeId: id, useTypeName: name, price: String(price), vat: String(vat) });
                          }}
                          style={{ padding: "5px 8px", borderRadius: 6, border: "1px solid #bae6fd", background: "#f0f9ff", color: "#0284c7", cursor: "pointer" }}
                          title="Edit Price/VAT"
                        >
                          <Pencil size={13} />
                        </button>
                        <button
                          type="button"
                          onClick={() => handleDelete(id)}
                          style={{ padding: "5px 8px", borderRadius: 6, border: "1px solid #fecaca", background: "#fef2f2", color: "#dc2626", cursor: "pointer" }}
                          title="Delete Use Type"
                        >
                          <Trash2 size={13} />
                        </button>
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}

      {/* Modal: Add STS Use Type */}
      {showAdd && (
        <div style={{ position: "fixed", inset: 0, background: "rgba(15,23,42,0.6)", display: "flex", alignItems: "center", justifyContent: "center", zIndex: 1000, padding: 16 }}>
          <div className="responsive-modal" style={{ background: "#fff", borderRadius: 16, maxWidth: 420, width: "100%", padding: 24 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 16 }}>
              <h3 style={{ margin: 0, fontSize: 17, fontWeight: 800, color: "#0f172a" }}>Add STS Use Type</h3>
              <button type="button" onClick={() => setShowAdd(false)} style={{ background: "none", border: "none", cursor: "pointer", color: "#64748b" }}><X size={18} /></button>
            </div>
            <form onSubmit={handleAdd} style={{ display: "flex", flexDirection: "column", gap: 12 }}>
              <div>
                <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#334155", marginBottom: 4 }}>Use Type ID *</label>
                <input required value={form.useTypeId} onChange={(e) => setForm({ ...form, useTypeId: e.target.value })} placeholder="e.g. RES01" style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }} />
              </div>
              <div>
                <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#334155", marginBottom: 4 }}>Use Type Name *</label>
                <input required value={form.useTypeName} onChange={(e) => setForm({ ...form, useTypeName: e.target.value })} placeholder="e.g. Residential" style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }} />
              </div>
              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#334155", marginBottom: 4 }}>Price (KES/m³) *</label>
                  <input type="number" step="0.01" required value={form.price} onChange={(e) => setForm({ ...form, price: e.target.value })} style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }} />
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#334155", marginBottom: 4 }}>VAT (%)</label>
                  <input type="number" step="0.01" required value={form.vat} onChange={(e) => setForm({ ...form, vat: e.target.value })} style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }} />
                </div>
              </div>
              <button type="submit" disabled={submitting} style={{ padding: "10px 16px", borderRadius: 8, border: "none", background: "#0284c7", color: "#fff", fontSize: 13, fontWeight: 700, cursor: "pointer", marginTop: 6 }}>
                {submitting ? "Saving..." : "Save STS Use Type"}
              </button>
            </form>
          </div>
        </div>
      )}

      {/* Modal: Edit STS Use Type */}
      {editing && (
        <div style={{ position: "fixed", inset: 0, background: "rgba(15,23,42,0.6)", display: "flex", alignItems: "center", justifyContent: "center", zIndex: 1000, padding: 16 }}>
          <div className="responsive-modal" style={{ background: "#fff", borderRadius: 16, maxWidth: 420, width: "100%", padding: 24 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 16 }}>
              <h3 style={{ margin: 0, fontSize: 17, fontWeight: 800, color: "#0f172a" }}>Update STS Use Type ({form.useTypeId})</h3>
              <button type="button" onClick={() => setEditing(null)} style={{ background: "none", border: "none", cursor: "pointer", color: "#64748b" }}><X size={18} /></button>
            </div>
            <form onSubmit={handleUpdate} style={{ display: "flex", flexDirection: "column", gap: 12 }}>
              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 10 }}>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#334155", marginBottom: 4 }}>Price (KES/m³) *</label>
                  <input type="number" step="0.01" required value={form.price} onChange={(e) => setForm({ ...form, price: e.target.value })} style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }} />
                </div>
                <div>
                  <label style={{ display: "block", fontSize: 12, fontWeight: 600, color: "#334155", marginBottom: 4 }}>VAT (%)</label>
                  <input type="number" step="0.01" required value={form.vat} onChange={(e) => setForm({ ...form, vat: e.target.value })} style={{ width: "100%", padding: "9px 12px", borderRadius: 8, border: "1px solid #cbd5e1", fontSize: 13 }} />
                </div>
              </div>
              <button type="submit" disabled={submitting} style={{ padding: "10px 16px", borderRadius: 8, border: "none", background: "#0284c7", color: "#fff", fontSize: 13, fontWeight: 700, cursor: "pointer", marginTop: 6 }}>
                {submitting ? "Updating..." : "Update Price & VAT"}
              </button>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
