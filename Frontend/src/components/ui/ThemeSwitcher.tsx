"use client";

import { useEffect, useState } from "react";
import { Moon, Sun } from "lucide-react";
import { useTheme } from "@/contexts/ThemeContext";

interface ThemeSwitcherProps {
  variant?: "on-navy" | "on-surface";
  compact?: boolean;
}

export default function ThemeSwitcher({
  variant = "on-surface",
  compact = false,
}: ThemeSwitcherProps) {
  const { theme, setTheme } = useTheme();
  const [mounted, setMounted] = useState(false);

  useEffect(() => {
    setMounted(true);
  }, []);

  // Avoid SSR hydration mismatches: server and new users always start in Light Mode.
  const activeMode = mounted ? theme : "light";
  const isDark = activeMode === "dark";

  const containerStyle =
    variant === "on-navy"
      ? {
          background: "rgba(7, 26, 51, 0.72)",
          border: "1px solid rgba(255, 255, 255, 0.16)",
        }
      : {
          background: "var(--ml-surface-soft)",
          border: "1px solid var(--ml-border)",
        };

  const getOptionStyle = (selected: boolean) => {
    if (selected) {
      return isDark
        ? {
            background: "#F2A93B",
            color: "#0B2545",
            boxShadow: "0 1px 4px rgba(0, 0, 0, 0.28)",
          }
        : variant === "on-navy"
          ? {
              background: "#FFFFFF",
              color: "#0B2545",
              boxShadow: "0 1px 4px rgba(11, 37, 69, 0.25)",
            }
          : {
              background: "#FFFFFF",
              color: "#0B2545",
              boxShadow: "0 1px 4px rgba(11, 37, 69, 0.12)",
            };
    }

    return {
      background: "transparent",
      color: variant === "on-navy" ? "#C9D6E5" : "var(--ml-text-secondary)",
      boxShadow: "none",
    };
  };

  return (
    <div
      role="group"
      aria-label="Theme mode"
      style={{
        display: "inline-flex",
        alignItems: "center",
        padding: 3,
        borderRadius: 999,
        gap: 2,
        ...containerStyle,
      }}
    >
      <button
        type="button"
        onClick={() => setTheme("light")}
        aria-pressed={!isDark}
        title="Light mode"
        style={{
          display: "inline-flex",
          alignItems: "center",
          gap: 5,
          padding: compact ? "5px 8px" : "5px 11px",
          borderRadius: 999,
          border: "none",
          fontSize: compact ? 11 : 12,
          fontWeight: 700,
          cursor: "pointer",
          minHeight: compact ? 28 : 30,
          whiteSpace: "nowrap",
          transition: "all 0.16s ease",
          ...getOptionStyle(!isDark),
        }}
      >
        <Sun size={compact ? 12 : 13} strokeWidth={2.3} />
        {!compact && <span>Light</span>}
      </button>

      <button
        type="button"
        onClick={() => setTheme("dark")}
        aria-pressed={isDark}
        title="Dark mode"
        style={{
          display: "inline-flex",
          alignItems: "center",
          gap: 5,
          padding: compact ? "5px 8px" : "5px 11px",
          borderRadius: 999,
          border: "none",
          fontSize: compact ? 11 : 12,
          fontWeight: 700,
          cursor: "pointer",
          minHeight: compact ? 28 : 30,
          whiteSpace: "nowrap",
          transition: "all 0.16s ease",
          ...getOptionStyle(isDark),
        }}
      >
        <Moon size={compact ? 12 : 13} strokeWidth={2.3} />
        {!compact && <span>Dark</span>}
      </button>
    </div>
  );
}
