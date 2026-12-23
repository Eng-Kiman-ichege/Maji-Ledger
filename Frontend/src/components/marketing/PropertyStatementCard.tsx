"use client";

import { useState } from "react";
import { BRAND_TOKENS } from "@/lib/marketing/siteConfig";

export default function PropertyStatementCard() {
  const [downloaded, setDownloaded] = useState(false);

  const handleSampleDownload = () => {
    const csv = [
      "Owner statement - January (Sample)",
      "Item,Amount (KES)",
      "Rent collected,342000",
      "Water collected,14400",
      "Expenses (repairs and caretaker),-38500",
      "Net to owner,317900",
    ].join("\n");

    const blob = new Blob([csv], { type: "text/csv;charset=utf-8;" });
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = "majiledger-sample-owner-statement-january.csv";
    document.body.appendChild(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(url);
    setDownloaded(true);
    setTimeout(() => setDownloaded(false), 3000);
  };

  const rows = [
    { label: "Rent collected", value: "KES 342,000", bold: false, highlight: false },
    { label: "Water collected", value: "KES 14,400", bold: false, highlight: false },
    { label: "Expenses (repairs, caretaker)", value: "– KES 38,500", bold: false, highlight: false },
    { label: "Net to owner", value: "KES 317,900", bold: true, highlight: true },
  ];

  return (
    <div
      style={{
        background: BRAND_TOKENS.surfaceCard,
        border: `1px solid ${BRAND_TOKENS.border}`,
        borderRadius: 18,
        padding: "24px 26px",
        boxShadow: "var(--shadow-card)",
      }}
    >
      <div
        style={{
          display: "flex",
          justifyContent: "space-between",
          alignItems: "center",
          marginBottom: 14,
        }}
      >
        <span style={{ fontSize: 15, fontWeight: 700, color: BRAND_TOKENS.ink }}>
          Owner statement &middot; January
        </span>
        <span style={{ fontSize: 12, color: BRAND_TOKENS.mutedLight }}>Sample</span>
      </div>

      <div style={{ display: "flex", flexDirection: "column" }}>
        {rows.map((r, i) => (
          <div
            key={r.label}
            style={{
              display: "flex",
              justifyContent: "space-between",
              alignItems: "center",
              padding: "11px 0",
              borderBottom: i === rows.length - 1 ? "none" : `1px solid ${BRAND_TOKENS.border}`,
              borderTop: r.bold ? `1.5px solid ${BRAND_TOKENS.border}` : undefined,
              fontSize: 14,
              fontWeight: r.bold ? 700 : 400,
              color: BRAND_TOKENS.mutedLight,
            }}
          >
            <span style={{ color: r.bold ? BRAND_TOKENS.ink : BRAND_TOKENS.mutedLight }}>{r.label}</span>
            <span style={{ color: r.highlight ? BRAND_TOKENS.amberText : BRAND_TOKENS.ink, fontWeight: r.bold ? 700 : 500 }}>
              {r.value}
            </span>
          </div>
        ))}
      </div>

      <div style={{ marginTop: 14 }}>
        <button
          type="button"
          onClick={handleSampleDownload}
          style={{
            background: BRAND_TOKENS.navyCta,
            color: "#FFFFFF",
            border: "none",
            borderRadius: 10,
            padding: "10px 18px",
            fontSize: 13,
            fontWeight: 700,
            cursor: "pointer",
            minHeight: 44,
          }}
        >
          {downloaded ? "Sample statement downloaded" : "Download PDF"}
        </button>
      </div>
    </div>
  );
}
