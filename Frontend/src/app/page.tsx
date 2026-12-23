import type { Metadata } from "next";
import Link from "next/link";
import { Building2, Droplets, MessageSquare, Smartphone } from "lucide-react";
import MarketingHeader from "@/components/marketing/MarketingHeader";
import MarketingFooter from "@/components/marketing/MarketingFooter";
import LossCalculator from "@/components/marketing/LossCalculator";
import { PricingPlanCards, SectionHeader, StartCtaBand } from "@/components/marketing/MarketingBlocks";
import { BRAND_TOKENS, SITE_CONFIG } from "@/lib/marketing/siteConfig";

export const metadata: Metadata = {
  title: "MajiLedger by SpaceKC — Rent, Utilities and Tenants in One Place",
  description:
    "Prepaid water meters with M-Pesa top-ups, rent collection and tenant management, and bulk SMS & airtime for landlords, managers, agencies, caretakers and developers.",
};

export default function HomePage() {
  const startSteps = [
    { num: "01", title: "Sign up free", desc: "Add your building and units in minutes." },
    { num: "02", title: "Add your tenants", desc: "Names and phone numbers are enough to start." },
    { num: "03", title: "Tenants pay on M-Pesa", desc: "Rent and water, matched to each unit." },
    { num: "04", title: "Add meters when ready", desc: "Book a free site visit to go prepaid." },
  ];

  return (
    <div style={{ minHeight: "100vh", background: BRAND_TOKENS.surfaceBase, color: BRAND_TOKENS.ink }}>
      <MarketingHeader activePath="/" pricingHref="#pricing" />

      {/* ── HERO ── */}
      <section style={{ background: BRAND_TOKENS.navy, color: "#FFFFFF", padding: "76px 24px 88px" }}>
        <div
          style={{
            maxWidth: 1200,
            margin: "0 auto",
            display: "grid",
            gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 360px), 1fr))",
            gap: 44,
            alignItems: "center",
          }}
        >
          <div>
            <div
              style={{
                fontSize: 13,
                fontWeight: 600,
                textTransform: "uppercase",
                letterSpacing: "0.08em",
                color: BRAND_TOKENS.amber,
                marginBottom: 16,
              }}
            >
              Rent, utilities and tenants in one place
            </div>
            <h1
              className="ml-serif"
              style={{
                fontSize: "clamp(40px, 6vw, 68px)",
                fontWeight: 700,
                lineHeight: 1.04,
                letterSpacing: "-0.025em",
                margin: "0 0 22px",
                color: "#FFFFFF",
              }}
            >
              Stop chasing rent and water money.
            </h1>
            <p
              style={{
                fontSize: "clamp(16px, 2vw, 19px)",
                lineHeight: 1.6,
                color: BRAND_TOKENS.mutedNavy,
                margin: "0 0 32px",
                maxWidth: 520,
              }}
            >
              Tenants pay rent and top up water on M-Pesa. You get invoices, receipts and a monthly statement without lifting a pen.
            </p>
            <div style={{ display: "flex", gap: 14, flexWrap: "wrap", alignItems: "center", marginBottom: 22 }}>
              <Link
                href="/get-started"
                style={{
                  background: BRAND_TOKENS.amber,
                  color: BRAND_TOKENS.onAmber,
                  fontWeight: 700,
                  fontSize: 15,
                  padding: "13px 24px",
                  borderRadius: 12,
                  textDecoration: "none",
                  minHeight: 46,
                  display: "inline-flex",
                  alignItems: "center",
                }}
              >
                Get Started Free
              </Link>
              <a
                href="#pricing"
                style={{
                  background: "transparent",
                  border: `1.5px solid ${BRAND_TOKENS.outlineButton}`,
                  color: "#FFFFFF",
                  fontWeight: 600,
                  fontSize: 15,
                  padding: "12px 22px",
                  borderRadius: 12,
                  textDecoration: "none",
                  minHeight: 46,
                  display: "inline-flex",
                  alignItems: "center",
                }}
              >
                See pricing
              </a>
            </div>
            <div style={{ fontSize: 13, color: BRAND_TOKENS.subMutedNavy }}>
              No card, no contract &middot; Payments via M-Pesa &middot; Simple enough for anyone on site
            </div>
          </div>

          {/* Static Sample Panel */}
          <div
            style={{
              background: BRAND_TOKENS.panelNavy,
              border: "1px solid rgba(255,255,255,0.1)",
              borderRadius: 20,
              padding: "24px 24px",
              display: "flex",
              flexDirection: "column",
              gap: 14,
            }}
          >
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <span style={{ fontSize: 14, fontWeight: 600, color: "#FFFFFF" }}>December &middot; Block B</span>
              <span style={{ fontSize: 12, color: BRAND_TOKENS.subMutedNavy }}>Sample</span>
            </div>

            {/* Row 1 */}
            <div
              style={{
                background: "rgba(11, 37, 69, 0.55)",
                border: "1px solid rgba(255,255,255,0.08)",
                borderRadius: 14,
                padding: "16px 18px",
              }}
            >
              <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 10 }}>
                <span style={{ fontSize: 14, color: BRAND_TOKENS.mutedNavy }}>Rent collected</span>
                <strong style={{ fontSize: 15, color: "#FFFFFF" }}>22 of 24 units</strong>
              </div>
              <div style={{ height: 6, borderRadius: 999, background: "rgba(255,255,255,0.12)", overflow: "hidden", marginBottom: 8 }}>
                <div style={{ width: "91.6%", height: "100%", background: BRAND_TOKENS.amber, borderRadius: 999 }} />
              </div>
              <div style={{ fontSize: 12, color: BRAND_TOKENS.subMutedNavy }}>2 reminders sent automatically</div>
            </div>

            {/* Row 2 */}
            <div
              style={{
                background: "rgba(11, 37, 69, 0.55)",
                border: "1px solid rgba(255,255,255,0.08)",
                borderRadius: 14,
                padding: "16px 18px",
              }}
            >
              <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 6 }}>
                <span style={{ fontSize: 14, color: BRAND_TOKENS.mutedNavy }}>Water</span>
                <strong style={{ fontSize: 14, color: BRAND_TOKENS.successNavy }}>Prepaid &middot; reconciled</strong>
              </div>
              <div style={{ fontSize: 13, color: BRAND_TOKENS.subMutedNavy }}>Bought 412 m&sup3; &middot; Used 398 m&sup3;</div>
            </div>

            {/* Row 3 */}
            <div
              style={{
                background: "rgba(11, 37, 69, 0.55)",
                border: "1px solid rgba(255,255,255,0.08)",
                borderRadius: 14,
                padding: "14px 18px",
                display: "flex",
                justifyContent: "space-between",
                alignItems: "center",
              }}
            >
              <span style={{ fontSize: 14, color: BRAND_TOKENS.mutedNavy }}>Owner statement</span>
              <span
                style={{
                  border: `1px solid ${BRAND_TOKENS.amber}`,
                  color: BRAND_TOKENS.amber,
                  fontSize: 12,
                  fontWeight: 700,
                  padding: "4px 10px",
                  borderRadius: 999,
                }}
              >
                Ready &middot; PDF
              </span>
            </div>
          </div>
        </div>
      </section>

      {/* ── ONE PLATFORM ── */}
      <section className="ml-section" style={{ background: BRAND_TOKENS.surfaceBase }}>
        <div style={{ maxWidth: 1200, margin: "0 auto" }}>
          <SectionHeader
            eyebrow="One platform"
            headline="Everything your building needs, in one place."
          />

          <div
            style={{
              display: "grid",
              gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 260px), 1fr))",
              gap: 20,
            }}
          >
            {/* Card 1: Utility billing (dark featured card) */}
            <Link
              href="/utility-billing"
              style={{
                background: BRAND_TOKENS.navy,
                color: "#FFFFFF",
                borderRadius: 18,
                padding: "26px 24px",
                textDecoration: "none",
                display: "flex",
                flexDirection: "column",
                justifyContent: "space-between",
                gap: 20,
              }}
            >
              <div>
                <div style={{ color: BRAND_TOKENS.amber, marginBottom: 14 }}>
                  <Droplets size={22} />
                </div>
                <h3 className="ml-serif" style={{ fontSize: 22, fontWeight: 700, margin: "0 0 10px", color: "#FFFFFF" }}>
                  Utility billing
                </h3>
                <p style={{ margin: 0, fontSize: 14, lineHeight: 1.6, color: BRAND_TOKENS.mutedNavy }}>
                  Prepaid water meters, M-Pesa top-ups and automatic reconciliation. No upfront cost for meters.
                </p>
              </div>
              <div style={{ fontSize: 14, fontWeight: 700, color: BRAND_TOKENS.amber }}>
                Explore utility billing &rarr;
              </div>
            </Link>

            {/* Card 2: Property management */}
            <Link
              href="/property-management"
              style={{
                background: BRAND_TOKENS.surfaceCard,
                border: `1px solid ${BRAND_TOKENS.border}`,
                borderRadius: 18,
                padding: "26px 24px",
                textDecoration: "none",
                display: "flex",
                flexDirection: "column",
                justifyContent: "space-between",
                gap: 20,
              }}
            >
              <div>
                <div style={{ color: BRAND_TOKENS.ink, marginBottom: 14 }}>
                  <Building2 size={22} />
                </div>
                <h3 className="ml-serif" style={{ fontSize: 22, fontWeight: 700, margin: "0 0 10px", color: BRAND_TOKENS.ink }}>
                  Property management
                </h3>
                <p style={{ margin: 0, fontSize: 14, lineHeight: 1.6, color: BRAND_TOKENS.mutedLight }}>
                  Rent invoices, M-Pesa matching, arrears reminders, tenant records and monthly owner statements.
                </p>
              </div>
              <div style={{ fontSize: 14, fontWeight: 700, color: BRAND_TOKENS.amberText }}>
                Explore property management &rarr;
              </div>
            </Link>

            {/* Card 3: Bulk SMS */}
            <Link
              id="messaging"
              href="/messaging"
              style={{
                background: BRAND_TOKENS.surfaceCard,
                border: `1px solid ${BRAND_TOKENS.border}`,
                borderRadius: 18,
                padding: "26px 24px",
                textDecoration: "none",
                display: "flex",
                flexDirection: "column",
                justifyContent: "space-between",
                gap: 20,
              }}
            >
              <div>
                <div style={{ color: BRAND_TOKENS.ink, marginBottom: 14 }}>
                  <MessageSquare size={22} />
                </div>
                <h3 className="ml-serif" style={{ fontSize: 22, fontWeight: 700, margin: "0 0 10px", color: BRAND_TOKENS.ink }}>
                  Bulk SMS
                </h3>
                <p style={{ margin: 0, fontSize: 14, lineHeight: 1.6, color: BRAND_TOKENS.mutedLight }}>
                  Rent reminders, water-off notices and receipts to every tenant at once, under your building&apos;s name.
                </p>
              </div>
              <div style={{ fontSize: 14, fontWeight: 700, color: BRAND_TOKENS.amberText }}>
                Explore bulk SMS &rarr;
              </div>
            </Link>

            {/* Card 4: Bulk airtime */}
            <Link
              href="/messaging"
              style={{
                background: BRAND_TOKENS.surfaceCard,
                border: `1px solid ${BRAND_TOKENS.border}`,
                borderRadius: 18,
                padding: "26px 24px",
                textDecoration: "none",
                display: "flex",
                flexDirection: "column",
                justifyContent: "space-between",
                gap: 20,
              }}
            >
              <div>
                <div style={{ color: BRAND_TOKENS.ink, marginBottom: 14 }}>
                  <Smartphone size={22} />
                </div>
                <h3 className="ml-serif" style={{ fontSize: 22, fontWeight: 700, margin: "0 0 10px", color: BRAND_TOKENS.ink }}>
                  Bulk airtime
                </h3>
                <p style={{ margin: 0, fontSize: 14, lineHeight: 1.6, color: BRAND_TOKENS.mutedLight }}>
                  Send airtime to caretakers and staff, or reward tenants who pay on time.
                </p>
              </div>
              <div style={{ fontSize: 14, fontWeight: 700, color: BRAND_TOKENS.amberText }}>
                Explore bulk airtime &rarr;
              </div>
            </Link>

            {/* Card 5: Mooveinn Coming Soon */}
            <a
              href={SITE_CONFIG.mooveinnUrl}
              target="_blank"
              rel="noopener noreferrer"
              style={{
                background: BRAND_TOKENS.surfaceCard,
                border: `1.5px dashed ${BRAND_TOKENS.inputBorder}`,
                borderRadius: 18,
                padding: "26px 24px",
                textDecoration: "none",
                display: "flex",
                flexDirection: "column",
                justifyContent: "space-between",
                gap: 16,
              }}
            >
              <div>
                <span
                  style={{
                    display: "inline-block",
                    background: BRAND_TOKENS.cream,
                    color: BRAND_TOKENS.amberText,
                    fontSize: 11,
                    fontWeight: 700,
                    letterSpacing: "0.06em",
                    padding: "4px 9px",
                    borderRadius: 999,
                    textTransform: "uppercase",
                    marginBottom: 12,
                  }}
                >
                  Coming soon
                </span>
                <h3 className="ml-serif" style={{ fontSize: 22, fontWeight: 700, margin: "0 0 10px", color: BRAND_TOKENS.ink }}>
                  Mooveinn
                </h3>
                <p style={{ margin: 0, fontSize: 14, lineHeight: 1.6, color: BRAND_TOKENS.mutedLight }}>
                  Empty units listed automatically for verified house-hunters. If it says vacant, it is.
                </p>
              </div>
              <div style={{ fontSize: 14, fontWeight: 700, color: BRAND_TOKENS.amberText }}>
                mooveinn.com &rarr;
              </div>
            </a>
          </div>
        </div>
      </section>

      {/* ── STORY BAND ── */}
      <section className="ml-section" style={{ background: BRAND_TOKENS.deepNavy, color: "#FFFFFF" }}>
        <div
          style={{
            maxWidth: 1200,
            margin: "0 auto",
            display: "grid",
            gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))",
            gap: 40,
            alignItems: "center",
          }}
        >
          <div>
            <SectionHeader
              dark
              eyebrow="The last day of the month"
              headline="A torch, a notebook and a long list of who hasn't paid."
              subtext="Meter readings by hand. Rent sent to three different numbers. Tenants who weren't home. An invoice from the borehole that collections don't cover."
            />
          </div>

          <div
            style={{
              background: BRAND_TOKENS.surfaceCard,
              borderRadius: 18,
              padding: "28px 30px",
              color: BRAND_TOKENS.ink,
            }}
          >
            <h3 className="ml-serif" style={{ fontSize: 22, fontWeight: 700, margin: "0 0 18px", color: BRAND_TOKENS.ink }}>
              With MajiLedger&hellip;
            </h3>
            <div style={{ display: "flex", flexDirection: "column", gap: 14, fontSize: 15, lineHeight: 1.55, color: BRAND_TOKENS.mutedLight }}>
              <div>
                <strong style={{ color: BRAND_TOKENS.ink }}>Rent lands in one place,</strong> matched to the right unit.
              </div>
              <div>
                <strong style={{ color: BRAND_TOKENS.ink }}>Water is paid before it&apos;s used,</strong> so there&apos;s nothing to chase.
              </div>
              <div>
                <strong style={{ color: BRAND_TOKENS.ink }}>Reminders go out by themselves,</strong> politely.
              </div>
              <div>
                <strong style={{ color: BRAND_TOKENS.ink }}>Your statement is ready</strong> the moment the month closes.
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* ── COLLECTIONS CHECK CALCULATOR ── */}
      <section id="calculator" className="ml-section" style={{ background: BRAND_TOKENS.pageTint }}>
        <div style={{ maxWidth: 1200, margin: "0 auto" }}>
          <SectionHeader
            eyebrow="Collections check"
            headline="How much are you chasing every month?"
          />
          <LossCalculator variant="home" />
        </div>
      </section>

      {/* ── PRICING ── */}
      <section id="pricing" className="ml-section" style={{ background: BRAND_TOKENS.surfaceBase }}>
        <span id="free" />
        <div style={{ maxWidth: 1200, margin: "0 auto" }}>
          <SectionHeader
            eyebrow="Pricing"
            headline="Start free. Stay free on our meters."
          />
          <PricingPlanCards showPayAsYouGo />
        </div>
      </section>

      {/* ── BOTTOM CTA ── */}
      <StartCtaBand
        steps={startSteps}
        headline="Stop chasing rent and water money."
        subtext='Send us "HI" on WhatsApp to get started.'
        whatsappLabel="Send HI on WhatsApp"
        secondaryMode="whatsapp-and-call"
      />

      <MarketingFooter />
    </div>
  );
}
