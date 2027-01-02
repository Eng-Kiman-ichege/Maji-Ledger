"use client";

import { useState, useEffect, type ReactNode } from "react";
import { usePathname } from "next/navigation";
import Link from "next/link";
import { Menu, X, ArrowLeftRight, Loader2 } from "lucide-react";
import { useAuth } from "@/contexts/AuthContext";
import DashboardSidebar from "@/components/layout/DashboardSidebar";
import ThemeSwitcher from "@/components/ui/ThemeSwitcher";

export default function DashboardShell({ children }: { children: ReactNode }) {
  const [mobileOpen, setMobileOpen] = useState(false);
  const [navLoadingLabel, setNavLoadingLabel] = useState<string | null>(null);
  const pathname = usePathname();
  const { user, activeSuite, setActiveSuite, logout, isOwner, isTenant } = useAuth();

  // Idle timeout auto-logout guard (defaults to 15 min, synced from /api/v1/security/overview when signed in)
  useEffect(() => {
    if (!user) return;
    let idleMs = 15 * 60 * 1000;
    let lastActivity = Date.now();
    const token = typeof window !== "undefined" ? localStorage.getItem("maji_token") : null;
    if (token) {
      fetch("/api/v1/security/overview", { headers: { Authorization: `Bearer ${token}` } })
        .then((r) => (r.ok ? r.json() : null))
        .then((d: { idleTimeoutMinutes?: number } | null) => {
          if (d?.idleTimeoutMinutes && d.idleTimeoutMinutes >= 5) {
            idleMs = d.idleTimeoutMinutes * 60 * 1000;
          }
        })
        .catch(() => {});
    }
    const bump = () => { lastActivity = Date.now(); };
    const events = ["mousedown", "keydown", "touchstart", "scroll"];
    events.forEach((ev) => window.addEventListener(ev, bump, { passive: true }));
    const checker = setInterval(() => {
      if (Date.now() - lastActivity > idleMs) {
        logout();
        if (typeof window !== "undefined") window.location.href = "/login?reason=idle";
      }
    }, 30000);
    return () => {
      events.forEach((ev) => window.removeEventListener(ev, bump));
      clearInterval(checker);
    };
  }, [user, logout]);

  const isWaterRoute =
    pathname.startsWith("/dashboard/water") ||
    pathname === "/dashboard/landlord/water" ||
    pathname === "/dashboard/tenant/water";

  const effectiveSuite = isWaterRoute ? "water" : activeSuite;
  const isProperty = effectiveSuite === "property";

  // Close drawer and clear nav loading state whenever user finishes navigating
  useEffect(() => {
    setMobileOpen(false);
    setNavLoadingLabel(null);
  }, [pathname]);

  useEffect(() => {
    const onNavStart = (e: Event) => {
      const custom = e as CustomEvent<{ href?: string; label?: string }>;
      setNavLoadingLabel(custom.detail?.label || "module");
    };
    window.addEventListener("maji:nav-start", onNavStart);
    return () => window.removeEventListener("maji:nav-start", onNavStart);
  }, []);

  useEffect(() => {
    if (!navLoadingLabel) return;
    const t = setTimeout(() => setNavLoadingLabel(null), 15000);
    return () => clearTimeout(t);
  }, [navLoadingLabel]);

  // Close on Escape key
  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape") setMobileOpen(false);
    };
    window.addEventListener("keydown", handleKeyDown);
    return () => window.removeEventListener("keydown", handleKeyDown);
  }, []);

  // Lock background scroll when drawer is open on mobile
  useEffect(() => {
    if (mobileOpen) {
      document.body.style.overflow = "hidden";
    } else {
      document.body.style.overflow = "";
    }
    return () => {
      document.body.style.overflow = "";
    };
  }, [mobileOpen]);

  const toggleSuite = () => {
    const nextSuite = isProperty ? "water" : "property";
    setActiveSuite(nextSuite);
  };

  const userInitials = user?.fullName
    ? user.fullName
        .split(" ")
        .map((n) => n[0])
        .join("")
        .slice(0, 2)
        .toUpperCase()
    : user?.email?.[0]?.toUpperCase() || "U";

  return (
    <div
      className="dashboard-shell-container"
      style={{
        display: "flex",
        minHeight: "100vh",
        background: "var(--ml-surface-tint)",
        position: "relative",
        transition: "background-color 0.2s ease",
      }}
    >
      {/* ── MOBILE BACKDROP OVERLAY ── */}
      {mobileOpen && (
        <div
          onClick={() => setMobileOpen(false)}
          className="dashboard-mobile-backdrop"
          style={{
            position: "fixed",
            inset: 0,
            background: "rgba(11, 37, 69, 0.65)",
            backdropFilter: "blur(4px)",
            WebkitBackdropFilter: "blur(4px)",
            zIndex: 999,
          }}
          aria-label="Close menu overlay"
        />
      )}

      {/* ── SIDEBAR DRAWER ── */}
      <DashboardSidebar mobileOpen={mobileOpen} onClose={() => setMobileOpen(false)} />

      {/* ── MAIN CONTENT AREA ── */}
      <div
        style={{
          flex: 1,
          minWidth: 0,
          display: "flex",
          flexDirection: "column",
        }}
      >
        {/* ── MOBILE STICKY TOP NAVBAR (Shown only on screens < 1024px) ── */}
        <header
          className="dashboard-mobile-header"
          style={{
            position: "sticky",
            top: 0,
            zIndex: 900,
            alignItems: "center",
            justifyContent: "space-between",
            padding: "10px 16px",
            background: "#0B2545",
            color: "#fff",
            borderBottom: "1px solid rgba(255,255,255,0.1)",
            boxShadow: "0 2px 12px rgba(7, 26, 51, 0.2)",
          }}
        >
          {/* Hamburger + Brand */}
          <div style={{ display: "flex", alignItems: "center", gap: 12 }}>
            <button
              onClick={() => setMobileOpen(true)}
              aria-label="Open navigation menu"
              style={{
                background: "rgba(255,255,255,0.15)",
                border: "1px solid rgba(255,255,255,0.2)",
                borderRadius: 8,
                padding: "8px",
                color: "#fff",
                cursor: "pointer",
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
              }}
            >
              <Menu size={20} />
            </button>

            <Link
              href={isOwner ? "/dashboard/landlord" : isTenant ? "/dashboard/tenant" : "/dashboard"}
              style={{ textDecoration: "none", display: "flex", alignItems: "center", gap: 8, color: "#fff" }}
            >
              <div
                style={{
                  width: 30,
                  height: 30,
                  borderRadius: "50%",
                  background: "#F2A93B",
                  color: "#0B2545",
                  display: "flex",
                  alignItems: "center",
                  justifyContent: "center",
                  fontSize: 15,
                  boxShadow: "0 2px 8px rgba(0,0,0,0.2)",
                }}
              >
                💧
              </div>
              <div style={{ display: "flex", flexDirection: "column" }}>
                <span className="ml-serif" style={{ fontSize: 15, fontWeight: 700, lineHeight: 1.1, letterSpacing: "-0.02em" }}>
                  MajiLedger
                </span>
                <span style={{ fontSize: 9, color: "#9FB3C8", fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.06em" }}>
                  Property &amp; Utility Suite
                </span>
              </div>
            </Link>
          </div>

          {/* Quick Theme + User initials */}
          <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
            <ThemeSwitcher variant="on-navy" compact />

            {!isTenant && (
              <Link
                href={isProperty ? "/dashboard/water" : "/dashboard/money"}
                onClick={() => toggleSuite()}
                style={{
                  display: "flex",
                  alignItems: "center",
                  gap: 5,
                  background: "rgba(255,255,255,0.15)",
                  border: "1px solid rgba(255,255,255,0.25)",
                  borderRadius: 8,
                  padding: "6px 10px",
                  color: "#fff",
                  fontSize: 11,
                  fontWeight: 700,
                  textDecoration: "none",
                }}
              >
                <ArrowLeftRight size={12} />
                <span>{isProperty ? "💧 Water" : "💰 Money"}</span>
              </Link>
            )}

            <div
              style={{
                width: 32,
                height: 32,
                borderRadius: "50%",
                background: "#F2A93B",
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
                fontSize: 12,
                fontWeight: 800,
                color: "#0B2545",
                border: "1.5px solid rgba(255,255,255,0.3)",
              }}
              title={user?.fullName || "User"}
            >
              {userInitials}
            </div>
          </div>
        </header>

        {/* ── DESKTOP STICKY TOP BAR (Shown on screens >= 1024px) ── */}
        <header
          className="dashboard-desktop-topbar"
          style={{
            position: "sticky",
            top: 0,
            zIndex: 800,
            alignItems: "center",
            justifyContent: "space-between",
            padding: "10px 32px",
            background: "var(--ml-surface-card)",
            borderBottom: "1px solid var(--ml-border)",
            transition: "background-color 0.2s ease, border-color 0.2s ease",
          }}
        >
          <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
            <span
              style={{
                display: "inline-flex",
                alignItems: "center",
                gap: 6,
                padding: "4px 10px",
                borderRadius: 999,
                background: "var(--ml-cream)",
                color: "var(--ml-amber-text)",
                fontSize: 11,
                fontWeight: 700,
                letterSpacing: "0.06em",
                textTransform: "uppercase",
              }}
            >
              {isProperty ? "MajiLedger · Property & Utilities" : "MajiLedger · Water"}
            </span>
            <span style={{ fontSize: 12, color: "var(--ml-text-dim)", fontWeight: 500 }}>
              {user?.role === "Manager" ? "Property Manager Workspace" : user?.role ? `${user.role} Workspace` : "Workspace"}
            </span>
          </div>

          <div style={{ display: "flex", alignItems: "center", gap: 12 }}>
            <ThemeSwitcher variant="on-surface" />

            <div
              style={{
                display: "inline-flex",
                alignItems: "center",
                gap: 8,
                padding: "4px 10px 4px 4px",
                borderRadius: 999,
                background: "var(--ml-surface-soft)",
                border: "1px solid var(--ml-border)",
              }}
              title={user?.email || user?.fullName || "User"}
            >
              <div
                style={{
                  width: 28,
                  height: 28,
                  borderRadius: "50%",
                  background: "#F2A93B",
                  color: "#0B2545",
                  display: "flex",
                  alignItems: "center",
                  justifyContent: "center",
                  fontSize: 11,
                  fontWeight: 800,
                }}
              >
                {userInitials}
              </div>
              <span style={{ fontSize: 12, fontWeight: 600, color: "var(--ml-text-primary)" }}>
                {user?.fullName || "Account"}
              </span>
            </div>
          </div>
        </header>

        {/* ── MAIN CONTENT ── */}
        <main
          className="dashboard-main-content"
          style={{
            flex: 1,
            minWidth: 0,
            overflowX: "hidden",
            background: "transparent",
            position: "relative",
          }}
        >
          {navLoadingLabel && (
            <>
              <style>{`
                @keyframes majiNavSlide { 0% { transform: translateX(-100%); } 100% { transform: translateX(300%); } }
                @keyframes majiShellSpin { to { transform: rotate(360deg); } }
              `}</style>
              <div
                style={{
                  position: "sticky",
                  top: 0,
                  left: 0,
                  right: 0,
                  height: 3,
                  background: "rgba(242, 169, 59, 0.2)",
                  overflow: "hidden",
                  zIndex: 850,
                }}
              >
                <div
                  style={{
                    width: "35%",
                    height: "100%",
                    background: "linear-gradient(90deg, #F2A93B, #9A5A0B)",
                    animation: "majiNavSlide 1.1s ease-in-out infinite",
                  }}
                />
              </div>
              <div
                style={{
                  position: "fixed",
                  top: 16,
                  right: 20,
                  zIndex: 950,
                  display: "inline-flex",
                  alignItems: "center",
                  gap: 8,
                  padding: "8px 14px",
                  borderRadius: 9999,
                  background: "#0B2545",
                  color: "#ffffff",
                  border: "1px solid rgba(242, 169, 59, 0.4)",
                  fontSize: 12,
                  fontWeight: 700,
                  boxShadow: "0 8px 24px rgba(11, 37, 69, 0.28)",
                }}
              >
                <Loader2 size={14} style={{ animation: "majiShellSpin 0.8s linear infinite" }} />
                <span>Opening {navLoadingLabel}…</span>
              </div>
            </>
          )}
          {children}
        </main>
      </div>
    </div>
  );
}
