"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import type { SystemSettingDto, SettingCategory } from "@/types/domain";
import { Sliders, Edit2, Save, X, Lock, CheckCircle2, AlertCircle } from "lucide-react";

export default function AdminSettingsPage() {
  const [settings, setSettings] = useState<SystemSettingDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [selectedCategory, setSelectedCategory] = useState<string>("All");
  const [editingKey, setEditingKey] = useState<string | null>(null);
  const [editValue, setEditValue] = useState("");
  const [saving, setSaving] = useState(false);
  const [msg, setMsg] = useState<{ text: string; type: "success" | "error" } | null>(null);

  useEffect(() => {
    fetchSettings();
  }, [selectedCategory]);

  const fetchSettings = async () => {
    try {
      setLoading(true);
      const url = selectedCategory === "All" ? "/api/v1/admin/settings" : `/api/v1/admin/settings?category=${selectedCategory}`;
      const res = await api.get<SystemSettingDto[]>(url);
      setSettings(res || []);
    } catch (err: unknown) {
      setMsg({ text: err instanceof Error ? err.message : "Failed to load settings.", type: "error" });
    } finally {
      setLoading(false);
    }
  };

  const startEdit = (s: SystemSettingDto) => {
    setEditingKey(s.key);
    setEditValue(s.value);
  };

  const cancelEdit = () => {
    setEditingKey(null);
    setEditValue("");
  };

  const handleSave = async (key: string) => {
    try {
      setSaving(true);
      setMsg(null);
      await api.put("/api/v1/admin/settings", {
        key,
        value: editValue,
      });
      setMsg({ text: `Setting '${key}' updated successfully.`, type: "success" });
      setEditingKey(null);
      fetchSettings();
    } catch (err: unknown) {
      setMsg({ text: err instanceof Error ? err.message : "Failed to update setting.", type: "error" });
    } finally {
      setSaving(false);
    }
  };

  const categories = ["All", "General", "PaymentGateway", "SmsGateway", "Billing", "Security"];

  return (
    <div style={{ padding: "28px 36px", maxWidth: 1200, margin: "0 auto", display: "flex", flexDirection: "column", gap: 24 }}>
      <div>
        <span style={{ fontSize: 11, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.08em", color: "var(--ml-text-primary)", background: "var(--ml-surface-soft)", padding: "3px 8px", borderRadius: 6 }}>
          Platform Configuration
        </span>
        <h1 style={{ margin: "6px 0 2px", fontSize: 24, fontWeight: 800, color: "var(--ml-text-primary)" }}>
          System Settings & Parameters
        </h1>
        <p style={{ margin: 0, fontSize: 13, color: "var(--ml-text-secondary)" }}>
          Manage global thresholds, automated billing grace periods, and payment gateway configuration.
        </p>
      </div>

      {msg && (
        <div
          style={{
            padding: "12px 16px",
            borderRadius: 8,
            fontSize: 13,
            display: "flex",
            alignItems: "center",
            gap: 10,
            background: msg.type === "success" ? "var(--ml-success-bg)" : "var(--ml-danger-bg)",
            color: msg.type === "success" ? "var(--ml-success)" : "var(--ml-danger)",
            border: msg.type === "success" ? "1px solid var(--ml-success-border)" : "1px solid var(--ml-danger-border)",
          }}
        >
          {msg.type === "success" ? <CheckCircle2 size={16} /> : <AlertCircle size={16} />}
          {msg.text}
        </div>
      )}

      {/* Filter Tabs */}
      <div style={{ display: "flex", gap: 8, flexWrap: "wrap" }}>
        {categories.map((c) => (
          <button
            key={c}
            onClick={() => setSelectedCategory(c)}
            style={{
              padding: "7px 14px",
              borderRadius: 8,
              border: selectedCategory === c ? "1px solid var(--ml-accent-link)" : "1px solid var(--ml-border)",
              background: selectedCategory === c ? "var(--ml-panel-cta-bg)" : "var(--ml-surface-card)",
              color: selectedCategory === c ? "#ffffff" : "var(--ml-text-secondary)",
              fontSize: 13,
              fontWeight: selectedCategory === c ? 600 : 500,
              cursor: "pointer",
            }}
          >
            {c}
          </button>
        ))}
      </div>

      {/* Settings Table */}
      <div style={{ background: "var(--ml-surface-card)", borderRadius: 12, border: "1px solid var(--ml-border)", overflow: "hidden" }}>
        {loading ? (
          <div style={{ padding: 40, textAlign: "center", color: "var(--ml-text-secondary)" }}>Loading system settings...</div>
        ) : settings.length === 0 ? (
          <div style={{ padding: 40, textAlign: "center", color: "var(--ml-text-dim)" }}>No configuration settings found.</div>
        ) : (
          <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 13 }}>
            <thead>
              <tr style={{ background: "var(--ml-surface-tint)", textAlign: "left", color: "var(--ml-text-secondary)", borderBottom: "1px solid var(--ml-border)" }}>
                <th style={{ padding: "12px 18px" }}>Setting Key</th>
                <th style={{ padding: "12px 18px" }}>Category</th>
                <th style={{ padding: "12px 18px" }}>Value</th>
                <th style={{ padding: "12px 18px" }}>Description</th>
                <th style={{ padding: "12px 18px", textAlign: "right" }}>Actions</th>
              </tr>
            </thead>
            <tbody>
              {settings.map((s) => (
                <tr key={s.id} style={{ borderBottom: "1px solid var(--ml-surface-soft)" }}>
                  <td style={{ padding: "14px 18px", fontWeight: 600, color: "var(--ml-text-primary)" }}>
                    <div style={{ display: "flex", alignItems: "center", gap: 6 }}>
                      {s.isEncrypted && <Lock size={13} color="var(--ml-amber-text)" />}
                      <code>{s.key}</code>
                    </div>
                  </td>
                  <td style={{ padding: "14px 18px", color: "var(--ml-text-secondary)" }}>
                    <span style={{ background: "var(--ml-surface-soft)", padding: "2px 8px", borderRadius: 4, fontSize: 11 }}>
                      {s.category}
                    </span>
                  </td>
                  <td style={{ padding: "14px 18px" }}>
                    {editingKey === s.key ? (
                      <input
                        type={s.isEncrypted ? "password" : "text"}
                        value={editValue}
                        onChange={(e) => setEditValue(e.target.value)}
                        style={{ padding: "6px 10px", borderRadius: 6, border: "1px solid var(--ml-accent-link)", fontSize: 13, width: "100%", maxWidth: 260 }}
                      />
                    ) : (
                      <span style={{ fontWeight: 600, color: "var(--ml-text-primary)", fontFamily: "monospace" }}>
                        {s.isEncrypted ? "••••••••••••" : s.value}
                      </span>
                    )}
                  </td>
                  <td style={{ padding: "14px 18px", color: "var(--ml-text-secondary)", maxWidth: 300 }}>
                    {s.description}
                  </td>
                  <td style={{ padding: "14px 18px", textAlign: "right" }}>
                    {editingKey === s.key ? (
                      <div style={{ display: "flex", justifyContent: "flex-end", gap: 6 }}>
                        <button
                          onClick={() => handleSave(s.key)}
                          disabled={saving}
                          style={{ background: "var(--ml-success)", color: "#ffffff", border: "none", borderRadius: 6, padding: "5px 10px", fontSize: 12, cursor: "pointer", display: "flex", alignItems: "center", gap: 4 }}
                        >
                          <Save size={13} /> Save
                        </button>
                        <button
                          onClick={cancelEdit}
                          style={{ background: "var(--ml-surface-soft)", color: "var(--ml-text-secondary)", border: "1px solid var(--ml-input-border)", borderRadius: 6, padding: "5px 10px", fontSize: 12, cursor: "pointer" }}
                        >
                          <X size={13} />
                        </button>
                      </div>
                    ) : (
                      <button
                        onClick={() => startEdit(s)}
                        style={{ background: "var(--ml-surface-tint)", border: "1px solid var(--ml-border)", borderRadius: 6, padding: "5px 10px", fontSize: 12, cursor: "pointer", color: "var(--ml-accent-link)", display: "inline-flex", alignItems: "center", gap: 4 }}
                      >
                        <Edit2 size={13} /> Edit
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
    </div>
  );
}
