import type { Metadata } from "next";
import Link from "next/link";
import { AlertCircle, Camera, FileText, Flashlight } from "lucide-react";
import MarketingHeader from "@/components/marketing/MarketingHeader";
import MarketingFooter from "@/components/marketing/MarketingFooter";
import LossCalculator from "@/components/marketing/LossCalculator";
import {
  FourFeatureListGrid,
  PricingPlanCards,
  SectionHeader,
  StartCtaBand,
} from "@/components/marketing/MarketingBlocks";
import { BRAND_TOKENS } from "@/lib/marketing/siteConfig";

export const metadata: Metadata = {
  title: "Utility Billing — MajiLedger Prepaid Water Meters",
  description:
    "Prepaid smart water meters with M-Pesa top-ups and automatic reconciliation. Zero upfront cost for meters.",
};

export default function UtilityBillingPage() {
  const storyMoments = [
    {
      icon: Flashlight,
      time: "6:10 AM · Block B, 3rd floor",
      text: "The corridor light is out again. Your caretaker holds a torch in one hand and a notebook in the other, squinting at meter dials.",
      accent: BRAND_TOKENS.amber,
    },
    {
      icon: FileText,
      time: "9:30 AM · Unit B7",
      text: "The meter is behind a locked door. The reading gets guessed. Forty units, worked out by hand on a calculator.",
      accent: "#9FB3C8",
    },
    {
      icon: AlertCircle,
      time: "3 days later · The disputes",
      text: "\"I wasn't even home last week.\" Bills get argued, cut or ignored. Some tenants simply don't pay.",
      accent: "#9FB3C8",
    },
    {
      icon: FileText,
      time: "10 days later · The invoice",
      text: "The borehole bill arrives. What you collected doesn't cover it, and nobody can say where the gap went.",
      accent: "#9FB3C8",
    },
  ];

  const startSteps = [
    { num: "01", title: "Free site visit", desc: "We count your units and check the plumbing." },
    { num: "02", title: "Meters installed", desc: "At no upfront cost to you." },
    { num: "03", title: "Tenants top up on M-Pesa", desc: "Any time, day or night." },
    { num: "04", title: "You get reconciled payouts", desc: "Bought vs used vs collected, every month." },
  ];

  return (
    <div style={{ minHeight: "100vh", background: BRAND_TOKENS.surfaceBase, color: BRAND_TOKENS.ink }}>
      <MarketingHeader activePath="/utility-billing" pricingHref="#pricing" />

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
              MajiLedger Utilities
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
              Stop chasing water money.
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
              Prepaid meters in every unit. Tenants top up on M-Pesa before they use water. You see every litre bought, used and collected, with no notebook and no month-end chase.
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
                href="#calculator"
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
                See what you&apos;re losing
              </a>
            </div>
            <div style={{ fontSize: 13, color: BRAND_TOKENS.subMutedNavy }}>
              No upfront cost for meters &middot; Tenants pay via M-Pesa &middot; Simple enough for anyone on site
            </div>
          </div>

          {/* Static Sample Dashboard */}
          <div
            style={{
              background: BRAND_TOKENS.panelNavy,
              border: "1px solid rgba(255,255,255,0.1)",
              borderRadius: 20,
              padding: "24px 24px",
              display: "flex",
              flexDirection: "column",
              gap: 16,
            }}
          >
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <span style={{ fontSize: 14, fontWeight: 600, color: "#FFFFFF" }}>This month &middot; Block B</span>
              <span style={{ fontSize: 12, color: BRAND_TOKENS.subMutedNavy }}>Sample dashboard</span>
            </div>

            <div style={{ display: "grid", gridTemplateColumns: "repeat(3, 1fr)", gap: 10 }}>
              <div style={{ background: "rgba(11, 37, 69, 0.55)", borderRadius: 12, padding: "12px 12px" }}>
                <div style={{ fontSize: 11, color: BRAND_TOKENS.subMutedNavy, marginBottom: 4 }}>Purchased</div>
                <div className="ml-serif" style={{ fontSize: 22, fontWeight: 700, color: "#FFFFFF" }}>412 m&sup3;</div>
              </div>
              <div style={{ background: "rgba(11, 37, 69, 0.55)", borderRadius: 12, padding: "12px 12px" }}>
                <div style={{ fontSize: 11, color: BRAND_TOKENS.subMutedNavy, marginBottom: 4 }}>Used</div>
                <div className="ml-serif" style={{ fontSize: 22, fontWeight: 700, color: "#FFFFFF" }}>398 m&sup3;</div>
              </div>
              <div style={{ background: "rgba(11, 37, 69, 0.55)", borderRadius: 12, padding: "12px 12px" }}>
                <div style={{ fontSize: 11, color: BRAND_TOKENS.subMutedNavy, marginBottom: 4 }}>Collected</div>
                <div className="ml-serif" style={{ fontSize: 22, fontWeight: 700, color: BRAND_TOKENS.amber }}>100%</div>
              </div>
            </div>

            <div
              style={{
                background: "rgba(11, 37, 69, 0.45)",
                borderRadius: 14,
                padding: "12px 16px",
                display: "flex",
                flexDirection: "column",
                gap: 10,
                fontSize: 13,
              }}
            >
              <div style={{ display: "flex", justifyContent: "space-between", color: BRAND_TOKENS.mutedNavy }}>
                <span>B7 topped up KES 500</span>
                <span style={{ color: BRAND_TOKENS.subMutedNavy }}>06:12</span>
              </div>
              <div style={{ display: "flex", justifyContent: "space-between", color: BRAND_TOKENS.mutedNavy, paddingTop: 8, borderTop: "1px solid rgba(255,255,255,0.06)" }}>
                <span>A3 topped up KES 300</span>
                <span style={{ color: BRAND_TOKENS.subMutedNavy }}>07:48</span>
              </div>
            </div>

            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", fontSize: 13 }}>
              <span style={{ color: BRAND_TOKENS.subMutedNavy }}>Ready for borehole invoice</span>
              <span style={{ color: BRAND_TOKENS.amber, fontWeight: 700 }}>Reconciled</span>
            </div>
          </div>
        </div>
      </section>

      {/* ── STORY CARDS + WITH MAJILEDGER ── */}
      <section className="ml-section" style={{ background: BRAND_TOKENS.deepNavy, color: "#FFFFFF" }}>
        <div style={{ maxWidth: 1200, margin: "0 auto" }}>
          <SectionHeader
            dark
            eyebrow="The last day of the month"
            headline="It starts with a torch and a notebook."
          />

          <div
            style={{
              display: "grid",
              gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 240px), 1fr))",
              gap: 18,
              marginBottom: 24,
            }}
          >
            {storyMoments.map((m) => {
              const Icon = m.icon;
              return (
                <div
                  key={m.time}
                  style={{
                    background: BRAND_TOKENS.panelNavy,
                    border: "1px solid rgba(255,255,255,0.08)",
                    borderRadius: 16,
                    padding: "22px 20px",
                    display: "flex",
                    flexDirection: "column",
                    gap: 12,
                  }}
                >
                  <div
                    style={{
                      width: 34,
                      height: 34,
                      borderRadius: 10,
                      border: `1px solid ${m.accent}`,
                      display: "inline-flex",
                      alignItems: "center",
                      justifyContent: "center",
                      color: m.accent,
                    }}
                  >
                    <Icon size={16} />
                  </div>
                  <div style={{ fontSize: 13, fontWeight: 700, color: BRAND_TOKENS.amber }}>{m.time}</div>
                  <p style={{ margin: 0, fontSize: 14, lineHeight: 1.55, color: BRAND_TOKENS.mutedNavy }}>{m.text}</p>
                </div>
              );
            })}
          </div>

          {/* White summary bar */}
          <div
            style={{
              background: BRAND_TOKENS.surfaceCard,
              borderRadius: 18,
              padding: "28px 30px",
              color: BRAND_TOKENS.ink,
              display: "grid",
              gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 190px), 1fr))",
              gap: 24,
              alignItems: "start",
            }}
          >
            <h3 className="ml-serif" style={{ fontSize: 22, fontWeight: 700, margin: 0 }}>
              With MajiLedger&hellip;
            </h3>
            <div>
              <div style={{ fontSize: 15, fontWeight: 700, marginBottom: 4 }}>No torch, no stairs</div>
              <div style={{ fontSize: 14, color: BRAND_TOKENS.mutedLight, lineHeight: 1.5 }}>
                Meters count every litre. No more climbing stairs to read them.
              </div>
            </div>
            <div>
              <div style={{ fontSize: 15, fontWeight: 700, marginBottom: 4 }}>No disputes</div>
              <div style={{ fontSize: 14, color: BRAND_TOKENS.mutedLight, lineHeight: 1.5 }}>
                Tenants buy water before they use it, and see every shilling.
              </div>
            </div>
            <div>
              <div style={{ fontSize: 15, fontWeight: 700, marginBottom: 4 }}>Money first</div>
              <div style={{ fontSize: 14, color: BRAND_TOKENS.mutedLight, lineHeight: 1.5 }}>
                Collections are in before the bulk invoice lands.
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* ── LOSS CALCULATOR ── */}
      <section id="calculator" className="ml-section" style={{ background: BRAND_TOKENS.pageTint }}>
        <div style={{ maxWidth: 1200, margin: "0 auto" }}>
          <SectionHeader
            eyebrow="Loss calculator"
            headline="How much water money are you chasing?"
            subtext="Move the sliders to match your building."
          />
          <LossCalculator variant="utility" />
        </div>
      </section>

      {/* ── CARETAKER PHONE APP ── */}
      <section className="ml-section" style={{ background: BRAND_TOKENS.surfaceBase }}>
        <div
          style={{
            maxWidth: 1200,
            margin: "0 auto",
            display: "grid",
            gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))",
            gap: 48,
            alignItems: "center",
          }}
        >
          <div>
            <h2
              className="ml-serif"
              style={{
                fontSize: "clamp(30px, 4.2vw, 44px)",
                fontWeight: 700,
                lineHeight: 1.1,
                color: BRAND_TOKENS.ink,
                margin: "0 0 12px",
              }}
            >
              Same caretaker. Better tools.
            </h2>
            <div style={{ fontSize: 18, fontWeight: 700, color: BRAND_TOKENS.amberText, marginBottom: 14 }}>
              If you can send M-Pesa, you can use MajiLedger.
            </div>
            <p style={{ fontSize: 16, lineHeight: 1.6, color: BRAND_TOKENS.mutedLight, margin: "0 0 28px" }}>
              No training course, no laptop, no spreadsheets. Your caretaker uses the phone already in their pocket.
            </p>

            <div style={{ display: "flex", flexDirection: "column", gap: 16 }}>
              {[
                "Tap the unit, type the number on the meter, or just snap a photo of it.",
                "Bills are worked out and sent to tenants by SMS automatically.",
                "Works in English and Kiswahili, on any smartphone, even on weak network.",
              ].map((stepText, idx) => (
                <div key={stepText} style={{ display: "flex", alignItems: "center", gap: 14 }}>
                  <span
                    style={{
                      width: 30,
                      height: 30,
                      borderRadius: "50%",
                      background: BRAND_TOKENS.cream,
                      color: BRAND_TOKENS.amberText,
                      fontWeight: 700,
                      fontSize: 14,
                      display: "inline-flex",
                      alignItems: "center",
                      justifyContent: "center",
                      flexShrink: 0,
                    }}
                  >
                    {idx + 1}
                  </span>
                  <span style={{ fontSize: 15, color: BRAND_TOKENS.ink, lineHeight: 1.5 }}>{stepText}</span>
                </div>
              ))}
            </div>
          </div>

          {/* Phone Mock */}
          <div style={{ display: "flex", justifyContent: "center" }}>
            <div
              style={{
                width: "100%",
                maxWidth: 320,
                background: BRAND_TOKENS.navy,
                borderRadius: 40,
                padding: 12,
                boxShadow: "0 20px 50px rgba(11, 37, 69, 0.22)",
              }}
            >
              <div
                style={{
                  background: BRAND_TOKENS.surfaceCard,
                  borderRadius: 30,
                  padding: "22px 18px",
                  color: BRAND_TOKENS.ink,
                }}
              >
                <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 16, fontSize: 12 }}>
                  <strong style={{ color: BRAND_TOKENS.ink }}>Block B readings</strong>
                  <span style={{ color: BRAND_TOKENS.mutedLight }}>14 of 24</span>
                </div>

                <div
                  style={{
                    border: `1px solid ${BRAND_TOKENS.border}`,
                    borderRadius: 14,
                    padding: "16px 14px",
                    textAlign: "center",
                    marginBottom: 14,
                  }}
                >
                  <div style={{ fontSize: 11, color: BRAND_TOKENS.mutedLight, marginBottom: 4 }}>Unit</div>
                  <div className="ml-serif" style={{ fontSize: 22, fontWeight: 700, marginBottom: 8 }}>B7</div>
                  <div
                    style={{
                      fontFamily: "monospace",
                      fontSize: 26,
                      fontWeight: 700,
                      letterSpacing: "0.08em",
                      color: BRAND_TOKENS.ink,
                    }}
                  >
                    04512
                  </div>
                </div>

                <div
                  style={{
                    border: `1px solid ${BRAND_TOKENS.border}`,
                    borderRadius: 10,
                    padding: "10px 12px",
                    textAlign: "center",
                    fontSize: 13,
                    fontWeight: 600,
                    color: BRAND_TOKENS.ink,
                    marginBottom: 10,
                    display: "flex",
                    alignItems: "center",
                    justifyContent: "center",
                    gap: 6,
                  }}
                >
                  <Camera size={14} /> Snap meter photo
                </div>

                <div
                  style={{
                    background: BRAND_TOKENS.amber,
                    color: BRAND_TOKENS.onAmber,
                    borderRadius: 10,
                    padding: "11px 12px",
                    textAlign: "center",
                    fontSize: 14,
                    fontWeight: 700,
                    marginBottom: 14,
                  }}
                >
                  Save &amp; next unit
                </div>

                <div style={{ display: "flex", flexDirection: "column", gap: 6, fontSize: 12, color: BRAND_TOKENS.mutedLight }}>
                  <div style={{ display: "flex", justifyContent: "space-between" }}>
                    <span>B6 &middot; 03981</span>
                    <span style={{ color: BRAND_TOKENS.successLight, fontWeight: 600 }}>Sent &check;</span>
                  </div>
                  <div style={{ display: "flex", justifyContent: "space-between" }}>
                    <span>B5 &middot; 05220</span>
                    <span style={{ color: BRAND_TOKENS.successLight, fontWeight: 600 }}>Sent &check;</span>
                  </div>
                </div>
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* ── PRICING & FULL FEATURE GRID ── */}
      <section id="pricing" className="ml-section" style={{ background: BRAND_TOKENS.pageTint }}>
        <span id="free" />
        <div style={{ maxWidth: 1200, margin: "0 auto", display: "flex", flexDirection: "column", gap: 28 }}>
          <SectionHeader
            eyebrow="Start free, today"
            headline="Throw away the notebook before the meters even arrive."
            subtext="Run rent, water and tenants in one place. No card, no contract."
          />
          <PricingPlanCards showPayAsYouGo={false} />
          <FourFeatureListGrid />
        </div>
      </section>

      {/* ── BOTTOM START CTA ── */}
      <StartCtaBand
        steps={startSteps}
        headline="Stop chasing water money."
        subtext='Send us "HI" on WhatsApp and we&apos;ll book your free site visit.'
        whatsappLabel="Send HI on WhatsApp"
        secondaryMode="whatsapp-and-call"
      />

      <MarketingFooter />
    </div>
  );
}
