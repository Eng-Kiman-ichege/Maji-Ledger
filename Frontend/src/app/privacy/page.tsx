import type { Metadata } from "next";
import Link from "next/link";
import MarketingHeader from "@/components/marketing/MarketingHeader";
import MarketingFooter from "@/components/marketing/MarketingFooter";
import { BRAND_TOKENS, SITE_CONFIG } from "@/lib/marketing/siteConfig";

export const metadata: Metadata = {
  title: "Space KC Privacy Policy — MajiLedger by SpaceKC",
  description:
    "Learn how Space KC collects, uses and protects your information across MajiLedger, Mooveinn, and bulk SMS and airtime services.",
};

const h2Style: React.CSSProperties = {
  fontSize: 20,
  fontWeight: 700,
  color: BRAND_TOKENS.ink,
  marginTop: 32,
  marginBottom: 10,
  lineHeight: 1.3,
};

const h3Style: React.CSSProperties = {
  fontSize: 15,
  fontWeight: 700,
  color: BRAND_TOKENS.ink,
  marginTop: 18,
  marginBottom: 6,
};

const pStyle: React.CSSProperties = {
  fontSize: 15,
  lineHeight: 1.7,
  color: BRAND_TOKENS.mutedLight,
  margin: "0 0 12px",
};

const ulStyle: React.CSSProperties = {
  margin: "0 0 14px",
  paddingLeft: 20,
  color: BRAND_TOKENS.mutedLight,
  fontSize: 15,
  lineHeight: 1.7,
  display: "flex",
  flexDirection: "column",
  gap: 6,
};

export default function PrivacyPage() {
  return (
    <div style={{ minHeight: "100vh", background: BRAND_TOKENS.pageTint, color: BRAND_TOKENS.ink, display: "flex", flexDirection: "column" }}>
      <MarketingHeader activePath="/privacy" />

      <main style={{ flex: 1, maxWidth: 860, width: "100%", margin: "0 auto", padding: "56px 24px 80px" }}>
        <article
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
          <h1 className="ml-serif" style={{ fontSize: "clamp(30px, 4vw, 40px)", fontWeight: 700, margin: "0 0 12px", lineHeight: 1.1 }}>
            Space KC privacy policy
          </h1>
          <p style={{ ...pStyle, fontSize: 16, marginBottom: 24 }}>
            Learn how Space KC collects, uses and protects your information.
          </p>

          <section aria-labelledby="privacy-intro">
            <h2 id="privacy-intro" style={h2Style}>Introduction</h2>
            <p style={pStyle}>
              Space KC Company Limited (&quot;Space KC&quot;, &quot;we&quot;, &quot;our&quot; or &quot;us&quot;) runs MajiLedger, Mooveinn (
              <a href="https://www.mooveinn.com" target="_blank" rel="noopener noreferrer" style={{ color: BRAND_TOKENS.amberText, fontWeight: 600 }}>
                mooveinn.com
              </a>
              ), and our bulk SMS and airtime services. This policy covers all of them. It explains what we collect, why, who sees it and what you can ask us to do.
            </p>
            <p style={pStyle}>
              It applies to everyone whose data we handle. That includes landlords, property managers and caretakers, house hunters, business clients and the people they send SMS or airtime to, suppliers and website visitors.
            </p>
          </section>

          <section aria-labelledby="sec-1">
            <h2 id="sec-1" style={h2Style}>1. Who is responsible for your data</h2>
            <ul style={ulStyle}>
              <li>
                <strong style={{ color: BRAND_TOKENS.ink }}>Data we collect for ourselves:</strong> We are responsible for data such as accounts, enquiries, token payments and Mooveinn searches.
              </li>
              <li>
                <strong style={{ color: BRAND_TOKENS.ink }}>MajiLedger tenant records:</strong> If your landlord added you to MajiLedger, the landlord decides what is collected and why, and we follow their instructions.
              </li>
              <li>
                <strong style={{ color: BRAND_TOKENS.ink }}>SMS and airtime recipients:</strong> If a business sent you an SMS or airtime through us, that business is responsible for your number.
              </li>
            </ul>
          </section>

          <section aria-labelledby="sec-2">
            <h2 id="sec-2" style={h2Style}>2. What we collect</h2>
            <p style={pStyle}>What we collect depends on how you use our services.</p>

            <h3 style={h3Style}>Tenants (MajiLedger)</h3>
            <ul style={ulStyle}>
              <li>Name and contact details</li>
              <li>Unit and meter number</li>
              <li>Lease dates</li>
              <li>Rent and water balances, and payments</li>
              <li>Repair requests</li>
              <li>ID number, if your landlord provides it</li>
            </ul>

            <h3 style={h3Style}>Landlords, property managers and caretakers</h3>
            <ul style={ulStyle}>
              <li>Name, contact details and role</li>
              <li>Account activity</li>
              <li>From landlords only: ID or passport number, KRA PIN, payment details, property location and proof of ownership</li>
            </ul>

            <h3 style={h3Style}>House hunters (Mooveinn)</h3>
            <ul style={ulStyle}>
              <li>Name and contact details</li>
              <li>Preferred area, budget and house type</li>
              <li>Move-in date</li>
              <li>Viewing requests</li>
            </ul>

            <h3 style={h3Style}>Bulk SMS and airtime</h3>
            <ul style={ulStyle}>
              <li>Business clients: contact and purchase details</li>
              <li>Recipients: phone number, message or airtime amount, and delivery status</li>
            </ul>

            <h3 style={h3Style}>Suppliers</h3>
            <ul style={ulStyle}>
              <li>Contact and payment details</li>
            </ul>

            <h3 style={h3Style}>Website visitors</h3>
            <ul style={ulStyle}>
              <li>What you send us, such as enquiries</li>
              <li>IP address</li>
              <li>Cookies (see section 8)</li>
            </ul>

            <h3 style={h3Style}>Where we get it</h3>
            <p style={pStyle}>
              We get this from you, your landlord or their staff, our business clients, and your mobile money provider or bank when you pay.
            </p>

            <h3 style={h3Style}>Sensitive data</h3>
            <p style={pStyle}>
              Property and financial details are sensitive data under Kenyan law, so we use them only to verify landlords, handle payments and keep required records.
            </p>
          </section>

          <section aria-labelledby="sec-3">
            <h2 id="sec-3" style={h2Style}>3. Why we use it</h2>
            <p style={pStyle}>We use your information to:</p>
            <ul style={ulStyle}>
              <li>
                <strong style={{ color: BRAND_TOKENS.ink }}>Provide the service you signed up for (contract):</strong> accounts, tokens, receipts, refunds, house viewings, SMS and airtime delivery, and support.
              </li>
              <li>
                <strong style={{ color: BRAND_TOKENS.ink }}>Meet the law (legal obligation):</strong> keep the records the law requires and respond to lawful requests.
              </li>
              <li>
                <strong style={{ color: BRAND_TOKENS.ink }}>Keep our services safe (legitimate interest):</strong> prevent fraud, abuse and unauthorised access.
              </li>
              <li>
                <strong style={{ color: BRAND_TOKENS.ink }}>Send marketing (consent):</strong> only with your consent. You can stop at any time.
              </li>
            </ul>
            <p style={pStyle}>
              If you do not give us the details a service needs, we cannot provide it. For example, we cannot issue a token without a phone and meter number.
            </p>
          </section>

          <section aria-labelledby="sec-4">
            <h2 id="sec-4" style={h2Style}>4. Who we share it with</h2>
            <p style={pStyle}>We do not sell your personal data. We share only what is needed with:</p>
            <ul style={ulStyle}>
              <li>
                <strong style={{ color: BRAND_TOKENS.ink }}>Your landlord or property manager:</strong> for their own property.
              </li>
              <li>
                <strong style={{ color: BRAND_TOKENS.ink }}>Landlords and agents on Mooveinn:</strong> when you ask to view a home they list.
              </li>
              <li>
                <strong style={{ color: BRAND_TOKENS.ink }}>Service providers:</strong> who help us with payments, hosting, email, SMS and airtime, and who may use it only for that work.
              </li>
              <li>
                <strong style={{ color: BRAND_TOKENS.ink }}>Professional advisers:</strong> our auditors and lawyers, in confidence.
              </li>
              <li>
                <strong style={{ color: BRAND_TOKENS.ink }}>Regulators and authorities:</strong> when the law requires it.
              </li>
              <li>
                <strong style={{ color: BRAND_TOKENS.ink }}>A new owner:</strong> if our business is sold.
              </li>
            </ul>
            <p style={pStyle}>
              We do not use MajiLedger tenant records on Mooveinn unless you expressly agree. We may publish statistics that cannot identify anyone.
            </p>
          </section>

          <section aria-labelledby="sec-5">
            <h2 id="sec-5" style={h2Style}>5. Data stored outside Kenya</h2>
            <p style={pStyle}>
              Some of our service providers store data outside Kenya. We use agreements that require them to protect it. We ask for your consent before storing sensitive data outside Kenya, and confirm that safeguards are in place.
            </p>
          </section>

          <section aria-labelledby="sec-6">
            <h2 id="sec-6" style={h2Style}>6. How long we keep it</h2>
            <p style={pStyle}>We keep your data only for as long as:</p>
            <ul style={ulStyle}>
              <li>We need it for the purposes in this policy, or</li>
              <li>The law requires us to keep it.</li>
            </ul>
            <p style={pStyle}>We then delete it or remove anything that identifies you.</p>
          </section>

          <section aria-labelledby="sec-7">
            <h2 id="sec-7" style={h2Style}>7. How we protect it</h2>
            <p style={pStyle}>We protect your data with:</p>
            <ul style={ulStyle}>
              <li>Access controls</li>
              <li>Secure logins</li>
              <li>Encrypted connections</li>
              <li>Backups</li>
              <li>Confidentiality duties for our staff and providers</li>
            </ul>

            <h3 style={h3Style}>If there is a breach</h3>
            <p style={pStyle}>
              If a breach puts you at real risk of harm, we will tell the Data Commissioner within 72 hours of becoming aware and inform you as soon as reasonably practicable. For records we hold for a landlord or business, we will tell them.
            </p>

            <h3 style={h3Style}>What you can do</h3>
            <p style={pStyle}>
              Keep your password private, and tell us quickly if you notice something suspicious.
            </p>
          </section>

          <section aria-labelledby="sec-8">
            <h2 id="sec-8" style={h2Style}>8. Cookies</h2>
            <p style={pStyle}>We use essential cookies to:</p>
            <ul style={ulStyle}>
              <li>Keep you logged in</li>
              <li>Keep the site secure</li>
              <li>Remember your preferences</li>
              <li>Analyze site usage</li>
              <li>Provide customer support</li>
            </ul>
            <p style={pStyle}>You can change cookies in your browser settings.</p>
          </section>

          <section aria-labelledby="sec-9">
            <h2 id="sec-9" style={h2Style}>9. Your rights</h2>
            <p style={pStyle}>You can ask us to:</p>
            <ul style={ulStyle}>
              <li><strong style={{ color: BRAND_TOKENS.ink }}>Access:</strong> give you a copy of your data</li>
              <li><strong style={{ color: BRAND_TOKENS.ink }}>Correction:</strong> correct inaccurate data</li>
              <li><strong style={{ color: BRAND_TOKENS.ink }}>Deletion:</strong> delete your data</li>
              <li><strong style={{ color: BRAND_TOKENS.ink }}>Restriction:</strong> limit how we use it</li>
              <li><strong style={{ color: BRAND_TOKENS.ink }}>Portability:</strong> send it to you or another provider in a usable format</li>
              <li><strong style={{ color: BRAND_TOKENS.ink }}>Opt-out:</strong> stop marketing</li>
              <li><strong style={{ color: BRAND_TOKENS.ink }}>Withdraw consent:</strong> at any time</li>
            </ul>
            <p style={pStyle}>To use these rights, contact us (see section 14).</p>
            <p style={pStyle}>
              We may need to confirm your identity, and we must keep some records by law. We will explain if we cannot do what you ask. Using your rights will not unfairly affect your service.
            </p>
          </section>

          <section aria-labelledby="sec-10">
            <h2 id="sec-10" style={h2Style}>10. Children</h2>
            <p style={pStyle}>
              Accounts are designed for people aged 18 and over. We do not knowingly collect information from children under 18. If we learn that we have collected personal information from a child under 18, we will delete it promptly.
            </p>
          </section>

          <section aria-labelledby="sec-11">
            <h2 id="sec-11" style={h2Style}>11. Other websites</h2>
            <p style={pStyle}>
              Our sites may link to others. Their own privacy policies apply there.
            </p>
          </section>

          <div
            style={{
              marginTop: 32,
              padding: "18px 20px",
              borderRadius: 12,
              background: BRAND_TOKENS.cream,
              border: "1px solid var(--ml-cream-border)",
              fontSize: 14,
              lineHeight: 1.65,
              color: BRAND_TOKENS.ink,
            }}
          >
            Questions or privacy requests? Email{" "}
            <a href={`mailto:${SITE_CONFIG.contactEmail}`} style={{ color: BRAND_TOKENS.amberText, fontWeight: 700, textDecoration: "underline" }}>
              {SITE_CONFIG.contactEmail}
            </a>
            .
          </div>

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
        </article>
      </main>

      <MarketingFooter />
    </div>
  );
}
