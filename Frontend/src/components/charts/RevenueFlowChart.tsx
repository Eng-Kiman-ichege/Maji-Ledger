"use client";

function formatKes(n: number) {
  return `KES ${n.toLocaleString("en-KE", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
}

interface RevenueFlowChartProps {
  grossCollections: number;
  smsDeliveredCount?: number;
  confirmedCount?: number;
}

export default function RevenueFlowChart({
  grossCollections,
  smsDeliveredCount = 0,
  confirmedCount = 0,
}: RevenueFlowChartProps) {
  // Financial economics:
  // Gross: 100% of confirmed collections
  // Platform fee: 5% of gross collections
  // SMS delivery expense: KES 0.80 per SMS sent
  // Payment Gateway / Escrow provider processing fee: ~1.2%
  // Owner Net Payout Pool: Remaining balance to property owners
  const gross = Math.max(grossCollections, 0);

  const platformFee = Math.round(gross * 0.05 * 100) / 100; // 5%
  const smsExpenses = Math.round(smsDeliveredCount * 0.8 * 100) / 100;
  const paymentGatewayFee = Math.round(gross * 0.012 * 100) / 100;
  const totalDeductions = Math.round((platformFee + smsExpenses + paymentGatewayFee) * 100) / 100;
  const ownerPayoutPool = Math.max(0, Math.round((gross - totalDeductions) * 100) / 100);
  const majiLedgerNetProfit = Math.max(0, Math.round((platformFee - smsExpenses * 0.5) * 100) / 100);

  const ownerPercent = gross > 0 ? ((ownerPayoutPool / gross) * 100).toFixed(1) : "93.8";
  const platformPercent = gross > 0 ? ((platformFee / gross) * 100).toFixed(1) : "5.0";
  const gatewayPercent = gross > 0 ? ((paymentGatewayFee / gross) * 100).toFixed(1) : "1.2";

  return (
    <div
      className="glass-card"
      style={{
        background: "var(--ml-surface-card)",
        border: "1px solid var(--ml-border)",
        borderRadius: 16,
        padding: "24px",
        position: "relative",
        boxShadow: "0 2px 12px -2px rgba(11, 37, 69, 0.06)",
      }}
    >
      {/* Header */}
      <div
        style={{
          display: "flex",
          justifyContent: "space-between",
          alignItems: "flex-start",
          marginBottom: 20,
          flexWrap: "wrap",
          gap: 12,
        }}
      >
        <div>
          <div style={{ display: "flex", alignItems: "center", gap: 8, marginBottom: 4 }}>
            <span
              style={{
                width: 10,
                height: 10,
                borderRadius: "50%",
                background: "var(--ml-success)",
              }}
            />
            <h3
              className="ml-serif"
              style={{
                fontSize: 18,
                fontWeight: 700,
                color: "var(--ml-text-primary)",
                margin: 0,
              }}
            >
              Revenue Settlement & Platform Deductions
            </h3>
          </div>
          <p style={{ fontSize: 13, color: "var(--ml-text-secondary)", margin: 0 }}>
            Automated waterfall: Gross collections minus platform deductions and owner disbursements
          </p>
        </div>

        <div
          style={{
            background: "var(--ml-success-bg)",
            border: "1px solid rgba(31,122,77,0.3)",
            padding: "6px 14px",
            borderRadius: 8,
            display: "flex",
            alignItems: "center",
            gap: 8,
          }}
        >
          <span style={{ fontSize: 12, fontWeight: 700, color: "var(--ml-success)" }}>Platform Margin:</span>
          <span
            className="ml-serif"
            style={{
              fontSize: 16,
              fontWeight: 700,
              color: "var(--ml-success)",
            }}
          >
            {formatKes(majiLedgerNetProfit)}
          </span>
        </div>
      </div>

      {/* Visual Stacked Progress Bar */}
      <div style={{ marginBottom: 20 }}>
        <div
          style={{
            height: 18,
            borderRadius: 9999,
            background: "var(--ml-surface-tint)",
            overflow: "hidden",
            display: "flex",
            boxShadow: "inset 0 1px 3px rgba(11,37,69,0.06)",
          }}
        >
          {/* Owner Payout */}
          <div
            style={{
              width: `${ownerPercent}%`,
              background: "linear-gradient(90deg, #071A33 0%, #0B2545 100%)",
              transition: "width 0.6s ease",
            }}
            title={`Owner Payouts: ${ownerPercent}%`}
          />
          {/* MajiLedger Platform Fee */}
          <div
            style={{
              width: `${platformPercent}%`,
              background: "linear-gradient(90deg, #1F7A4D 0%, #7FD1A8 100%)",
              transition: "width 0.6s ease",
            }}
            title={`MajiLedger Platform Fee: ${platformPercent}%`}
          />
          {/* Gateway & SMS */}
          <div
            style={{
              width: `${gatewayPercent}%`,
              background: "linear-gradient(90deg, #9A5A0B 0%, #F2A93B 100%)",
              transition: "width 0.6s ease",
            }}
            title={`Gateway & SMS Expenses: ${gatewayPercent}%`}
          />
        </div>

        <div
          style={{
            display: "flex",
            justifyContent: "space-between",
            marginTop: 8,
            fontSize: 12,
            color: "var(--ml-text-secondary)",
            flexWrap: "wrap",
            gap: 8,
          }}
        >
          <span style={{ display: "flex", alignItems: "center", gap: 5 }}>
            <span style={{ width: 8, height: 8, borderRadius: "50%", background: "var(--ml-navy-cta-bg)" }} />
            Property Owner Payouts ({ownerPercent}%)
          </span>
          <span style={{ display: "flex", alignItems: "center", gap: 5 }}>
            <span style={{ width: 8, height: 8, borderRadius: "50%", background: "var(--ml-success)" }} />
            MajiLedger Fee ({platformPercent}%)
          </span>
          <span style={{ display: "flex", alignItems: "center", gap: 5 }}>
            <span style={{ width: 8, height: 8, borderRadius: "50%", background: "#F2A93B" }} />
            Gateway & SMS Costs ({gatewayPercent}%)
          </span>
        </div>
      </div>

      {/* Breakdown 4-Card Grid */}
      <div
        style={{
          display: "grid",
          gridTemplateColumns: "repeat(auto-fit, minmax(200px, 1fr))",
          gap: 12,
        }}
      >
        {/* Gross */}
        <div
          style={{
            padding: "14px 16px",
            background: "var(--ml-surface-tint)",
            borderRadius: 10,
            border: "1px solid var(--ml-border)",
          }}
        >
          <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-text-secondary)", textTransform: "uppercase" }}>
            Total Collections
          </div>
          <div
            className="ml-serif"
            style={{
              fontSize: 19,
              fontWeight: 700,
              color: "var(--ml-text-primary)",
              marginTop: 4,
            }}
          >
            {formatKes(gross)}
          </div>
          <div style={{ fontSize: 11, color: "var(--ml-text-dim)", marginTop: 4 }}>
            From {confirmedCount.toLocaleString()} confirmed payments
          </div>
        </div>

        {/* Owner Net Payout */}
        <div
          style={{
            padding: "14px 16px",
            background: "var(--ml-surface-soft)",
            borderRadius: 10,
            border: "1px solid var(--ml-input-border)",
          }}
        >
          <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-accent-link)", textTransform: "uppercase" }}>
            Owner Payouts (Payable)
          </div>
          <div
            className="ml-serif"
            style={{
              fontSize: 19,
              fontWeight: 700,
              color: "var(--ml-text-primary)",
              marginTop: 4,
            }}
          >
            {formatKes(ownerPayoutPool)}
          </div>
          <div style={{ fontSize: 11, color: "var(--ml-text-secondary)", marginTop: 4 }}>
            Net disbursed to landlords
          </div>
        </div>

        {/* Deductions (SMS & Gateway) */}
        <div
          style={{
            padding: "14px 16px",
            background: "var(--ml-cream)",
            borderRadius: 10,
            border: "1px solid rgba(242,169,59,0.45)",
          }}
        >
          <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-amber-text)", textTransform: "uppercase" }}>
            Direct Deductions
          </div>
          <div
            className="ml-serif"
            style={{
              fontSize: 19,
              fontWeight: 700,
              color: "var(--ml-text-primary)",
              marginTop: 4,
            }}
          >
            {formatKes(smsExpenses + paymentGatewayFee)}
          </div>
          <div style={{ fontSize: 11, color: "var(--ml-amber-text)", marginTop: 4 }}>
            SMS ({smsDeliveredCount} sent) + Gateway
          </div>
        </div>

        {/* MajiLedger Platform Margin */}
        <div
          style={{
            padding: "14px 16px",
            background: "var(--ml-success-bg)",
            borderRadius: 10,
            border: "1px solid rgba(31,122,77,0.3)",
          }}
        >
          <div style={{ fontSize: 11, fontWeight: 700, color: "var(--ml-success)", textTransform: "uppercase" }}>
            MajiLedger Net Profit
          </div>
          <div
            className="ml-serif"
            style={{
              fontSize: 19,
              fontWeight: 700,
              color: "var(--ml-success)",
              marginTop: 4,
            }}
          >
            {formatKes(majiLedgerNetProfit)}
          </div>
          <div style={{ fontSize: 11, color: "var(--ml-success)", marginTop: 4 }}>
            Retained system revenue
          </div>
        </div>
      </div>
    </div>
  );
}
