"use client";

import { useCallback, useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import {
  Camera,
  CheckCircle2,
  ClipboardCheck,
  FileSignature,
  Gauge,
  MapPin,
  Plus,
  Rocket,
  Upload,
} from "lucide-react";

interface GeotaggedPhoto {
  label: string;
  photoDataUrl: string;
  latitude?: number;
  longitude?: number;
  capturedAtUtc: string;
}

interface InstallUnitRow {
  apartmentId: string;
  unitNumber: string;
  isOccupied: boolean;
  assignedMeterNumber?: string;
}

interface FieldInstallJob {
  id: string;
  propertyId: string;
  propertyName: string;
  county?: string;
  town?: string;
  propertyLatitude?: number;
  propertyLongitude?: number;
  propertyVerificationLevel: number;
  assignedAgentName: string;
  status: string;
  pinConfirmed: boolean;
  confirmedLatitude?: number;
  confirmedLongitude?: number;
  unitCheckCompleted: boolean;
  verifiedUnitCount: number;
  digitalAgreementSigned: boolean;
  agreementCommissionModel: "Percentage" | "FixedFee";
  agreementCommissionRateValue: number;
  agreementSignerName?: string;
  agreementReference?: string;
  proofOfRightUploaded: boolean;
  proofDocumentTitle?: string;
  geotaggedPhotos: GeotaggedPhoto[];
  metersInstalledCount: number;
  units: InstallUnitRow[];
}

interface WorkbenchDto {
  jobs: FieldInstallJob[];
  properties: { id: string; name: string; setupStatus: string; verificationLevel: number }[];
  installers: { userId: string; fullName: string; email: string }[];
  availableStock: { id: string; serialNumber: string; meterNumber: string; status: string }[];
}

export default function FieldInstallWorkbenchPage() {
  const [data, setData] = useState<WorkbenchDto | null>(null);
  const [activeJobId, setActiveJobId] = useState("");
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [toast, setToast] = useState("");
  const [error, setError] = useState("");

  // Schedule new job
  const [newPropId, setNewPropId] = useState("");
  const [newAgentId, setNewAgentId] = useState("");

  // Step 1: GPS Pin
  const [lat, setLat] = useState("-1.2921");
  const [lng, setLng] = useState("36.8219");

  // Step 2: Geotagged site photo
  const [photoLabel, setPhotoLabel] = useState("Main Riser & Manifold");
  const [photoDataUrl, setPhotoDataUrl] = useState("");

  // Step 3: Unit check + missing units
  const [verifiedUnits, setVerifiedUnits] = useState("0");
  const [missingUnitsText, setMissingUnitsText] = useState("");

  // Step 4: Digital Meter Agreement
  const [commModel, setCommModel] = useState<"Percentage" | "FixedFee">("Percentage");
  const [commRate, setCommRate] = useState("10");
  const [signerName, setSignerName] = useState("");

  // Step 5: Proof of right
  const [proofTitle, setProofTitle] = useState("Landlord Meter Mandate");
  const [proofFileName, setProofFileName] = useState("");
  const [proofDataUrl, setProofDataUrl] = useState("");

  // Step 6: Per-unit / bulk meter scan
  const [unitSerials, setUnitSerials] = useState<Record<string, string>>({});
  const [bulkScanCsv, setBulkScanCsv] = useState("");

  const load = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const res = await api.get<WorkbenchDto>("/api/v1/field-ops/installs/workbench");
      setData(res);
      if (res.properties.length > 0 && !newPropId) setNewPropId(res.properties[0].id);
      if (res.installers.length > 0 && !newAgentId) setNewAgentId(res.installers[0].userId);
      if (res.jobs.length > 0) {
        const chosen = res.jobs.find((j) => j.id === activeJobId) || res.jobs[0];
        setActiveJobId(chosen.id);
        setVerifiedUnits(String(chosen.verifiedUnitCount || chosen.units.length || 1));
        if (chosen.confirmedLatitude) setLat(String(chosen.confirmedLatitude));
        if (chosen.confirmedLongitude) setLng(String(chosen.confirmedLongitude));
      }
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Could not load field installation workbench.");
    } finally {
      setLoading(false);
    }
  }, [activeJobId, newAgentId, newPropId]);

  useEffect(() => {
    void load();
  }, [load]);

  const activeJob = data?.jobs.find((j) => j.id === activeJobId) || data?.jobs[0] || null;

  const scheduleJob = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!newPropId) return;
    setBusy(true);
    setError("");
    try {
      const created = await api.post<FieldInstallJob>("/api/v1/field-ops/installs/schedule", {
        propertyId: newPropId,
        assignedAgentUserId: newAgentId || null,
        scheduledVisitUtc: new Date().toISOString(),
      });
      setActiveJobId(created.id);
      setToast(`Field site visit scheduled for ${created.propertyName}.`);
      await load();
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Failed to schedule visit.");
    } finally {
      setBusy(false);
    }
  };

  const captureGps = () => {
    if (!navigator.geolocation) return;
    navigator.geolocation.getCurrentPosition(
      (pos) => {
        setLat(pos.coords.latitude.toFixed(6));
        setLng(pos.coords.longitude.toFixed(6));
      },
      () => setError("GPS permission denied; enter pin coordinates manually.")
    );
  };

  const confirmPin = async () => {
    if (!activeJob) return;
    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/field-ops/installs/${activeJob.id}/pin`, {
        latitude: Number(lat),
        longitude: Number(lng),
      });
      setToast("Building GPS pin confirmed cleanly.");
      await load();
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Pin confirmation failed.");
    } finally {
      setBusy(false);
    }
  };

  const handlePhotoFile = (e: React.ChangeEvent<HTMLInputElement>) => {
    const f = e.target.files?.[0];
    if (!f) return;
    const reader = new FileReader();
    reader.onload = () => {
      if (typeof reader.result === "string") setPhotoDataUrl(reader.result);
    };
    reader.readAsDataURL(f);
  };

  const uploadPhoto = async () => {
    if (!activeJob || !photoDataUrl) return;
    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/field-ops/installs/${activeJob.id}/photos`, {
        photos: [
          {
            label: photoLabel,
            photoDataUrl,
            latitude: Number(lat) || null,
            longitude: Number(lng) || null,
          },
        ],
      });
      setPhotoDataUrl("");
      setToast(`Saved geotagged photo: ${photoLabel}`);
      await load();
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Photo save failed.");
    } finally {
      setBusy(false);
    }
  };

  const confirmUnits = async () => {
    if (!activeJob) return;
    setBusy(true);
    setError("");
    try {
      const missing = missingUnitsText
        .split(",")
        .map((s) => s.trim())
        .filter(Boolean);
      await api.post(`/api/v1/field-ops/installs/${activeJob.id}/unit-check`, {
        verifiedUnitCount: Number(verifiedUnits) || activeJob.units.length || 1,
        missingUnitLabels: missing.length > 0 ? missing : null,
      });
      setMissingUnitsText("");
      setToast("On-site unit check recorded.");
      await load();
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Unit check failed.");
    } finally {
      setBusy(false);
    }
  };

  const signAgreement = async () => {
    if (!activeJob || !signerName.trim()) {
      setError("Enter the landlord or manager signer name.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/field-ops/installs/${activeJob.id}/agreement`, {
        commissionModel: commModel,
        commissionRateValue: Number(commRate) || 10,
        signerName: signerName.trim(),
      });
      setToast("Digital meter agreement signed & synced to property water commission.");
      await load();
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Could not sign digital agreement.");
    } finally {
      setBusy(false);
    }
  };

  const handleProofFile = (e: React.ChangeEvent<HTMLInputElement>) => {
    const f = e.target.files?.[0];
    if (!f) return;
    setProofFileName(f.name);
    const reader = new FileReader();
    reader.onload = () => {
      if (typeof reader.result === "string") setProofDataUrl(reader.result);
    };
    reader.readAsDataURL(f);
  };

  const uploadProof = async () => {
    if (!activeJob || !proofDataUrl) {
      setError("Select a proof-of-right document first.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/field-ops/installs/${activeJob.id}/proof`, {
        documentTitle: proofTitle,
        fileName: proofFileName || "proof.pdf",
        fileDataUrl: proofDataUrl,
      });
      setProofDataUrl("");
      setToast("Proof-of-right document attached to installation job.");
      await load();
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Upload failed.");
    } finally {
      setBusy(false);
    }
  };

  const scanMeters = async () => {
    if (!activeJob) return;
    const scans: { apartmentId: string; serialNumber: string; meterNumber?: string }[] = [];

    for (const u of activeJob.units) {
      const serial = (unitSerials[u.apartmentId] || "").trim();
      if (serial) scans.push({ apartmentId: u.apartmentId, serialNumber: serial, meterNumber: serial });
    }

    // Parse bulk lines: UnitNumber,SerialNumber
    if (bulkScanCsv.trim()) {
      for (const line of bulkScanCsv.split(/\r?\n/)) {
        const parts = line.split(/[,\t;]+/).map((s) => s.trim()).filter(Boolean);
        if (parts.length < 2) continue;
        const unitMatch = activeJob.units.find((u) => u.unitNumber.toLowerCase() === parts[0].toLowerCase());
        if (unitMatch) {
          scans.push({ apartmentId: unitMatch.apartmentId, serialNumber: parts[1], meterNumber: parts[2] || parts[1] });
        }
      }
    }

    if (scans.length === 0) {
      setError("Enter at least one meter serial number against a unit (or paste bulk Unit,Serial lines).");
      return;
    }

    setBusy(true);
    setError("");
    try {
      await api.post(`/api/v1/field-ops/installs/${activeJob.id}/scan-meters`, { scans });
      setBulkScanCsv("");
      setUnitSerials({});
      setToast(`Scanned & installed ${scans.length} prepaid meter(s) onto units.`);
      await load();
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Meter scan failed.");
    } finally {
      setBusy(false);
    }
  };

  const completeInstall = async () => {
    if (!activeJob) return;
    setBusy(true);
    setError("");
    try {
      const res = await api.post<FieldInstallJob>(`/api/v1/field-ops/installs/${activeJob.id}/complete`, {
        completionNotes: "Site install completed cleanly from mobile workbench.",
      });
      setToast(`${res.propertyName} is now LIVE at Verification Level ${res.propertyVerificationLevel} (100-unit free limit removed)!`);
      await load();
    } catch (ex: unknown) {
      setError(ex instanceof Error ? ex.message : "Could not complete install job.");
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

  if (loading && !data) {
    return <div style={{ padding: 24, color: "var(--ml-text-secondary)" }}>Loading Field-Agent Mobile Install Flow...</div>;
  }

  return (
    <div style={{ padding: "20px 24px 60px", maxWidth: 1180, display: "flex", flexDirection: "column", gap: 18 }}>
      <div>
        <div style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-amber-text)" }}>
          SpaceKC Field Operations
        </div>
        <h1 className="ml-serif" style={{ margin: "4px 0 0", fontSize: 27, fontWeight: 700 }}>
          Field-Agent Mobile Meter Installation
        </h1>
      </div>

      {toast && <div style={{ padding: "10px 14px", borderRadius: 10, background: "rgba(31,122,77,0.12)", color: "#1F7A4D", fontSize: 13, fontWeight: 600 }}>{toast}</div>}
      {error && <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>{error}</div>}

      {/* Schedule & Active Jobs Strip */}
      <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 16, display: "flex", flexDirection: "column", gap: 12 }}>
        <form onSubmit={scheduleJob} style={{ display: "flex", gap: 8, flexWrap: "wrap", alignItems: "center" }}>
          <select value={newPropId} onChange={(e) => setNewPropId(e.target.value)} style={{ ...inputStyle, flex: 1, minWidth: 180 }}>
            {data?.properties.map((p) => (
              <option key={p.id} value={p.id}>{p.name} (L{p.verificationLevel})</option>
            ))}
          </select>
          <select value={newAgentId} onChange={(e) => setNewAgentId(e.target.value)} style={{ ...inputStyle, flex: 1, minWidth: 170 }}>
            {data?.installers.map((u) => (
              <option key={u.userId} value={u.userId}>{u.fullName}</option>
            ))}
          </select>
          <button type="submit" disabled={busy} style={{ padding: "9px 14px", borderRadius: 9, border: "none", background: "#0B2545", color: "#fff", fontSize: 13, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
            <Plus size={14} /> Schedule Site Visit
          </button>
        </form>

        <div style={{ display: "flex", gap: 8, flexWrap: "wrap" }}>
          {data?.jobs.map((j) => (
            <button
              key={j.id}
              type="button"
              onClick={() => setActiveJobId(j.id)}
              style={{
                padding: "8px 12px",
                borderRadius: 10,
                border: activeJob?.id === j.id ? "2px solid #F2A93B" : "1px solid var(--ml-border)",
                background: activeJob?.id === j.id ? "#FDF0DA" : "var(--ml-surface-tint)",
                color: "#0B2545",
                fontSize: 12,
                fontWeight: 700,
                cursor: "pointer",
              }}
            >
              {j.propertyName} · {j.status} ({j.metersInstalledCount} meters)
            </button>
          ))}
        </div>
      </div>

      {activeJob && (
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 330px), 1fr))", gap: 16 }}>
          {/* Step 1 & 2: Pin + Geotagged Site Photos */}
          <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 16, display: "flex", flexDirection: "column", gap: 10 }}>
            <div style={{ fontWeight: 800, fontSize: 15, display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <span><MapPin size={15} color="#F2A93B" style={{ verticalAlign: "middle" }} /> 1. GPS Pin &amp; Site Photos</span>
              {activeJob.pinConfirmed && <CheckCircle2 size={16} color="#1F7A4D" />}
            </div>
            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 8 }}>
              <input value={lat} onChange={(e) => setLat(e.target.value)} placeholder="Latitude" style={inputStyle} />
              <input value={lng} onChange={(e) => setLng(e.target.value)} placeholder="Longitude" style={inputStyle} />
            </div>
            <div style={{ display: "flex", gap: 8 }}>
              <button type="button" onClick={captureGps} style={{ flex: 1, padding: "8px", borderRadius: 8, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 12, fontWeight: 700, cursor: "pointer" }}>
                Use Current GPS
              </button>
              <button type="button" disabled={busy} onClick={confirmPin} style={{ flex: 1, padding: "8px", borderRadius: 8, border: "none", background: "#0B2545", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer" }}>
                Confirm Pin
              </button>
            </div>
            <hr style={{ borderColor: "var(--ml-border)", width: "100%" }} />
            <input value={photoLabel} onChange={(e) => setPhotoLabel(e.target.value)} placeholder="Photo label (Manifold / Riser / Building)" style={inputStyle} />
            <input type="file" accept="image/*" capture="environment" onChange={handlePhotoFile} style={{ ...inputStyle, padding: 6 }} />
            <button type="button" disabled={busy || !photoDataUrl} onClick={uploadPhoto} style={{ padding: "8px 12px", borderRadius: 8, border: "none", background: "#F2A93B", color: "#0B2545", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", justifyContent: "center", gap: 5 }}>
              <Camera size={13} /> Save Geotagged Photo ({activeJob.geotaggedPhotos.length})
            </button>
          </div>

          {/* Step 3, 4 & 5: Unit Check, Digital Agreement & Proof of Right */}
          <div style={{ background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 16, display: "flex", flexDirection: "column", gap: 10 }}>
            <div style={{ fontWeight: 800, fontSize: 15, display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <span><ClipboardCheck size={15} color="#F2A93B" style={{ verticalAlign: "middle" }} /> 2. Unit Check, Agreement &amp; Proof</span>
              {activeJob.digitalAgreementSigned && <CheckCircle2 size={16} color="#1F7A4D" />}
            </div>
            <div style={{ display: "grid", gridTemplateColumns: "90px 1fr", gap: 8 }}>
              <input type="number" min={1} value={verifiedUnits} onChange={(e) => setVerifiedUnits(e.target.value)} style={inputStyle} />
              <input placeholder="Missing units to add (comma-sep: A5, A6)" value={missingUnitsText} onChange={(e) => setMissingUnitsText(e.target.value)} style={inputStyle} />
            </div>
            <button type="button" disabled={busy} onClick={confirmUnits} style={{ padding: "8px", borderRadius: 8, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 12, fontWeight: 700, cursor: "pointer" }}>
              Save Unit Count ({activeJob.units.length} units mapped)
            </button>
            <div style={{ display: "grid", gridTemplateColumns: "1fr 90px", gap: 8 }}>
              <select value={commModel} onChange={(e) => setCommModel(e.target.value as "Percentage" | "FixedFee")} style={inputStyle}>
                <option value="Percentage">Water Split %</option>
                <option value="FixedFee">Fixed KES / Tx</option>
              </select>
              <input type="number" step="0.5" value={commRate} onChange={(e) => setCommRate(e.target.value)} style={inputStyle} />
            </div>
            <div style={{ display: "flex", gap: 8 }}>
              <input placeholder="Landlord/Agent signer name" value={signerName} onChange={(e) => setSignerName(e.target.value)} style={inputStyle} />
              <button type="button" disabled={busy} onClick={signAgreement} style={{ padding: "8px 12px", borderRadius: 8, border: "none", background: "#0B2545", color: "#fff", fontSize: 12, fontWeight: 700, cursor: "pointer", whiteSpace: "nowrap", display: "inline-flex", alignItems: "center", gap: 4 }}>
                <FileSignature size={13} /> Sign Agreement
              </button>
            </div>
            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 8 }}>
              <input value={proofTitle} onChange={(e) => setProofTitle(e.target.value)} placeholder="Proof doc title" style={inputStyle} />
              <input type="file" accept=".pdf,.png,.jpg,.jpeg" onChange={handleProofFile} style={{ ...inputStyle, padding: 6 }} />
            </div>
            <button type="button" disabled={busy || !proofDataUrl} onClick={uploadProof} style={{ padding: "8px", borderRadius: 8, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", justifyContent: "center", gap: 5 }}>
              <Upload size={13} /> {activeJob.proofOfRightUploaded ? `Proof Uploaded: ${activeJob.proofDocumentTitle}` : "Attach Proof of Right"}
            </button>
          </div>

          {/* Step 6 & 7: Per-Unit / Bulk Meter Scan & Complete Go-Live */}
          <div style={{ gridColumn: "1 / -1", background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)", borderRadius: 14, padding: 16, display: "flex", flexDirection: "column", gap: 12 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10 }}>
              <div style={{ fontWeight: 800, fontSize: 16, display: "flex", alignItems: "center", gap: 6 }}>
                <Gauge size={17} color="#F2A93B" /> 3. Scan Meters per Unit or Bulk Meter Record
              </div>
              {activeJob.status !== "CompletedLive" && (
                <button type="button" disabled={busy || !activeJob.pinConfirmed} onClick={completeInstall} style={{ padding: "10px 18px", borderRadius: 10, border: "none", background: "#1F7A4D", color: "#fff", fontSize: 13, fontWeight: 700, cursor: activeJob.pinConfirmed ? "pointer" : "not-allowed", display: "inline-flex", alignItems: "center", gap: 6 }}>
                  <Rocket size={15} /> Complete Install (Move to Level 2 &amp; Lift Limit)
                </button>
              )}
            </div>

            <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fill, minmax(220px, 1fr))", gap: 10 }}>
              {activeJob.units.map((u) => (
                <div key={u.apartmentId} style={{ padding: 10, borderRadius: 10, border: "1px solid var(--ml-border)", fontSize: 12 }}>
                  <div style={{ fontWeight: 700 }}>Unit {u.unitNumber}</div>
                  <div style={{ fontSize: 11, color: u.assignedMeterNumber ? "#1F7A4D" : "var(--ml-text-secondary)", marginBottom: 4 }}>
                    {u.assignedMeterNumber ? `Installed: ${u.assignedMeterNumber}` : "No meter linked"}
                  </div>
                  <input
                    placeholder="Scan or type meter serial"
                    value={unitSerials[u.apartmentId] || ""}
                    onChange={(e) => setUnitSerials({ ...unitSerials, [u.apartmentId]: e.target.value })}
                    style={inputStyle}
                  />
                </div>
              ))}
            </div>

            <div>
              <label style={{ fontSize: 12, fontWeight: 600 }}>Bulk Meter Record (paste `UnitNumber,SerialNumber` one per line)</label>
              <textarea
                rows={3}
                placeholder={"A1,0152110203170\nA2,0152110203171"}
                value={bulkScanCsv}
                onChange={(e) => setBulkScanCsv(e.target.value)}
                style={{ ...inputStyle, fontFamily: "monospace" }}
              />
            </div>

            <button type="button" disabled={busy} onClick={scanMeters} style={{ alignSelf: "flex-start", padding: "10px 18px", borderRadius: 9, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer" }}>
              Save &amp; Provision Scanned Meters
            </button>
          </div>
        </div>
      )}
    </div>
  );
}
