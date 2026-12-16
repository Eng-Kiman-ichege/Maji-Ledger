import type { Metadata } from "next";
import Link from "next/link";
import {
  Building2,
  Droplets,
  Gauge,
  Receipt,
  QrCode,
  ArrowRight,
  CheckCircle2,
  Smartphone,
  Lock,
  Layers,
  ShieldCheck,
  FileText,
  CreditCard,
  Wrench,
  Users,
  TrendingUp,
  Star,
  Calendar,
  Mail,
  Phone,
} from "lucide-react";

export const metadata: Metadata = {
  title: "PropertyLedger & MajiLedger — Unified Property & Utility Management Platform",
  description:
    "Integrated property and utility management platform: manage properties, tenancies, rent billing, and maintenance in PropertyLedger, or monitor prepaid smart water meters, STS tokens, and M-Pesa payouts in MajiLedger.",
};

export default function HomePage() {
  const landlordBenefits = [
    { icon: Gauge, text: "No manual meter readings" },
    { icon: Smartphone, text: "Tenants pay via M-Pesa, 24/7" },
    { icon: CheckCircle2, text: "Automatic monthly reconciliation" },
    { icon: ShieldCheck, text: "No upfront cost to landlords" },
  ];

  const howItWorksSteps = [
    {
      step: "01",
      title: "We install the meter",
      desc: "Our technical team supplies, installs, and commissions IEC 62055-41 smart prepaid water meters at your property with zero upfront cost to landlords.",
      color: "#e0f2fe",
      accent: "#0284c7",
      icon: "🔧",
    },
    {
      step: "02",
      title: "Tenants buy tokens via M-Pesa",
      desc: "Residents scan their unit QR code or pay via M-Pesa 24/7 and instantly receive their 20-digit STS prepaid water token via web & SMS.",
      color: "#dcfce7",
      accent: "#15803d",
      icon: "📲",
    },
    {
      step: "03",
      title: "Landlords get reconciled payouts",
      desc: "Every collection is automatically tracked and reconciled monthly, with transparent utility statements and timely payouts direct to landlords.",
      color: "#e0e7ff",
      accent: "#4f46e5",
      icon: "🏦",
    },
  ];

  return (
    <div style={{ minHeight: "100vh", background: "#f8fafc", fontFamily: "'Inter', 'Plus Jakarta Sans', sans-serif" }}>

      {/* ── TOP NAV ── */}
      <nav style={{
        borderBottom: "1px solid rgba(226,232,240,0.8)",
        background: "rgba(255,255,255,0.95)",
        backdropFilter: "blur(16px)",
        position: "sticky", top: 0, zIndex: 50,
        boxShadow: "0 1px 20px rgba(0,0,0,0.06)",
      }}>
        <div style={{ maxWidth: 1240, margin: "0 auto", padding: "14px 24px", display: "flex", alignItems: "center", justifyContent: "space-between", flexWrap: "wrap", gap: 16 }}>
          <div style={{ display: "flex", alignItems: "center", gap: 12 }}>
            <div style={{ width: 42, height: 42, borderRadius: 12, background: "linear-gradient(135deg, #4f46e5 0%, #0284c7 100%)", display: "flex", alignItems: "center", justifyContent: "center", fontSize: 20, boxShadow: "0 4px 14px rgba(79,70,229,0.3)" }}>
              🏢
            </div>
            <div>
              <div style={{ fontWeight: 900, fontSize: 18, letterSpacing: "-0.4px", lineHeight: 1.1, color: "#0f172a" }}>
                Property<span style={{ color: "#4f46e5" }}>Ledger</span>
                <span style={{ fontSize: 13, color: "#94a3b8", fontWeight: 600, margin: "0 6px" }}>+</span>
                <span style={{ color: "#0284c7" }}>Maji</span>Ledger
              </div>
              <div style={{ fontSize: 10, color: "#94a3b8", fontWeight: 700, letterSpacing: "0.08em", textTransform: "uppercase" }}>
                Property &amp; Utility Management Platform
              </div>
            </div>
          </div>
          <div style={{ display: "flex", gap: 10, alignItems: "center", flexWrap: "wrap" }}>
            <a href="#contact" style={{ display: "flex", alignItems: "center", gap: 6, padding: "8px 14px", background: "#f1f5f9", color: "#334155", border: "1px solid #e2e8f0", borderRadius: 8, fontSize: 13, fontWeight: 600, textDecoration: "none" }}>
              <Calendar size={14} /> Book a demo
            </a>
            <Link href="/login?suite=property" prefetch={false} style={{ display: "flex", alignItems: "center", gap: 6, padding: "9px 18px", background: "linear-gradient(135deg, #4f46e5, #6366f1)", color: "#fff", borderRadius: 9, fontSize: 13, fontWeight: 700, textDecoration: "none", boxShadow: "0 4px 12px rgba(79,70,229,0.3)" }}>
              <Building2 size={14} /> PropertyLedger
            </Link>
            <Link href="/login?suite=water" prefetch={false} style={{ display: "flex", alignItems: "center", gap: 6, padding: "9px 18px", background: "linear-gradient(135deg, #0284c7, #0ea5e9)", color: "#fff", borderRadius: 9, fontSize: 13, fontWeight: 700, textDecoration: "none", boxShadow: "0 4px 12px rgba(2,132,199,0.3)" }}>
              <Droplets size={14} /> MajiLedger
            </Link>
          </div>
        </div>
      </nav>

      {/* ── HERO ── */}
      <section style={{ position: "relative", overflow: "hidden", background: "linear-gradient(135deg, #1e1b4b 0%, #3730a3 35%, #4f46e5 60%, #0284c7 100%)", color: "#fff", padding: "76px 24px 86px" }}>
        <div style={{ position: "absolute", left: -100, top: -100, width: 400, height: 400, borderRadius: "50%", background: "rgba(255,255,255,0.04)", pointerEvents: "none" }} />
        <div style={{ position: "absolute", right: -60, bottom: -80, width: 320, height: 320, borderRadius: "50%", background: "rgba(255,255,255,0.05)", pointerEvents: "none" }} />
        <div style={{ position: "absolute", left: "50%", top: "20%", width: 160, height: 160, borderRadius: "50%", background: "rgba(14,165,233,0.15)", pointerEvents: "none" }} />

        <div style={{ maxWidth: 960, margin: "0 auto", textAlign: "center", position: "relative" }}>
          <div style={{ display: "inline-flex", alignItems: "center", gap: 8, background: "rgba(255,255,255,0.12)", backdropFilter: "blur(8px)", border: "1px solid rgba(255,255,255,0.2)", borderRadius: 24, padding: "8px 18px", marginBottom: 28, fontSize: 13, fontWeight: 600 }}>
            <Star size={14} style={{ color: "#fbbf24" }} /> Role-Based Access · Scoped Landlord Ledgers · M-Pesa Integration
          </div>
          <h1 style={{ fontSize: "clamp(32px, 6vw, 60px)", fontWeight: 900, letterSpacing: "-1.5px", lineHeight: 1.1, margin: "0 0 20px", fontFamily: "'Plus Jakarta Sans', sans-serif" }}>
            Unified Property &amp; Utility<br />
            <span style={{ background: "linear-gradient(90deg, #a5b4fc, #38bdf8)", WebkitBackgroundClip: "text", WebkitTextFillColor: "transparent" }}>
              Management Platform
            </span>
          </h1>
          <p style={{ fontSize: "clamp(15px, 2vw, 18px)", color: "rgba(255,255,255,0.78)", lineHeight: 1.7, maxWidth: 700, margin: "0 auto 36px" }}>
            Manage your property portfolio, tenancies, and rent collection in <strong style={{ color: "#a5b4fc" }}>PropertyLedger</strong> — or monitor prepaid smart water meters, STS tokens, and M-Pesa vending in <strong style={{ color: "#38bdf8" }}>MajiLedger</strong>.
          </p>
          <div style={{ display: "flex", gap: 14, justifyContent: "center", flexWrap: "wrap" }}>
            <Link href="/login?suite=property" prefetch={false} style={{ display: "flex", alignItems: "center", gap: 10, padding: "14px 26px", background: "rgba(255,255,255,0.15)", backdropFilter: "blur(8px)", border: "1px solid rgba(255,255,255,0.3)", borderRadius: 12, color: "#fff", fontSize: 15, fontWeight: 700, textDecoration: "none", transition: "all 0.2s" }}>
              <Lock size={16} /> Open PropertyLedger <ArrowRight size={16} />
            </Link>
            <Link href="/login?suite=water" prefetch={false} style={{ display: "flex", alignItems: "center", gap: 10, padding: "14px 26px", background: "rgba(14,165,233,0.28)", backdropFilter: "blur(8px)", border: "1px solid rgba(14,165,233,0.45)", borderRadius: 12, color: "#fff", fontSize: 15, fontWeight: 700, textDecoration: "none", transition: "all 0.2s" }}>
              <Lock size={16} /> Open MajiLedger <ArrowRight size={16} />
            </Link>
            <a href="#contact" style={{ display: "flex", alignItems: "center", gap: 10, padding: "14px 26px", background: "#fff", borderRadius: 12, color: "#1e1b4b", fontSize: 15, fontWeight: 800, textDecoration: "none", boxShadow: "0 8px 24px rgba(0,0,0,0.2)" }}>
              <Calendar size={16} /> Book a demo
            </a>
          </div>

          {/* Landlord Benefits Strip */}
          <div style={{
            display: "grid",
            gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 200px), 1fr))",
            gap: 14,
            marginTop: 52,
          }}>
            {landlordBenefits.map((b) => {
              const Icon = b.icon;
              return (
                <div
                  key={b.text}
                  style={{
                    background: "rgba(255,255,255,0.1)",
                    backdropFilter: "blur(10px)",
                    border: "1px solid rgba(255,255,255,0.18)",
                    borderRadius: 14,
                    padding: "16px 18px",
                    display: "flex",
                    alignItems: "center",
                    justifyContent: "center",
                    gap: 10,
                    fontSize: 14,
                    fontWeight: 700,
                    color: "#fff",
                  }}
                >
                  <Icon size={18} style={{ color: "#38bdf8", flexShrink: 0 }} />
                  <span>{b.text}</span>
                </div>
              );
            })}
          </div>
        </div>
      </section>

      {/* ── TWO PLATFORM CARDS ── */}
      <section style={{ maxWidth: 1200, margin: "0 auto", padding: "72px 24px 60px" }}>
        <div style={{ textAlign: "center", marginBottom: 48 }}>
          <h2 style={{ fontSize: "clamp(24px, 4vw, 36px)", fontWeight: 900, color: "#0f172a", letterSpacing: "-0.6px", margin: "0 0 12px", fontFamily: "'Plus Jakarta Sans', sans-serif" }}>
            Two Powerful Platforms, One Login
          </h2>
          <p style={{ fontSize: 16, color: "#64748b", maxWidth: 620, margin: "0 auto" }}>
            Switch between PropertyLedger and MajiLedger from the same account — completely separated dashboards, navigation, and data.
          </p>
        </div>

        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 360px), 1fr))", gap: 28 }}>

          {/* PropertyLedger Card */}
          <div style={{ background: "#fff", borderRadius: 20, border: "1px solid #e0e7ff", boxShadow: "0 8px 40px -8px rgba(79,70,229,0.15)", overflow: "hidden", display: "flex", flexDirection: "column" }}>
            <div style={{ background: "linear-gradient(135deg, #4f46e5 0%, #6366f1 60%, #818cf8 100%)", padding: "32px 32px 28px", color: "#fff", position: "relative", overflow: "hidden" }}>
              <div style={{ position: "absolute", right: -30, top: -30, width: 160, height: 160, borderRadius: "50%", background: "rgba(255,255,255,0.08)" }} />
              <div style={{ display: "flex", alignItems: "center", gap: 14, marginBottom: 16, position: "relative" }}>
                <div style={{ width: 52, height: 52, borderRadius: 14, background: "rgba(255,255,255,0.2)", display: "flex", alignItems: "center", justifyContent: "center", fontSize: 26, border: "1px solid rgba(255,255,255,0.3)" }}>🏢</div>
                <div>
                  <div style={{ fontSize: 10, fontWeight: 800, letterSpacing: "0.1em", color: "rgba(255,255,255,0.7)", textTransform: "uppercase" }}>Property Management</div>
                  <div style={{ fontSize: 24, fontWeight: 900, letterSpacing: "-0.5px", fontFamily: "'Plus Jakarta Sans', sans-serif" }}>PropertyLedger</div>
                </div>
              </div>
              <p style={{ fontSize: 14, color: "rgba(255,255,255,0.85)", lineHeight: 1.5, margin: 0, position: "relative" }}>
                Complete real estate management platform for landlords, property managers, and administrators.
              </p>
            </div>
            <div style={{ padding: "28px 32px", flex: 1, display: "flex", flexDirection: "column" }}>
              <div style={{ display: "flex", flexDirection: "column", gap: 10, marginBottom: 28, flex: 1 }}>
                {[
                  { icon: <Building2 size={15} color="#6366f1" />, text: "Multi-property portfolio management" },
                  { icon: <Users size={15} color="#6366f1" />, text: "Tenant & tenancy agreement tracking" },
                  { icon: <CreditCard size={15} color="#6366f1" />, text: "Rent invoicing & payment collection" },
                  { icon: <Wrench size={15} color="#6366f1" />, text: "Maintenance request management" },
                  { icon: <FileText size={15} color="#6366f1" />, text: "Financial reports & rent statements" },
                  { icon: <ShieldCheck size={15} color="#6366f1" />, text: "Role-based access: Admin, Manager, Landlord, Tenant" },
                ].map((item, i) => (
                  <div key={i} style={{ display: "flex", alignItems: "center", gap: 10, fontSize: 14, color: "#334155" }}>
                    <div style={{ width: 28, height: 28, borderRadius: 7, background: "#f0f0ff", display: "flex", alignItems: "center", justifyContent: "center", flexShrink: 0 }}>
                      {item.icon}
                    </div>
                    {item.text}
                  </div>
                ))}
              </div>
              <Link href="/login?suite=property" prefetch={false} style={{ display: "flex", alignItems: "center", justifyContent: "center", gap: 8, padding: "13px 20px", background: "linear-gradient(135deg, #4f46e5, #6366f1)", color: "#fff", borderRadius: 10, fontSize: 14, fontWeight: 700, textDecoration: "none", boxShadow: "0 4px 14px rgba(79,70,229,0.35)" }}>
                <Lock size={16} /> Open PropertyLedger <ArrowRight size={16} />
              </Link>
            </div>
          </div>

          {/* MajiLedger Card */}
          <div style={{ background: "#fff", borderRadius: 20, border: "1px solid #bae6fd", boxShadow: "0 8px 40px -8px rgba(2,132,199,0.15)", overflow: "hidden", display: "flex", flexDirection: "column" }}>
            <div style={{ background: "linear-gradient(135deg, #0284c7 0%, #0ea5e9 60%, #38bdf8 100%)", padding: "32px 32px 28px", color: "#fff", position: "relative", overflow: "hidden" }}>
              <div style={{ position: "absolute", right: -30, top: -30, width: 160, height: 160, borderRadius: "50%", background: "rgba(255,255,255,0.08)" }} />
              <div style={{ display: "flex", alignItems: "center", gap: 14, marginBottom: 16, position: "relative" }}>
                <div style={{ width: 52, height: 52, borderRadius: 14, background: "rgba(255,255,255,0.2)", display: "flex", alignItems: "center", justifyContent: "center", fontSize: 26, border: "1px solid rgba(255,255,255,0.3)" }}>💧</div>
                <div>
                  <div style={{ fontSize: 10, fontWeight: 800, letterSpacing: "0.1em", color: "rgba(255,255,255,0.7)", textTransform: "uppercase" }}>Utility Management</div>
                  <div style={{ fontSize: 24, fontWeight: 900, letterSpacing: "-0.5px", fontFamily: "'Plus Jakarta Sans', sans-serif" }}>MajiLedger</div>
                </div>
              </div>
              <p style={{ fontSize: 14, color: "rgba(255,255,255,0.85)", lineHeight: 1.5, margin: 0, position: "relative" }}>
                Smart prepaid water utility management platform with IEC 62055-41 STS token vending and live M-Pesa integration.
              </p>
            </div>
            <div style={{ padding: "28px 32px", flex: 1, display: "flex", flexDirection: "column" }}>
              <div style={{ display: "flex", flexDirection: "column", gap: 10, marginBottom: 28, flex: 1 }}>
                {[
                  { icon: <Gauge size={15} color="#0284c7" />, text: "IEC 62055-41 STS prepaid smart water meters" },
                  { icon: <Receipt size={15} color="#0284c7" />, text: "Instant 20-digit water token vending via M-Pesa" },
                  { icon: <TrendingUp size={15} color="#0284c7" />, text: "Dynamic tiered tariffs & custom unit pricing" },
                  { icon: <QrCode size={15} color="#0284c7" />, text: "QR traceability & Scan-to-Pay for residents" },
                  { icon: <Layers size={15} color="#0284c7" />, text: "Live water consumption & telemetry tracking" },
                  { icon: <CheckCircle2 size={15} color="#0284c7" />, text: "Automatic monthly reconciliation & landlord payouts" },
                ].map((item, i) => (
                  <div key={i} style={{ display: "flex", alignItems: "center", gap: 10, fontSize: 14, color: "#334155" }}>
                    <div style={{ width: 28, height: 28, borderRadius: 7, background: "#f0f9ff", display: "flex", alignItems: "center", justifyContent: "center", flexShrink: 0 }}>
                      {item.icon}
                    </div>
                    {item.text}
                  </div>
                ))}
              </div>
              <Link href="/login?suite=water" prefetch={false} style={{ display: "flex", alignItems: "center", justifyContent: "center", gap: 8, padding: "13px 20px", background: "linear-gradient(135deg, #0284c7, #0ea5e9)", color: "#fff", borderRadius: 10, fontSize: 14, fontWeight: 700, textDecoration: "none", boxShadow: "0 4px 14px rgba(2,132,199,0.35)" }}>
                <Lock size={16} /> Open MajiLedger <ArrowRight size={16} />
              </Link>
            </div>
          </div>
        </div>
      </section>

      {/* ── HOW IT WORKS ── */}
      <section style={{ background: "#fff", padding: "68px 24px", borderTop: "1px solid #e2e8f0", borderBottom: "1px solid #e2e8f0" }}>
        <div style={{ maxWidth: 1120, margin: "0 auto" }}>
          <div style={{ textAlign: "center", marginBottom: 48 }}>
            <span style={{ display: "inline-block", fontSize: 11, fontWeight: 800, textTransform: "uppercase", letterSpacing: "0.1em", color: "#0284c7", background: "#e0f2fe", padding: "5px 12px", borderRadius: 999, marginBottom: 12 }}>
              How it Works
            </span>
            <h2 style={{ fontSize: "clamp(24px, 3.8vw, 34px)", fontWeight: 900, color: "#0f172a", letterSpacing: "-0.6px", margin: "0 0 12px", fontFamily: "'Plus Jakarta Sans', sans-serif" }}>
              Simple Utility Management from Installation to Payout
            </h2>
            <p style={{ fontSize: 15, color: "#64748b", maxWidth: 580, margin: "0 auto" }}>
              From meter commissioning to instant M-Pesa token delivery and reconciled landlord payouts — with zero upfront cost to landlords.
            </p>
          </div>

          <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 280px), 1fr))", gap: 24 }}>
            {howItWorksSteps.map((item) => (
              <div
                key={item.step}
                style={{
                  background: "#f8fafc",
                  borderRadius: 18,
                  padding: "28px 24px",
                  border: "1px solid #e2e8f0",
                  display: "flex",
                  flexDirection: "column",
                  gap: 14,
                }}
              >
                <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between" }}>
                  <div style={{ width: 48, height: 48, borderRadius: 14, background: item.color, display: "flex", alignItems: "center", justifyContent: "center", fontSize: 22 }}>
                    {item.icon}
                  </div>
                  <span style={{ fontSize: 26, fontWeight: 900, color: item.accent, opacity: 0.35 }}>{item.step}</span>
                </div>
                <h3 style={{ margin: 0, fontSize: 18, fontWeight: 800, color: "#0f172a" }}>{item.title}</h3>
                <p style={{ margin: 0, fontSize: 14, color: "#64748b", lineHeight: 1.6 }}>{item.desc}</p>
              </div>
            ))}
          </div>

          <div style={{ textAlign: "center", marginTop: 36 }}>
            <a
              href="mailto:hello@spacekc.com?subject=Book%20a%20Demo%20%E2%80%94%20PropertyLedger%20%26%20MajiLedger"
              style={{
                display: "inline-flex",
                alignItems: "center",
                gap: 8,
                padding: "14px 28px",
                background: "linear-gradient(135deg, #4f46e5, #0284c7)",
                color: "#fff",
                borderRadius: 12,
                fontSize: 15,
                fontWeight: 800,
                textDecoration: "none",
                boxShadow: "0 8px 24px rgba(79,70,229,0.28)",
              }}
            >
              <Calendar size={17} /> Book a demo <ArrowRight size={16} />
            </a>
          </div>
        </div>
      </section>

      {/* ── FEATURES GRID ── */}
      <section style={{ background: "linear-gradient(180deg, #f8fafc 0%, #fff 100%)", padding: "60px 24px 72px" }}>
        <div style={{ maxWidth: 1100, margin: "0 auto" }}>
          <div style={{ textAlign: "center", marginBottom: 48 }}>
            <h2 style={{ fontSize: "clamp(22px, 3.5vw, 32px)", fontWeight: 900, color: "#0f172a", letterSpacing: "-0.5px", margin: "0 0 10px", fontFamily: "'Plus Jakarta Sans', sans-serif" }}>
              Built for Real Estate Operations
            </h2>
            <p style={{ fontSize: 15, color: "#64748b", maxWidth: 560, margin: "0 auto" }}>
              Everything a property owner, manager, or utility operator needs in one integrated platform.
            </p>
          </div>
          <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(220px, 1fr))", gap: 20 }}>
            {[
              { icon: "🏦", title: "M-Pesa Integration", desc: "Real-time payment processing and confirmation callbacks 24/7", color: "#dcfce7", border: "#bbf7d0" },
              { icon: "🔐", title: "Role-Based Access", desc: "Admin, Manager, Landlord, Finance Officer, Tenant roles", color: "#e0e7ff", border: "#c7d2fe" },
              { icon: "📊", title: "Financial Reports", desc: "Automatic monthly reconciliation, rent statements, and utility revenue analytics", color: "#fef3c7", border: "#fde68a" },
              { icon: "💧", title: "STS Tokens", desc: "IEC 62055-41 compliant 20-digit prepaid water tokens", color: "#e0f2fe", border: "#bae6fd" },
              { icon: "📱", title: "Scan-to-Pay", desc: "QR code-based resident self-service water vending", color: "#fff7ed", border: "#fed7aa" },
              { icon: "🔔", title: "Smart Alerts", desc: "Arrears notifications, maintenance alerts, and water token SMS delivery", color: "#fdf2f8", border: "#f5d0fe" },
            ].map(f => (
              <div key={f.title} style={{ background: "#fff", borderRadius: 14, padding: "22px 20px", border: `1px solid ${f.border}`, boxShadow: "0 2px 10px -4px rgba(0,0,0,0.06)" }}>
                <div style={{ width: 48, height: 48, borderRadius: 12, background: f.color, display: "flex", alignItems: "center", justifyContent: "center", fontSize: 22, marginBottom: 14, border: `1px solid ${f.border}` }}>
                  {f.icon}
                </div>
                <div style={{ fontWeight: 800, fontSize: 15, color: "#0f172a", marginBottom: 6 }}>{f.title}</div>
                <div style={{ fontSize: 13, color: "#64748b", lineHeight: 1.5 }}>{f.desc}</div>
              </div>
            ))}
          </div>
        </div>
      </section>

      {/* ── CONTACT & DEMO CTA ── */}
      <section id="contact" style={{ background: "linear-gradient(135deg, #0f172a 0%, #1e293b 100%)", padding: "56px 24px" }}>
        <div style={{ maxWidth: 1020, margin: "0 auto", display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 300px), 1fr))", gap: 28, alignItems: "center" }}>
          <div style={{ color: "#fff" }}>
            <div style={{ fontSize: 11, fontWeight: 800, textTransform: "uppercase", letterSpacing: "0.1em", color: "#38bdf8", marginBottom: 8 }}>
              Get Started · Space KC
            </div>
            <h2 style={{ fontSize: "clamp(22px, 3vw, 28px)", fontWeight: 900, margin: "0 0 10px" }}>
              Ready to modernize your property &amp; utility management?
            </h2>
            <p style={{ fontSize: 14, color: "#94a3b8", lineHeight: 1.6, margin: "0 0 22px" }}>
              Book a live walkthrough of PropertyLedger &amp; MajiLedger for your buildings, or reach our team directly.
            </p>
            <div style={{ display: "flex", gap: 12, flexWrap: "wrap" }}>
              <a
                href="mailto:hello@spacekc.com?subject=Book%20a%20Demo%20%E2%80%94%20PropertyLedger%20%26%20MajiLedger"
                style={{ display: "inline-flex", alignItems: "center", gap: 8, padding: "12px 22px", background: "linear-gradient(135deg, #0284c7, #0ea5e9)", color: "#fff", borderRadius: 10, fontSize: 14, fontWeight: 700, textDecoration: "none", boxShadow: "0 4px 14px rgba(2,132,199,0.4)" }}
              >
                <Calendar size={16} /> Book a demo
              </a>
              <Link href="/login?suite=water" prefetch={false} style={{ display: "inline-flex", alignItems: "center", gap: 8, padding: "12px 20px", background: "rgba(255,255,255,0.1)", border: "1px solid rgba(255,255,255,0.2)", color: "#fff", borderRadius: 10, fontSize: 14, fontWeight: 600, textDecoration: "none" }}>
                <Smartphone size={16} /> Launch Scan-to-Pay
              </Link>
            </div>
          </div>

          <div style={{ background: "rgba(255,255,255,0.06)", border: "1px solid rgba(255,255,255,0.12)", borderRadius: 16, padding: "24px 26px", color: "#fff", display: "flex", flexDirection: "column", gap: 16 }}>
            <div style={{ fontSize: 15, fontWeight: 800 }}>Contact Details</div>
            <a href="mailto:hello@spacekc.com" style={{ display: "flex", alignItems: "center", gap: 12, color: "#e2e8f0", textDecoration: "none", fontSize: 14 }}>
              <div style={{ width: 38, height: 38, borderRadius: 10, background: "rgba(56,189,248,0.16)", color: "#38bdf8", display: "flex", alignItems: "center", justifyContent: "center", flexShrink: 0 }}>
                <Mail size={18} />
              </div>
              <div>
                <div style={{ fontSize: 11, color: "#94a3b8", fontWeight: 700, textTransform: "uppercase" }}>Email</div>
                <div style={{ fontWeight: 700 }}>hello@spacekc.com</div>
              </div>
            </a>
            <div style={{ display: "flex", alignItems: "center", gap: 12, color: "#cbd5e1", fontSize: 14 }}>
              <div style={{ width: 38, height: 38, borderRadius: 10, background: "rgba(129,140,248,0.16)", color: "#a5b4fc", display: "flex", alignItems: "center", justifyContent: "center", flexShrink: 0 }}>
                <Phone size={18} />
              </div>
              <div>
                <div style={{ fontSize: 11, color: "#94a3b8", fontWeight: 700, textTransform: "uppercase" }}>Phone</div>
                <div style={{ fontSize: 13, color: "#94a3b8" }}>Dedicated support line coming soon — email hello@spacekc.com to schedule a call</div>
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* ── FOOTER ── */}
      <footer style={{ borderTop: "1px solid #e2e8f0", background: "#f8fafc", padding: "28px 24px", textAlign: "center", fontSize: 13, color: "#64748b" }}>
        <p style={{ margin: "0 0 4px", fontWeight: 600, color: "#334155" }}>
          PropertyLedger &amp; MajiLedger — Real Estate &amp; Utility Management Platform
        </p>
        <p style={{ margin: 0, fontSize: 12, color: "#94a3b8" }}>
          © {new Date().getFullYear()} Space KC. Built by Space KC.
        </p>
      </footer>
    </div>
  );
}
