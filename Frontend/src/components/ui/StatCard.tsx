"use client";

import React from "react";

interface StatCardProps {
  icon: React.ReactNode;
  label: string;
  value: string | number;
  sub?: string;
  change?: string;
  trend?: "up" | "down" | "neutral" | string;
  accent?: boolean;
  colorScheme?: "blue" | "emerald" | "amber" | "indigo" | "rose" | "teal";
}

const COLOR_SCHEMES = {
  blue: {
    iconBg: "var(--ml-surface-soft)",
    iconColor: "var(--ml-text-primary)",
    badgeBg: "var(--ml-surface-soft)",
    badgeColor: "var(--ml-accent-link)",
    borderGlow: "var(--ml-border)",
  },
  emerald: {
    iconBg: "var(--ml-success-bg)",
    iconColor: "var(--ml-success)",
    badgeBg: "var(--ml-success-bg)",
    badgeColor: "var(--ml-success)",
    borderGlow: "var(--ml-success-border)",
  },
  amber: {
    iconBg: "var(--ml-cream)",
    iconColor: "var(--ml-amber-text)",
    badgeBg: "var(--ml-cream)",
    badgeColor: "var(--ml-amber-text)",
    borderGlow: "var(--ml-cream-border)",
  },
  indigo: {
    iconBg: "var(--ml-cream)",
    iconColor: "var(--ml-text-primary)",
    badgeBg: "var(--ml-cream)",
    badgeColor: "var(--ml-amber-text)",
    borderGlow: "var(--ml-cream-border)",
  },
  rose: {
    iconBg: "var(--ml-danger-bg)",
    iconColor: "var(--ml-danger)",
    badgeBg: "var(--ml-danger-bg)",
    badgeColor: "var(--ml-danger)",
    borderGlow: "var(--ml-danger-border)",
  },
  teal: {
    iconBg: "var(--ml-success-bg)",
    iconColor: "var(--ml-success)",
    badgeBg: "var(--ml-success-bg)",
    badgeColor: "var(--ml-success)",
    borderGlow: "var(--ml-success-border)",
  },
};

export default function StatCard({
  icon,
  label,
  value,
  sub,
  change,
  trend,
  accent,
  colorScheme = "blue",
}: StatCardProps) {
  const scheme = COLOR_SCHEMES[colorScheme] ?? COLOR_SCHEMES.blue;
  const displayText = change || sub;
  const isUp = trend === "up";
  const isDown = trend === "down";

  return (
    <div
      className="glass-card-interactive"
      style={{
        background: "var(--ml-surface-card)",
        border: "1px solid var(--ml-border)",
        borderRadius: 16,
        boxShadow: "var(--shadow-card)",
        padding: "20px 22px",
        display: "flex",
        flexDirection: "column",
        justifyContent: "space-between",
        position: "relative",
        overflow: "hidden",
        borderTop: accent ? `3px solid #F2A93B` : undefined,
      }}
    >
      <div>
        <div
          style={{
            display: "flex",
            alignItems: "center",
            justifyContent: "space-between",
            marginBottom: 12,
          }}
        >
          <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
            <div
              style={{
                width: 38,
                height: 38,
                borderRadius: 10,
                background: scheme.iconBg,
                color: scheme.iconColor,
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
                fontSize: 18,
                flexShrink: 0,
                border: `1px solid ${scheme.borderGlow}`,
              }}
            >
              {icon}
            </div>
            <span
              style={{
                fontSize: 12,
                fontWeight: 600,
                color: "var(--color-text-muted)",
                letterSpacing: "0.03em",
                textTransform: "uppercase",
              }}
            >
              {label}
            </span>
          </div>

          {displayText && (
            <span
              style={{
                fontSize: 11,
                fontWeight: 600,
                padding: "3px 8px",
                borderRadius: 9999,
                background: isUp ? "var(--ml-success-bg)" : isDown ? "var(--ml-danger-bg)" : "var(--ml-surface-tint)",
                color: isUp ? "var(--ml-success)" : isDown ? "var(--ml-danger)" : "var(--ml-text-secondary)",
                border: `1px solid ${isUp ? "var(--ml-success-border)" : isDown ? "var(--ml-danger-border)" : "var(--ml-border)"}`,
                display: "flex",
                alignItems: "center",
                gap: 3,
              }}
            >
              {isUp ? "↑ " : isDown ? "↓ " : ""}
              {displayText}
            </span>
          )}
        </div>

        <div
          className="ml-serif"
          style={{
            fontSize: 26,
            fontWeight: 700,
            letterSpacing: "-0.5px",
            lineHeight: 1.15,
            color: "var(--ml-text-primary)",
          }}
        >
          {value}
        </div>
      </div>
    </div>
  );
}
