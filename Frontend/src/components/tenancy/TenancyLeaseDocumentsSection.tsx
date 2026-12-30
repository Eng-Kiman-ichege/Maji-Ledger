"use client";

import { useCallback, useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import { Download, FileText, Trash2, Upload } from "lucide-react";

interface LeaseDoc {
  id: string;
  title: string;
  documentCategory: string;
  fileName: string;
  fileSizeBytes: number;
  uploadedBy: string;
  createdAt: string;
}

export default function TenancyLeaseDocumentsSection({
  tenancyId,
  readOnly = false,
}: {
  tenancyId: string;
  readOnly?: boolean;
}) {
  const [docs, setDocs] = useState<LeaseDoc[]>([]);
  const [title, setTitle] = useState("");
  const [category, setCategory] = useState("SignedLease");
  const [fileName, setFileName] = useState("");
  const [contentType, setContentType] = useState("application/pdf");
  const [fileSize, setFileSize] = useState(0);
  const [fileDataUrl, setFileDataUrl] = useState("");
  const [busy, setBusy] = useState(false);
  const [err, setErr] = useState("");

  const load = useCallback(async () => {
    try {
      const res = await api.get<LeaseDoc[]>(`/api/v1/tenancies/${tenancyId}/leases`);
      setDocs(res || []);
    } catch {}
  }, [tenancyId]);

  useEffect(() => {
    void load();
  }, [load]);

  const handleFile = (e: React.ChangeEvent<HTMLInputElement>) => {
    const f = e.target.files?.[0];
    if (!f) return;
    setFileName(f.name);
    setContentType(f.type || "application/pdf");
    setFileSize(f.size);
    if (!title) setTitle(f.name.replace(/\.[^.]+$/, ""));
    const reader = new FileReader();
    reader.onload = () => {
      if (typeof reader.result === "string") setFileDataUrl(reader.result);
    };
    reader.readAsDataURL(f);
  };

  const handleUpload = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!fileDataUrl) {
      setErr("Choose a signed lease PDF or image to upload.");
      return;
    }
    setBusy(true);
    setErr("");
    try {
      await api.post(`/api/v1/tenancies/${tenancyId}/leases`, {
        title: title.trim() || fileName,
        documentCategory: category,
        fileName,
        contentType,
        fileSizeBytes: fileSize,
        fileDataUrl,
      });
      setTitle("");
      setFileName("");
      setFileDataUrl("");
      await load();
    } catch (ex: unknown) {
      setErr(ex instanceof Error ? ex.message : "Upload failed.");
    } finally {
      setBusy(false);
    }
  };

  const handleDownload = async (doc: LeaseDoc) => {
    try {
      const token = typeof window !== "undefined" ? localStorage.getItem("maji_token") : null;
      const baseUrl = process.env.NEXT_PUBLIC_API_URL || "";
      const resp = await fetch(`${baseUrl}/api/v1/tenancies/leases/${doc.id}/download`, {
        headers: token ? { Authorization: `Bearer ${token}` } : undefined,
      });
      if (!resp.ok) throw new Error("Download failed");
      const blob = await resp.blob();
      const url = URL.createObjectURL(blob);
      const a = document.createElement("a");
      a.href = url;
      a.download = doc.fileName;
      a.click();
      URL.revokeObjectURL(url);
    } catch {
      setErr("Could not download lease document.");
    }
  };

  const handleDelete = async (id: string) => {
    try {
      await api.delete(`/api/v1/tenancies/leases/${id}`);
      await load();
    } catch {
      setErr("Could not delete document.");
    }
  };

  return (
    <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)", padding: 20, display: "flex", flexDirection: "column", gap: 14 }}>
      <h2 style={{ fontSize: 16, fontWeight: 700, margin: 0, display: "flex", alignItems: "center", gap: 8 }}>
        <FileText size={18} color="#F2A93B" /> Tenancy Lease &amp; Signed Agreements
      </h2>

      {err && <div style={{ fontSize: 12, color: "var(--ml-danger)" }}>{err}</div>}

      {!readOnly && (
        <form onSubmit={handleUpload} style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(170px, 1fr))", gap: 8, alignItems: "center" }}>
          <input
            placeholder="Document title (e.g. Signed 12M Lease)"
            value={title}
            onChange={(e) => setTitle(e.target.value)}
            style={{ padding: "8px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 12 }}
          />
          <select
            value={category}
            onChange={(e) => setCategory(e.target.value)}
            style={{ padding: "8px 10px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 12 }}
          >
            <option value="SignedLease">Signed Lease</option>
            <option value="Addendum">Renewal Addendum</option>
            <option value="IdDocument">Tenant ID / KRA PIN</option>
            <option value="InventoryChecklist">Inventory Checklist</option>
          </select>
          <input type="file" accept=".pdf,.png,.jpg,.jpeg" onChange={handleFile} style={{ fontSize: 12 }} />
          <button
            type="submit"
            disabled={busy || !fileDataUrl}
            style={{ padding: "8px 12px", borderRadius: 8, border: "none", background: "#0B2545", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", justifyContent: "center", gap: 5 }}
          >
            <Upload size={13} /> Upload Lease
          </button>
        </form>
      )}

      {docs.length === 0 ? (
        <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>No lease documents uploaded to this tenancy yet.</div>
      ) : (
        <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
          {docs.map((d) => (
            <div key={d.id} style={{ display: "flex", justifyContent: "space-between", alignItems: "center", padding: "8px 12px", borderRadius: 8, border: "1px solid var(--ml-border)", fontSize: 12 }}>
              <div>
                <strong>{d.title}</strong> ({d.documentCategory}) · {d.fileName} · {(d.fileSizeBytes / 1024).toFixed(1)} KB
                <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>
                  Uploaded by {d.uploadedBy} on {new Date(d.createdAt).toLocaleDateString()}
                </div>
              </div>
              <div style={{ display: "flex", gap: 6 }}>
                <button type="button" onClick={() => handleDownload(d)} style={{ padding: "5px 9px", borderRadius: 6, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 11, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 4 }}>
                  <Download size={12} /> Download
                </button>
                {!readOnly && (
                  <button type="button" onClick={() => handleDelete(d.id)} style={{ padding: "5px 8px", borderRadius: 6, border: "1px solid var(--ml-danger-border)", background: "var(--ml-danger-bg)", color: "var(--ml-danger)", cursor: "pointer" }}>
                    <Trash2 size={12} />
                  </button>
                )}
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
