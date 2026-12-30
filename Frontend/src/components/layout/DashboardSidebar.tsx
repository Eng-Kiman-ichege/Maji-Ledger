"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import {
  LayoutDashboard,
  Building2,
  Gauge,
  Receipt,
  QrCode,
  Users,
  LogOut,
  ExternalLink,
  ShieldCheck,
  Home,
  FileText,
  TrendingDown,
  CreditCard,
  BarChart3,
  Droplets,
  Activity,
  RefreshCw,
  Wrench,
  Bell,
  User,
  Sliders,
  AlertTriangle,
  Zap,
  ChevronRight,
  Loader2,
  X,
  Wallet,
} from "lucide-react";
import { useAuth } from "@/contexts/AuthContext";
import type { PlatformSuite } from "@/contexts/AuthContext";

export interface DashboardSidebarProps {
  mobileOpen?: boolean;
  onClose?: () => void;
}

export default function DashboardSidebar({ mobileOpen = false, onClose }: DashboardSidebarProps = {}) {
  const pathname = usePathname();
  const router = useRouter();
  const { user, isAdmin, isOwner, isTenant, isSalesTeam, activeSuite, setActiveSuite, logout } = useAuth();
  const [pendingHref, setPendingHref] = useState<string | null>(null);

  useEffect(() => {
    setPendingHref(null);
  }, [pathname]);

  useEffect(() => {
    if (!pendingHref) return;
    const t = setTimeout(() => setPendingHref(null), 15000);
    return () => clearTimeout(t);
  }, [pendingHref]);

  const startNavigation = (href: string, label: string) => {
    onClose?.();
    if (pathname !== href) {
      setPendingHref(href);
      if (typeof window !== "undefined") {
        window.dispatchEvent(new CustomEvent("maji:nav-start", { detail: { href, label } }));
      }
    }
  };

  const handleLogout = () => {
    logout();
    router.push("/login");
  };

  const isWaterRoute =
    pathname.startsWith("/dashboard/water") ||
    pathname === "/dashboard/landlord/water" ||
    pathname === "/dashboard/tenant/water";

  const effectiveSuite: PlatformSuite = isWaterRoute ? "water" : activeSuite;
  const isProperty = effectiveSuite === "property";

  const handleSwitchSuite = (targetSuite: PlatformSuite) => {
    setActiveSuite(targetSuite);
    const targetPath =
      targetSuite === "property"
        ? isOwner ? "/dashboard/landlord" : isTenant ? "/dashboard/tenant" : "/dashboard"
        : isOwner ? "/dashboard/landlord/water" : isTenant ? "/dashboard/tenant/water" : "/dashboard/water";
    startNavigation(targetPath, targetSuite === "property" ? "PropertyLedger" : "MajiLedger");
    router.push(targetPath);
  };

  const isActive = (href: string) =>
    href === "/dashboard" ? pathname === "/dashboard" : pathname.startsWith(href);

  const userInitials = user?.fullName
    ? user.fullName.split(" ").map((n) => n[0]).join("").slice(0, 2).toUpperCase()
    : user?.email?.[0]?.toUpperCase() || "U";

  // ── Colors ──
  const brandPrimary = "#F2A93B";
  const brandBg = "linear-gradient(180deg, var(--ml-deep-navy) 0%, var(--ml-navy) 55%, var(--ml-panel-navy) 100%)";

  // ── Nav groups ──
  const propertyGeneralItems = [
    { href: "/dashboard", label: "Property Dashboard", icon: LayoutDashboard },
    { href: "/dashboard/setup", label: "Setup Checklist", icon: Sliders },
    { href: "/dashboard/permissions", label: "Permissions & Approvals", icon: ShieldCheck },
    { href: "/dashboard/verification", label: "Verification & Fraud", icon: ShieldCheck },
    { href: "/dashboard/security", label: "Security & 2FA", icon: ShieldCheck },
    { href: "/dashboard/properties", label: "Properties Portfolio", icon: Building2 },
    { href: "/dashboard/mooveinn", label: "Mooveinn Vacancies", icon: Home },
    { href: "/dashboard/landlord", label: "Landlord Portal", icon: Home },
    ...(isAdmin ? [{ href: "/dashboard/users", label: "User Management", icon: Users }] : []),
  ];
  const rentLedgerItems = [
    { href: "/dashboard/rent", label: "Rent Dashboard", icon: Home },
    { href: "/dashboard/payments/setup", label: "Payment & Commissions", icon: Wallet },
    { href: "/dashboard/finance/payouts", label: "Payouts & Remittances", icon: FileText },
    { href: "/dashboard/rent/charges", label: "Invoicing & Charges", icon: FileText },
    { href: "/dashboard/rent/payments", label: "Record Payment", icon: CreditCard },
    { href: "/dashboard/rent/arrears", label: "Arrears Aging", icon: TrendingDown },
    { href: "/dashboard/tenancies/move-out", label: "Notice & Move-Out", icon: FileText },
    { href: "/dashboard/rent/statements", label: "Rent Statements", icon: BarChart3 },
    { href: "/dashboard/sms-wallet", label: "SMS Wallet", icon: Bell },
  ];
  const adminControlItems = [
    ...(isSalesTeam ? [{ href: "/dashboard/sales", label: "Sales CRM & Pilot 400", icon: Activity }] : []),
    ...(isSalesTeam ? [{ href: "/dashboard/field-install", label: "Field Agent Install", icon: Gauge }] : []),
    { href: "/dashboard/admin", label: "Admin Control Centre", icon: ShieldCheck },
    { href: "/dashboard/admin/settings", label: "System Parameters", icon: Sliders },
    { href: "/dashboard/admin/audit", label: "Audit Trail", icon: Activity },
  ];
  const reconciliationItems = [
    { href: "/dashboard/finance/reconciliation", label: "Financial Reconciliation", icon: RefreshCw },
    { href: "/dashboard/finance/payouts", label: "Payouts, Contracts & Exports", icon: Wallet },
    { href: "/dashboard/finance/discrepancies", label: "Discrepancy Queue", icon: AlertTriangle },
    { href: "/dashboard/finance/reports", label: "Consolidated NOI Reports", icon: FileText },
  ];
  const analyticsItems = [
    { href: "/dashboard/analytics", label: "Portfolio Analytics", icon: BarChart3 },
  ];
  const landlordPropertyItems = [
    { href: "/dashboard/landlord", label: "Executive Overview", icon: LayoutDashboard },
    { href: "/dashboard/setup", label: "Setup Checklist", icon: Sliders },
    { href: "/dashboard/payments/setup", label: "Payment & Commissions", icon: Wallet },
    { href: "/dashboard/finance/payouts", label: "Payouts & Remittances", icon: FileText },
    { href: "/dashboard/permissions", label: "Permissions & Approvals", icon: ShieldCheck },
    { href: "/dashboard/verification", label: "Verification & Fraud", icon: ShieldCheck },
    { href: "/dashboard/security", label: "Security & 2FA", icon: ShieldCheck },
    { href: "/dashboard/sms-wallet", label: "SMS Wallet", icon: Bell },
    { href: "/dashboard/landlord/properties", label: "My Properties", icon: Building2 },
    { href: "/dashboard/landlord/apartments", label: "Apartments & Units", icon: Home },
    { href: "/dashboard/mooveinn", label: "Mooveinn Vacancies", icon: Home },
    { href: "/dashboard/landlord/tenants", label: "Tenants & Leases", icon: Users },
    { href: "/dashboard/tenancies/move-out", label: "Notice & Move-Out", icon: FileText },
    { href: "/dashboard/landlord/rent", label: "Rent Collections", icon: CreditCard },
    { href: "/dashboard/landlord/maintenance", label: "Maintenance", icon: Wrench },
    { href: "/dashboard/landlord/reports", label: "Financial Reports", icon: BarChart3 },
    { href: "/dashboard/landlord/statements", label: "Rent Statements", icon: FileText },
    { href: "/dashboard/landlord/notifications", label: "Notifications", icon: Bell },
    { href: "/dashboard/landlord/profile", label: "Account Profile", icon: User },
  ];
  const tenantPropertyItems = [
    { href: "/dashboard/tenant", label: "Resident Hub", icon: LayoutDashboard },
    { href: "/dashboard/tenant/tenancy", label: "Tenancy & Lease", icon: FileText },
    { href: "/dashboard/tenant/rent", label: "Rent & Payments", icon: CreditCard },
    { href: "/dashboard/tenant/maintenance", label: "Maintenance Requests", icon: Wrench },
    { href: "/dashboard/tenant/profile", label: "Resident Profile", icon: User },
  ];
  const waterMainItems = [
    { href: "/dashboard/water", label: "Water Dashboard", icon: LayoutDashboard },
    { href: "/dashboard/water/transactions", label: "Water Transactions", icon: Receipt },
    { href: "/dashboard/water/tokens", label: "Token Generation", icon: Zap },
    { href: "/dashboard/water/qr", label: "QR Scan-to-Pay", icon: QrCode },
    { href: "/dashboard/water/reports", label: "Water Reports", icon: BarChart3 },
  ];
  const waterInfrastructureItems = [
    { href: "/dashboard/water/readings", label: "Manual Meter Register", icon: FileText },
    { href: "/dashboard/water/meters", label: "Meters Registry", icon: Gauge },
    { href: "/dashboard/water/stock", label: "Meter Stock & Spares", icon: Gauge },
    { href: "/dashboard/water/tariffs", label: "Tariff Management", icon: Sliders },
    { href: "/dashboard/water/consumption", label: "Consumption Analytics", icon: Activity },
    { href: "/dashboard/water/reconciliation", label: "M-Pesa Reconciliation", icon: RefreshCw },
  ];
  const landlordWaterItems = [
    { href: "/dashboard/landlord/water", label: "Water Overview", icon: LayoutDashboard },
    { href: "/dashboard/water/readings", label: "Manual Meter Register", icon: FileText },
    { href: "/dashboard/water/meters", label: "My Meters", icon: Gauge },
    { href: "/dashboard/water/transactions", label: "Water Revenue", icon: Receipt },
  ];
  const tenantWaterItems = [
    { href: "/dashboard/tenant/water", label: "Buy Water Tokens", icon: Droplets },
  ];

  const renderNavItem = (item: { href: string; label: string; icon: React.ComponentType<{ size?: number }> }) => {
    const active = isActive(item.href);
    const isPending = pendingHref === item.href;
    const Icon = item.icon;
    return (
      <Link
        key={item.href}
        href={item.href}
        onClick={() => startNavigation(item.href, item.label)}
        style={{
          display: "flex",
          alignItems: "center",
          gap: 10,
          padding: "9px 14px",
          borderRadius: 10,
          textDecoration: "none",
          fontSize: 13,
          fontWeight: active || isPending ? 700 : 500,
          color: active || isPending ? "#fff" : "rgba(255,255,255,0.6)",
          background: isPending
            ? "rgba(255,255,255,0.22)"
            : active
              ? "rgba(255,255,255,0.15)"
              : "transparent",
          borderLeft: active || isPending ? `3px solid ${brandPrimary}` : "3px solid transparent",
          transition: "all 0.15s ease",
          marginBottom: 2,
          position: "relative",
        }}
        onMouseEnter={(e) => {
          if (!active && !isPending) {
            e.currentTarget.style.background = "rgba(255,255,255,0.08)";
            e.currentTarget.style.color = "rgba(255,255,255,0.9)";
          }
        }}
        onMouseLeave={(e) => {
          if (!active && !isPending) {
            e.currentTarget.style.background = "transparent";
            e.currentTarget.style.color = "rgba(255,255,255,0.6)";
          }
        }}
      >
        <Icon size={16} />
        <span style={{ flex: 1 }}>{item.label}</span>
        {isPending ? (
          <Loader2 size={14} style={{ animation: "majiSidebarSpin 0.8s linear infinite" }} />
        ) : (
          active && <ChevronRight size={12} style={{ opacity: 0.7 }} />
        )}
      </Link>
    );
  };

  const renderNavSection = (title: string, items: { href: string; label: string; icon: React.ComponentType<{ size?: number }> }[]) => (
    <div style={{ marginBottom: 20 }}>
      <div style={{
        fontSize: 9, fontWeight: 800, color: "rgba(201, 214, 229, 0.55)",
        textTransform: "uppercase", letterSpacing: "0.12em",
        padding: "0 14px", marginBottom: 6
      }}>
        {title}
      </div>
      {items.map(renderNavItem)}
    </div>
  );

  return (
    <aside
      className={`dashboard-sidebar ${mobileOpen ? "mobile-open" : ""}`}
      style={{
        background: brandBg,
        borderRight: "1px solid var(--ml-border)",
        overflowY: "auto",
        overflowX: "hidden",
        boxShadow: "2px 0 20px rgba(0,0,0,0.25)",
        scrollbarWidth: "none",
      }}
    >
      <style>{`
        aside::-webkit-scrollbar { display: none; }
        @keyframes majiSidebarSpin { to { transform: rotate(360deg); } }
      `}</style>

      {/* ── BRAND HEADER ── */}
      <div style={{ padding: "18px 16px 14px", borderBottom: "1px solid rgba(255,255,255,0.08)" }}>
        <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", marginBottom: 16 }}>
          <Link
            href="/"
            onClick={() => onClose?.()}
            style={{ textDecoration: "none", display: "flex", alignItems: "center", gap: 10, minWidth: 0, flex: 1 }}
          >
            <div style={{
              width: 36, height: 36, borderRadius: "50%",
              background: "#F2A93B",
              color: "#0B2545",
              display: "flex", alignItems: "center", justifyContent: "center",
              fontSize: 18, boxShadow: "0 4px 12px rgba(0,0,0,0.28)",
              flexShrink: 0,
            }}>
              {isProperty ? "🏢" : "💧"}
            </div>
            <div style={{ minWidth: 0, flex: 1 }}>
              <div className="ml-serif" style={{ fontSize: 17, fontWeight: 700, color: "#fff", lineHeight: 1.1, letterSpacing: "-0.02em", whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
                {isProperty ? (
                  <>Property<span style={{ color: "#F2A93B" }}>Ledger</span></>
                ) : (
                  <>Maji<span style={{ color: "#F2A93B" }}>Ledger</span></>
                )}
              </div>
              <div style={{ fontSize: 9, color: "#9FB3C8", fontWeight: 700, letterSpacing: "0.1em", textTransform: "uppercase", whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
                {isProperty ? "Property Management" : "Utility Management"}
              </div>
            </div>
          </Link>

          {onClose && (
            <button
              onClick={onClose}
              className="sidebar-mobile-close-btn"
              aria-label="Close navigation menu"
              style={{
                background: "rgba(255,255,255,0.12)",
                border: "1px solid rgba(255,255,255,0.18)",
                borderRadius: 8,
                width: 32,
                height: 32,
                cursor: "pointer",
                color: "#fff",
                display: "none", // shown only on mobile by media query
                alignItems: "center",
                justifyContent: "center",
                flexShrink: 0,
                marginLeft: 8,
              }}
            >
              <X size={18} />
            </button>
          )}
        </div>

        {/* Suite Switcher */}
        <div style={{ background: "rgba(7, 26, 51, 0.7)", borderRadius: 10, padding: 4, display: "flex", gap: 4, border: "1px solid rgba(255,255,255,0.1)" }}>
          <button
            onClick={() => handleSwitchSuite("property")}
            style={{
              flex: 1, padding: "7px 0", borderRadius: 7, border: "none", cursor: "pointer",
              fontSize: 11, fontWeight: 700, transition: "all 0.2s ease",
              background: isProperty ? "#F2A93B" : "transparent",
              color: isProperty ? "#0B2545" : "#C9D6E5",
              boxShadow: isProperty ? "0 2px 8px rgba(242,169,59,0.3)" : "none",
            }}
          >
            🏢 Property
          </button>
          <button
            onClick={() => handleSwitchSuite("water")}
            style={{
              flex: 1, padding: "7px 0", borderRadius: 7, border: "none", cursor: "pointer",
              fontSize: 11, fontWeight: 700, transition: "all 0.2s ease",
              background: !isProperty ? "#F2A93B" : "transparent",
              color: !isProperty ? "#0B2545" : "#C9D6E5",
              boxShadow: !isProperty ? "0 2px 8px rgba(242,169,59,0.3)" : "none",
            }}
          >
            💧 Maji
          </button>
        </div>

        {/* Role Badge */}
        <div style={{ marginTop: 10, display: "flex", alignItems: "center", gap: 8 }}>
          <div style={{
            fontSize: 9, fontWeight: 800, padding: "3px 8px", borderRadius: 5,
            background: isAdmin ? "rgba(242,169,59,0.22)" : isOwner ? "rgba(127,209,168,0.18)" : "rgba(255,255,255,0.1)",
            color: isAdmin ? "#F2A93B" : isOwner ? "#7FD1A8" : "#C9D6E5",
            border: `1px solid ${isAdmin ? "rgba(242,169,59,0.35)" : isOwner ? "rgba(127,209,168,0.35)" : "rgba(255,255,255,0.14)"}`,
            textTransform: "uppercase", letterSpacing: "0.08em",
          }}>
            {isAdmin ? "ADMIN" : isOwner ? "OWNER" : isTenant ? "TENANT" : "USER"}
          </div>
          <span style={{ fontSize: 11, color: "rgba(255,255,255,0.4)", fontWeight: 500, flex: 1, overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap" }}>
            {user?.fullName?.split(" ")[0] || "User"}
          </span>
        </div>
      </div>

      {/* ── NAVIGATION ── */}
      <nav style={{ flex: 1, padding: "16px 8px", overflowY: "auto", display: "flex", flexDirection: "column", scrollbarWidth: "none" }}>
        {isProperty ? (
          isTenant ? (
            renderNavSection("Resident Portal", tenantPropertyItems)
          ) : isOwner ? (
            renderNavSection("Landlord Portal", landlordPropertyItems)
          ) : (
            <>
              {renderNavSection("Portfolio & Leases", propertyGeneralItems)}
              {renderNavSection("Rent Ledger", rentLedgerItems)}
              {!isAdmin ? null : renderNavSection("Administration", adminControlItems)}
              {renderNavSection("Treasury & Reconciliation", reconciliationItems)}
              {renderNavSection("Business Intelligence", analyticsItems)}
            </>
          )
        ) : (
          isTenant ? (
            renderNavSection("Utility Management", tenantWaterItems)
          ) : isOwner ? (
            renderNavSection("Utility Management", landlordWaterItems)
          ) : (
            <>
              {renderNavSection("Utility Management", waterMainItems)}
              {renderNavSection("Infrastructure & Hardware", waterInfrastructureItems)}
            </>
          )
        )}
      </nav>

      {/* ── BOTTOM SECTION ── */}
      <div style={{ padding: "12px", borderTop: "1px solid rgba(255,255,255,0.08)" }}>
        <Link
          href="/dashboard/water/qr"
          onClick={() => onClose?.()}
          style={{
            display: "flex", alignItems: "center", justifyContent: "space-between",
            padding: "9px 12px", background: "rgba(255,255,255,0.08)",
            borderRadius: 10, border: "1px solid rgba(255,255,255,0.1)",
            textDecoration: "none", fontSize: 12,
            color: "rgba(255,255,255,0.6)", fontWeight: 600, marginBottom: 10,
            transition: "all 0.15s ease",
          }}
          onMouseEnter={e => { e.currentTarget.style.background = "rgba(255,255,255,0.14)"; e.currentTarget.style.color = "#fff"; }}
          onMouseLeave={e => { e.currentTarget.style.background = "rgba(255,255,255,0.08)"; e.currentTarget.style.color = "rgba(255,255,255,0.6)"; }}
        >
          <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
            <span>📱</span><span>Resident Scan-to-Pay</span>
          </div>
          <ExternalLink size={12} />
        </Link>

        {/* User Profile */}
        <div style={{
          display: "flex", alignItems: "center", gap: 10,
          padding: "10px 12px", background: "rgba(255,255,255,0.08)",
          borderRadius: 10, border: "1px solid rgba(255,255,255,0.1)",
        }}>
          <div style={{
            width: 34, height: 34, borderRadius: "50%",
            background: "#F2A93B",
            display: "flex", alignItems: "center", justifyContent: "center",
            fontSize: 13, fontWeight: 800, color: "#0B2545", flexShrink: 0,
            boxShadow: `0 2px 8px rgba(0,0,0,0.3)`,
          }}>
            {userInitials}
          </div>
          <div style={{ flex: 1, minWidth: 0 }}>
            <div style={{ fontSize: 12, fontWeight: 700, color: "#fff", whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }} title={user?.fullName || "User"}>
              {user?.fullName || "Platform User"}
            </div>
            <div style={{ fontSize: 10, color: "rgba(255,255,255,0.4)", whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }} title={user?.email || ""}>
              {user?.email || "Signed in"}
            </div>
          </div>
          <button
            onClick={handleLogout}
            title="Sign out"
            style={{ background: "rgba(255,255,255,0.1)", border: "none", cursor: "pointer", padding: 7, borderRadius: 8, color: "rgba(255,255,255,0.5)", display: "flex", alignItems: "center", justifyContent: "center", transition: "all 0.15s ease" }}
            onMouseEnter={e => { e.currentTarget.style.color = "#fca5a5"; e.currentTarget.style.background = "rgba(239,68,68,0.2)"; }}
            onMouseLeave={e => { e.currentTarget.style.color = "rgba(255,255,255,0.5)"; e.currentTarget.style.background = "rgba(255,255,255,0.1)"; }}
          >
            <LogOut size={15} />
          </button>
        </div>
      </div>
    </aside>
  );
}
