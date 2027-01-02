"use client";

import { Suspense, useCallback, useEffect, useMemo, useRef, useState } from "react";
import Link from "next/link";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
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

function SearchParamsObserver({ onChange }: { onChange: (qs: string) => void }) {
  const searchParams = useSearchParams();
  const str = searchParams?.toString() || "";
  useEffect(() => {
    onChange(str ? `?${str}` : "");
  }, [str, onChange]);
  return null;
}

export default function DashboardSidebar({ mobileOpen = false, onClose }: DashboardSidebarProps = {}) {
  const pathname = usePathname();
  const router = useRouter();
  const { user, isAdmin, isOwner, isManager, isCaretaker, isTenant, isSalesTeam, logout } = useAuth();

  const [pendingHref, setPendingHref] = useState<string | null>(null);
  const [currentSearch, setCurrentSearch] = useState("");
  const [currentHash, setCurrentHash] = useState("");
  const [menuContext, setMenuContext] = useState<MenuContractContextDto | null>(null);
  // Single open accordion group at a time: opening one automatically closes any other
  const [openGroupId, setOpenGroupId] = useState<string | null>(null);

  const groupRefs = useRef<Record<string, HTMLDivElement | null>>({});

  useEffect(() => {
    if (typeof window !== "undefined") {
      setCurrentHash(window.location.hash || "");
    }
    const syncHash = () => {
      if (typeof window !== "undefined") {
        setCurrentHash(window.location.hash || "");
      }
    };
    window.addEventListener("hashchange", syncHash);
    window.addEventListener("popstate", syncHash);
    return () => {
      window.removeEventListener("hashchange", syncHash);
      window.removeEventListener("popstate", syncHash);
    };
  }, [pathname, currentSearch]);

  useEffect(() => {
    setPendingHref(null);
  }, [pathname, currentSearch, currentHash]);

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

  const startNavigation = (href: string, label: string, groupId: string) => {
    onClose?.();
    setOpenGroupId(groupId);
    const hashIdx = href.indexOf("#");
    const nextHash = hashIdx >= 0 ? href.slice(hashIdx) : "";
    setCurrentHash(nextHash);

    const targetBase = href.split("#")[0];
    const curFull = `${pathname}${currentSearch}`;
    if (curFull !== targetBase && !href.includes("#")) {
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

  const hasFullControl = menuContext?.hasFullControl ?? false;
  const setupPending = menuContext ? (menuContext.setupIncompleteCount > 0 || menuContext.totalProperties === 0) : true;
  const actionCount = menuContext?.totalActionItems ?? 0;
  const isPureLandlord = isOwner && !isManager && !isAdmin;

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

    // Core Property Manager / Simplified Owner Menu Structure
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
          { href: "/dashboard/money?tab=collections", label: "1. Rent Collections", icon: CreditCard, matchPaths: ["/dashboard/rent", "/dashboard/rent/payments", "/dashboard/rent/charges"] },
          { href: "/dashboard/money?tab=expenses", label: "2. Expenses", icon: Receipt },
          { href: "/dashboard/money?tab=commission", label: "3. Commission", icon: Percent },
          { href: "/dashboard/money?tab=remittances", label: "4. Remittances to Owners", icon: Banknote, matchPaths: ["/dashboard/finance/payouts"] },
          { href: "/dashboard/money?tab=payouts", label: "5. Payouts (Option 2)", icon: Wallet },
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
        subtitle: hasFullControl ? "Contracts & remittances" : "Contracts & statements",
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
        subtitle: hasFullControl ? "Full control money flow" : "Paid straight to owner",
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
        subtitle: hasFullControl ? "Expenses & owner costs" : "Passed to owner",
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

  const isSubItemActive = useCallback(
    (item: NavSubItem) => {
      const [beforeHash, hashPart] = item.href.split("#");
      const [baseClean, queryPart] = beforeHash.split("?");

      // Explicit hash items (e.g., #actions, #approvals, #statement)
      if (hashPart) {
        return pathname === baseClean && currentHash === `#${hashPart}`;
      }

      // Explicit query items (e.g., ?tab=invite, ?tab=collections)
      if (queryPart) {
        return pathname === baseClean && currentSearch.includes(queryPart);
      }

      // When viewing a tabbed/hashed sub-route on the same pathname, don't light up the default bare item too
      const hasTabQuery = currentSearch.includes("tab=");
      if (hasTabQuery && pathname === baseClean) {
        return false;
      }

      if (baseClean === "/dashboard/permissions" && currentHash === "#approvals") return false;
      if (baseClean === "/dashboard/sms-wallet" && (currentHash === "#statement" || currentHash === "#sender-id")) return false;
      if (baseClean === "/dashboard" && currentHash === "#actions") return false;

      if (baseClean === "/dashboard" || baseClean === "/dashboard/landlord" || baseClean === "/dashboard/tenant" || baseClean === "/dashboard/water") {
        return pathname === baseClean;
      }

      if (item.matchPaths?.some((p) => pathname === p || pathname.startsWith(`${p}/`))) {
        return true;
      }

      return pathname === baseClean || pathname.startsWith(`${baseClean}/`);
    },
    [pathname, currentSearch, currentHash]
  );

  // Resolve which group holds the current active page so only that group opens automatically on route transitions
  const activeGroupId = useMemo(() => {
    for (const g of menuGroups) {
      if (g.items.some((item) => isSubItemActive(item))) {
        return g.id;
      }
    }
    return menuGroups[0]?.id ?? "home";
  }, [menuGroups, isSubItemActive]);

  useEffect(() => {
    setOpenGroupId(activeGroupId);
  }, [activeGroupId]);

  const toggleGroup = (id: string) => {
    setOpenGroupId((prev) => {
      const next = prev === id ? null : id;
      if (next && typeof window !== "undefined") {
        requestAnimationFrame(() => {
          groupRefs.current[next]?.scrollIntoView({ block: "nearest", behavior: "smooth" });
        });
      }
      return next;
    });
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
      ? `Mixed (${menuContext.fullControlCount} Full · ${menuContext.collectionOnlyCount} Coll.)`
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
        boxShadow: "2px 0 20px rgba(0,0,0,0.25)",
      }}
    >
      <style>{`
        @keyframes majiSidebarSpin { to { transform: rotate(360deg); } }
      `}</style>

      <Suspense fallback={null}>
        <SearchParamsObserver onChange={setCurrentSearch} />
      </Suspense>

      {/* ── BRAND HEADER (Fixed height, never shrinks) ── */}
      <div
        style={{
          flexShrink: 0,
          padding: "16px 16px 14px",
          borderBottom: "1px solid rgba(255,255,255,0.09)",
        }}
      >
        <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", marginBottom: 11 }}>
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
                  lineHeight: 1.15,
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
                  marginTop: 1,
                }}
              >
                Property &amp; Utility Suite
              </div>
            </div>
          </Link>

          {onClose && (
            <button
              type="button"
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

        {/* Role & Contract Adaptation Pill */}
        <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", gap: 6 }}>
          <span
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
              flexShrink: 0,
            }}
          >
            {isAdmin ? "ADMIN" : isManager ? "MANAGER" : isOwner ? "OWNER" : isCaretaker ? "CARETAKER" : isTenant ? "TENANT" : user?.role || "USER"}
          </span>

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
                minWidth: 0,
              }}
            >
              {contractBadgeText}
            </Link>
          )}
        </div>
      </div>

      {/* ── SCROLLABLE ACCORDION NAVIGATION ── */}
      <nav
        aria-label="Main Menu"
        className="ml-sidebar-nav"
        style={{
          padding: "10px 10px 14px",
          display: "flex",
          flexDirection: "column",
          gap: 3,
        }}
      >
        {menuGroups.map((group) => {
          const isOpen = openGroupId === group.id;
          const hasActiveChild = group.items.some((it) => isSubItemActive(it));
          const GroupIcon = group.icon;

          return (
            <div
              key={group.id}
              ref={(el) => {
                groupRefs.current[group.id] = el;
              }}
              style={{
                flexShrink: 0,
                borderRadius: 11,
                background: isOpen ? "rgba(255,255,255,0.035)" : "transparent",
                transition: "background 0.16s ease",
              }}
            >
              <button
                type="button"
                aria-expanded={isOpen}
                onClick={() => toggleGroup(group.id)}
                className="ml-sidebar-group-btn"
                style={{
                  width: "100%",
                  display: "flex",
                  alignItems: "center",
                  gap: 10,
                  padding: "9px 11px",
                  borderRadius: 10,
                  border: hasActiveChild
                    ? "1px solid rgba(242, 169, 59, 0.28)"
                    : "1px solid transparent",
                  cursor: "pointer",
                  textAlign: "left",
                  background: hasActiveChild
                    ? "rgba(242, 169, 59, 0.14)"
                    : isOpen
                      ? "rgba(255,255,255,0.08)"
                      : "transparent",
                  color: hasActiveChild || isOpen ? "#FFFFFF" : "rgba(255,255,255,0.82)",
                  transition: "background 0.15s ease, color 0.15s ease, border-color 0.15s ease",
                }}
              >
                <span
                  style={{
                    color: hasActiveChild || isOpen ? "#F2A93B" : "rgba(255,255,255,0.74)",
                    display: "flex",
                    alignItems: "center",
                    justifyContent: "center",
                    flexShrink: 0,
                  }}
                >
                  <GroupIcon size={17} />
                </span>
                <span style={{ flex: 1, minWidth: 0 }}>
                  <span
                    style={{
                      display: "block",
                      fontSize: 13.5,
                      fontWeight: hasActiveChild || isOpen ? 700 : 600,
                      lineHeight: 1.25,
                      whiteSpace: "nowrap",
                      overflow: "hidden",
                      textOverflow: "ellipsis",
                    }}
                  >
                    {group.label}
                  </span>
                  {group.subtitle && (
                    <span
                      style={{
                        display: "block",
                        fontSize: 10,
                        lineHeight: 1.25,
                        color: "rgba(201, 214, 229, 0.68)",
                        marginTop: 2,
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
                      lineHeight: 1.2,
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
                <span
                  style={{
                    color: isOpen ? "#F2A93B" : "rgba(255,255,255,0.5)",
                    display: "flex",
                    alignItems: "center",
                    justifyContent: "center",
                    flexShrink: 0,
                  }}
                >
                  {isOpen ? <ChevronDown size={15} /> : <ChevronRight size={15} />}
                </span>
              </button>

              {isOpen && (
                <div
                  style={{
                    marginTop: 4,
                    marginBottom: 8,
                    marginLeft: 18,
                    paddingLeft: 10,
                    paddingRight: 4,
                    borderLeft: "1.5px solid rgba(242, 169, 59, 0.38)",
                    display: "flex",
                    flexDirection: "column",
                    gap: 2,
                  }}
                >
                  {group.items.map((item) => {
                    const active = isSubItemActive(item);
                    const isPending = pendingHref === item.href;
                    const Icon = item.icon;
                    return (
                      <Link
                        key={item.href}
                        href={item.href}
                        onClick={() => startNavigation(item.href, item.label, group.id)}
                        className="ml-sidebar-sublink"
                        style={{
                          display: "flex",
                          alignItems: "center",
                          gap: 9,
                          padding: "7px 10px",
                          minHeight: 33,
                          borderRadius: 8,
                          textDecoration: "none",
                          fontSize: 12.5,
                          lineHeight: 1.25,
                          fontWeight: active || isPending ? 700 : 500,
                          color: active || isPending ? "#FFFFFF" : "rgba(201, 214, 229, 0.82)",
                          background: active || isPending ? "rgba(255,255,255,0.14)" : "transparent",
                          borderLeft: active || isPending ? "3px solid #F2A93B" : "3px solid transparent",
                          transition: "background 0.14s ease, color 0.14s ease",
                          flexShrink: 0,
                        }}
                      >
                        <span style={{ display: "flex", alignItems: "center", flexShrink: 0, color: active ? "#F2A93B" : "inherit" }}>
                          <Icon size={14} />
                        </span>
                        <span
                          style={{
                            flex: 1,
                            minWidth: 0,
                            whiteSpace: "nowrap",
                            overflow: "hidden",
                            textOverflow: "ellipsis",
                          }}
                        >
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
                              flexShrink: 0,
                            }}
                          >
                            {item.badgeText}
                          </span>
                        )}
                        {isPending && (
                          <Loader2 size={13} style={{ flexShrink: 0, animation: "majiSidebarSpin 0.8s linear infinite" }} />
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

      {/* ── BOTTOM SECTION (Fixed height, never shrinks) ── */}
      <div
        style={{
          flexShrink: 0,
          padding: "10px 12px 12px",
          borderTop: "1px solid rgba(255,255,255,0.09)",
          background: "rgba(5, 19, 38, 0.35)",
        }}
      >
        <Link
          href="/dashboard/water/qr"
          onClick={() => onClose?.()}
          style={{
            display: "flex",
            alignItems: "center",
            justifyContent: "space-between",
            padding: "8px 11px",
            background: "rgba(255,255,255,0.07)",
            borderRadius: 10,
            border: "1px solid rgba(255,255,255,0.1)",
            textDecoration: "none",
            fontSize: 12,
            color: "rgba(255,255,255,0.78)",
            fontWeight: 600,
            marginBottom: 8,
            transition: "all 0.15s ease",
          }}
        >
          <div style={{ display: "flex", alignItems: "center", gap: 8, minWidth: 0 }}>
            <QrCode size={14} color="#F2A93B" style={{ flexShrink: 0 }} />
            <span style={{ whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>Resident Scan-to-Pay</span>
          </div>
          <ExternalLink size={12} style={{ flexShrink: 0 }} />
        </Link>

        {/* User Profile */}
        <div
          style={{
            display: "flex",
            alignItems: "center",
            gap: 10,
            padding: "9px 11px",
            background: "rgba(255,255,255,0.07)",
            borderRadius: 10,
            border: "1px solid rgba(255,255,255,0.1)",
          }}
        >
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
                color: "rgba(255,255,255,0.55)",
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
            type="button"
            onClick={handleLogout}
            title="Sign out"
            style={{
              background: "rgba(255,255,255,0.1)",
              border: "none",
              cursor: "pointer",
              padding: 7,
              borderRadius: 8,
              color: "rgba(255,255,255,0.7)",
              display: "flex",
              alignItems: "center",
              justifyContent: "center",
              flexShrink: 0,
            }}
          >
            <LogOut size={15} />
          </button>
        </div>
      </div>
    </aside>
  );
}
