"use client";

import { useEffect, useState } from "react";
import * as XLSX from "xlsx";
import { Download, Upload, CheckCircle2, AlertTriangle, XCircle, RefreshCw, FileSpreadsheet } from "lucide-react";
import { api } from "@/lib/api/client";

export type BulkImportType = "Tenants" | "Units" | "OpeningArrears";

interface ColumnSpec {
  key: string;
  label: string;
  required: boolean;
  example: string;
}

interface TemplateMeta {
  importType: string;
  title: string;
  description: string;
  columns: ColumnSpec[];
  sampleCsvContent: string;
}

interface RowValidation {
  rowIndex: number;
  status: "Ready" | "Warning" | "Error";
  messages: string[];
  normalizedValues: Record<string, string | null>;
}

interface ValidationResult {
  importType: string;
  totalRows: number;
  readyCount: number;
  warningCount: number;
  errorCount: number;
  rows: RowValidation[];
}

interface CommitResult {
  importType: string;
  importedCount: number;
  skippedErrorCount: number;
  welcomeSmsSentCount: number;
  failedRows: RowValidation[];
}

export interface UniversalBulkImporterProps {
  propertyId: string;
  importType: BulkImportType;
  onCommitted?: () => void;
}

export default function UniversalBulkImporter({
  propertyId,
  importType,
  onCommitted,
}: UniversalBulkImporterProps) {
  const [template, setTemplate] = useState<TemplateMeta | null>(null);
  const [headers, setHeaders] = useState<string[]>([]);
  const [rawRows, setRawRows] = useState<Record<string, string | null>[]>([]);
  const [columnMapping, setColumnMapping] = useState<Record<string, string>>({});
  const [validation, setValidation] = useState<ValidationResult | null>(null);
  const [sendWelcomeSms, setSendWelcomeSms] = useState(true);
  const [busy, setBusy] = useState(false);
  const [errorMsg, setErrorMsg] = useState("");
  const [commitResult, setCommitResult] = useState<CommitResult | null>(null);

  useEffect(() => {
    api.get<TemplateMeta>(`/api/v1/imports/templates/${importType}`)
      .then((res) => setTemplate(res))
      .catch(() => {});
  }, [importType]);

  const autoMapColumns = (incomingHeaders: string[], cols: ColumnSpec[]) => {
    const map: Record<string, string> = {};
    for (const col of cols) {
      const targetNorm = col.key.toLowerCase();
      const match = incomingHeaders.find((h) => {
        const hn = h.trim().toLowerCase().replace(/[^a-z0-9]/g, "");
        return hn === targetNorm || hn.includes(targetNorm) || col.label.toLowerCase().replace(/[^a-z0-9]/g, "").includes(hn);
      });
      if (match) map[col.key] = match;
    }
    return map;
  };

  const handleDownloadTemplate = (format: "xlsx" | "csv") => {
    if (!template) return;
    if (format === "csv") {
      const blob = new Blob([template.sampleCsvContent], { type: "text/csv;charset=utf-8;" });
      const url = URL.createObjectURL(blob);
      const a = document.createElement("a");
      a.href = url;
      a.download = `MajiLedger_${template.importType}_Template.csv`;
      a.click();
      URL.revokeObjectURL(url);
      return;
    }
    const sampleObj: Record<string, string> = {};
    template.columns.forEach((c) => { sampleObj[c.key] = c.example; });
    const ws = XLSX.utils.json_to_sheet([sampleObj]);
    const wb = XLSX.utils.book_new();
    XLSX.utils.book_append_sheet(wb, ws, template.importType);
    XLSX.writeFile(wb, `MajiLedger_${template.importType}_Template.xlsx`);
  };

  const runServerValidate = async (
    rowsToCheck: Record<string, string | null>[],
    mappingToUse: Record<string, string>
  ) => {
    if (!propertyId || rowsToCheck.length === 0) return;
    setBusy(true);
    setErrorMsg("");
    try {
      const res = await api.post<ValidationResult>("/api/v1/imports/validate", {
        propertyId,
        importType,
        rows: rowsToCheck,
        columnMapping: mappingToUse,
      });
      setValidation(res);
    } catch (e: unknown) {
      setErrorMsg(e instanceof Error ? e.message : "Failed to validate spreadsheet rows.");
    } finally {
      setBusy(false);
    }
  };

  const handleFileUpload = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    setErrorMsg("");
    setCommitResult(null);

    try {
      const buf = await file.arrayBuffer();
      const wb = XLSX.read(buf, { type: "array" });
      const sheetName = wb.SheetNames[0];
      if (!sheetName) {
        setErrorMsg("No worksheet found in uploaded file.");
        return;
      }
      const ws = wb.Sheets[sheetName];
      const jsonRows = XLSX.utils.sheet_to_json<Record<string, unknown>>(ws, { defval: "" });
      if (jsonRows.length === 0) {
        setErrorMsg("The uploaded spreadsheet has no data rows.");
        return;
      }

      const detectedHeaders = Object.keys(jsonRows[0]);
      const normalizedRows = jsonRows.map((r) => {
        const clean: Record<string, string | null> = {};
        for (const h of detectedHeaders) {
          clean[h] = r[h] === null || r[h] === undefined ? "" : String(r[h]).trim();
        }
        return clean;
      });

      const autoMap = template ? autoMapColumns(detectedHeaders, template.columns) : {};
      setHeaders(detectedHeaders);
      setRawRows(normalizedRows);
      setColumnMapping(autoMap);
      await runServerValidate(normalizedRows, autoMap);
    } catch (err: unknown) {
      setErrorMsg(err instanceof Error ? err.message : "Could not read file. Upload a valid .xlsx or .csv file.");
    }
  };

  const handleCellEdit = (rowIdxZeroBased: number, canonicalKey: string, nextValue: string) => {
    const mappedHeader = columnMapping[canonicalKey] || canonicalKey;
    const nextRows = rawRows.map((r, idx) =>
      idx === rowIdxZeroBased ? { ...r, [mappedHeader]: nextValue } : r
    );
    setRawRows(nextRows);
    setColumnMapping((prev) => ({ ...prev, [canonicalKey]: mappedHeader }));
  };

  const handleDownloadErrors = () => {
    const failed = validation?.rows.filter((r) => r.status === "Error") || [];
    if (failed.length === 0) return;
    const exportRows = failed.map((r) => ({
      Row: r.rowIndex,
      ...r.normalizedValues,
      Errors: r.messages.join("; "),
    }));
    const ws = XLSX.utils.json_to_sheet(exportRows);
    const wb = XLSX.utils.book_new();
    XLSX.utils.book_append_sheet(wb, ws, "Errors");
    XLSX.writeFile(wb, `MajiLedger_${importType}_Errors.xlsx`);
  };

  const handleCommit = async () => {
    if (rawRows.length === 0) return;
    setBusy(true);
    setErrorMsg("");
    try {
      const res = await api.post<CommitResult>("/api/v1/imports/commit", {
        propertyId,
        importType,
        rows: rawRows,
        columnMapping,
        sendWelcomeSms: importType === "Tenants" ? sendWelcomeSms : false,
        siteOriginUrl: typeof window !== "undefined" ? window.location.origin : null,
      });
      setCommitResult(res);
      onCommitted?.();
    } catch (e: unknown) {
      setErrorMsg(e instanceof Error ? e.message : "Import commit failed.");
    } finally {
      setBusy(false);
    }
  };

  const cols = template?.columns || [];

  return (
    <div style={{ display: "flex", flexDirection: "column", gap: 16 }}>
      {/* Header & Template Downloads */}
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 12, padding: "14px 16px", borderRadius: 12, background: "var(--ml-surface-soft)", border: "1px solid var(--ml-border)" }}>
        <div>
          <div style={{ fontSize: 14, fontWeight: 700, color: "var(--ml-text-primary)", display: "flex", alignItems: "center", gap: 6 }}>
            <FileSpreadsheet size={16} color="var(--ml-amber-text)" />
            {template?.title || `Import ${importType}`}
          </div>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 2 }}>
            {template?.description || "Upload .xlsx or .csv to validate and import in bulk."}
          </div>
        </div>
        <div style={{ display: "flex", gap: 8, flexWrap: "wrap" }}>
          <button
            type="button"
            onClick={() => handleDownloadTemplate("xlsx")}
            style={{ padding: "8px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-card)", color: "var(--ml-text-primary)", fontSize: 12, fontWeight: 600, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 6 }}
          >
            <Download size={13} /> .xlsx Template
          </button>
          <button
            type="button"
            onClick={() => handleDownloadTemplate("csv")}
            style={{ padding: "8px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-card)", color: "var(--ml-text-primary)", fontSize: 12, fontWeight: 600, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 6 }}
          >
            <Download size={13} /> .csv Template
          </button>
          <label style={{ padding: "8px 14px", borderRadius: 8, border: "none", background: "#F2A93B", color: "#0B2545", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 6 }}>
            <Upload size={13} /> Upload File
            <input type="file" accept=".xlsx,.xls,.csv" onChange={handleFileUpload} style={{ display: "none" }} />
          </label>
        </div>
      </div>

      {errorMsg && (
        <div style={{ padding: "10px 14px", borderRadius: 10, background: "var(--ml-danger-bg)", border: "1px solid var(--ml-danger-border)", color: "var(--ml-danger)", fontSize: 13 }}>
          {errorMsg}
        </div>
      )}

      {/* Column Mapping */}
      {headers.length > 0 && cols.length > 0 && (
        <div style={{ padding: "14px 16px", borderRadius: 12, background: "var(--ml-surface-card)", border: "1px solid var(--ml-border)" }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 10, flexWrap: "wrap", gap: 8 }}>
            <span style={{ fontSize: 13, fontWeight: 700, color: "var(--ml-text-primary)" }}>
              Match your columns ({rawRows.length} rows detected)
            </span>
            <button
              type="button"
              disabled={busy}
              onClick={() => runServerValidate(rawRows, columnMapping)}
              style={{ padding: "6px 12px", borderRadius: 8, border: "1px solid var(--ml-input-border)", background: "var(--ml-surface-soft)", color: "var(--ml-text-primary)", fontSize: 12, fontWeight: 600, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}
            >
              <RefreshCw size={12} /> Re-validate
            </button>
          </div>
          <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(170px, 1fr))", gap: 10 }}>
            {cols.map((col) => (
              <div key={col.key}>
                <label style={{ display: "block", fontSize: 11, fontWeight: 600, color: "var(--ml-text-secondary)", marginBottom: 4 }}>
                  {col.label} {col.required ? "*" : ""}
                </label>
                <select
                  value={columnMapping[col.key] || ""}
                  onChange={(e) => {
                    const nextMap = { ...columnMapping, [col.key]: e.target.value };
                    setColumnMapping(nextMap);
                  }}
                  style={{ width: "100%", padding: "7px 9px", borderRadius: 8, border: "1px solid var(--ml-input-border)", fontSize: 12, background: "var(--ml-input-bg)", color: "var(--ml-text-primary)" }}
                >
                  <option value="">-- Auto / Unmapped --</option>
                  {headers.map((h) => (
                    <option key={h} value={h}>{h}</option>
                  ))}
                </select>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* Validation Preview & In-Place Fixes */}
      {validation && (
        <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
          <div style={{ display: "flex", gap: 10, flexWrap: "wrap", alignItems: "center", justifyContent: "space-between" }}>
            <div style={{ display: "flex", gap: 10, flexWrap: "wrap" }}>
              <span style={{ padding: "5px 12px", borderRadius: 999, fontSize: 12, fontWeight: 700, background: "rgba(31,122,77,0.12)", color: "#1F7A4D" }}>
                <CheckCircle2 size={13} style={{ verticalAlign: "middle", marginRight: 4 }} />
                {validation.readyCount} Ready
              </span>
              <span style={{ padding: "5px 12px", borderRadius: 999, fontSize: 12, fontWeight: 700, background: "#FDF0DA", color: "#9A5A0B" }}>
                <AlertTriangle size={13} style={{ verticalAlign: "middle", marginRight: 4 }} />
                {validation.warningCount} Warnings
              </span>
              <span style={{ padding: "5px 12px", borderRadius: 999, fontSize: 12, fontWeight: 700, background: "var(--ml-danger-bg)", color: "var(--ml-danger)" }}>
                <XCircle size={13} style={{ verticalAlign: "middle", marginRight: 4 }} />
                {validation.errorCount} Errors
              </span>
            </div>

            {validation.errorCount > 0 && (
              <button
                type="button"
                onClick={handleDownloadErrors}
                style={{ padding: "7px 12px", borderRadius: 8, border: "1px solid var(--ml-danger-border)", background: "var(--ml-danger-bg)", color: "var(--ml-danger)", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}
              >
                <Download size={13} /> Download Error File
              </button>
            )}
          </div>

          <div style={{ overflowX: "auto", border: "1px solid var(--ml-border)", borderRadius: 12, background: "var(--ml-surface-card)" }}>
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 12 }}>
              <thead>
                <tr style={{ background: "var(--ml-surface-soft)", borderBottom: "1px solid var(--ml-border)", textAlign: "left" }}>
                  <th style={{ padding: "9px 10px" }}>#</th>
                  <th style={{ padding: "9px 10px" }}>Status</th>
                  {cols.slice(0, 4).map((c) => (
                    <th key={c.key} style={{ padding: "9px 10px" }}>{c.label}</th>
                  ))}
                  <th style={{ padding: "9px 10px" }}>Notes (edit cells inline & click Re-validate)</th>
                </tr>
              </thead>
              <tbody>
                {validation.rows.slice(0, 50).map((row) => (
                  <tr key={row.rowIndex} style={{ borderBottom: "1px solid var(--ml-border)" }}>
                    <td style={{ padding: "8px 10px", fontWeight: 600 }}>{row.rowIndex}</td>
                    <td style={{ padding: "8px 10px", fontWeight: 700, color: row.status === "Error" ? "var(--ml-danger)" : row.status === "Warning" ? "#9A5A0B" : "#1F7A4D" }}>
                      {row.status}
                    </td>
                    {cols.slice(0, 4).map((c) => (
                      <td key={c.key} style={{ padding: "6px 8px" }}>
                        <input
                          type="text"
                          value={rawRows[row.rowIndex - 1]?.[columnMapping[c.key] || c.key] ?? row.normalizedValues[c.key] ?? ""}
                          onChange={(e) => handleCellEdit(row.rowIndex - 1, c.key, e.target.value)}
                          style={{ width: "100%", minWidth: 95, padding: "5px 7px", borderRadius: 6, border: "1px solid var(--ml-input-border)", fontSize: 12, background: "var(--ml-input-bg)", color: "var(--ml-text-primary)" }}
                        />
                      </td>
                    ))}
                    <td style={{ padding: "8px 10px", color: "var(--ml-text-secondary)" }}>
                      {row.messages.length > 0 ? row.messages.join(" ") : "Ready to import"}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 12 }}>
            {importType === "Tenants" ? (
              <label style={{ display: "inline-flex", alignItems: "center", gap: 8, fontSize: 13, fontWeight: 600, color: "var(--ml-text-primary)", cursor: "pointer" }}>
                <input
                  type="checkbox"
                  checked={sendWelcomeSms}
                  onChange={(e) => setSendWelcomeSms(e.target.checked)}
                  style={{ accentColor: "#F2A93B" }}
                />
                Send welcome SMS to imported tenants
              </label>
            ) : <span />}

            <button
              type="button"
              disabled={busy || (validation.readyCount + validation.warningCount) === 0}
              onClick={handleCommit}
              style={{ padding: "10px 18px", borderRadius: 10, border: "none", background: "#0B2545", color: "#FFFFFF", fontSize: 13, fontWeight: 700, cursor: busy ? "not-allowed" : "pointer" }}
            >
              {busy ? "Importing..." : `Import ${validation.readyCount + validation.warningCount} Valid Rows`}
            </button>
          </div>
        </div>
      )}

      {commitResult && (
        <div style={{ padding: "12px 16px", borderRadius: 12, background: "rgba(31,122,77,0.1)", border: "1px solid rgba(31,122,77,0.25)", color: "#1F7A4D", fontSize: 13 }}>
          <strong>Import complete:</strong> {commitResult.importedCount} {commitResult.importType} rows imported
          {commitResult.skippedErrorCount > 0 ? `, ${commitResult.skippedErrorCount} error rows skipped` : ""}
          {commitResult.welcomeSmsSentCount > 0 ? `, ${commitResult.welcomeSmsSentCount} welcome SMS sent` : ""}.
        </div>
      )}
    </div>
  );
}
