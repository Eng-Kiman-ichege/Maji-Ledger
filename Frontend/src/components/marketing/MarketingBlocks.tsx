import Link from "next/link";
import { BRAND_TOKENS, SITE_CONFIG, getSupportCallAction, getWhatsAppHref } from "@/lib/marketing/siteConfig";

interface SectionHeaderProps {
  eyebrow: string;
  headline: string;
  subtext?: string;
  dark?: boolean;
  maxWidth?: number;
}

export function SectionHeader({ eyebrow, headline, subtext, dark = false, maxWidth = 680 }: SectionHeaderProps) {
  return (
    <div style={{ maxWidth, marginBottom: 40 }}>
      <div
        style={{
          fontSize: 13,
          fontWeight: 600,
          textTransform: "uppercase",
          letterSpacing: "0.08em",
          color: dark ? BRAND_TOKENS.amber : BRAND_TOKENS.amberText,
          marginBottom: 10,
        }}
      >
        {eyebrow}
      </div>
      <h2
        className="ml-serif"
        style={{
          fontSize: "clamp(30px, 4.4vw, 44px)",
          fontWeight: 700,
          lineHeight: 1.1,
          letterSpacing: "-0.02em",
          color: dark ? "#FFFFFF" : BRAND_TOKENS.ink,
          margin: 0,
        }}
      >
        {headline}
      </h2>
      {subtext && (
        <p
          style={{
            marginTop: 14,
            marginBottom: 0,
            fontSize: 17,
            lineHeight: 1.6,
            color: dark ? BRAND_TOKENS.mutedNavy : BRAND_TOKENS.mutedLight,
          }}
        >
          {subtext}
        </p>
      )}
    </div>
  );
}

export function PricingPlanCards({ showPayAsYouGo = true }: { showPayAsYouGo?: boolean }) {
  return (
    <div style={{ display: "flex", flexDirection: "column", gap: 20 }}>
      <div
        style={{
          display: "grid",
          gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 300px), 1fr))",
          gap: 20,
        }}
      >
        {/* Free Plan */}
        <div
          style={{
            background: BRAND_TOKENS.surfaceCard,
            border: `1px solid ${BRAND_TOKENS.border}`,
            borderRadius: 18,
            padding: "28px 28px",
          }}
        >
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
              marginBottom: 16,
            }}
          >
            Free plan
          </span>
          <h3
            className="ml-serif"
            style={{
              fontSize: 26,
              fontWeight: 700,
              color: BRAND_TOKENS.ink,
              margin: "0 0 10px",
              lineHeight: 1.15,
            }}
          >
            Free up to 100 units
          </h3>
          <p style={{ margin: 0, fontSize: 15, lineHeight: 1.6, color: BRAND_TOKENS.mutedLight }}>
            All property management tools: rent invoices, receipts, arrears, statements, tenant records and the phone readings app.
          </p>
        </div>

        {/* With MajiLedger Meters */}
        <div
          style={{
            background: BRAND_TOKENS.navy,
            borderRadius: 18,
            padding: "28px 28px",
            color: "#FFFFFF",
          }}
        >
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
              marginBottom: 16,
            }}
          >
            With MajiLedger meters
          </span>
          <h3
            className="ml-serif"
            style={{
              fontSize: 26,
              fontWeight: 700,
              color: "#FFFFFF",
              margin: "0 0 10px",
              lineHeight: 1.15,
            }}
          >
            Everything free, no unit limit
          </h3>
          <p style={{ margin: 0, fontSize: 15, lineHeight: 1.6, color: BRAND_TOKENS.mutedNavy }}>
            Prepaid meters at no upfront cost, plus the full suite for any size of building.
          </p>
        </div>
      </div>

      {showPayAsYouGo && (
        <div
          style={{
            background: BRAND_TOKENS.surfaceCard,
            border: `1px solid ${BRAND_TOKENS.border}`,
            borderRadius: 18,
            padding: "24px 28px",
          }}
        >
          <span
            style={{
              display: "inline-block",
              background: BRAND_TOKENS.surfaceSoft,
              color: BRAND_TOKENS.ink,
              fontSize: 11,
              fontWeight: 700,
              letterSpacing: "0.06em",
              padding: "5px 10px",
              borderRadius: 999,
              textTransform: "uppercase",
              marginBottom: 12,
            }}
          >
            Pay as you go
          </span>
          <h3
            className="ml-serif"
            style={{
              fontSize: 24,
              fontWeight: 700,
              color: BRAND_TOKENS.ink,
              margin: "0 0 8px",
            }}
          >
            Bulk SMS &amp; airtime
          </h3>
          <p style={{ margin: 0, fontSize: 15, color: BRAND_TOKENS.mutedLight, lineHeight: 1.5 }}>
            Top up and pay only for what you send.{" "}
            <strong style={{ color: BRAND_TOKENS.ink }}>{SITE_CONFIG.smsRateLabel}</strong> per message.
          </p>
        </div>
      )}
    </div>
  );
}

export function FourFeatureListGrid() {
  const columns = [
    {
      title: "Rent & money",
      items: [
        { text: "Rent invoices sent by SMS or WhatsApp" },
        { text: "M-Pesa payments matched to units" },
        { text: "Automatic receipts" },
        { text: "Arrears tracker with polite reminders" },
        { text: "Monthly owner statement (PDF)" },
        { text: "Deposit tracker" },
        { text: "Expense log" },
      ],
    },
    {
      title: "Tenants & units",
      items: [
        { text: "Tenant records in one place" },
        { text: "Digital lease, signed on a phone" },
        { text: "Move-in & move-out photo checklist" },
        { text: "Vacancy board" },
      ],
    },
    {
      title: "Caretaker & operations",
      items: [
        { text: "Phone readings app: no more notebook" },
        { text: "Water bills to tenants by SMS" },
        { text: "Maintenance requests by SMS or WhatsApp" },
        { text: "Notice board to all tenants at once" },
      ],
    },
    {
      title: "Insight",
      items: [
        { text: "Building health check" },
        { text: "Monthly collection score" },
        { text: "Year-end rental income summary" },
        { text: "Free vacancy listing on Mooveinn", badge: "Coming soon" },
      ],
    },
  ];

  return (
    <div
      style={{
        display: "grid",
        gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 240px), 1fr))",
        gap: 20,
      }}
    >
      {columns.map((col) => (
        <div
          key={col.title}
          style={{
            background: BRAND_TOKENS.surfaceCard,
            border: `1px solid ${BRAND_TOKENS.border}`,
            borderRadius: 18,
            padding: "24px 22px",
          }}
        >
          <h4
            style={{
              fontSize: 16,
              fontWeight: 700,
              color: BRAND_TOKENS.ink,
              margin: "0 0 16px",
            }}
          >
            {col.title}
          </h4>
          <ul
            style={{
              margin: 0,
              padding: "0 0 0 18px",
              display: "flex",
              flexDirection: "column",
              gap: 10,
              fontSize: 14,
              lineHeight: 1.5,
              color: BRAND_TOKENS.mutedLight,
            }}
          >
            {col.items.map((item) => (
              <li key={item.text}>
                <span>{item.text}</span>
                {item.badge && (
                  <span
                    style={{
                      display: "inline-block",
                      marginLeft: 6,
                      background: BRAND_TOKENS.cream,
                      color: BRAND_TOKENS.amberText,
                      fontSize: 11,
                      fontWeight: 700,
                      padding: "2px 7px",
                      borderRadius: 999,
                    }}
                  >
                    {item.badge}
                  </span>
                )}
              </li>
            ))}
          </ul>
        </div>
      ))}
    </div>
  );
}

interface StartStep {
  num: string;
  title: string;
  desc: string;
}

interface StartCtaBandProps {
  id?: string;
  steps?: StartStep[];
  headline: string;
  subtext: string;
  primaryButtonLabel?: string;
  primaryButtonHref?: string;
  whatsappLabel?: string;
  secondaryMode?: "whatsapp-and-call" | "whatsapp-only" | "get-started-and-whatsapp";
}

export function StartCtaBand({
  id = "start",
  steps,
  headline,
  subtext,
  primaryButtonLabel = "Get Started Free",
  primaryButtonHref = "/get-started",
  whatsappLabel = "Send HI on WhatsApp",
  secondaryMode = "whatsapp-and-call",
}: StartCtaBandProps) {
  const whatsAppHref = getWhatsAppHref("HI");
  const supportAction = getSupportCallAction();

  return (
    <section id={id} style={{ background: BRAND_TOKENS.navy, padding: "88px 24px", color: "#FFFFFF" }}>
      <div style={{ maxWidth: 1200, margin: "0 auto", display: "flex", flexDirection: "column", gap: 40 }}>
        {steps && steps.length > 0 && (
          <div
            style={{
              display: "grid",
              gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 220px), 1fr))",
              gap: 24,
            }}
          >
            {steps.map((s) => (
              <div key={s.num}>
                <div
                  className="ml-serif"
                  style={{
                    fontSize: 28,
                    fontWeight: 700,
                    color: BRAND_TOKENS.amber,
                    marginBottom: 8,
                    lineHeight: 1,
                  }}
                >
                  {s.num}
                </div>
                <div style={{ fontSize: 17, fontWeight: 700, color: "#FFFFFF", marginBottom: 6 }}>
                  {s.title}
                </div>
                <div style={{ fontSize: 14, color: BRAND_TOKENS.subMutedNavy, lineHeight: 1.55 }}>
                  {s.desc}
                </div>
              </div>
            ))}
          </div>
        )}

        <div
          style={{
            background: BRAND_TOKENS.panelNavy,
            borderRadius: 20,
            padding: "36px 36px",
            display: "flex",
            alignItems: "center",
            justifyContent: "space-between",
            flexWrap: "wrap",
            gap: 24,
          }}
        >
          <div style={{ maxWidth: 560 }}>
            <h2
              className="ml-serif"
              style={{
                fontSize: "clamp(28px, 4vw, 38px)",
                fontWeight: 700,
                color: "#FFFFFF",
                lineHeight: 1.12,
                margin: "0 0 10px",
              }}
            >
              {headline}
            </h2>
            <p style={{ margin: 0, fontSize: 16, color: BRAND_TOKENS.mutedNavy, lineHeight: 1.55 }}>
              {subtext}
            </p>
          </div>

          <div style={{ display: "flex", gap: 12, flexWrap: "wrap", alignItems: "center" }}>
            {secondaryMode === "get-started-and-whatsapp" ? (
              <>
                <Link
                  href={primaryButtonHref}
                  style={{
                    background: BRAND_TOKENS.amber,
                    color: BRAND_TOKENS.onAmber,
                    fontWeight: 700,
                    fontSize: 15,
                    padding: "13px 22px",
                    borderRadius: 12,
                    textDecoration: "none",
                    minHeight: 46,
                    display: "inline-flex",
                    alignItems: "center",
                  }}
                >
                  {primaryButtonLabel}
                </Link>
                <a
                  href={whatsAppHref}
                  target={whatsAppHref.startsWith("http") ? "_blank" : undefined}
                  rel={whatsAppHref.startsWith("http") ? "noopener noreferrer" : undefined}
                  style={{
                    background: "transparent",
                    border: `1.5px solid ${BRAND_TOKENS.outlineButton}`,
                    color: "#FFFFFF",
                    fontWeight: 600,
                    fontSize: 15,
                    padding: "12px 20px",
                    borderRadius: 12,
                    textDecoration: "none",
                    minHeight: 46,
                    display: "inline-flex",
                    alignItems: "center",
                    gap: 8,
                  }}
                >
                  {whatsappLabel}
                </a>
              </>
            ) : (
              <>
                <a
                  href={whatsAppHref}
                  target={whatsAppHref.startsWith("http") ? "_blank" : undefined}
                  rel={whatsAppHref.startsWith("http") ? "noopener noreferrer" : undefined}
                  style={{
                    background: BRAND_TOKENS.amber,
                    color: BRAND_TOKENS.onAmber,
                    fontWeight: 700,
                    fontSize: 15,
                    padding: "13px 22px",
                    borderRadius: 12,
                    textDecoration: "none",
                    minHeight: 46,
                    display: "inline-flex",
                    alignItems: "center",
                    gap: 8,
                  }}
                >
                  {whatsappLabel}
                </a>
                {secondaryMode === "whatsapp-and-call" && (
                  <a
                    href={supportAction.href}
                    style={{
                      background: "transparent",
                      border: `1.5px solid ${BRAND_TOKENS.outlineButton}`,
                      color: "#FFFFFF",
                      fontWeight: 600,
                      fontSize: 15,
                      padding: "12px 20px",
                      borderRadius: 12,
                      textDecoration: "none",
                      minHeight: 46,
                      display: "inline-flex",
                      alignItems: "center",
                    }}
                  >
                    {supportAction.label}
                  </a>
                )}
              </>
            )}
          </div>
        </div>
      </div>
    </section>
  );
}
