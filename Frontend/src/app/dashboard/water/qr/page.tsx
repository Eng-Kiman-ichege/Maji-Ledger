"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import type { WaterMeterDto, PropertyDto, MeterStickerDto } from "@/types/domain";
import {
  QrCode,
  RefreshCw,
  Printer,
  Copy,
  CheckCircle2,
  AlertTriangle,
  Search,
  ExternalLink,
  ShieldAlert,
  Building2,
  Download,
  X,
} from "lucide-react";

export default function WaterQrPage() {
  const [meters, setMeters] = useState<WaterMeterDto[]>([]);
  const [properties, setProperties] = useState<PropertyDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [search, setSearch] = useState("");
  const [propertyFilter, setPropertyFilter] = useState("");
  const [copiedToken, setCopiedToken] = useState<string | null>(null);

  // Sticker preview modal with real SVG/dataUri QR image
  const [stickerMeter, setStickerMeter] = useState<WaterMeterDto | null>(null);
  const [stickerData, setStickerData] = useState<MeterStickerDto | null>(null);
  const [stickerLoading, setStickerLoading] = useState(false);
  const [processingId, setProcessingId] = useState<string | null>(null);
  const [actionError, setActionError] = useState("");

  useEffect(() => {
    loadMeters();
    loadProperties();
  }, [propertyFilter]);

  const loadProperties = async () => {
    try {
      const res = await api.get<PropertyDto[]>("/api/v1/properties");
      setProperties(res);
    } catch {
      // Property filter remains optional if properties fail to load
    }
  };

  const loadMeters = async () => {
    setLoading(true);
    setLoadError(null);
    try {
      const params = new URLSearchParams();
      if (propertyFilter) params.append("propertyId", propertyFilter);
      const query = params.toString();
      const res = await api.get<WaterMeterDto[]>(`/api/v1/water/meters${query ? `?${query}` : ""}`);
      setMeters(res);
    } catch (err: any) {
      setLoadError(err?.message || "Failed to load water meters.");
    } finally {
      setLoading(false);
    }
  };

  const handleOpenSticker = async (meter: WaterMeterDto) => {
    setStickerMeter(meter);
    setStickerData(null);
    setStickerLoading(true);
    setActionError("");
    try {
      const origin = typeof window !== "undefined" ? window.location.origin : "";
      const sticker = await api.get<MeterStickerDto>(
        `/api/v1/water/meters/${meter.id}/qr/sticker?baseUrl=${encodeURIComponent(origin)}`
      );
      setStickerData(sticker);
    } catch (err: any) {
      setActionError(err?.message || "Failed to load QR sticker image");
    } finally {
      setStickerLoading(false);
    }
  };

  const handleGenerateQr = async (meter: WaterMeterDto) => {
    setProcessingId(meter.id);
    setActionError("");
    try {
      const origin = typeof window !== "undefined" ? window.location.origin : "";
      const sticker = await api.post<MeterStickerDto>(
        `/api/v1/water/meters/${meter.id}/qr/generate`,
        { baseUrl: origin }
      );
      await loadMeters();
      setStickerMeter({ ...meter, activeQrCodeToken: sticker.publicToken });
      setStickerData(sticker);
    } catch (err: any) {
      setActionError(err?.message || "Failed to generate QR code");
    } finally {
      setProcessingId(null);
    }
  };

  const handleRevokeQr = async (meterId: string) => {
    if (!confirm("Are you sure you want to revoke this meter's QR code? Existing physical stickers will stop working.")) {
      return;
    }
    setProcessingId(meterId);
    setActionError("");
    try {
      await api.post(`/api/v1/water/meters/${meterId}/qr/revoke`, {
        reason: "Revoked via Water QR Console",
      });
      if (stickerMeter?.id === meterId) {
        setStickerMeter(null);
        setStickerData(null);
      }
      await loadMeters();
    } catch (err: any) {
      setActionError(err?.message || "Failed to revoke QR code");
    } finally {
      setProcessingId(null);
    }
  };

  const handleCopyUrl = (publicToken: string) => {
    const url = `${window.location.origin}/pay/${publicToken}`;
    navigator.clipboard.writeText(url);
    setCopiedToken(publicToken);
    setTimeout(() => setCopiedToken(null), 2000);
  };

  const handleDownloadSvg = () => {
    if (!stickerData?.qrCodeSvg) return;
    const blob = new Blob([stickerData.qrCodeSvg], { type: "image/svg+xml;charset=utf-8" });
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = `maji-qr-${stickerData.meterNumber}.svg`;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    URL.revokeObjectURL(url);
  };

  const filtered = meters.filter((m) => {
    const q = search.toLowerCase();
    return (
      m.meterNumber.toLowerCase().includes(q) ||
      (m.propertyName && m.propertyName.toLowerCase().includes(q)) ||
      (m.unitNumber && m.unitNumber.toLowerCase().includes(q)) ||
      (m.activeQrCodeToken && m.activeQrCodeToken.toLowerCase().includes(q))
    );
  });

  const activeQrCount = meters.filter((m) => m.activeQrCodeToken).length;

  return (
    <div style={{ padding: "28px 32px", maxWidth: 1400, margin: "0 auto" }}>
      {/* Header */}
      <div
        style={{
          display: "flex",
          justifyContent: "space-between",
          alignItems: "flex-start",
          marginBottom: 24,
          flexWrap: "wrap",
          gap: 16,
        }}
      >
        <div>
          <div style={{ display: "flex", alignItems: "center", gap: 10, marginBottom: 4 }}>
            <span
              style={{
                fontSize: 12,
                fontWeight: 700,
                color: "var(--ml-accent-link)",
                background: "var(--ml-surface-soft)",
                padding: "3px 8px",
                borderRadius: 4,
                border: "1px solid var(--ml-input-border)",
                textTransform: "uppercase",
              }}
            >
              Water Ledger
            </span>
          </div>
          <h1 style={{ fontSize: 24, fontWeight: 800, color: "var(--ml-text-primary)", margin: 0 }}>
            Scan-to-Pay QR Management
          </h1>
          <p style={{ fontSize: 14, color: "var(--ml-text-secondary)", margin: "4px 0 0" }}>
            Generate scannable meter QR codes, preview/download stickers, and test customer Scan-to-Pay links
          </p>
        </div>
      </div>

      {/* Stats */}
      <div
        style={{
          display: "grid",
          gridTemplateColumns: "repeat(auto-fit, minmax(220px, 1fr))",
          gap: 16,
          marginBottom: 24,
        }}
      >
        <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, padding: 18, border: "1px solid var(--ml-border)" }}>
          <div style={{ display: "flex", alignItems: "center", gap: 10, color: "var(--ml-success)", fontSize: 12, fontWeight: 700, textTransform: "uppercase" }}>
            <QrCode size={16} /> Active QR Codes
          </div>
          <div style={{ fontSize: 24, fontWeight: 800, color: "var(--ml-text-primary)", marginTop: 6 }}>{activeQrCount}</div>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>Meters enabled for mobile scan</div>
        </div>

        <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, padding: 18, border: "1px solid var(--ml-border)" }}>
          <div style={{ display: "flex", alignItems: "center", gap: 10, color: "var(--ml-text-secondary)", fontSize: 12, fontWeight: 700, textTransform: "uppercase" }}>
            <ShieldAlert size={16} /> Meters Without QR
          </div>
          <div style={{ fontSize: 24, fontWeight: 800, color: "var(--ml-text-primary)", marginTop: 6 }}>{meters.length - activeQrCount}</div>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>Eligible for QR sticker generation</div>
        </div>

        <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, padding: 18, border: "1px solid var(--ml-border)" }}>
          <div style={{ display: "flex", alignItems: "center", gap: 10, color: "var(--ml-accent-link)", fontSize: 12, fontWeight: 700, textTransform: "uppercase" }}>
            <Building2 size={16} /> Total Tracked Meters
          </div>
          <div style={{ fontSize: 24, fontWeight: 800, color: "var(--ml-text-primary)", marginTop: 6 }}>{meters.length}</div>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>Across portfolio</div>
        </div>
      </div>

      {loadError && (
        <div
          style={{
            padding: "12px 16px",
            background: "var(--ml-danger-bg)",
            border: "1px solid var(--ml-danger-border)",
            borderRadius: 10,
            color: "var(--ml-danger-accent)",
            fontSize: 13,
            marginBottom: 16,
            display: "flex",
            justifyContent: "space-between",
            alignItems: "center",
          }}
        >
          <span>{loadError}</span>
          <button
            onClick={loadMeters}
            style={{ background: "var(--ml-danger-accent)", color: "#fff", border: "none", borderRadius: 6, padding: "5px 12px", fontSize: 12, fontWeight: 700, cursor: "pointer" }}
          >
            Retry
          </button>
        </div>
      )}

      {actionError && (
        <div
          style={{
            padding: "12px 16px",
            background: "var(--ml-danger-bg)",
            border: "1px solid var(--ml-danger-border)",
            borderRadius: 10,
            color: "var(--ml-danger-accent)",
            fontSize: 14,
            marginBottom: 20,
            display: "flex",
            alignItems: "center",
            gap: 8,
          }}
        >
          <AlertTriangle size={16} /> {actionError}
        </div>
      )}

      {/* Filters */}
      <div
        style={{
          background: "var(--ml-surface-card)",
          padding: 16,
          borderRadius: 12,
          border: "1px solid var(--ml-border)",
          marginBottom: 20,
          display: "flex",
          gap: 12,
          flexWrap: "wrap",
          alignItems: "center",
        }}
      >
        <div style={{ position: "relative", flex: 1, minWidth: 240 }}>
          <Search
            size={16}
            style={{ position: "absolute", left: 12, top: "50%", transform: "translateY(-50%)", color: "var(--ml-text-dim)" }}
          />
          <input
            type="text"
            placeholder="Search by meter #, property, house unit, or QR token..."
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            style={{
              width: "100%",
              padding: "9px 12px 9px 36px",
              borderRadius: 8,
              border: "1px solid var(--ml-input-border)",
              fontSize: 14,
              outline: "none",
            }}
          />
        </div>

        <select
          value={propertyFilter}
          onChange={(e) => setPropertyFilter(e.target.value)}
          style={{
            padding: "9px 12px",
            borderRadius: 8,
            border: "1px solid var(--ml-input-border)",
            fontSize: 14,
            outline: "none",
            background: "var(--ml-surface-card)",
            color: "var(--ml-text-secondary)",
          }}
        >
          <option value="">All Properties</option>
          {properties.map((p) => (
            <option key={p.id} value={p.id}>
              {p.propertyName || p.name}
            </option>
          ))}
        </select>

        <button
          onClick={loadMeters}
          style={{
            display: "inline-flex",
            alignItems: "center",
            gap: 6,
            padding: "9px 14px",
            background: "var(--ml-surface-tint)",
            border: "1px solid var(--ml-input-border)",
            borderRadius: 8,
            fontSize: 14,
            fontWeight: 500,
            cursor: "pointer",
            color: "var(--ml-text-secondary)",
          }}
        >
          <RefreshCw size={14} /> Refresh
        </button>
      </div>

      {/* Table */}
      <div
        style={{
          background: "var(--ml-surface-card)",
          borderRadius: 12,
          border: "1px solid var(--ml-border)",
          overflow: "hidden",
        }}
      >
        {loading ? (
          <div style={{ padding: 48, textAlign: "center", color: "var(--ml-text-secondary)" }}>Loading QR records...</div>
        ) : filtered.length === 0 ? (
          <div style={{ padding: 48, textAlign: "center" }}>
            <QrCode size={40} style={{ color: "#C9D6E5", margin: "0 auto 12px" }} />
            <div style={{ fontSize: 16, fontWeight: 600, color: "var(--ml-text-secondary)" }}>No meters found</div>
          </div>
        ) : (
          <div style={{ overflowX: "auto" }}>
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 14 }}>
              <thead>
                <tr style={{ background: "var(--ml-surface-tint)", borderBottom: "1px solid var(--ml-border)", textAlign: "left" }}>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>Meter #</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>Apartment & House #</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>QR Public Token</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)" }}>Scan-to-Pay URL</th>
                  <th style={{ padding: "12px 16px", fontWeight: 600, color: "var(--ml-text-secondary)", textAlign: "right" }}>
                    Actions
                  </th>
                </tr>
              </thead>
              <tbody>
                {filtered.map((m) => (
                  <tr key={m.id} style={{ borderBottom: "1px solid var(--ml-surface-soft)" }}>
                    <td style={{ padding: "14px 16px" }}>
                      <div style={{ fontWeight: 700, color: "var(--ml-text-primary)" }}>{m.meterNumber}</div>
                      <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>{m.type} · {m.integrationType}</div>
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      {m.propertyName ? (
                        <div>
                          <div style={{ fontWeight: 600, color: "var(--ml-text-primary)" }}>{m.propertyName}</div>
                          <div style={{ fontSize: 12, color: "var(--ml-accent-link)", fontWeight: 600 }}>
                            {m.buildingName ? `${m.buildingName} · ` : ""}House/Unit {m.unitNumber}
                          </div>
                        </div>
                      ) : (
                        <span style={{ color: "var(--ml-text-dim)", fontStyle: "italic" }}>Unassigned (assign in Meters)</span>
                      )}
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      {m.activeQrCodeToken ? (
                        <code
                          style={{
                            fontSize: 12,
                            fontWeight: 600,
                            color: "var(--ml-success)",
                            background: "var(--ml-success-bg)",
                            padding: "3px 8px",
                            borderRadius: 4,
                            border: "1px solid var(--ml-success-border)",
                          }}
                        >
                          {m.activeQrCodeToken}
                        </code>
                      ) : (
                        <span style={{ fontSize: 12, color: "var(--ml-text-dim)" }}>No active QR</span>
                      )}
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      {m.activeQrCodeToken ? (
                        <div style={{ display: "flex", alignItems: "center", gap: 6 }}>
                          <span style={{ fontSize: 12, color: "var(--ml-text-secondary)", fontFamily: "monospace" }}>
                            /pay/{m.activeQrCodeToken.slice(0, 12)}...
                          </span>
                          <button
                            onClick={() => handleCopyUrl(m.activeQrCodeToken!)}
                            style={{
                              border: "none",
                              background: "none",
                              cursor: "pointer",
                              color: copiedToken === m.activeQrCodeToken ? "var(--ml-success)" : "var(--ml-text-dim)",
                            }}
                            title="Copy full payment URL"
                          >
                            {copiedToken === m.activeQrCodeToken ? (
                              <CheckCircle2 size={15} />
                            ) : (
                              <Copy size={15} />
                            )}
                          </button>
                          <a
                            href={`/pay/${m.activeQrCodeToken}`}
                            target="_blank"
                            rel="noopener noreferrer"
                            style={{ color: "var(--ml-accent-link)" }}
                            title="Open scan-to-pay landing page"
                          >
                            <ExternalLink size={14} />
                          </a>
                        </div>
                      ) : (
                        <span style={{ fontSize: 12, color: "var(--ml-text-dim)" }}>—</span>
                      )}
                    </td>
                    <td style={{ padding: "14px 16px", textAlign: "right" }}>
                      <div style={{ display: "flex", justifyContent: "flex-end", gap: 8 }}>
                        {m.activeQrCodeToken ? (
                          <>
                            <button
                              onClick={() => handleOpenSticker(m)}
                              style={{
                                padding: "6px 10px",
                                background: "var(--ml-surface-soft)",
                                border: "1px solid var(--ml-input-border)",
                                borderRadius: 6,
                                fontSize: 12,
                                fontWeight: 600,
                                color: "var(--ml-accent-link)",
                                cursor: "pointer",
                                display: "inline-flex",
                                alignItems: "center",
                                gap: 4,
                              }}
                            >
                              <Printer size={13} /> View / Print QR
                            </button>
                            <button
                              onClick={() => handleRevokeQr(m.id)}
                              disabled={processingId === m.id}
                              style={{
                                padding: "6px 10px",
                                background: "var(--ml-danger-bg)",
                                border: "1px solid var(--ml-danger-border)",
                                borderRadius: 6,
                                fontSize: 12,
                                fontWeight: 600,
                                color: "var(--ml-danger-accent)",
                                cursor: "pointer",
                              }}
                            >
                              Revoke
                            </button>
                          </>
                        ) : (
                          <button
                            onClick={() => handleGenerateQr(m)}
                            disabled={processingId === m.id}
                            style={{
                              padding: "6px 12px",
                              background: "var(--ml-panel-cta-bg)",
                              border: "none",
                              borderRadius: 6,
                              fontSize: 12,
                              fontWeight: 600,
                              color: "#fff",
                              cursor: processingId === m.id ? "wait" : "pointer",
                              display: "inline-flex",
                              alignItems: "center",
                              gap: 4,
                            }}
                          >
                            <QrCode size={13} /> {processingId === m.id ? "Generating..." : "Generate QR"}
                          </button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {/* Modal: View / Print Real Scannable Sticker */}
      {stickerMeter && stickerMeter.activeQrCodeToken && (
        <div
          style={{
            position: "fixed",
            inset: 0,
            background: "rgba(15, 23, 42, 0.6)",
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
            zIndex: 1000,
            padding: 16,
          }}
        >
          <div
            className="responsive-modal"
            style={{
              background: "var(--ml-surface-card)",
              borderRadius: 16,
              maxWidth: 460,
              width: "100%",
              padding: 24,
              textAlign: "center",
            }}
          >
            <div style={{ display: "flex", justifyContent: "space-between", marginBottom: 16 }}>
              <h2 style={{ fontSize: 16, fontWeight: 700, margin: 0, color: "var(--ml-text-primary)" }}>
                Physical Meter QR Sticker
              </h2>
              <button
                onClick={() => {
                  setStickerMeter(null);
                  setStickerData(null);
                }}
                style={{ background: "none", border: "none", cursor: "pointer", color: "var(--ml-text-secondary)" }}
              >
                <X size={20} />
              </button>
            </div>

            {/* Printable Sticker Box */}
            <div
              id="printable-sticker"
              style={{
                border: "3px solid var(--ml-accent-link)",
                borderRadius: 12,
                padding: "20px 16px",
                background: "var(--ml-surface-soft)",
                margin: "0 auto 20px",
              }}
            >
              <div style={{ fontSize: 13, fontWeight: 800, textTransform: "uppercase", color: "var(--ml-accent-link)", letterSpacing: "0.05em" }}>
                MAJILEDGER · PREPAID WATER
              </div>
              <div style={{ fontSize: 18, fontWeight: 800, color: "var(--ml-text-primary)", marginTop: 4 }}>
                {stickerData?.propertyName || stickerMeter.propertyName || "Direct Water Meter"}
              </div>
              <div style={{ fontSize: 14, fontWeight: 700, color: "var(--ml-accent-link)", marginBottom: 12 }}>
                {stickerData?.unitNumber && stickerData.unitNumber !== stickerData.meterNumber
                  ? `${stickerData.buildingName ? `${stickerData.buildingName} · ` : ""}HOUSE / UNIT ${stickerData.unitNumber}`
                  : stickerMeter.unitNumber
                  ? `HOUSE / UNIT ${stickerMeter.unitNumber}`
                  : "SCAN-TO-PAY SMART METER"}
              </div>

              <div
                style={{
                  background: "var(--ml-surface-card)",
                  padding: 14,
                  borderRadius: 12,
                  display: "inline-block",
                  boxShadow: "0 2px 8px rgba(0,0,0,0.06)",
                  border: "1px solid var(--ml-input-border)",
                  margin: "6px 0",
                }}
              >
                {stickerLoading ? (
                  <div style={{ width: 180, height: 180, display: "flex", alignItems: "center", justifyContent: "center", color: "var(--ml-text-secondary)", fontSize: 13 }}>
                    Generating QR SVG...
                  </div>
                ) : stickerData?.qrCodeDataUri ? (
                  <img
                    src={stickerData.qrCodeDataUri}
                    alt={`QR code for meter ${stickerMeter.meterNumber}`}
                    width={180}
                    height={180}
                    style={{ display: "block" }}
                  />
                ) : (
                  <div style={{ width: 180, height: 180, display: "flex", alignItems: "center", justifyContent: "center", color: "var(--ml-danger-accent)", fontSize: 12 }}>
                    QR image unavailable
                  </div>
                )}
              </div>

              <div style={{ marginTop: 10 }}>
                <div style={{ fontSize: 12, fontWeight: 700, color: "var(--ml-text-secondary)" }}>
                  METER: <span style={{ fontFamily: "monospace", color: "var(--ml-text-primary)" }}>{stickerMeter.meterNumber}</span>
                </div>
                {stickerData?.paymentUrl && (
                  <div style={{ fontSize: 10, color: "var(--ml-text-secondary)", marginTop: 4, wordBreak: "break-all", fontFamily: "monospace" }}>
                    {stickerData.paymentUrl}
                  </div>
                )}
                <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", marginTop: 4 }}>
                  Scan with your phone camera to pay &amp; receive your water token
                </div>
              </div>
            </div>

            <div style={{ display: "flex", gap: 8, justifyContent: "center", flexWrap: "wrap" }}>
              <button
                onClick={() => window.print()}
                style={{
                  padding: "9px 14px",
                  background: "var(--ml-panel-cta-bg)",
                  border: "none",
                  borderRadius: 8,
                  fontWeight: 600,
                  fontSize: 13,
                  color: "#fff",
                  cursor: "pointer",
                  display: "inline-flex",
                  alignItems: "center",
                  gap: 6,
                }}
              >
                <Printer size={15} /> Print
              </button>
              {stickerData?.qrCodeSvg && (
                <button
                  onClick={handleDownloadSvg}
                  style={{
                    padding: "9px 14px",
                    background: "var(--ml-navy-cta-bg)",
                    border: "none",
                    borderRadius: 8,
                    fontWeight: 600,
                    fontSize: 13,
                    color: "#fff",
                    cursor: "pointer",
                    display: "inline-flex",
                    alignItems: "center",
                    gap: 6,
                  }}
                >
                  <Download size={15} /> Download SVG
                </button>
              )}
              <button
                onClick={() => handleCopyUrl(stickerMeter.activeQrCodeToken!)}
                style={{
                  padding: "9px 14px",
                  background: "var(--ml-surface-soft)",
                  border: "none",
                  borderRadius: 8,
                  fontWeight: 600,
                  fontSize: 13,
                  color: "var(--ml-text-secondary)",
                  cursor: "pointer",
                  display: "inline-flex",
                  alignItems: "center",
                  gap: 6,
                }}
              >
                <Copy size={15} /> {copiedToken === stickerMeter.activeQrCodeToken ? "Copied" : "Copy URL"}
              </button>
              <a
                href={`/pay/${stickerMeter.activeQrCodeToken}`}
                target="_blank"
                rel="noopener noreferrer"
                style={{
                  padding: "9px 14px",
                  background: "var(--ml-success-bg)",
                  border: "1px solid var(--ml-success-border)",
                  borderRadius: 8,
                  fontWeight: 600,
                  fontSize: 13,
                  color: "var(--ml-success)",
                  textDecoration: "none",
                  display: "inline-flex",
                  alignItems: "center",
                  gap: 6,
                }}
              >
                <ExternalLink size={15} /> Test Page
              </a>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
