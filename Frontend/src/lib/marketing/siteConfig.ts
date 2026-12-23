/**
 * Design tokens & runtime configuration for the MajiLedger marketing site (by SpaceKC).
 *
 * All bracketed design placeholders are backed by NEXT_PUBLIC_* environment variables
 * with non-bracketed safe defaults so no raw `[PLACEHOLDER]` text renders in production.
 */

export const BRAND_TOKENS = {
  // Brand & Fixed Dark Surfaces
  navy: "var(--ml-navy)",
  deepNavy: "var(--ml-deep-navy)",
  panelNavy: "var(--ml-panel-navy)",
  amber: "var(--ml-amber)",
  onAmber: "var(--ml-on-amber)",
  amberText: "var(--ml-amber-text)",
  cream: "var(--ml-cream)",
  mutedNavy: "var(--ml-muted-on-navy)",
  subMutedNavy: "var(--ml-submuted-on-navy)",
  outlineButton: "#6F8AA8",
  successNavy: "var(--ml-success-on-navy)",

  // Adaptive Light / Dark Surfaces & Text
  surfaceBase: "var(--ml-surface-base)",
  surfaceCard: "var(--ml-surface-card)",
  surfaceSoft: "var(--ml-surface-soft)",
  pageTint: "var(--ml-surface-tint)",
  border: "var(--ml-border)",
  inputBg: "var(--ml-input-bg)",
  inputBorder: "var(--ml-input-border)",
  ink: "var(--ml-text-primary)",
  mutedLight: "var(--ml-text-secondary)",
  textDim: "var(--ml-text-dim)",
  navyCta: "var(--ml-navy-cta-bg)",
  successLight: "var(--ml-success)",
} as const;

export const SITE_CONFIG = {
  brandName: "MajiLedger",
  companyName: "SpaceKC",
  contactEmail: "hello@spacekc.com",
  mooveinnUrl: "https://www.mooveinn.com",

  // TODO: Set NEXT_PUBLIC_WHATSAPP_NUMBER (international format without +, e.g. 254712345678)
  whatsappNumber: (process.env.NEXT_PUBLIC_WHATSAPP_NUMBER ?? "").replace(/\D/g, ""),

  // TODO: Set NEXT_PUBLIC_SUPPORT_PHONE once SpaceKC registers its dedicated phone line
  supportPhone: (process.env.NEXT_PUBLIC_SUPPORT_PHONE ?? "").trim(),

  // TODO: Set NEXT_PUBLIC_SMS_RATE (e.g. "KES 0.80") once bulk SMS tier rates are confirmed
  smsRateLabel: (process.env.NEXT_PUBLIC_SMS_RATE ?? "").trim() || "Pay-as-you-go rates",

  // TODO: Set NEXT_PUBLIC_SENDER_SETUP_FEE (e.g. "KES 5,000") once Sender ID setup fee is confirmed
  senderSetupFeeLabel:
    (process.env.NEXT_PUBLIC_SENDER_SETUP_FEE ?? "").trim() || "Quoted on onboarding",

  // TODO: Set NEXT_PUBLIC_AIRTIME_FEE (e.g. "Zero fee" or "% fee") once airtime margin is confirmed
  airtimeFeeLabel: (process.env.NEXT_PUBLIC_AIRTIME_FEE ?? "").trim() || "Volume rates",

  // TODO: Set NEXT_PUBLIC_CARETAKER_REWARD (e.g. "KES 1,500") once referral reward amount is confirmed
  caretakerRewardPhrase: (process.env.NEXT_PUBLIC_CARETAKER_REWARD ?? "").trim()
    ? `you get a thank-you reward of ${process.env.NEXT_PUBLIC_CARETAKER_REWARD!.trim()}.`
    : "you earn a caretaker thank-you referral reward.",

  // TODO: Set NEXT_PUBLIC_ONBOARDING_SLA (e.g. "2 hours") once team response window is confirmed
  onboardingResponsePhrase: (process.env.NEXT_PUBLIC_ONBOARDING_SLA ?? "").trim()
    ? `within ${process.env.NEXT_PUBLIC_ONBOARDING_SLA!.trim()}`
    : "shortly",

  // TODO: Set NEXT_PUBLIC_SAMPLE_PAYBILL for illustrative sample messages on Property Management page
  samplePaybillLabel: (process.env.NEXT_PUBLIC_SAMPLE_PAYBILL ?? "").trim() || "your building PayBill",
} as const;

export function getWhatsAppHref(message = "Hi MajiLedger, I would like to get started"): string {
  if (SITE_CONFIG.whatsappNumber) {
    return `https://wa.me/${SITE_CONFIG.whatsappNumber}?text=${encodeURIComponent(message)}`;
  }
  return `mailto:${SITE_CONFIG.contactEmail}?subject=${encodeURIComponent("MajiLedger Onboarding Inquiry")}&body=${encodeURIComponent(message)}`;
}

export function getSupportCallAction(): { href: string; label: string } {
  if (SITE_CONFIG.supportPhone) {
    return { href: `tel:${SITE_CONFIG.supportPhone.replace(/\s+/g, "")}`, label: `Call ${SITE_CONFIG.supportPhone}` };
  }
  return { href: `mailto:${SITE_CONFIG.contactEmail}`, label: `Email ${SITE_CONFIG.contactEmail}` };
}
