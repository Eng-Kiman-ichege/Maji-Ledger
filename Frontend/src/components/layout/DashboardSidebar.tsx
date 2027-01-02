"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import {
  Home,
  UserCheck,
  Building2,
  Users,
  Droplets,
  Wallet,
  Landmark,
  UserPlus,
  MessageSquare,
  Wrench,
  ShieldCheck,
  ChevronDown,
  ChevronRight,
  LogOut,
  ExternalLink,
  Loader2,
  X,
  Gauge,
  Receipt,
  Zap,
  QrCode,
  FileText,
  CreditCard,
  TrendingDown,
  BarChart3,
  Sliders,
  Activity,
  RefreshCw,
  AlertTriangle,
  Percent,
  Banknote,
  DoorOpen,
} from "lucide-react";
import { api } from "@/lib/api/client";
import { useAuth } from "@/contexts/AuthContext";
import type { MenuContractContextDto } from "@/types/domain";

export interface DashboardSidebarProps {
  mobileOpen?: boolean;
  onClose?: () => void;
}

interface NavSubItem {
  href: string;
  label: string;
  icon: React.ComponentType<{ size?: number }>;
  matchPaths?: string[];
  badgeText?: string;
}

interface NavDropdownGroup {
  id: string;
  label: string;
  icon: React.ComponentType<{ size?: number }>;
  subtitle?: string;
  badgeText?: string;
  badgeTone?: "amber" | "green" | "muted";
  items: NavSubItem[];
}

export default function DashboardSidebar({ mobileOpen = false, onClose }: DashboardSidebarProps = {}) {
  const pathname = usePathname();
  const router = useRouter();
  const { user, isAdmin, isOwner, isManager, isCaretaker, isTenant, isSalesTeam, logout } = useAuth();
  const [pendingHref, setPendingHref] = useState<string | null>(null);
  const [currentSearchAndHash, setCurrentSearchAndHash] = useState("");
  const [menuContext, setMenuContext] = useState<MenuContractContextDto | null>(null);
  const [openGroupIds, setOpenGroupIds] = useState<Record<string, boolean>>({});

  // Track query & hash safely without triggering Next.js SSR useSearchParams bailout
  useEffect(() => {
    const syncLoc = () => {
      if (typeof window !== "undefined") {
        setCurrentSearchAndHash(`${window.location.search}${window.location.hash}`);
      }
    };
    syncLoc();
    window.addEventListener("popstate", syncLoc);
    window.addEventListener("hashchange", syncLoc);
    return () => {
      window.removeEventListener("popstate", syncLoc);
      window.removeEventListener("hashchange", syncLoc);
    };
  }, [pathname]);

  useEffect(() => {
    setPendingHref(null);
  }, [pathname, currentSearchAndHash]);

  useEffect(() => {
    if (!pendingHref) return;
    const t = setTimeout(() => setPendingHref(null), 15000);
    return () => clearTimeout(t);
  }, [pendingHref]);

  const loadMenuContext = useCallback(async () => {
    if (!user || isTenant) return;
    try {
      const ctx = await api.get<MenuContractContextDto>("/api/v1/dashboard/menu-context");
      setMenuContext(ctx);
    } catch {
      // Keep graceful defaults if offline or non-property role
    }
  }, [user, isTenant]);

  useEffect(() => {
    void loadMenuContext();
  }, [loadMenuContext]);

  useEffect(() => {
    const onUpdated = () => {
      void loadMenuContext();
    };
    window.addEventListener("maji:contracts-updated", onUpdated);
    return () => window.removeEventListener("maji:contracts-updated", onUpdated);
  }, [loadMenuContext]);

  const startNavigation = (href: string, label: string) => {
    onClose?.();
    const targetClean = href.split("#")[0];
    const curFull = `${pathname}${typeof window !== "undefined" ? window.location.search : ""}`;
    if (curFull !== targetClean && !href.includes("#")) {
      setPendingHref(href);
      if (typeof window !== "undefined") {
        window.dispatchEvent(new CustomEvent("maji:nav-start", { detail: { href, label } }));
      }
    }
    if (typeof window !== "undefined") {
      setTimeout(() => {
        setCurrentSearchAndHash(`${window.location.search}${window.location.hash}`);
      }, 60);
    }
  };

  const handleLogout = () => {
    logout();
    router.push("/login");
  };

  const fullUrl = `${pathname}${currentSearchAndHash}`;

  const isSubItemActive = useCallback(
    (item: NavSubItem) => {
      const [base, queryOrHash] = item.href.split("?");
      const [baseClean, hashPart] = base.split("#");
      if (queryOrHash) {
        return pathname === baseClean && currentSearchAndHash.includes(queryOrHash);
      }
      if (hashPart) {
        return pathname === baseClean && currentSearchAndHash.includes(`#${hashPart}`);
      }
      if (baseClean === "/dashboard" || baseClean === "/dashboard/landlord" || baseClean === "/dashboard/tenant" || baseClean === "/dashboard/water") {
        return pathname === baseClean && (!currentSearchAndHash || !currentSearchAndHash.includes("tab="));
      }
      if (item.matchPaths?.some((p) => pathname === p || pathname.startsWith(`${p}/`))) {
        return true;
      }
      return pathname === baseClean || pathname.startsWith(`${baseClean}/`);
    },
    [pathname, currentSearchAndHash]
  );

  // Determine effective contract mode across held properties:
  // If user holds >= 1 FullControl property -> Full Control features unlock (even in mixed portfolios);
  // If 0 FullControl properties -> Collection Only mode ("Paid straight to owner", How You Get Paid hidden).
  const hasFullControl = menuContext?.hasFullControl ?? false;
  const isCollectionOnlyPortfolio = menuContext ? menuContext.isCollectionOnlyPortfolio : true;
  const setupPending = menuContext ? (menuContext.setupIncompleteCount > 0 || menuContext.totalProperties === 0) : true;
  const actionCount = menuContext?.totalActionItems ?? 0;

  const isPureLandlord = isOwner && !isManager && !isAdmin;

  // Build dropdown menu groups cleanly adapted to role & contracts held
  const menuGroups: NavDropdownGroup[] = useMemo(() => {
    if (isTenant) {
      return [
        {
          id: "tenant-home",
          label: "Home",
          icon: Home,
          items: [
            { href: "/dashboard/tenant", label: "Resident Hub", icon: Home },
            { href: "/dashboard/tenant/profile", label: "My Profile", icon: UserCheck },
          ],
        },
        {
          id: "tenant-rent",
          label: "Tenancy & Rent",
          icon: Wallet,
          items: [
            { href: "/dashboard/tenant/tenancy", label: "My Lease", icon: FileText },
            { href: "/dashboard/tenant/rent", label: "Rent & Payments", icon: CreditCard },
          ],
        },
        {
          id: "tenant-water",
          label: "Water",
          icon: Droplets,
          items: [{ href: "/dashboard/tenant/water", label: "Buy Water Tokens", icon: Droplets }],
        },
        {
          id: "tenant-repairs",
          label: "Repairs",
          icon: Wrench,
          items: [{ href: "/dashboard/tenant/maintenance", label: "Maintenance Requests", icon: Wrench }],
        },
      ];
    }

    if (isCaretaker) {
      return [
        {
          id: "home",
          label: "Home",
          icon: Home,
          badgeText: actionCount > 0 ? String(actionCount) : undefined,
          badgeTone: "amber",
          items: [
            { href: "/dashboard", label: "Portfolio Overview", icon: Home },
            { href: "/dashboard/setup", label: "Setup Checklist", icon: Sliders },
          ],
        },
        {
          id: "buildings",
          label: "Buildings",
          icon: Building2,
          items: [
            { href: "/dashboard/properties", label: "Properties & Units", icon: Building2 },
            { href: "/dashboard/mooveinn", label: "Mooveinn Vacancies", icon: DoorOpen },
          ],
        },
        {
          id: "tenants",
          label: "Tenants",
          icon: Users,
          items: [
            { href: "/dashboard/tenants", label: "Tenants & Leases", icon: Users },
            { href: "/dashboard/tenancies/move-out", label: "Notice & Move-Out", icon: FileText },
          ],
        },
        {
          id: "water",
          label: "Water",
          icon: Droplets,
          items: [
            { href: "/dashboard/water/readings", label: "Manual Meter Register", icon: FileText },
            { href: "/dashboard/water/meters", label: "Meters Registry", icon: Gauge },
          ],
        },
        {
          id: "repairs",
          label: "Repairs",
          icon: Wrench,
          items: [{ href: "/dashboard/repairs", label: "Maintenance Requests", icon: Wrench }],
        },
        {
          id: "sms",
          label: "SMS Credit",
          icon: MessageSquare,
          subtitle: menuContext ? `${menuContext.smsMessagesRemaining} SMS left` : undefined,
          items: [{ href: "/dashboard/sms-wallet", label: "SMS Remaining", icon: MessageSquare }],
        },
      ];
    }

    // Core 10-item Property Manager / Simplified Owner Menu Structure
    const homeItems: NavSubItem[] = [
      {
        href: isPureLandlord ? "/dashboard/landlord" : "/dashboard",
        label: "Portfolio Overview",
        icon: Home,
        matchPaths: isPureLandlord ? ["/dashboard/landlord"] : ["/dashboard"],
      },
      {
        href: isPureLandlord ? "/dashboard/landlord/notifications" : "/dashboard#actions",
        label: "Items Needing Action",
        icon: AlertTriangle,
        badgeText: actionCount > 0 ? String(actionCount) : undefined,
      },
    ];
    if (setupPending) {
      homeItems.push({ href: "/dashboard/setup", label: "Setup Checklist", icon: Sliders });
    }

    const ownerItems: NavSubItem[] = [
      { href: "/dashboard/owners", label: "Owners & Contracts", icon: UserCheck },
      { href: "/dashboard/owners?tab=invite", label: "Invite Owner", icon: UserPlus },
      { href: "/dashboard/owners?tab=statements", label: "Owner Statements Sent", icon: FileText },
    ];
    if (hasFullControl) {
      ownerItems.push({ href: "/dashboard/owners?tab=remittances", label: "Remittance Status", icon: Banknote });
    }

    const moneyItems: NavSubItem[] = hasFullControl
      ? [
          // Exact order the money moves for Full-Control Properties
          { href: "/dashboard/money?tab=collections", label: "1. Rent Collections", icon: CreditCard, matchPaths: ["/dashboard/rent", "/dashboard/rent/payments", "/dashboard/rent/charges"] },
          { href: "/dashboard/money?tab=expenses", label: "2. Expenses", icon: Receipt },
          { href: "/dashboard/money?tab=commission", label: "3. Commission", icon: Percent },
          { href: "/dashboard/money?tab=remittances", label: "4. Remittances to Owners", icon: Banknote, matchPaths: ["/dashboard/finance/payouts"] },
          { href: "/dashboard/money?tab=payouts", label: "5. Payouts (Option 2)", icon: Wallet, matchPaths: ["/dashboard/payments/setup"] },
          { href: "/dashboard/money?tab=reports", label: "6. Financial Reports", icon: BarChart3, matchPaths: ["/dashboard/finance/reports", "/dashboard/rent/arrears", "/dashboard/rent/statements"] },
        ]
      : [
          { href: "/dashboard/money?tab=collections", label: "Rent Collections (View only)", icon: CreditCard, matchPaths: ["/dashboard/rent"] },
          { href: "/dashboard/rent/statements", label: "Rent Statements", icon: FileText },
          { href: "/dashboard/money?tab=reports", label: "Financial Reports", icon: BarChart3, matchPaths: ["/dashboard/finance/reports", "/dashboard/rent/arrears"] },
        ];

    const groups: NavDropdownGroup[] = [
      {
        id: "home",
        label: "Home",
        icon: Home,
        badgeText: actionCount > 0 ? String(actionCount) : undefined,
        badgeTone: "amber",
        items: homeItems,
      },
      {
        id: "owners",
        label: "Owners",
        icon: UserCheck,
        subtitle: hasFullControl ? "Contracts, statements & remittances" : "Contracts & statements",
        items: ownerItems,
      },
      {
        id: "buildings",
        label: "Buildings",
        icon: Building2,
        items: [
          {
            href: isPureLandlord ? "/dashboard/landlord/properties" : "/dashboard/properties",
            label: "Properties by Owner",
            icon: Building2,
            matchPaths: ["/dashboard/properties", "/dashboard/landlord/properties", "/dashboard/landlord/buildings"],
          },
          {
            href: isPureLandlord ? "/dashboard/landlord/apartments" : "/dashboard/setup?tab=units",
            label: "Apartments & Units",
            icon: Sliders,
            matchPaths: ["/dashboard/landlord/apartments"],
          },
          { href: "/dashboard/mooveinn", label: "Mooveinn Vacancies", icon: DoorOpen },
        ],
      },
      {
        id: "tenants",
        label: "Tenants",
        icon: Users,
        items: [
          {
            href: isPureLandlord ? "/dashboard/landlord/tenants" : "/dashboard/tenants",
            label: "Tenants & Leases",
            icon: Users,
            matchPaths: ["/dashboard/tenants", "/dashboard/landlord/tenants"],
          },
          { href: "/dashboard/tenancies/move-out", label: "Notice & Move-Out", icon: FileText },
          { href: "/dashboard/tenants?tab=sms", label: "Send an SMS", icon: MessageSquare },
        ],
      },
      {
        id: "water",
        label: "Water",
        icon: Droplets,
        items: [
          { href: "/dashboard/water/readings", label: "Manual Meter Register", icon: FileText },
          {
            href: isPureLandlord ? "/dashboard/landlord/water" : "/dashboard/water",
            label: "MajiLedger Collections",
            icon: Droplets,
            matchPaths: ["/dashboard/water", "/dashboard/landlord/water"],
          },
          { href: "/dashboard/water/transactions", label: "Water Transactions", icon: Receipt },
          { href: "/dashboard/water/meters", label: "Meters & QR Pay", icon: Gauge },
          { href: "/dashboard/water/tokens", label: "Token Generation", icon: Zap },
          { href: "/dashboard/water/tariffs", label: "Tariffs & Reports", icon: Sliders, matchPaths: ["/dashboard/water/reports", "/dashboard/water/consumption"] },
        ],
      },
      {
        id: "money",
        label: "Money",
        icon: Wallet,
        subtitle: hasFullControl ? "Full control money flow" : "View only · Paid straight to owner",
        badgeText: hasFullControl ? undefined : "View only",
        badgeTone: hasFullControl ? undefined : "muted",
        items: moneyItems,
      },
      ...(menuContext?.showHowYouGetPaid || hasFullControl
        ? [
            {
              id: "how-you-get-paid",
              label: "How You Get Paid",
              icon: Landmark,
              subtitle: "Bank / PayBill & payouts",
              items: [
                { href: "/dashboard/how-you-get-paid", label: "Bank / PayBill Account", icon: Landmark },
                { href: "/dashboard/how-you-get-paid?tab=schedule", label: "Payout Schedule", icon: Sliders },
                { href: "/dashboard/how-you-get-paid?tab=history", label: "Payout History", icon: Receipt },
              ],
            } satisfies NavDropdownGroup,
          ]
        : []),
      {
        id: "team",
        label: "My Team",
        icon: UserPlus,
        items: [
          { href: "/dashboard/permissions", label: "Invite Staff & Roles", icon: UserPlus },
          { href: "/dashboard/permissions#approvals", label: "Needs Approval Queue", icon: ShieldCheck },
          { href: "/dashboard/security", label: "Security & 2FA", icon: ShieldCheck },
          ...(isAdmin ? [{ href: "/dashboard/users", label: "Platform Users", icon: Users }] : []),
        ],
      },
      {
        id: "sms-credit",
        label: "SMS Credit",
        icon: MessageSquare,
        badgeText: menuContext ? `${menuContext.smsMessagesRemaining}` : undefined,
        badgeTone: menuContext?.lowSmsAlert ? "amber" : "green",
        items: [
          { href: "/dashboard/sms-wallet", label: "Wallet & M-Pesa Top-Up", icon: Wallet },
          { href: "/dashboard/sms-wallet#statement", label: "Usage Statement", icon: BarChart3 },
          { href: "/dashboard/sms-wallet#sender-id", label: "Sender ID", icon: MessageSquare },
        ],
      },
      {
        id: "repairs",
        label: "Repairs",
        icon: Wrench,
        subtitle: hasFullControl ? "Costs -> expenses / owner" : "Costs passed to owner",
        items: [
          {
            href: "/dashboard/repairs",
            label: "Maintenance Requests",
            icon: Wrench,
            matchPaths: ["/dashboard/repairs", "/dashboard/landlord/maintenance"],
          },
          { href: "/dashboard/repairs?tab=costs", label: "Assign & Repair Costs", icon: Banknote },
        ],
      },
    ];

    if (isAdmin || isSalesTeam) {
      groups.push({
        id: "spacekc-admin",
        label: "SpaceKC Operations",
        icon: ShieldCheck,
        subtitle: "Platform & Sales tools",
        items: [
          ...(isSalesTeam ? [{ href: "/dashboard/sales", label: "Sales CRM & Pilot 400", icon: Activity }] : []),
          ...(isSalesTeam ? [{ href: "/dashboard/field-install", label: "Field Agent Install", icon: Gauge }] : []),
          { href: "/dashboard/payments/setup", label: "PayBill Splits & M-Pesa Sync", icon: CreditCard },
          { href: "/dashboard/water/stock", label: "Meter Stock & Spares", icon: Gauge },
          { href: "/dashboard/water/reconciliation", label: "M-Pesa Water Recon", icon: RefreshCw },
          { href: "/dashboard/finance/reconciliation", label: "Financial Reconciliation", icon: RefreshCw },
          { href: "/dashboard/finance/discrepancies", label: "Discrepancy Queue", icon: AlertTriangle },
          { href: "/dashboard/verification", label: "Verification & Fraud", icon: ShieldCheck },
          { href: "/dashboard/analytics", label: "Portfolio Analytics", icon: BarChart3 },
          ...(isAdmin
            ? [
                { href: "/dashboard/admin", label: "Admin Control Centre", icon: ShieldCheck },
                { href: "/dashboard/admin/settings", label: "System Parameters", icon: Sliders },
                { href: "/dashboard/admin/audit", label: "Audit Trail", icon: Activity },
              ]
            : []),
        ],
      });
    }

    return groups;
  }, [isTenant, isCaretaker, isPureLandlord, isAdmin, isSalesTeam, hasFullControl, setupPending, actionCount, menuContext]);

  // Automatically open the dropdown containing the current route while preserving user toggles
  const activeGroupId = useMemo(() => {
    for (const g of menuGroups) {
      if (g.items.some((item) => isSubItemActive(item))) {
        return g.id;
      }
    }
    return menuGroups[0]?.id ?? "home";
  }, [menuGroups, isSubItemActive]);

  useEffect(() => {
    setOpenGroupIds((prev) => (prev[activeGroupId] === true ? prev : { ...prev, [activeGroupId]: true }));
  }, [activeGroupId]);

  const toggleGroup = (id: string) => {
    setOpenGroupIds((prev) => ({ ...prev, [id]: !prev[id] }));
  };

  const userInitials = user?.fullName
    ? user.fullName
        .split(" ")
        .map((n) => n[0])
        .join("")
        .slice(0, 2)
        .toUpperCase()
    : user?.email?.[0]?.toUpperCase() || "U";

  const contractBadgeText = !menuContext || menuContext.totalProperties === 0
    ? "Setup"
    : menuContext.fullControlCount > 0 && menuContext.collectionOnlyCount > 0
      ? `Mixed (${menuContext.fullControlCount} Full · ${menuContext.collectionOnlyCount} Collection)`
      : menuContext.hasFullControl
        ? "Full Control"
        : "Collection Only";

  const contractBadgeColor = menuContext?.hasFullControl ? "#7FD1A8" : "#F2A93B";

  return (
    <aside
      className={`dashboard-sidebar ${mobileOpen ? "mobile-open" : ""}`}
      style={{
        background: "linear-gradient(180deg, var(--ml-deep-navy) 0%, var(--ml-navy) 55%, var(--ml-panel-navy) 100%)",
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
        <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", marginBottom: 12 }}>
          <Link
            href={isPureLandlord ? "/dashboard/landlord" : isTenant ? "/dashboard/tenant" : "/dashboard"}
            onClick={() => onClose?.()}
            style={{ textDecoration: "none", display: "flex", alignItems: "center", gap: 10, minWidth: 0, flex: 1 }}
          >
            <div
              style={{
                width: 36,
                height: 36,
                borderRadius: "50%",
                background: "#F2A93B",
                color: "#0B2545",
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
                fontSize: 18,
                boxShadow: "0 4px 12px rgba(0,0,0,0.28)",
                flexShrink: 0,
              }}
            >
              💧
            </div>
            <div style={{ minWidth: 0, flex: 1 }}>
              <div
                className="ml-serif"
                style={{
                  fontSize: 17,
                  fontWeight: 700,
                  color: "#fff",
                  lineHeight: 1.1,
                  letterSpacing: "-0.02em",
                  whiteSpace: "nowrap",
                  overflow: "hidden",
                  textOverflow: "ellipsis",
                }}
              >
                Maji<span style={{ color: "#F2A93B" }}>Ledger</span>
              </div>
              <div
                style={{
                  fontSize: 9,
                  color: "#9FB3C8",
                  fontWeight: 700,
                  letterSpacing: "0.09em",
                  textTransform: "uppercase",
                  whiteSpace: "nowrap",
                  overflow: "hidden",
                  textOverflow: "ellipsis",
                }}
              >
                Property &amp; Utility Suite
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
                display: "none",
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

        {/* Role & Active Contract Adaptation Indicator */}
        <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", gap: 6, flexWrap: "wrap" }}>
          <div
            style={{
              fontSize: 9,
              fontWeight: 800,
              padding: "3px 8px",
              borderRadius: 5,
              background: isAdmin ? "rgba(242,169,59,0.22)" : isManager ? "rgba(242,169,59,0.16)" : "rgba(127,209,168,0.18)",
              color: isAdmin || isManager ? "#F2A93B" : "#7FD1A8",
              border: "1px solid rgba(255,255,255,0.16)",
              textTransform: "uppercase",
              letterSpacing: "0.08em",
            }}
          >
            {isAdmin ? "ADMIN" : isManager ? "MANAGER" : isOwner ? "OWNER" : isCaretaker ? "CARETAKER" : isTenant ? "TENANT" : user?.role || "USER"}
          </div>

          {!isTenant && (
            <Link
              href="/dashboard/owners"
              onClick={() => onClose?.()}
              title="Menu adapts automatically based on Collection Only vs Full Control contracts held per property"
              style={{
                fontSize: 10,
                fontWeight: 700,
                padding: "3px 8px",
                borderRadius: 999,
                background: "rgba(255,255,255,0.08)",
                color: contractBadgeColor,
                border: "1px solid rgba(255,255,255,0.12)",
                textDecoration: "none",
                whiteSpace: "nowrap",
                overflow: "hidden",
                textOverflow: "ellipsis",
                maxWidth: 155,
              }}
            >
              {contractBadgeText}
            </Link>
          )}
        </div>
      </div>

      {/* ── COLLAPSIBLE DROPDOWN NAVIGATION ── */}
      <nav
        aria-label="Main Menu"
        style={{
          flex: 1,
          padding: "12px 10px",
          overflowY: "auto",
          display: "flex",
          flexDirection: "column",
          gap: 4,
          scrollbarWidth: "none",
        }}
      >
        {menuGroups.map((group) => {
          const isOpen = !!openGroupIds[group.id];
          const hasActiveChild = group.items.some((it) => isSubItemActive(it));
          const GroupIcon = group.icon;

          return (
            <div key={group.id} style={{ borderRadius: 11, overflow: "hidden" }}>
              <button
                type="button"
                aria-expanded={isOpen}
                onClick={() => toggleGroup(group.id)}
                style={{
                  width: "100%",
                  display: "flex",
                  alignItems: "center",
                  gap: 10,
                  padding: "10px 12px",
                  borderRadius: 10,
                  border: "none",
                  cursor: "pointer",
                  textAlign: "left",
                  background: hasActiveChild
                    ? "rgba(242, 169, 59, 0.14)"
                    : isOpen
                      ? "rgba(255,255,255,0.07)"
                      : "transparent",
                  color: hasActiveChild || isOpen ? "#FFFFFF" : "rgba(255,255,255,0.78)",
                  transition: "background 0.15s ease, color 0.15s ease",
                }}
              >
                <span style={{ color: hasActiveChild ? "#F2A93B" : "rgba(255,255,255,0.75)", display: "flex", flexShrink: 0 }}>
                  <GroupIcon size={17} />
                </span>
                <span style={{ flex: 1, minWidth: 0 }}>
                  <span style={{ display: "block", fontSize: 13.5, fontWeight: hasActiveChild ? 700 : 600, lineHeight: 1.2 }}>
                    {group.label}
                  </span>
                  {group.subtitle && (
                    <span
                      style={{
                        display: "block",
                        fontSize: 10,
                        color: "rgba(201, 214, 229, 0.65)",
                        marginTop: 1,
                        whiteSpace: "nowrap",
                        overflow: "hidden",
                        textOverflow: "ellipsis",
                      }}
                    >
                      {group.subtitle}
                    </span>
                  )}
                </span>
                {group.badgeText && (
                  <span
                    style={{
                      fontSize: 10,
                      fontWeight: 800,
                      padding: "2px 7px",
                      borderRadius: 999,
                      background:
                        group.badgeTone === "amber"
                          ? "#F2A93B"
                          : group.badgeTone === "green"
                            ? "rgba(127, 209, 168, 0.2)"
                            : "rgba(255,255,255,0.12)",
                      color:
                        group.badgeTone === "amber"
                          ? "#0B2545"
                          : group.badgeTone === "green"
                            ? "#7FD1A8"
                            : "#C9D6E5",
                      flexShrink: 0,
                    }}
                  >
                    {group.badgeText}
                  </span>
                )}
                <span style={{ color: "rgba(255,255,255,0.5)", display: "flex", flexShrink: 0 }}>
                  {isOpen ? <ChevronDown size={15} /> : <ChevronRight size={15} />}
                </span>
              </button>

              {isOpen && (
                <div
                  style={{
                    marginTop: 3,
                    marginBottom: 6,
                    marginLeft: 18,
                    paddingLeft: 10,
                    borderLeft: "1.5px solid rgba(242, 169, 59, 0.35)",
                    display: "flex",
                    flexDirection: "column",
                    gap: 2,
                  }}
                >
                  {group.items.map((item) => {
                    const active = isSubItemActive(item) || (fullUrl === item.href);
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
                          gap: 9,
                          padding: "7px 10px",
                          borderRadius: 8,
                          textDecoration: "none",
                          fontSize: 12.5,
                          fontWeight: active || isPending ? 700 : 500,
                          color: active || isPending ? "#FFFFFF" : "rgba(201, 214, 229, 0.78)",
                          background: active || isPending ? "rgba(255,255,255,0.13)" : "transparent",
                          borderLeft: active || isPending ? "3px solid #F2A93B" : "3px solid transparent",
                          transition: "all 0.14s ease",
                        }}
                      >
                        <Icon size={14} />
                        <span style={{ flex: 1, minWidth: 0, whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
                          {item.label}
                        </span>
                        {item.badgeText && (
                          <span
                            style={{
                              fontSize: 10,
                              fontWeight: 800,
                              padding: "1px 6px",
                              borderRadius: 999,
                              background: "#F2A93B",
                              color: "#0B2545",
                            }}
                          >
                            {item.badgeText}
                          </span>
                        )}
                        {isPending && (
                          <Loader2 size={13} style={{ animation: "majiSidebarSpin 0.8s linear infinite" }} />
                        )}
                      </Link>
                    );
                  })}
                </div>
              )}
            </div>
          );
        })}
      </nav>

      {/* ── BOTTOM SECTION ── */}
      <div style={{ padding: "12px", borderTop: "1px solid rgba(255,255,255,0.08)" }}>
        <Link
          href="/dashboard/water/qr"
          onClick={() => onClose?.()}
          style={{
            display: "flex",
            alignItems: "center",
            justifyContent: "space-between",
            padding: "9px 12px",
            background: "rgba(255,255,255,0.08)",
            borderRadius: 10,
            border: "1px solid rgba(255,255,255,0.1)",
            textDecoration: "none",
            fontSize: 12,
            color: "rgba(255,255,255,0.72)",
            fontWeight: 600,
            marginBottom: 10,
            transition: "all 0.15s ease",
          }}
        >
          <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
            <QrCode size={14} color="#F2A93B" />
            <span>Resident Scan-to-Pay</span>
          </div>
          <ExternalLink size={12} />
        </Link>

        {/* User Profile */}
        <div
          style={{
            display: "flex",
            alignItems: "center",
            gap: 10,
            padding: "10px 12px",
            background: "rgba(255,255,255,0.08)",
            borderRadius: 10,
            border: "1px solid rgba(255,255,255,0.1)",
          }}
        >
          <div
            style={{
              width: 34,
              height: 34,
              borderRadius: "50%",
              background: "#F2A93B",
              display: "flex",
              alignItems: "center",
              justifyContent: "center",
              fontSize: 13,
              fontWeight: 800,
              color: "#0B2545",
              flexShrink: 0,
              boxShadow: "0 2px 8px rgba(0,0,0,0.3)",
            }}
          >
            {userInitials}
          </div>
          <div style={{ flex: 1, minWidth: 0 }}>
            <div
              style={{
                fontSize: 12,
                fontWeight: 700,
                color: "#fff",
                whiteSpace: "nowrap",
                overflow: "hidden",
                textOverflow: "ellipsis",
              }}
              title={user?.fullName || "User"}
            >
              {user?.fullName || "Platform User"}
            </div>
            <div
              style={{
                fontSize: 10,
                color: "rgba(255,255,255,0.5)",
                whiteSpace: "nowrap",
                overflow: "hidden",
                textOverflow: "ellipsis",
              }}
              title={user?.email || ""}
            >
              {user?.email || user?.phoneNumber || "Signed in"}
            </div>
          </div>
          <button
            onClick={handleLogout}
            title="Sign out"
            style={{
              background: "rgba(255,255,255,0.1)",
              border: "none",
              cursor: "pointer",
              padding: 7,
              borderRadius: 8,
              color: "rgba(255,255,255,0.65)",
              display: "flex",
              alignItems: "center",
              justifyContent: "center",
            }}
          >
            <LogOut size={15} />
          </button>
        </div>
      </div>
    </aside>
  );
}
