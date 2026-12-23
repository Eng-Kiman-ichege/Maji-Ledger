import type { Metadata } from "next";
import Link from "next/link";
import MarketingHeader from "@/components/marketing/MarketingHeader";
import MarketingFooter from "@/components/marketing/MarketingFooter";
import { BRAND_TOKENS, SITE_CONFIG } from "@/lib/marketing/siteConfig";

export const metadata: Metadata = {
  title: "Privacy Policy — MajiLedger by SpaceKC",
  description: "How MajiLedger by SpaceKC handles property, tenant, meter and contact data.",
};

export default function PrivacyPage() {
  return (
    <div style={{ minHeight: "100vh", background: BRAND_TOKENS.pageTint, color: BRAND_TOKENS.ink, display: "flex", flexDirection: "column" }}>
      <MarketingHeader activePath="/privacy" />

      <main style={{ flex: 1, maxWidth: 820, width: "100%", margin: "0 auto", padding: "56px 24px 80px" }}>
        <div
          style={{
            background: BRAND_TOKENS.surfaceCard,
            border: `1px solid ${BRAND_TOKENS.border}`,
            borderRadius: 18,
            padding: "40px 36px",
          }}
        >
          <div
            style={{
              fontSize: 13,
              fontWeight: 600,
              textTransform: "uppercase",
              letterSpacing: "0.08em",
              color: BRAND_TOKENS.amberText,
              marginBottom: 10,
            }}
          >
            Legal &amp; Privacy
          </div>
          <h1 className="ml-serif" style={{ fontSize: 38, fontWeight: 700, margin: "0 0 18px", lineHeight: 1.1 }}>
            Privacy Policy
          </h1>
          <p style={{ fontSize: 15, lineHeight: 1.7, color: BRAND_TOKENS.mutedLight }}>
            MajiLedger (operated by SpaceKC) collects only the details needed to provision your property account, verify phone numbers via one-time SMS passcodes, manage prepaid water vending and rent reconciliation, and schedule onboarding support.
          </p>
          <h2 style={{ fontSize: 18, fontWeight: 700, marginTop: 28, marginBottom: 8 }}>
            Information We Collect
          </h2>
          <p style={{ fontSize: 15, lineHeight: 1.7, color: BRAND_TOKENS.mutedLight }}>
            When you submit the Get Started form, we collect your name, role, verified phone number, email address, property location details (including optional map coordinates), and caretaker referral information where provided.
          </p>
          <h2 style={{ fontSize: 18, fontWeight: 700, marginTop: 24, marginBottom: 8 }}>
            Contact Us
          </h2>
          <p style={{ fontSize: 15, lineHeight: 1.7, color: BRAND_TOKENS.mutedLight }}>
            For privacy or data deletion requests, email{" "}
            <a href={`mailto:${SITE_CONFIG.contactEmail}`} style={{ color: BRAND_TOKENS.amberText, fontWeight: 600 }}>
              {SITE_CONFIG.contactEmail}
            </a>
            .
          </p>

          <div style={{ marginTop: 28 }}>
            <Link
              href="/get-started"
              style={{
                display: "inline-flex",
                alignItems: "center",
                background: BRAND_TOKENS.amber,
                color: BRAND_TOKENS.onAmber,
                fontWeight: 700,
                fontSize: 14,
                padding: "11px 20px",
                borderRadius: 10,
                textDecoration: "none",
                minHeight: 44,
              }}
            >
              Continue to Get Started Free
            </Link>
          </div>
        </div>
      </main>

      <MarketingFooter />
    </div>
  );
}
