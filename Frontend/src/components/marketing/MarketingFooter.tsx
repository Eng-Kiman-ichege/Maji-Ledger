import Link from "next/link";
import { BRAND_TOKENS, SITE_CONFIG } from "@/lib/marketing/siteConfig";

export default function MarketingFooter() {
  const footerLinks = [
    { href: "/", label: "Home" },
    { href: "/utility-billing", label: "Utility billing" },
    { href: "/property-management", label: "Property management" },
    { href: "/messaging", label: "Bulk SMS & airtime" },
    { href: "/privacy", label: "Privacy" },
  ];

  return (
    <footer
      style={{
        background: BRAND_TOKENS.deepNavy,
        borderTop: "1px solid rgba(255, 255, 255, 0.06)",
        color: BRAND_TOKENS.subMutedNavy,
        padding: "28px 24px",
      }}
    >
      <div
        style={{
          maxWidth: 1200,
          margin: "0 auto",
          display: "flex",
          alignItems: "center",
          justifyContent: "space-between",
          flexWrap: "wrap",
          gap: 16,
          fontSize: 13,
        }}
      >
        <div>
          <span style={{ color: "#FFFFFF", fontWeight: 600 }}>MajiLedger by SpaceKC</span>
          {" · "}
          <span>Rent, utilities and tenants in one place</span>
        </div>

        <div
          style={{
            display: "flex",
            alignItems: "center",
            flexWrap: "wrap",
            gap: 20,
          }}
        >
          {footerLinks.map((item) => (
            <Link
              key={item.href}
              href={item.href}
              style={{
                color: BRAND_TOKENS.subMutedNavy,
                textDecoration: "underline",
                textUnderlineOffset: "3px",
                minHeight: 44,
                display: "inline-flex",
                alignItems: "center",
              }}
            >
              {item.label}
            </Link>
          ))}
          <a
            href={`mailto:${SITE_CONFIG.contactEmail}`}
            style={{
              color: BRAND_TOKENS.subMutedNavy,
              textDecoration: "underline",
              textUnderlineOffset: "3px",
              minHeight: 44,
              display: "inline-flex",
              alignItems: "center",
            }}
          >
            {SITE_CONFIG.contactEmail}
          </a>
        </div>
      </div>
    </footer>
  );
}
