"use client";

import { useCallback, useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import {
  AlertTriangle,
  BadgeCheck,
  CheckCircle2,
  Eye,
  FileLock2,
  ShieldAlert,
  ShieldCheck,
  Trash2,
  Upload,
} from "lucide-react";

interface VerificationState {
  propertyId: string;
  propertyName: string;
  verificationLevel: number;
  accountSuspendedForReview: boolean;
  suspensionReason?: string;
  idCheckPassed: boolean;
  idDocumentType?: string;
  idNumberMasked?: string;
  verifiedLegalName?: string;
  idProviderName?: string;
  idProviderReference?: string;
  proofOfRightSubmitted: boolean;
  proofOfRightApproved: boolean;
  payoutNameMatched: boolean;
  payoutAccountNameSnapshot?: string;
  payoutNameMatchScorePercent: number;
  vacancyPhotoWindowDays: number;
  latestVacancyPhotoAtUtc?: string;
  vacancyPhotoCount: number;
  vacancyPhotosFresh: boolean;
}

interface VaultDoc {
  id: string;
  documentType: string;
  title: string;
  fileName: string;
  isEncrypted: boolean;
  retentionDays: number;
  retainUntilUtc: string;
  purgedAtUtc?: string;
  accessCount: number;
  lastAccessedBy?: string;
}

interface FraudFlag {
  id: string;
  ruleCode: string;
  severity: string;
  status: "OpenUnderReview" | "Cleared" | "ConfirmedBlocked";
  description: string;
  accountPausedForReview: boolean;
  reviewedBy?: string;
  createdAt: string;
}

interface OverviewDto {
  activeProperty?: VerificationState;
  properties: { id: string; name: string; verificationLevel: number }[];
  vaultDocuments: VaultDoc[];
  fraudFlags: FraudFlag[];
  canModerateCompliance: boolean;
}

export default function VerificationAndFraudPage() {
  const [selectedPropertyId, setSelectedPropertyId] = useState("");
  const [data, setData] = useState<OverviewDto | null>(null);
  const [decryptedPreview, setDecryptedPreview] = useState<{ title: string; dataUrl: string } | null>(null);
  const [busy, setBusy] = useState(false);
  const [toast, setToast] = useState("");
  const [error, setError] = useState("");

  // ID Check form
  const [idType, setIdType] = useState("NationalId");
  const [idNumber, setIdNumber] = useState("");
  const [fullName, setFullName] = useState("");

  // Vault Document form
  const [docType, setDocType] = useState("TitleDeed");
  const [docTitle, setDocTitle] = useState("");
  const [docFileName, setDocFileName] = useState("");
  const [docContentType, setDocContentType] = useState("application/pdf");
  const [docDataUrl, setDocDataUrl] = useState("");

  const load = useCallback(async (propId?: string) => {
    setError("");
    try {
      const res = await api.get<OverviewDto>(
        `/api/v1/verification/overview${propId ? `?propertyId=${propId}` : ""}`
      );
      setData(res);
      if (res.activeProperty && !propId) setSelectedPropertyId(res.activeProperty.propertyId);
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Could not load verification dashboard.");
    }
  }, []);

  useEffect(() => {
    void load();
  }, [load]);

  const activeProp = data?.activeProperty;

  const handleRunIdCheck = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!activeProp) return;
    setBusy(true);
    setError("");
    try {
      const res = await api.post<VerificationState>("/api/v1/verification/id-check", {
        propertyId: activeProp.propertyId,
        idType,
        idNumber: idNumber.trim(),
        declaredFullName: fullName.trim(),
      });
      setToast(res.idCheckPassed ? `ID checked via ${res.idProviderName} (${res.idProviderReference}).` : "ID verification declined.");
      await load(activeProp.propertyId);
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "ID check failed.");
    } finally {
      setBusy(false);
    }
  };

  const handleDocFile = (e: React.ChangeEvent<HTMLInputElement>) => {
    const f = e.target.files?.[0];
    if (!f) return;
    setDocFileName(f.name);
    setDocContentType(f.type || "application/pdf");
    if (!docTitle) setDocTitle(f.name.replace(/\.[^.]+$/, ""));
    const reader = new FileReader();
    reader.onload = () => {
      if (typeof reader.result === "string") setDocDataUrl(reader.result);
    };
    reader.readAsDataURL(f);
  };

  const handleUploadEncrypted = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!activeProp || !docDataUrl) return;
    setBusy(true);
    setError("");
    try {
      await api.post("/api/v1/verification/documents/upload", {
        propertyId: activeProp.propertyId,
        documentType: docType,
        title: docTitle || docType,
        fileName: docFileName || "document.pdf",
        contentType: docContentType,
        plaintextDataUrl: docDataUrl,
      });
      setDocDataUrl("");
      setDocFileName("");
      setDocTitle("");
      setToast("Document encrypted (AES-256-GCM) and vaulted under Data Protection Act schedule.");
      await load(activeProp.propertyId);
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Upload failed.");
    } finally {
      setBusy(false);
    }
  };

  const handleDecrypt = async (docId: string) => {
    setBusy(true);
    setError("");
    try {
      const dec = await api.post<{ title: string; plaintextDataUrl: string }>(`/api/v1/verification/documents/${docId}/decrypt`, {});
      setDecryptedPreview({ title: dec.title, dataUrl: dec.plaintextDataUrl });
      await load(activeProp?.propertyId);
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Access restricted.");
    } finally {
      setBusy(false);
    }
  };

  const handleReviewProof = async (approve: boolean) => {
    if (!activeProp) return;
    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/verification/properties/${activeProp.propertyId}/review-proof`, { approve });
      setToast(approve ? "Proof of right approved — Verification Level updated!" : "Proof declined.");
      await load(activeProp.propertyId);
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Proof review failed.");
    } finally {
      setBusy(false);
    }
  };

  const handleEvaluateFraud = async () => {
    if (!activeProp) return;
    setBusy(true);
    try {
      const flags = await api.post<FraudFlag[]>(`/api/v1/verification/properties/${activeProp.propertyId}/evaluate-fraud`, {});
      setToast(flags.length === 0 ? "0 new fraud red flags detected." : `Raised ${flags.length} red-flag rule(s).`);
      await load(activeProp.propertyId);
    } finally {
      setBusy(false);
    }
  };

  const handleResolveFlag = async (flagId: string, decision: "Cleared" | "ConfirmedBlocked") => {
    setBusy(true);
    try {
      await api.post(`/api/v1/verification/fraud-flags/${flagId}/resolve`, { decision });
      setToast(`Flag marked ${decision}.`);
      await load(activeProp?.propertyId);
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Resolve failed.");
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
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-end", flexWrap: "wrap", gap: 12 }}>
        <div>
          <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)", display: "flex", alignItems: "center", gap: 6 }}>
            <ShieldCheck size={14} /> Trust Levels 1–3 &amp; Data Protection Act Vault
          </div>
          <h1 className="ml-serif" style={{ margin: "4px 0 0", fontSize: 28, fontWeight: 700 }}>
            Verification Levels, Encrypted Docs &amp; Fraud Review
          </h1>
        </div>

        <select
          value={selectedPropertyId}
          onChange={(e) => {
            setSelectedPropertyId(e.target.value);
            void load(e.target.value);
          }}
          style={{ ...inputStyle, width: "auto", minWidth: 220 }}
        >
          {data?.properties.map((p) => (
            <option key={p.id} value={p.id}>{p.name} (Level {p.verificationLevel})</option>
          ))}
        </select>
      </div>

      {toast && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{toast}</div>}
      {error && <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{error}</div>}

      {activeProp?.accountSuspendedForReview && (
        <div style={{ padding: "12px 16px", borderRadius: 12, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13, fontWeight: 700, display: "flex", alignItems: "center", gap: 8 }}>
          <ShieldAlert size={18} /> Account Paused for Fraud Review: {activeProp.suspensionReason}
        </div>
      )}

      {/* Level Progress Cards */}
      {activeProp && (
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(210px, 1fr))", gap: 14 }}>
          <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 16 }}>
            <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)" }}>CURRENT TRUST LEVEL</div>
            <div className="ml-serif" style={{ fontSize: 30, fontWeight: 700, color: "#1F7A4D", display: "flex", alignItems: "center", gap: 6 }}>
              <BadgeCheck size={24} /> Level {activeProp.verificationLevel} / 3
            </div>
          </div>
          <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 16 }}>
            <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)" }}>ID &amp; PAYOUT MATCH</div>
            <div style={{ fontSize: 14, fontWeight: 700, marginTop: 6 }}>
              {activeProp.idCheckPassed ? `Verified (${activeProp.idNumberMasked})` : "Pending ID Check"}
            </div>
            <div style={{ fontSize: 12, color: activeProp.payoutNameMatched ? "#1F7A4D" : "#9A5A0B", marginTop: 2 }}>
              Payout Match: {activeProp.payoutNameMatched ? `Matched (${activeProp.payoutNameMatchScorePercent}%)` : "Unmatched / Pending"}
            </div>
          </div>
          <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 16 }}>
            <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)" }}>PROOF OF RIGHT</div>
            <div style={{ fontSize: 14, fontWeight: 700, marginTop: 6 }}>
              {activeProp.proofOfRightApproved ? "Approved" : activeProp.proofOfRightSubmitted ? "Submitted (Review Needed)" : "Not Submitted"}
            </div>
            {data?.canModerateCompliance && activeProp.proofOfRightSubmitted && !activeProp.proofOfRightApproved && (
              <div style={{ display: "flex", gap: 6, marginTop: 6 }}>
                <button type="button" onClick={() => handleReviewProof(true)} style={{ padding: "4px 8px", borderRadius: 6, border: "none", background: "#1F7A4D", color: "#fff", fontSize: 11, fontWeight: 700, cursor: "pointer" }}>Approve</button>
                <button type="button" onClick={() => handleReviewProof(false)} style={{ padding: "4px 8px", borderRadius: 6, border: "none", background: "#b91c1c", color: "#fff", fontSize: 11, fontWeight: 700, cursor: "pointer" }}>Decline</button>
              </div>
            )}
          </div>
          <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 16 }}>
            <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)" }}>DATED VACANCY PHOTOS (L3)</div>
            <div style={{ fontSize: 14, fontWeight: 700, marginTop: 6, color: activeProp.vacancyPhotosFresh ? "#1F7A4D" : "#9A5A0B" }}>
              {activeProp.vacancyPhotoCount} Photo(s) · {activeProp.vacancyPhotosFresh ? `Fresh (<${activeProp.vacancyPhotoWindowDays}d)` : "Upload for Level 3"}
            </div>
          </div>
        </div>
      )}

      {/* ID Provider Check + Encrypted Vault Upload */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 320px), 1fr))", gap: 18 }}>
        <form onSubmit={handleRunIdCheck} style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 18, display: "flex", flexDirection: "column", gap: 10 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 18 }}>1. Provider National ID / Passport Check</h2>
          <select value={idType} onChange={(e) => setIdType(e.target.value)} style={inputStyle}>
            <option value="NationalId">Kenya National ID</option>
            <option value="Passport">Passport</option>
          </select>
          <input required placeholder="ID or Passport Number" value={idNumber} onChange={(e) => setIdNumber(e.target.value)} style={inputStyle} />
          <input required placeholder="Legal Full Name (must match Payout Account)" value={fullName} onChange={(e) => setFullName(e.target.value)} style={inputStyle} />
          <button type="submit" disabled={busy || !activeProp} style={{ padding: "9px 14px", borderRadius: 9, border: "none", background: "#0B2545", color: "#fff", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
            Run Provider ID Verification
          </button>
        </form>

        <form onSubmit={handleUploadEncrypted} style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 18, display: "flex", flexDirection: "column", gap: 10 }}>
          <h2 className="ml-serif" style={{ margin: 0, fontSize: 18, display: "flex", alignItems: "center", gap: 6 }}>
            <FileLock2 size={16} color="#F2A93B" /> 2. AES-256 Encrypted Vault &amp; Vacancy Photos
          </h2>
          <select value={docType} onChange={(e) => setDocType(e.target.value)} style={inputStyle}>
            <option value="TitleDeed">Title Deed (Proof of Right)</option>
            <option value="ManagementMandate">Management Mandate</option>
            <option value="NationalIdFront">ID Copy (Front)</option>
            <option value="CertificateOfIncorporation">Certificate of Incorporation</option>
            <option value="VacancyPhoto">Dated Vacancy Photo (Unlocks Level 3)</option>
          </select>
          <input placeholder="Document title" value={docTitle} onChange={(e) => setDocTitle(e.target.value)} style={inputStyle} />
          <input type="file" accept=".pdf,.png,.jpg,.jpeg" onChange={handleDocFile} style={{ ...inputStyle, padding: 6 }} />
          <button type="submit" disabled={busy || !docDataUrl || !activeProp} style={{ padding: "9px 14px", borderRadius: 9, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer", display: "inline-flex", alignItems: "center", justifyContent: "center", gap: 6 }}>
            <Upload size={13} /> Encrypt &amp; Upload to Vault
          </button>
        </form>
      </div>

      {/* Encrypted Vault + Red-Flag Fraud Queue */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))", gap: 18 }}>
        <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 18 }}>
          <h3 className="ml-serif" style={{ margin: "0 0 10px", fontSize: 18 }}>Encrypted Vault Documents (DPA Retention)</h3>
          {(data?.vaultDocuments || []).length === 0 ? (
            <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>No documents stored in the encrypted vault yet.</div>
          ) : (
            <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
              {data!.vaultDocuments.map((d) => (
                <div key={d.id} style={{ padding: 10, borderRadius: 9, border: "1px solid var(--ml-border)", fontSize: 12, display: "flex", justifyContent: "space-between", alignItems: "center", gap: 8 }}>
                  <div>
                    <strong>{d.title}</strong> ({d.documentType})
                    <div style={{ fontSize: 11, color: "var(--ml-text-secondary)" }}>
                      AES-256 Encrypted · Retain until {new Date(d.retainUntilUtc).toLocaleDateString()} · Reads: {d.accessCount}
                    </div>
                  </div>
                  <button type="button" onClick={() => handleDecrypt(d.id)} style={{ padding: "5px 10px", borderRadius: 7, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 11, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 4 }}>
                    <Eye size={12} /> Decrypt
                  </button>
                </div>
              ))}
            </div>
          )}
          {decryptedPreview && (
            <div style={{ marginTop: 12, padding: 10, borderRadius: 10, border: "1px solid #1F7A4D" }}>
              <div style={{ fontSize: 12, fontWeight: 700, marginBottom: 6 }}>Decrypted View: {decryptedPreview.title}</div>
              {decryptedPreview.dataUrl.startsWith("data:image/") ? (
                <img src={decryptedPreview.dataUrl} alt={decryptedPreview.title} style={{ maxWidth: "100%", maxHeight: 180, borderRadius: 8 }} />
              ) : (
                <a href={decryptedPreview.dataUrl} download={decryptedPreview.title} style={{ fontSize: 12, fontWeight: 700, color: "#0B2545" }}>Download Decrypted File</a>
              )}
            </div>
          )}
        </div>

        <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 18, display: "flex", flexDirection: "column", gap: 10 }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
            <h3 className="ml-serif" style={{ margin: 0, fontSize: 18, display: "flex", alignItems: "center", gap: 6 }}>
              <AlertTriangle size={16} color="#F2A93B" /> Red-Flag Fraud Review Queue
            </h3>
            <button type="button" disabled={busy || !activeProp} onClick={handleEvaluateFraud} style={{ padding: "6px 10px", borderRadius: 8, border: "none", background: "#0B2545", color: "#fff", fontSize: 11, fontWeight: 700, cursor: "pointer" }}>
              Scan Property
            </button>
          </div>

          {(data?.fraudFlags || []).length === 0 ? (
            <div style={{ fontSize: 12, color: "#1F7A4D", fontWeight: 600 }}><CheckCircle2 size={13} style={{ verticalAlign: "middle" }} /> Clean: No fraud red flags triggered.</div>
          ) : (
            data!.fraudFlags.map((f) => (
              <div key={f.id} style={{ padding: 10, borderRadius: 9, border: "1px solid var(--ml-border)", fontSize: 12 }}>
                <div style={{ display: "flex", justifyContent: "space-between", fontWeight: 700 }}>
                  <span>[{f.severity}] {f.ruleCode}</span>
                  <span>{f.status}</span>
                </div>
                <div style={{ color: "var(--ml-text-secondary)", marginTop: 3 }}>{f.description}</div>
                {data?.canModerateCompliance && f.status === "OpenUnderReview" && (
                  <div style={{ display: "flex", gap: 6, marginTop: 8 }}>
                    <button type="button" onClick={() => handleResolveFlag(f.id, "Cleared")} style={{ padding: "4px 9px", borderRadius: 6, border: "none", background: "#1F7A4D", color: "#fff", fontSize: 11, fontWeight: 700, cursor: "pointer" }}>Clear &amp; Restore Account</button>
                    <button type="button" onClick={() => handleResolveFlag(f.id, "ConfirmedBlocked")} style={{ padding: "4px 9px", borderRadius: 6, border: "none", background: "#b91c1c", color: "#fff", fontSize: 11, fontWeight: 700, cursor: "pointer" }}><Trash2 size={11} /> Confirm Block</button>
                  </div>
                )}
              </div>
            ))
          )}
        </div>
      </div>
    </div>
  );
}
