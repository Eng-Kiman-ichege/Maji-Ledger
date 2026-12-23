import type { Metadata } from "next";
import Link from "next/link";
import MarketingHeader from "@/components/marketing/MarketingHeader";
import MarketingFooter from "@/components/marketing/MarketingFooter";
import { SectionHeader, StartCtaBand } from "@/components/marketing/MarketingBlocks";
import { BRAND_TOKENS, SITE_CONFIG } from "@/lib/marketing/siteConfig";

export const metadata: Metadata = {
  title: "Bulk SMS & Airtime — MajiLedger by SpaceKC",
  description:
    "Send branded SMS under your building or business name and top up airtime in bulk. Pay as you go via M-Pesa.",
};

export default function MessagingPage() {
  const landlordCases = [
    {
      dark: true,
      title: "Rent reminders",
      desc: "Sent before the due date and after, automatically, to only the units that owe.",
    },
    {
      dark: true,
      title: "Notices to the whole building",
      desc: "Water off, power works, gate changes, meetings. One message, everyone knows.",
    },
    {
      dark: true,
      title: "Receipts & balances",
      desc: "Every rent payment and water top-up confirmed by SMS under your building's name.",
    },
    {
      dark: false,
      title: "Maintenance updates",
      desc: "Tell a tenant when the plumber is coming and when the job is done.",
    },
    {
      dark: false,
      title: "Airtime for caretakers & staff",
      desc: "Top up your caretaker, guards and cleaners in one go, every month.",
    },
    {
      dark: false,
      title: "Reward on-time payers",
      desc: "Send a little airtime to tenants who pay early. Good tenants stay longer.",
    },
  ];

  const businessCases = [
    {
      title: "Fintechs, SACCOs & lenders",
      desc: "Repayment reminders, transaction alerts, one-time codes, airtime cashback.",
    },
    {
      title: "Schools",
      desc: "Fee reminders, closing dates and notices to every parent.",
    },
    {
      title: "Shops & SMEs",
      desc: "Offers, order updates and loyalty airtime for repeat customers.",
    },
    {
      title: "NGOs & field teams",
      desc: "Airtime for staff and volunteers, alerts to whole communities.",
    },
  ];

  const capabilities = [
    { title: "Your own sender name", desc: "Messages arrive from your building or business, not a random number." },
    { title: "Personalised messages", desc: "Each person's name, unit or balance filled in for you." },
    { title: "Schedule ahead", desc: "Write once, send on the right day and time." },
    { title: "Delivery reports", desc: "See who received each message and who didn't." },
    { title: "Top up via M-Pesa", desc: "Add credit in seconds. No contracts, no monthly fee." },
    { title: "API for developers", desc: "Send SMS and airtime from your own app or system." },
  ];

  return (
    <div style={{ minHeight: "100vh", background: BRAND_TOKENS.surfaceBase, color: BRAND_TOKENS.ink }}>
      <MarketingHeader activePath="/messaging" pricingHref="#pricing" />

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
              Bulk SMS &amp; airtime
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
              Reach everyone in one send.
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
              Send SMS under your own name and airtime to anyone, from one account. Made for landlords and property managers, and ready for any business.
            </p>
            <div style={{ display: "flex", gap: 14, flexWrap: "wrap", alignItems: "center", marginBottom: 22 }}>
              <Link
                href="/get-started?need=sms"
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
                Top up &amp; send
              </Link>
              <a
                href="#business"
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
                For businesses
              </a>
            </div>
            <div style={{ fontSize: 13, color: BRAND_TOKENS.subMutedNavy }}>
              Top up via M-Pesa &middot; Pay only for what you send &middot; Delivery reports on every message
            </div>
          </div>

          {/* Static Sample SMS Composer */}
          <div
            style={{
              background: BRAND_TOKENS.panelNavy,
              border: "1px solid rgba(255,255,255,0.1)",
              borderRadius: 20,
              padding: "24px 24px",
              display: "flex",
              flexDirection: "column",
              gap: 12,
            }}
          >
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <span style={{ fontSize: 14, fontWeight: 600, color: "#FFFFFF" }}>New message</span>
              <span style={{ fontSize: 12, color: BRAND_TOKENS.subMutedNavy }}>Sample</span>
            </div>

            <div style={{ background: "rgba(11, 37, 69, 0.55)", borderRadius: 10, padding: "11px 14px", display: "flex", justifyContent: "space-between", fontSize: 13 }}>
              <span style={{ color: BRAND_TOKENS.subMutedNavy }}>From</span>
              <strong style={{ color: "#FFFFFF" }}>BLOCK-B</strong>
            </div>

            <div style={{ background: "rgba(11, 37, 69, 0.55)", borderRadius: 10, padding: "11px 14px", display: "flex", justifyContent: "space-between", fontSize: 13 }}>
              <span style={{ color: BRAND_TOKENS.subMutedNavy }}>To</span>
              <strong style={{ color: "#FFFFFF" }}>All tenants &middot; 24</strong>
            </div>

            <div style={{ background: "rgba(11, 37, 69, 0.55)", borderRadius: 12, padding: "14px 14px", fontSize: 13, lineHeight: 1.55, color: "#FFFFFF" }}>
              Hi <span style={{ background: "rgba(242,169,59,0.22)", color: BRAND_TOKENS.amber, padding: "1px 6px", borderRadius: 4 }}>&#123;name&#125;</span>, water will be off tomorrow 9am–12pm for tank cleaning. Sorry for the inconvenience. &mdash; Caretaker
            </div>

            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginTop: 4 }}>
              <span style={{ fontSize: 12, color: BRAND_TOKENS.subMutedNavy }}>
                24 SMS &middot; {SITE_CONFIG.smsRateLabel}
              </span>
              <Link
                href="/get-started?need=sms"
                style={{
                  background: BRAND_TOKENS.amber,
                  color: BRAND_TOKENS.onAmber,
                  fontWeight: 700,
                  fontSize: 13,
                  padding: "9px 16px",
                  borderRadius: 10,
                  textDecoration: "none",
                }}
              >
                Send now
              </Link>
            </div>
          </div>
        </div>
      </section>

      {/* ── LANDLORD USE CASES ── */}
      <section className="ml-section" style={{ background: BRAND_TOKENS.surfaceBase }}>
        <div style={{ maxWidth: 1200, margin: "0 auto" }}>
          <SectionHeader
            eyebrow="For landlords & property managers"
            headline="Every tenant told, every time. Without a single phone call."
            subtext="Built into MajiLedger, so your tenant list is already there. Pick a building, a floor or one unit, and send."
          />

          <div
            style={{
              display: "grid",
              gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 260px), 1fr))",
              gap: 18,
            }}
          >
            {landlordCases.map((c) => (
              <div
                key={c.title}
                style={{
                  background: c.dark ? BRAND_TOKENS.ink : "#FFFFFF",
                  color: c.dark ? "#FFFFFF" : BRAND_TOKENS.ink,
                  border: c.dark ? "none" : `1px solid ${BRAND_TOKENS.border}`,
                  borderRadius: 16,
                  padding: "24px 22px",
                }}
              >
                <h3 style={{ fontSize: 17, fontWeight: 700, margin: "0 0 10px" }}>{c.title}</h3>
                <p style={{ margin: 0, fontSize: 14, lineHeight: 1.55, color: c.dark ? BRAND_TOKENS.mutedNavy : BRAND_TOKENS.mutedLight }}>
                  {c.desc}
                </p>
              </div>
            ))}
          </div>
        </div>
      </section>

      {/* ── ANY BUSINESS ── */}
      <section id="business" className="ml-section" style={{ background: BRAND_TOKENS.pageTint }}>
        <div style={{ maxWidth: 1200, margin: "0 auto" }}>
          <SectionHeader
            eyebrow="For any business"
            headline="Not a landlord? It works for you too."
          />

          <div
            style={{
              display: "grid",
              gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 240px), 1fr))",
              gap: 18,
            }}
          >
            {businessCases.map((b) => (
              <div
                key={b.title}
                style={{
                  background: BRAND_TOKENS.surfaceCard,
                  border: `1px solid ${BRAND_TOKENS.border}`,
                  borderRadius: 16,
                  padding: "24px 22px",
                }}
              >
                <h3 style={{ fontSize: 16, fontWeight: 700, margin: "0 0 10px", color: BRAND_TOKENS.ink }}>{b.title}</h3>
                <p style={{ margin: 0, fontSize: 14, lineHeight: 1.55, color: BRAND_TOKENS.mutedLight }}>{b.desc}</p>
              </div>
            ))}
          </div>
        </div>
      </section>

      {/* ── CAPABILITIES ── */}
      <section className="ml-section" style={{ background: BRAND_TOKENS.surfaceBase }}>
        <div style={{ maxWidth: 1200, margin: "0 auto" }}>
          <h2
            className="ml-serif"
            style={{
              fontSize: "clamp(28px, 4vw, 40px)",
              fontWeight: 700,
              color: BRAND_TOKENS.ink,
              margin: "0 0 36px",
              lineHeight: 1.15,
            }}
          >
            Everything you need to send with confidence.
          </h2>

          <div
            style={{
              display: "grid",
              gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 250px), 1fr))",
              gap: 28,
            }}
          >
            {capabilities.map((cap) => (
              <div key={cap.title}>
                <h3 style={{ fontSize: 16, fontWeight: 700, color: BRAND_TOKENS.ink, margin: "0 0 8px" }}>
                  {cap.title}
                </h3>
                <p style={{ margin: 0, fontSize: 14, lineHeight: 1.55, color: BRAND_TOKENS.mutedLight }}>
                  {cap.desc}
                </p>
              </div>
            ))}
          </div>
        </div>
      </section>

      {/* ── MESSAGING PRICING ── */}
      <section id="pricing" className="ml-section" style={{ background: BRAND_TOKENS.pageTint }}>
        <span id="free" />
        <div style={{ maxWidth: 1200, margin: "0 auto", display: "flex", flexDirection: "column", gap: 20 }}>
          <h2
            className="ml-serif"
            style={{
              fontSize: "clamp(28px, 4vw, 40px)",
              fontWeight: 700,
              color: BRAND_TOKENS.ink,
              margin: "0 0 12px",
            }}
          >
            Pay only for what you send.
          </h2>

          <div
            style={{
              display: "grid",
              gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 300px), 1fr))",
              gap: 20,
            }}
          >
            <div style={{ background: BRAND_TOKENS.surfaceBase, border: `1px solid ${BRAND_TOKENS.border}`, borderRadius: 18, padding: "28px 28px" }}>
              <span
                style={{
                  display: "inline-block",
                  background: BRAND_TOKENS.cream,
                  color: BRAND_TOKENS.amberText,
                  fontSize: 11,
                  fontWeight: 700,
                  letterSpacing: "0.06em",
                  padding: "5px 10px",
                  borderRadius: 999,
                  textTransform: "uppercase",
                  marginBottom: 14,
                }}
              >
                Bulk SMS
              </span>
              <h3 className="ml-serif" style={{ fontSize: 28, fontWeight: 700, color: BRAND_TOKENS.ink, margin: "0 0 8px" }}>
                {SITE_CONFIG.smsRateLabel}
              </h3>
              <p style={{ margin: 0, fontSize: 14, color: BRAND_TOKENS.mutedLight }}>
                Lower rates for larger volumes. Sender name setup: {SITE_CONFIG.senderSetupFeeLabel}.
              </p>
            </div>

            <div style={{ background: BRAND_TOKENS.surfaceBase, border: `1px solid ${BRAND_TOKENS.border}`, borderRadius: 18, padding: "28px 28px" }}>
              <span
                style={{
                  display: "inline-block",
                  background: BRAND_TOKENS.cream,
                  color: BRAND_TOKENS.amberText,
                  fontSize: 11,
                  fontWeight: 700,
                  letterSpacing: "0.06em",
                  padding: "5px 10px",
                  borderRadius: 999,
                  textTransform: "uppercase",
                  marginBottom: 14,
                }}
              >
                Bulk airtime
              </span>
              <h3 className="ml-serif" style={{ fontSize: 28, fontWeight: 700, color: BRAND_TOKENS.ink, margin: "0 0 8px" }}>
                {SITE_CONFIG.airtimeFeeLabel}
              </h3>
              <p style={{ margin: 0, fontSize: 14, color: BRAND_TOKENS.mutedLight }}>
                Send to any network, one person or thousands at once.
              </p>
            </div>
          </div>

          <div style={{ background: BRAND_TOKENS.navy, borderRadius: 18, padding: "26px 28px", color: "#FFFFFF" }}>
            <span
              style={{
                display: "inline-block",
                background: BRAND_TOKENS.amber,
                color: BRAND_TOKENS.onAmber,
                fontSize: 11,
                fontWeight: 700,
                letterSpacing: "0.06em",
                padding: "5px 10px",
                borderRadius: 999,
                textTransform: "uppercase",
                marginBottom: 12,
              }}
            >
              MajiLedger landlords
            </span>
            <h3 className="ml-serif" style={{ fontSize: 24, fontWeight: 700, margin: "0 0 6px" }}>
              Receipts included
            </h3>
            <p style={{ margin: 0, fontSize: 14, color: BRAND_TOKENS.mutedNavy }}>
              Rent and water receipts to tenants come with your MajiLedger plan. Pay as you go for everything else.
            </p>
          </div>
        </div>
      </section>

      {/* ── BOTTOM CTA ── */}
      <StartCtaBand
        headline="Your first message is a minute away."
        subtext="Top up via M-Pesa and send, or talk to us about volumes and the API."
        primaryButtonLabel="Top up & send"
        primaryButtonHref="/get-started?need=sms"
        whatsappLabel="Talk to us on WhatsApp"
        secondaryMode="get-started-and-whatsapp"
      />

      <MarketingFooter />
    </div>
  );
}
