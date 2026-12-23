"use client";

import type { PaymentAttemptStatus, PaymentChannel } from "@/types/domain";

const STATUS_CONFIG: Record<
  PaymentAttemptStatus,
  { label: string; color: string; bg: string; border: string; dot: string }
> = {
  Confirmed: {
    label: "Confirmed",
    color: "var(--ml-success)",
    bg: "var(--ml-success-bg)",
    border: "var(--ml-success-border)",
    dot: "var(--ml-success)",
  },
  Initiated: {
    label: "Initiated",
    color: "var(--ml-text-primary)",
    bg: "var(--ml-surface-soft)",
    border: "var(--ml-input-border)",
    dot: "var(--ml-accent-link)",
  },
  Failed: {
    label: "Failed",
    color: "var(--ml-danger)",
    bg: "var(--ml-danger-bg)",
    border: "var(--ml-danger-border)",
    dot: "var(--ml-danger-accent)",
  },
  Expired: {
    label: "Expired",
    color: "var(--ml-text-secondary)",
    bg: "var(--ml-surface-tint)",
    border: "var(--ml-border)",
    dot: "var(--ml-text-dim)",
  },
  Reversed: {
    label: "Reversed",
    color: "var(--ml-amber-text)",
    bg: "var(--ml-cream)",
    border: "var(--ml-cream-border)",
    dot: "#F2A93B",
  },
};

const CHANNEL_CONFIG: Record<PaymentChannel, { label: string; color: string; bg: string; border: string }> = {
  MpesaPaybill: {
    label: "M-Pesa Paybill",
    color: "var(--ml-success)",
    bg: "var(--ml-success-bg)",
    border: "var(--ml-success-border)",
  },
  ScanToPay: {
    label: "Scan-to-Pay",
    color: "var(--ml-amber-text)",
    bg: "var(--ml-cream)",
    border: "var(--ml-cream-border)",
  },
  AirtelMoneyPaybill: {
    label: "Airtel Money",
    color: "var(--ml-danger)",
    bg: "var(--ml-danger-bg)",
    border: "var(--ml-danger-border)",
  },
  Ussd: {
    label: "USSD",
    color: "var(--ml-text-primary)",
    bg: "var(--ml-surface-soft)",
    border: "var(--ml-input-border)",
  },
};

export function StatusBadge({ status }: { status: PaymentAttemptStatus }) {
  const cfg = STATUS_CONFIG[status] ?? STATUS_CONFIG.Expired;
  return (
    <span
      style={{
        display: "inline-flex",
        alignItems: "center",
        gap: 6,
        padding: "3px 10px",
        borderRadius: 9999,
        fontSize: 12,
        fontWeight: 600,
        color: cfg.color,
        background: cfg.bg,
        border: `1px solid ${cfg.border}`,
        letterSpacing: "0.01em",
        whiteSpace: "nowrap",
      }}
    >
      <span
        style={{
          width: 6,
          height: 6,
          borderRadius: "50%",
          backgroundColor: cfg.dot,
        }}
      />
      {cfg.label}
    </span>
  );
}

export function ChannelBadge({ channel }: { channel: PaymentChannel }) {
  const cfg = CHANNEL_CONFIG[channel] ?? {
    label: channel,
    color: "var(--ml-text-secondary)",
    bg: "var(--ml-surface-tint)",
    border: "var(--ml-border)",
  };

  return (
    <span
      style={{
        display: "inline-flex",
        alignItems: "center",
        padding: "3px 10px",
        borderRadius: 9999,
        fontSize: 12,
        fontWeight: 600,
        color: cfg.color,
        background: cfg.bg,
        border: `1px solid ${cfg.border}`,
        whiteSpace: "nowrap",
      }}
    >
      {cfg.label}
    </span>
  );
}
