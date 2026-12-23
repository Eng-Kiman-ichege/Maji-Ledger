import type { Metadata } from "next";
import Link from "next/link";
import MarketingHeader from "@/components/marketing/MarketingHeader";
import MarketingFooter from "@/components/marketing/MarketingFooter";
import PropertyStatementCard from "@/components/marketing/PropertyStatementCard";
import {
  FourFeatureListGrid,
  SectionHeader,
  StartCtaBand,
} from "@/components/marketing/MarketingBlocks";
import { BRAND_TOKENS, SITE_CONFIG } from "@/lib/marketing/siteConfig";

export const metadata: Metadata = {
  title: "Property Management — MajiLedger by SpaceKC",
  description:
    "Rent invoices, automatic M-Pesa unit matching, arrears reminders, tenant records, maintenance tracking and monthly owner statements.",
};

export default function PropertyManagementPage() {
  const janUnits = [
    { unit: "B1", amount: "KES 15,000", status: "Paid", statusColor: BRAND_TOKENS.successNavy },
    { unit: "B2", amount: "KES 15,000", status: "Paid", statusColor: BRAND_TOKENS.successNavy },
    { unit: "B3", amount: "KES 12,000", status: "3 days late · reminded", statusColor: BRAND_TOKENS.amber },
    { unit: "B4", amount: "KES 15,000", status: "Paid", statusColor: BRAND_TOKENS.successNavy },
  ];

  const maintenanceSample = [
    { label: "A2 · Kitchen tap leaking", badge: "Fixed", bg: "var(--ml-success-bg)", color: BRAND_TOKENS.successLight },
    { label: "B6 · Door lock stuck", badge: "Caretaker on it", bg: BRAND_TOKENS.cream, color: BRAND_TOKENS.amberText },
    { label: "C1 · Bulb out, stairway", badge: "New", bg: BRAND_TOKENS.surfaceSoft, color: BRAND_TOKENS.ink },
  ];

  return (
    <div style={{ minHeight: "100vh", background: BRAND_TOKENS.surfaceBase, color: BRAND_TOKENS.ink }}>
      <MarketingHeader activePath="/property-management" pricingHref="#pricing" />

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
              MajiLedger Property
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
              Rent in. Receipts out. No chasing.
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
              Invoices go out by themselves, M-Pesa payments match to the right unit, and late payers get a polite reminder. You just read the statement.
            </p>
            <div style={{ display: "flex", gap: 14, flexWrap: "wrap", alignItems: "center" }}>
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
                href="#start"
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
                Book a demo
              </a>
            </div>
          </div>

          {/* Static Sample Panel */}
          <div
            style={{
              background: BRAND_TOKENS.panelNavy,
              border: "1px solid rgba(255,255,255,0.1)",
              borderRadius: 20,
              padding: "24px 24px",
            }}
          >
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 14 }}>
              <span style={{ fontSize: 14, fontWeight: 600, color: "#FFFFFF" }}>January rent &middot; Block B</span>
              <span style={{ fontSize: 12, color: BRAND_TOKENS.subMutedNavy }}>Sample</span>
            </div>

            <div style={{ display: "flex", flexDirection: "column" }}>
              {janUnits.map((u, idx) => (
                <div
                  key={u.unit}
                  style={{
                    display: "flex",
                    justifyContent: "space-between",
                    alignItems: "center",
                    padding: "12px 0",
                    borderBottom: idx === janUnits.length - 1 ? "none" : "1px solid rgba(255,255,255,0.08)",
                    fontSize: 14,
                  }}
                >
                  <span style={{ color: "#FFFFFF", fontWeight: 500 }}>
                    {u.unit} &middot; {u.amount}
                  </span>
                  <span style={{ color: u.statusColor, fontWeight: 600, fontSize: 13 }}>{u.status}</span>
                </div>
              ))}
            </div>
          </div>
        </div>
      </section>

      {/* ── ALTERNATING FEATURE ROWS ── */}
      <section className="ml-section" style={{ background: BRAND_TOKENS.surfaceBase }}>
        <div style={{ maxWidth: 1200, margin: "0 auto", display: "flex", flexDirection: "column", gap: 72 }}>
          {/* Row A */}
          <div
            style={{
              display: "grid",
              gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))",
              gap: 44,
              alignItems: "center",
            }}
          >
            <div>
              <SectionHeader
                eyebrow="Invoices & M-Pesa matching"
                headline='No more "who sent this KES 15,000?"'
                subtext="Every tenant gets their invoice by SMS or WhatsApp with your PayBill and their unit as the account number. Payments land matched to the right unit, and a receipt goes back automatically."
              />
            </div>

            <div
              style={{
                background: BRAND_TOKENS.pageTint,
                border: `1px solid ${BRAND_TOKENS.border}`,
                borderRadius: 18,
                padding: "24px 22px",
                display: "flex",
                flexDirection: "column",
                gap: 14,
              }}
            >
              <div
                style={{
                  alignSelf: "flex-start",
                  maxWidth: "85%",
                  background: BRAND_TOKENS.surfaceCard,
                  border: `1px solid ${BRAND_TOKENS.border}`,
                  borderRadius: 14,
                  padding: "14px 16px",
                  fontSize: 13,
                  lineHeight: 1.5,
                  color: BRAND_TOKENS.ink,
                }}
              >
                Hi Jane, your January rent for B4 is KES 15,000. Pay via {SITE_CONFIG.samplePaybillLabel}, account B4. Thank you.
              </div>
              <div
                style={{
                  alignSelf: "flex-end",
                  maxWidth: "85%",
                  background: BRAND_TOKENS.navy,
                  borderRadius: 14,
                  padding: "14px 16px",
                  fontSize: 13,
                  lineHeight: 1.5,
                  color: "#FFFFFF",
                }}
              >
                Received KES 15,000 for B4. Receipt RX-0142. Balance KES 0.
              </div>
              <div style={{ textAlign: "center", fontSize: 12, color: BRAND_TOKENS.mutedLight }}>
                Sample messages
              </div>
            </div>
          </div>

          {/* Row B */}
          <div
            style={{
              display: "grid",
              gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))",
              gap: 44,
              alignItems: "center",
            }}
          >
            <PropertyStatementCard />
            <div>
              <SectionHeader
                eyebrow="Statements & arrears"
                headline="Know where every shilling went."
                subtext="Rent, water and expenses in one monthly statement, ready the moment the month closes. Arrears are tracked by unit and days late, with reminders that go out on their own."
              />
            </div>
          </div>

          {/* Row C */}
          <div
            style={{
              display: "grid",
              gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))",
              gap: 44,
              alignItems: "center",
            }}
          >
            <div>
              <SectionHeader
                eyebrow="Tenants & maintenance"
                headline="Every tenant, lease and leaking tap in one place."
                subtext="Tenant records, digital leases signed on a phone, move-in and move-out photo checklists, and maintenance requests tenants send by SMS or WhatsApp."
              />
            </div>

            <div
              style={{
                background: BRAND_TOKENS.pageTint,
                border: `1px solid ${BRAND_TOKENS.border}`,
                borderRadius: 18,
                padding: "22px 22px",
                display: "flex",
                flexDirection: "column",
                gap: 10,
              }}
            >
              <div style={{ fontSize: 15, fontWeight: 700, color: BRAND_TOKENS.ink, marginBottom: 4 }}>
                Maintenance requests
              </div>
              {maintenanceSample.map((m) => (
                <div
                  key={m.label}
                  style={{
                    background: BRAND_TOKENS.surfaceCard,
                    border: `1px solid ${BRAND_TOKENS.border}`,
                    borderRadius: 12,
                    padding: "12px 14px",
                    display: "flex",
                    justifyContent: "space-between",
                    alignItems: "center",
                    gap: 10,
                  }}
                >
                  <span style={{ fontSize: 14, color: BRAND_TOKENS.ink }}>{m.label}</span>
                  <span
                    style={{
                      background: m.bg,
                      color: m.color,
                      fontSize: 12,
                      fontWeight: 700,
                      padding: "4px 10px",
                      borderRadius: 999,
                      whiteSpace: "nowrap",
                    }}
                  >
                    {m.badge}
                  </span>
                </div>
              ))}
              <div style={{ textAlign: "center", fontSize: 12, color: BRAND_TOKENS.mutedLight, marginTop: 4 }}>
                Sample
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* ── PRICING & ADD-ON STRIP ── */}
      <section id="pricing" className="ml-section" style={{ background: BRAND_TOKENS.pageTint }}>
        <span id="free" />
        <div style={{ maxWidth: 1200, margin: "0 auto", display: "flex", flexDirection: "column", gap: 24 }}>
          <SectionHeader
            eyebrow="Pricing"
            headline="Free up to 100 units. No card, no contract."
            subtext="On MajiLedger meters? Everything is free, with no unit limit."
          />

          <FourFeatureListGrid />

          {/* Pay-as-you-go Add-on Strip */}
          <div
            style={{
              background: BRAND_TOKENS.surfaceCard,
              border: `1px solid ${BRAND_TOKENS.border}`,
              borderRadius: 18,
              padding: "24px 28px",
              display: "flex",
              justifyContent: "space-between",
              alignItems: "center",
              flexWrap: "wrap",
              gap: 16,
            }}
          >
            <div>
              <h3 style={{ fontSize: 18, fontWeight: 700, color: BRAND_TOKENS.ink, margin: "0 0 6px" }}>
                Add-ons: Bulk SMS &amp; bulk airtime
              </h3>
              <p style={{ margin: 0, fontSize: 14, color: BRAND_TOKENS.mutedLight }}>
                Message every tenant under your building&apos;s name, or send airtime to staff. Pay only for what you send: {SITE_CONFIG.smsRateLabel}.
              </p>
            </div>
            <span
              style={{
                background: BRAND_TOKENS.surfaceSoft,
                color: BRAND_TOKENS.ink,
                fontSize: 11,
                fontWeight: 700,
                letterSpacing: "0.06em",
                padding: "6px 12px",
                borderRadius: 999,
                textTransform: "uppercase",
              }}
            >
              Pay as you go
            </span>
          </div>
        </div>
      </section>

      {/* ── BOTTOM START CTA ── */}
      <StartCtaBand
        headline="Stop chasing rent."
        subtext='Start free today, or send "HI" on WhatsApp and we&apos;ll set you up.'
        primaryButtonLabel="Get Started Free"
        primaryButtonHref="/get-started"
        whatsappLabel="Send HI on WhatsApp"
        secondaryMode="get-started-and-whatsapp"
      />

      <MarketingFooter />
    </div>
  );
}
