"use client";

import { useState } from "react";
import Link from "next/link";
import { Menu, X } from "lucide-react";
import { BRAND_TOKENS } from "@/lib/marketing/siteConfig";
import ThemeSwitcher from "@/components/ui/ThemeSwitcher";

interface MarketingHeaderProps {
  activePath?: "/" | "/utility-billing" | "/property-management" | "/messaging" | "/privacy" | "/get-started";
  pricingHref?: string;
  minimal?: boolean;
}

export function BrandLogo() {
  return (
    <Link
      href="/"
      style={{
        display: "inline-flex",
        alignItems: "center",
        gap: 10,
        textDecoration: "none",
        minHeight: 44,
        flexShrink: 0,
      }}
    >
      <span
        style={{
          width: 34,
          height: 34,
          borderRadius: "50%",
          background: BRAND_TOKENS.amber,
          display: "inline-flex",
          alignItems: "center",
          justifyContent: "center",
          flexShrink: 0,
        }}
        aria-hidden="true"
      >
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none">
          <path
            d="M12 2.5C12 2.5 5.5 10.6 5.5 15.2a6.5 6.5 0 0 0 13 0C18.5 10.6 12 2.5 12 2.5Z"
            fill={BRAND_TOKENS.onAmber}
          />
        </svg>
      </span>
      <span
        className="ml-serif"
        style={{
          fontSize: 20,
          fontWeight: 700,
          color: "#FFFFFF",
          letterSpacing: "-0.02em",
          lineHeight: 1,
        }}
      >
        MajiLedger
      </span>
    </Link>
  );
}

export default function MarketingHeader({
  activePath = "/",
  pricingHref = "/#pricing",
  minimal = false,
}: MarketingHeaderProps) {
  const [mobileOpen, setMobileOpen] = useState(false);

  const navLinks = [
    { href: "/utility-billing", label: "Utility billing" },
    { href: "/property-management", label: "Property management" },
    { href: "/messaging", label: "Bulk SMS & airtime" },
    { href: pricingHref, label: "Pricing" },
    { href: "/login", label: "Sign in" },
  ];

  return (
    <header
      style={{
        background: BRAND_TOKENS.navy,
        borderBottom: "1px solid rgba(255, 255, 255, 0.08)",
        position: "sticky",
        top: 0,
        zIndex: 60,
      }}
    >
      <div
        style={{
          maxWidth: 1200,
          margin: "0 auto",
          padding: "12px 24px",
          display: "flex",
          alignItems: "center",
          justifyContent: "space-between",
          gap: 16,
        }}
      >
        <BrandLogo />

        {minimal ? (
          <div style={{ display: "inline-flex", alignItems: "center", gap: 12 }}>
            <ThemeSwitcher variant="on-navy" />
            <Link
              href="/"
              style={{
                color: BRAND_TOKENS.mutedNavy,
                textDecoration: "none",
                fontSize: 14,
                fontWeight: 500,
                display: "inline-flex",
                alignItems: "center",
                minHeight: 44,
                padding: "0 8px",
              }}
            >
              &larr; Back to site
            </Link>
          </div>
        ) : (
          <>
            <nav className="ml-desktop-nav" aria-label="Primary navigation">
              {navLinks.map((item) => {
                const isCurrent = item.href === activePath;
                return (
                  <Link
                    key={item.label}
                    href={item.href}
                    style={{
                      color: isCurrent ? "#FFFFFF" : BRAND_TOKENS.mutedNavy,
                      fontWeight: isCurrent ? 700 : 500,
                      fontSize: 14,
                      textDecoration: "none",
                      whiteSpace: "nowrap",
                      minHeight: 44,
                      display: "inline-flex",
                      alignItems: "center",
                      transition: "color 0.15s ease",
                    }}
                  >
                    {item.label}
                  </Link>
                );
              })}

              <ThemeSwitcher variant="on-navy" />

              <Link
                href="/get-started"
                style={{
                  background: BRAND_TOKENS.amber,
                  color: BRAND_TOKENS.onAmber,
                  fontWeight: 700,
                  fontSize: 14,
                  padding: "10px 18px",
                  borderRadius: 10,
                  textDecoration: "none",
                  whiteSpace: "nowrap",
                  minHeight: 44,
                  display: "inline-flex",
                  alignItems: "center",
                  boxShadow: "0 2px 10px rgba(242, 169, 59, 0.25)",
                }}
              >
                Get Started Free
              </Link>
            </nav>

            <div className="ml-mobile-toggle" style={{ alignItems: "center", gap: 8 }}>
              <ThemeSwitcher variant="on-navy" compact />
              <button
                type="button"
                aria-label={mobileOpen ? "Close menu" : "Open menu"}
                aria-expanded={mobileOpen}
                onClick={() => setMobileOpen((prev) => !prev)}
                style={{
                  background: "rgba(255,255,255,0.08)",
                  border: "1px solid rgba(255,255,255,0.16)",
                  borderRadius: 10,
                  color: "#FFFFFF",
                  minWidth: 44,
                  minHeight: 44,
                  display: "inline-flex",
                  alignItems: "center",
                  justifyContent: "center",
                  cursor: "pointer",
                }}
              >
                {mobileOpen ? <X size={20} /> : <Menu size={20} />}
              </button>
            </div>
          </>
        )}
      </div>

      {!minimal && mobileOpen && (
        <div
          className="ml-mobile-drawer"
          style={{
            background: BRAND_TOKENS.deepNavy,
            borderTop: "1px solid rgba(255,255,255,0.08)",
            padding: "12px 24px 20px",
          }}
        >
          <div style={{ display: "flex", flexDirection: "column", gap: 4 }}>
            {navLinks.map((item) => {
              const isCurrent = item.href === activePath;
              return (
                <Link
                  key={item.label}
                  href={item.href}
                  onClick={() => setMobileOpen(false)}
                  style={{
                    color: isCurrent ? "#FFFFFF" : BRAND_TOKENS.mutedNavy,
                    fontWeight: isCurrent ? 700 : 500,
                    fontSize: 15,
                    textDecoration: "none",
                    minHeight: 44,
                    display: "flex",
                    alignItems: "center",
                    padding: "4px 0",
                    borderBottom: "1px solid rgba(255,255,255,0.06)",
                  }}
                >
                  {item.label}
                </Link>
              );
            })}
            <Link
              href="/get-started"
              onClick={() => setMobileOpen(false)}
              style={{
                marginTop: 12,
                background: BRAND_TOKENS.amber,
                color: BRAND_TOKENS.onAmber,
                fontWeight: 700,
                fontSize: 15,
                borderRadius: 12,
                textDecoration: "none",
                minHeight: 46,
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
              }}
            >
              Get Started Free
            </Link>
          </div>
        </div>
      )}
    </header>
  );
}
