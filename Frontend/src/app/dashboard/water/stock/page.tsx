"use client";

import { useCallback, useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import { AlertTriangle, CheckCircle2, PackageCheck, RefreshCw, Search, UserPlus } from "lucide-react";

interface StockItem {
  id: string;
  serialNumber: string;
  meterNumber: string;
  manufacturer?: string;
  model?: string;
  supplierBatch?: string;
  status: "InStore" | "Assigned" | "Installed" | "Faulty" | "Replaced" | "Retired";
  warrantyMonths: number;
  warrantyExpiresAtUtc?: string;
  assignedInstallerName?: string;
  installedAtUtc?: string;
  faultReason?: string;
  replacedBySerialNumber?: string;
}

interface StockOverview {
  totalCount: number;
  inStoreCount: number;
  assignedCount: number;
  installedCount: number;
  faultyOrReplacedCount: number;
  items: StockItem[];
  installers: { userId: string; fullName: string }[];
}

export default function MeterStockRegisterPage() {
  const [data, setData] = useState<StockOverview | null>(null);
  const [search, setSearch] = useState("");
  const [statusFilter, setStatusFilter] = useState("");
  const [serialsText, setSerialsText] = useState("");
  const [warrantyMonths, setWarrantyMonths] = useState("24");
  const [supplierBatch, setSupplierBatch] = useState("BATCH-2027-01");
  const [selectedIds, setSelectedIds] = useState<string[]>([]);
  const [installerId, setInstallerId] = useState("");
  const [faultId, setFaultId] = useState("");
  const [faultReason, setFaultReason] = useState("");
  const [replacementId, setReplacementId] = useState("");
  const [busy, setBusy] = useState(false);
  const [toast, setToast] = useState("");
  const [error, setError] = useState("");

  const load = useCallback(async () => {
    setError("");
    try {
      const qs = new URLSearchParams();
      if (statusFilter) qs.set("status", statusFilter);
      if (search.trim()) qs.set("search", search.trim());
      const res = await api.get<StockOverview>(`/api/v1/field-ops/stock?${qs.toString()}`);
      setData(res);
      if (res.installers.length > 0 && !installerId) setInstallerId(res.installers[0].userId);
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Could not load meter stock register.");
    }
  }, [installerId, search, statusFilter]);

  useEffect(() => {
    void load();
  }, [load]);

  const receiveBatch = async (e: React.FormEvent) => {
    e.preventDefault();
    const rows = serialsText
      .split(/\r?\n|,/)
      .map((s) => s.trim())
      .filter(Boolean)
      .map((s) => ({ serialNumber: s, meterNumber: s }));
    if (rows.length === 0) return;

    setBusy(true);
    setError("");
    try {
      const created = await api.post<StockItem[]>("/api/v1/field-ops/stock/receive", {
        rows,
        warrantyMonths: Number(warrantyMonths) || 24,
        manufacturer: "SpaceKC STS",
        model: "Smart Prepaid",
        supplierBatch,
      });
      setSerialsText("");
      setToast(`Received ${created.length} meter serial(s) into store inventory.`);
      await load();
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Stock receive failed.");
    } finally {
      setBusy(false);
    }
  };

  const assignToInstaller = async () => {
    if (selectedIds.length === 0 || !installerId) return;
    setBusy(true);
    setError("");
    try {
      const res = await api.post<{ assignedCount: number }>("/api/v1/field-ops/stock/assign", {
        stockItemIds: selectedIds,
        installerUserId: installerId,
      });
      setSelectedIds([]);
      setToast(`Assigned ${res.assignedCount} meter(s) to installer.`);
      await load();
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Assignment failed.");
    } finally {
      setBusy(false);
    }
  };

  const replaceFaulty = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!faultId || !faultReason.trim()) return;
    setBusy(true);
    setError("");
    try {
      await api.post("/api/v1/field-ops/stock/replace", {
        faultyStockItemId: faultId,
        faultReason: faultReason.trim(),
        replacementStockItemId: replacementId || null,
      });
      setFaultId("");
      setFaultReason("");
      setReplacementId("");
      setToast("Recorded faulty meter and swapped replacement unit cleanly.");
      await load();
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Replacement failed.");
    } finally {
      setBusy(false);
    }
  };

  const inputStyle: React.CSSProperties = {
    width: "100%",
    padding: "9px 11px",
    borderRadius: 9,
    border: "1px solid var(--ml-input-border)",
    fontSize: 13,
    background: "var(--ml-input-bg)",
    color: "var(--ml-text-primary)",
  };

  return (
    <div style={{ padding: "24px 28px 60px", maxWidth: 1220, display: "flex", flexDirection: "column", gap: 20 }}>
      <div>
        <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 6 }}>
          <PackageCheck size={14} /> Serial-Number Inventory &amp; Warranties
        </div>
        <h1 className="ml-serif" style={{ margin: "4px 0 0", fontSize: 28, fontWeight: 700 }}>
          Meter Stock, Installer Assignment &amp; Replacements
        </h1>
      </div>

      {toast && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{toast}</div>}
      {error && <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{error}</div>}

      {data && (
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(180px, 1fr))", gap: 12 }}>
          <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 12, padding: 14 }}>
            <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", fontWeight: 700 }}>IN STORE</div>
            <div className="ml-serif" style={{ fontSize: 28, fontWeight: 700 }}>{data.inStoreCount}</div>
          </div>
          <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 12, padding: 14 }}>
            <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", fontWeight: 700 }}>ASSIGNED</div>
            <div className="ml-serif" style={{ fontSize: 28, fontWeight: 700, color: "#9A5A0B" }}>{data.assignedCount}</div>
          </div>
          <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 12, padding: 14 }}>
            <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", fontWeight: 700 }}>INSTALLED &amp; LIVE</div>
            <div className="ml-serif" style={{ fontSize: 28, fontWeight: 700, color: "#1F7A4D" }}>{data.installedCount}</div>
          </div>
          <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 12, padding: 14 }}>
            <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", fontWeight: 700 }}>FAULTY / REPLACED</div>
            <div className="ml-serif" style={{ fontSize: 28, fontWeight: 700, color: "#b91c1c" }}>{data.faultyOrReplacedCount}</div>
          </div>
        </div>
      )}

      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 320px), 1fr))", gap: 18 }}>
        <form onSubmit={receiveBatch} style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 18, display: "flex", flexDirection: "column", gap: 10 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 18 }}>Receive Serial Numbers Into Store</h2>
          <textarea
            required
            rows={3}
            placeholder={"Paste serials one per line or comma-separated\n0152110203190\n0152110203191"}
            value={serialsText}
            onChange={(e) => setSerialsText(e.target.value)}
            style={{ ...inputStyle, fontFamily: "monospace" }}
          />
          <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 8 }}>
            <input value={supplierBatch} onChange={(e) => setSupplierBatch(e.target.value)} placeholder="Batch ref" style={inputStyle} />
            <input type="number" min={1} max={120} value={warrantyMonths} onChange={(e) => setWarrantyMonths(e.target.value)} placeholder="Warranty (months)" style={inputStyle} />
          </div>
          <button type="submit" disabled={busy} style={{ padding: "9px 14px", borderRadius: 9, border: "none", background: "#0B2545", color: "#fff", fontSize: 13, fontWeight: 700, cursor: "pointer" }}>
            Receive Meter Stock
          </button>
        </form>

        <form onSubmit={replaceFaulty} style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 18, display: "flex", flexDirection: "column", gap: 10 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 18, display: "flex", alignItems: "center", gap: 6 }}>
            <AlertTriangle size={16} color="#F2A93B" /> Report Fault &amp; Swap Replacement
          </h2>
          <select required value={faultId} onChange={(e) => setFaultId(e.target.value)} style={inputStyle}>
            <option value="">-- Select Installed/Assigned Meter --</option>
            {data?.items.filter((i) => i.status === "Installed" || i.status === "Assigned").map((i) => (
              <option key={i.id} value={i.id}>{i.serialNumber} ({i.status})</option>
            ))}
          </select>
          <input required placeholder="Fault reason (e.g. LCD blank / Valve stuck)" value={faultReason} onChange={(e) => setFaultReason(e.target.value)} style={inputStyle} />
          <select value={replacementId} onChange={(e) => setReplacementId(e.target.value)} style={inputStyle}>
            <option value="">Optional replacement stock meter</option>
            {data?.items.filter((i) => i.status === "InStore" || i.status === "Assigned").map((i) => (
              <option key={i.id} value={i.id}>{i.serialNumber} ({i.status})</option>
            ))}
          </select>
          <button type="submit" disabled={busy} style={{ padding: "9px 14px", borderRadius: 9, border: "none", background: "#F2A93B", color: "#0B2545", fontSize: 13, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", justifyContent: "center", gap: 6 }}>
            <RefreshCw size={13} /> Record Fault &amp; Replace Unit Meter
          </button>
        </form>
      </div>

      {/* Filter, Assign & Table */}
      <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 18, display: "flex", flexDirection: "column", gap: 12 }}>
        <div style={{ display: "flex", gap: 8, flexWrap: "wrap", alignItems: "center" }}>
          <div style={{ display: "flex", alignItems: "center", gap: 6, flex: 1, minWidth: 200 }}>
            <Search size={14} />
            <input placeholder="Search serial, meter no, installer..." value={search} onChange={(e) => setSearch(e.target.value)} style={inputStyle} />
          </div>
          <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)} style={{ ...inputStyle, width: "auto" }}>
            <option value="">All Statuses</option>
            <option value="InStore">InStore</option>
            <option value="Assigned">Assigned</option>
            <option value="Installed">Installed</option>
            <option value="Faulty">Faulty</option>
            <option value="Replaced">Replaced</option>
          </select>
          <select value={installerId} onChange={(e) => setInstallerId(e.target.value)} style={{ ...inputStyle, width: "auto" }}>
            {data?.installers.map((u) => (
              <option key={u.userId} value={u.userId}>{u.fullName}</option>
            ))}
          </select>
          <button type="button" disabled={busy || selectedIds.length === 0} onClick={assignToInstaller} style={{ padding: "9px 12px", borderRadius: 8, border: "none", background: "#0B2545", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
            <UserPlus size={13} /> Assign ({selectedIds.length}) to Installer
          </button>
        </div>

        <div style={{ overflowX: "auto" }}>
          <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
            <thead>
              <tr style={{ borderBottom: "1px solid var(--ml-border)", textAlign: "left", color: "var(--ml-text-secondary)" }}>
                <th style={{ padding: 8 }}>Select</th>
                <th style={{ padding: 8 }}>Serial Number</th>
                <th style={{ padding: 8 }}>Status</th>
                <th style={{ padding: 8 }}>Installer</th>
                <th style={{ padding: 8 }}>Warranty Until</th>
                <th style={{ padding: 8 }}>Notes / Replacement</th>
              </tr>
            </thead>
            <tbody>
              {(data?.items || []).map((i) => (
                <tr key={i.id} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                  <td style={{ padding: 8 }}>
                    {i.status === "InStore" && (
                      <input
                        type="checkbox"
                        checked={selectedIds.includes(i.id)}
                        onChange={(e) =>
                          setSelectedIds(e.target.checked ? [...selectedIds, i.id] : selectedIds.filter((x) => x !== i.id))
                        }
                      />
                    )}
                  </td>
                  <td style={{ padding: 8, fontWeight: 700 }}>{i.serialNumber}</td>
                  <td style={{ padding: 8 }}>
                    <span style={{ padding: "2px 8px", borderRadius: 999, background: i.status === "Installed" ? "rgba(31,122,77,0.12)" : "#FDF0DA", color: i.status === "Installed" ? "#1F7A4D" : "#9A5A0B", fontWeight: 700 }}>
                      {i.status}
                    </span>
                  </td>
                  <td style={{ padding: 8 }}>{i.assignedInstallerName || "—"}</td>
                  <td style={{ padding: 8 }}>{i.warrantyExpiresAtUtc ? new Date(i.warrantyExpiresAtUtc).toLocaleDateString() : `${i.warrantyMonths}m from install`}</td>
                  <td style={{ padding: 8 }}>
                    {i.replacedBySerialNumber ? <span style={{ color: "#1F7A4D" }}><CheckCircle2 size={11} /> Replaced by {i.replacedBySerialNumber}</span> : i.faultReason || i.supplierBatch || "—"}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
