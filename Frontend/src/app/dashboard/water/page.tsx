"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import type { WaterDashboardDto, WaterTransactionDto } from "@/types/domain";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useAuth } from "@/contexts/AuthContext";
import {
  Droplets,
  Building2,
  Gauge,
  TrendingUp,
  CreditCard,
  QrCode,
  FileText,
  AlertTriangle,
  ArrowUpRight,
  Activity,
  RefreshCw,
  CheckCircle2,
  Zap,
  BarChart2,
} from "lucide-react";

function formatKes(n: number) {
  if (n >= 1_000_000) return `KES ${(n / 1_000_000).toFixed(1)}M`;
  if (n >= 1_000) return `KES ${(n / 1_000).toFixed(0)}K`;
  return `KES ${Number(n || 0).toLocaleString("en-KE", { minimumFractionDigits: 0, maximumFractionDigits: 0 })}`;
}
function formatKesFull(n: number) {
  return `KES ${Number(n || 0).toLocaleString("en-KE", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
}

/** Minimal SVG bar chart – sky blue theme */
function WaterBarChart({ values, color = "var(--ml-accent-link)" }: { values: number[]; color?: string }) {
  const max = Math.max(...values, 1);
  const w = 180; const h = 52; const gap = 4;
  const bw = (w - gap * (values.length - 1)) / values.length;
  return (
    <svg width={w} height={h} style={{ display: "block" }}>
      <defs>
        <linearGradient id="waterBarGrad" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor={color} stopOpacity="1" />
          <stop offset="100%" stopColor={color} stopOpacity="0.3" />
        </linearGradient>
      </defs>
      {values.map((v, i) => {
        const bh = Math.max(4, (v / max) * (h - 4));
        return (
          <rect
            key={i}
            x={i * (bw + gap)}
            y={h - bh}
            width={bw}
            height={bh}
            rx={3}
            fill={i === values.length - 1 ? color : "url(#waterBarGrad)"}
            opacity={i === values.length - 1 ? 1 : 0.4 + (i / values.length) * 0.5}
          />
        );
      })}
    </svg>
  );
}

/** Donut chart */
function DonutChart({ pct, color, size = 76 }: { pct: number; color: string; size?: number }) {
  const r = (size - 14) / 2;
  const circ = 2 * Math.PI * r;
  const fill = Math.min(pct / 100, 1) * circ;
  return (
    <svg width={size} height={size} style={{ transform: "rotate(-90deg)" }}>
      <circle cx={size/2} cy={size/2} r={r} fill="none" stroke="var(--ml-surface-soft)" strokeWidth={10} />
      <circle cx={size/2} cy={size/2} r={r} fill="none" stroke={color} strokeWidth={10}
        strokeDasharray={`${fill} ${circ - fill}`} strokeLinecap="round" />
    </svg>
  );
}

export default function WaterDashboardPage() {
  const router = useRouter();
  const { setActiveSuite } = useAuth();
  const [data, setData] = useState<WaterDashboardDto | null>(null);
  const [recentTx, setRecentTx] = useState<WaterTransactionDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => { loadDashboard(); }, []);

  const loadDashboard = async () => {
    setLoading(true);
    try {
      const [res, txs] = await Promise.all([
        api.get<WaterDashboardDto>("/api/v1/water/dashboard"),
        api.get<WaterTransactionDto[]>("/api/v1/water/transactions").catch(() => []),
      ]);
      setData(res);
      setRecentTx(txs);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Failed to load water dashboard");
    } finally {
      setLoading(false);
    }
  };

  const totalMeters = data?.totalMeters || 0;
  const meterHealthPct = totalMeters > 0 ? Math.round(((data?.activeMeters || 0) / totalMeters) * 100) : 0;
  const now = new Date();
  const trendVals = Array.from({ length: 6 }, (_, idx) => {
    const d = new Date(now.getFullYear(), now.getMonth() - (5 - idx), 1);
    const ym = `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}`;
    const sum = recentTx
      .filter((tx) => tx.transactionDate && tx.transactionDate.startsWith(ym))
      .reduce((acc, tx) => acc + (tx.amount || 0), 0);
    return idx === 5 && sum === 0 ? Math.round(data?.totalRevenue || 0) : Math.round(sum);
  });

  if (loading) {
    return (
      <div style={{ display:"flex", flexDirection:"column", alignItems:"center", justifyContent:"center", minHeight:"60vh", gap:16 }}>
        <div style={{ width:52, height:52, borderRadius:"50%", border:"4px solid var(--ml-surface-soft)", borderTopColor:"var(--ml-accent-link)", animation:"spin 0.8s linear infinite" }} />
        <p style={{ color:"var(--ml-accent-link)", fontWeight:700, fontSize:15 }}>Loading MajiLedger…</p>
        <style>{`@keyframes spin{to{transform:rotate(360deg)}}`}</style>
      </div>
    );
  }

  if (error) {
    return (
      <div style={{ display:"flex", flexDirection:"column", alignItems:"center", justifyContent:"center", minHeight:"60vh", gap:12 }}>
        <AlertTriangle size={40} color="var(--ml-danger-accent)" />
        <p style={{ color:"var(--ml-text-secondary)", margin:0 }}>{error}</p>
        <button onClick={loadDashboard} style={{ padding:"10px 20px", background:"var(--ml-panel-cta-bg)", color:"#fff", border:"none", borderRadius:8, fontWeight:700, cursor:"pointer" }}>Retry</button>
      </div>
    );
  }

  return (
    <div className="dashboard-page-container" style={{ padding:"28px 32px", maxWidth:1440, margin:"0 auto" }}>

      {/* ── HERO BANNER – Sky Blue ── */}
      <div className="responsive-hero" style={{
        background:"linear-gradient(135deg, #071A33 0%, #0B2545 55%, #12345C 100%)",
        borderRadius:20, padding:"32px 36px", marginBottom:28,
        position:"relative", overflow:"hidden", color:"#fff",
      }}>
        <div style={{ position:"absolute", right:-80, top:-80, width:280, height:280, borderRadius:"50%", background:"rgba(255,255,255,0.05)", pointerEvents:"none" }} />
        <div style={{ position:"absolute", right:60, bottom:-60, width:160, height:160, borderRadius:"50%", background:"rgba(255,255,255,0.08)", pointerEvents:"none" }} />
        <div style={{ position:"absolute", left:"45%", top:-30, width:140, height:140, borderRadius:"50%", background:"rgba(11,37,69,0.14)", pointerEvents:"none" }} />

        <div style={{ display:"flex", alignItems:"center", justifyContent:"space-between", flexWrap:"wrap", gap:16, position:"relative" }}>
          <div>
            <div style={{ display:"flex", alignItems:"center", gap:10, marginBottom:10 }}>
              <div style={{ background:"rgba(255,255,255,0.15)", borderRadius:10, padding:"6px 12px", fontSize:11, fontWeight:700, letterSpacing:"0.08em", textTransform:"uppercase" }}>
                💧 MajiLedger · Utility Management
              </div>
              <div style={{ background:"rgba(242,169,59,0.22)", borderRadius:6, padding:"4px 10px", fontSize:11, fontWeight:800, border:"1px solid rgba(255,255,255,0.2)" }}>
                Active Workspace
              </div>
            </div>
            <h1 style={{ fontSize:"clamp(22px, 3vw, 32px)", fontWeight:900, margin:"0 0 6px", letterSpacing:"-0.5px" }}>
              Prepaid Water Ledger & Monitoring
            </h1>
            <p style={{ fontSize:14, color:"rgba(255,255,255,0.75)", margin:0 }}>
              Real-time revenue, STS token vending, meter telemetry & M-Pesa reconciliation
            </p>
          </div>
          <div style={{ display:"flex", gap:10, flexWrap:"wrap" }}>
            <button onClick={loadDashboard} style={{ display:"flex", alignItems:"center", gap:8, padding:"10px 18px", background:"rgba(255,255,255,0.15)", border:"1px solid rgba(255,255,255,0.3)", borderRadius:10, color:"#fff", fontSize:13, fontWeight:700, cursor:"pointer" }}>
              <RefreshCw size={15} /> Refresh
            </button>
            <button onClick={() => { setActiveSuite("property"); router.push("/dashboard"); }}
              style={{ display:"flex", alignItems:"center", gap:8, padding:"10px 18px", background:"rgba(255,255,255,0.1)", border:"1px solid rgba(255,255,255,0.2)", borderRadius:10, color:"rgba(255,255,255,0.8)", fontSize:13, fontWeight:600, cursor:"pointer" }}>
              🏢 PropertyLedger →
            </button>
          </div>
        </div>

        {/* Quick stat pills */}
        <div className="responsive-stat-strip" style={{ display:"flex", gap:16, marginTop:24, flexWrap:"wrap", position:"relative" }}>
          {[
            { label:"Total Revenue", value: formatKes(data?.totalRevenue || 0), icon:"💰" },
            { label:"Units Purchased", value: `${Number(data?.totalUnitsSold || 0).toFixed(0)} m³`, icon:"📦" },
            { label:"Active Meters", value: data?.activeMeters || 0, icon:"⚡" },
            { label:"Failed Payments", value: data?.failedPayments || 0, icon:"⚠️" },
            { label:"Pending Tokens", value: data?.pendingTokens || 0, icon:"🔑" },
          ].map(s => (
            <div key={s.label} className="responsive-stat-pill" style={{ background:"rgba(255,255,255,0.1)", backdropFilter:"blur(8px)", border:"1px solid rgba(255,255,255,0.15)", borderRadius:12, padding:"10px 16px", display:"flex", flexDirection:"column", gap:2, minWidth:120 }}>
              <span style={{ fontSize:9, fontWeight:700, letterSpacing:"0.08em", textTransform:"uppercase", color:"rgba(255,255,255,0.6)" }}>{s.icon} {s.label}</span>
              <span style={{ fontSize:22, fontWeight:900, lineHeight:1.2 }}>{s.value}</span>
            </div>
          ))}
        </div>
      </div>

      {/* ── KPI CARDS ── */}
      <div style={{ display:"grid", gridTemplateColumns:"repeat(auto-fit, minmax(260px, 1fr))", gap:20, marginBottom:28 }}>

        {/* Water Revenue */}
        <div style={{ background:"var(--ml-surface-card)", borderRadius:16, padding:24, border:"1px solid var(--ml-border)", boxShadow:"0 2px 12px -4px rgba(0,0,0,0.08)" }}>
          <div style={{ display:"flex", justifyContent:"space-between", alignItems:"flex-start", marginBottom:8 }}>
            <div>
              <div style={{ fontSize:11, fontWeight:700, color:"var(--ml-accent-link)", textTransform:"uppercase", letterSpacing:"0.07em" }}>Total Water Revenue</div>
              <div style={{ fontSize:32, fontWeight:900, color:"var(--ml-text-primary)", lineHeight:1.1, marginTop:4 }}>
                {formatKes(data?.totalRevenue || 0)}
              </div>
              <div style={{ fontSize:12, color:"var(--ml-text-secondary)", marginTop:2 }}>
                {Number(data?.totalUnitsSold || 0).toFixed(2)} m³ purchased
              </div>
            </div>
            <div style={{ background:"linear-gradient(135deg, var(--ml-cream), var(--ml-cream-end))", borderRadius:12, padding:"10px 12px", border:"1px solid #F2A93B" }}>
              <Droplets size={22} color="var(--ml-accent-link)" />
            </div>
          </div>
          <WaterBarChart values={trendVals} color="var(--ml-accent-link)" />
          <div style={{ display:"flex", justifyContent:"space-between", marginTop:6, fontSize:11, color:"var(--ml-text-dim)" }}>
            <span>6 months ago</span><span>This month</span>
          </div>
          <Link href="/dashboard/water/transactions" style={{ display:"flex", alignItems:"center", gap:4, fontSize:12, fontWeight:600, color:"var(--ml-accent-link)", textDecoration:"none", marginTop:10 }}>
            All Transactions <ArrowUpRight size={13} />
          </Link>
        </div>

        {/* Meter Health */}
        <div style={{ background:"var(--ml-surface-card)", borderRadius:16, padding:24, border:"1px solid var(--ml-border)", boxShadow:"0 2px 12px -4px rgba(0,0,0,0.08)" }}>
          <div style={{ display:"flex", justifyContent:"space-between", alignItems:"flex-start", marginBottom:16 }}>
            <div>
              <div style={{ fontSize:11, fontWeight:700, color:"var(--ml-text-primary)", textTransform:"uppercase", letterSpacing:"0.07em" }}>Meter Health</div>
              <div style={{ fontSize:32, fontWeight:900, color:"var(--ml-text-primary)", lineHeight:1.1, marginTop:4 }}>
                {data?.activeMeters || 0}
              </div>
              <div style={{ fontSize:12, color:"var(--ml-text-secondary)", marginTop:2 }}>active of {totalMeters} total meters</div>
            </div>
            <div style={{ position:"relative", width:76, height:76 }}>
              <DonutChart pct={meterHealthPct} color="var(--ml-accent-link)" size={76} />
              <div style={{ position:"absolute", inset:0, display:"flex", alignItems:"center", justifyContent:"center", fontSize:13, fontWeight:800, color:"var(--ml-accent-link)" }}>
                {meterHealthPct}%
              </div>
            </div>
          </div>
          <div style={{ display:"grid", gridTemplateColumns:"1fr 1fr 1fr", gap:8 }}>
            {[
              { label:"Active", value: data?.activeMeters || 0, color:"var(--ml-success)", bg:"var(--ml-success-bg)" },
              { label:"Inactive", value: totalMeters - (data?.activeMeters || 0), color:"var(--ml-text-secondary)", bg:"var(--ml-surface-tint)" },
              { label:"Pending", value: data?.pendingTokens || 0, color:"var(--ml-danger-accent)", bg:"var(--ml-danger-bg)" },
            ].map(s => (
              <div key={s.label} style={{ background:s.bg, borderRadius:8, padding:"8px 10px", textAlign:"center" }}>
                <div style={{ fontSize:16, fontWeight:900, color:s.color }}>{s.value}</div>
                <div style={{ fontSize:10, color:"var(--ml-text-dim)", fontWeight:600 }}>{s.label}</div>
              </div>
            ))}
          </div>
          <Link href="/dashboard/water/meters" style={{ display:"flex", alignItems:"center", gap:4, fontSize:12, fontWeight:600, color:"var(--ml-accent-link)", textDecoration:"none", marginTop:12 }}>
            Meters Registry <ArrowUpRight size={13} />
          </Link>
        </div>

        {/* Transaction Status */}
        <div style={{ background:"var(--ml-surface-card)", borderRadius:16, padding:24, border:`1px solid ${(data?.failedPayments || 0) > 0 ? "var(--ml-danger-border)" : "var(--ml-border)"}`, boxShadow:"0 2px 12px -4px rgba(0,0,0,0.08)" }}>
          <div style={{ display:"flex", justifyContent:"space-between", alignItems:"flex-start", marginBottom:12 }}>
            <div>
              <div style={{ fontSize:11, fontWeight:700, color:(data?.failedPayments || 0) > 0 ? "var(--ml-danger-accent)" : "var(--ml-success)", textTransform:"uppercase", letterSpacing:"0.07em" }}>
                Transaction Health
              </div>
              <div style={{ fontSize:32, fontWeight:900, color:(data?.failedPayments || 0) > 0 ? "var(--ml-danger-accent)" : "var(--ml-text-primary)", lineHeight:1.1, marginTop:4 }}>
                {data?.failedPayments || 0}
              </div>
              <div style={{ fontSize:12, color:"var(--ml-text-secondary)", marginTop:2 }}>
                {(data?.failedPayments || 0) > 0 ? "failed transactions need attention" : "No failed transactions"}
              </div>
            </div>
            <div style={{ background:(data?.failedPayments || 0) > 0 ? "linear-gradient(135deg,var(--ml-danger-bg),var(--ml-danger-bg))" : "linear-gradient(135deg,var(--ml-success-bg),var(--ml-success-bg))", borderRadius:12, padding:"10px 12px", border:`1px solid ${(data?.failedPayments || 0) > 0 ? "var(--ml-danger-border)" : "var(--ml-success-border)"}` }}>
              {(data?.failedPayments || 0) > 0 ? <AlertTriangle size={22} color="var(--ml-danger-accent)" /> : <CheckCircle2 size={22} color="var(--ml-success)" />}
            </div>
          </div>
          <div style={{ display:"flex", flexDirection:"column", gap:8 }}>
            {[
              { label:"Pending Token Generation", value: data?.pendingTokens || 0, color:"var(--ml-amber-text)", bg:"var(--ml-cream)" },
              { label:"Failed Transactions", value: data?.failedPayments || 0, color:"var(--ml-danger-accent)", bg:"var(--ml-danger-bg)" },
            ].map(s => (
              <div key={s.label} style={{ display:"flex", justifyContent:"space-between", alignItems:"center", background:s.bg, borderRadius:8, padding:"8px 12px" }}>
                <span style={{ fontSize:12, color:"var(--ml-text-secondary)" }}>{s.label}</span>
                <span style={{ fontSize:14, fontWeight:800, color:s.color }}>{s.value}</span>
              </div>
            ))}
          </div>
          <Link href="/dashboard/water/reconciliation" style={{ display:"flex", alignItems:"center", gap:4, fontSize:12, fontWeight:600, color:"var(--ml-amber-text)", textDecoration:"none", marginTop:12 }}>
            Reconciliation Queue <ArrowUpRight size={13} />
          </Link>
        </div>

        {/* Consumption Summary – dark card */}
        <div style={{ background:"linear-gradient(135deg, #071A33 0%, #0B2545 60%, #0B2545 100%)", borderRadius:16, padding:24, border:"1px solid var(--ml-text-primary)", boxShadow:"0 4px 20px -4px rgba(11,37,69,0.4)", color:"#fff" }}>
          <div style={{ fontSize:11, fontWeight:700, color:"rgba(255,255,255,0.5)", textTransform:"uppercase", letterSpacing:"0.07em", marginBottom:14 }}>Consumption Summary</div>
          {[
            { label:"Total Purchased", value: `${Number(data?.totalUnitsSold || 0).toFixed(2)} m³`, color:"#F2A93B" },
            { label:"Consumption (Meters)", value: `${Number(data?.totalConsumption || 0).toFixed(2)} m³`, color:"#7FD1A8" },
            { label:"Total Revenue", value: formatKesFull(data?.totalRevenue || 0), color:"#7FD1A8" },
            { label:"Properties with Water", value: data?.propertyBreakdowns?.length || 0, color:"#C9D6E5" },
          ].map(r => (
            <div key={r.label} style={{ display:"flex", justifyContent:"space-between", alignItems:"center", padding:"10px 0", borderBottom:"1px solid rgba(255,255,255,0.08)" }}>
              <span style={{ fontSize:12, color:"rgba(255,255,255,0.6)" }}>{r.label}</span>
              <span style={{ fontSize:14, fontWeight:800, color:r.color }}>{r.value}</span>
            </div>
          ))}
          <Link href="/dashboard/water/reports" style={{ display:"flex", alignItems:"center", gap:4, fontSize:12, fontWeight:600, color:"#F2A93B", textDecoration:"none", marginTop:12 }}>
            <FileText size={13} /> Full Water Report
          </Link>
        </div>
      </div>

      {/* ── PROPERTY BREAKDOWN TABLE ── */}
      {data?.propertyBreakdowns && data.propertyBreakdowns.length > 0 && (
        <div style={{ background:"var(--ml-surface-card)", borderRadius:16, border:"1px solid var(--ml-border)", boxShadow:"0 2px 12px -4px rgba(0,0,0,0.06)", marginBottom:28, overflow:"hidden" }}>
          <div style={{ padding:"20px 24px", borderBottom:"1px solid var(--ml-surface-soft)", display:"flex", justifyContent:"space-between", alignItems:"center" }}>
            <div>
              <h2 style={{ fontSize:16, fontWeight:800, color:"var(--ml-text-primary)", margin:0 }}>Water Revenue by Property</h2>
              <p style={{ fontSize:12, color:"var(--ml-text-secondary)", margin:"2px 0 0" }}>{data.propertyBreakdowns.length} properties with water meters</p>
            </div>
            <Link href="/dashboard/water/transactions" style={{ fontSize:13, fontWeight:600, color:"var(--ml-accent-link)", textDecoration:"none", display:"flex", alignItems:"center", gap:4 }}>
              All Transactions <ArrowUpRight size={14} />
            </Link>
          </div>
          <div style={{ overflowX:"auto" }}>
            <table style={{ width:"100%", borderCollapse:"collapse" }}>
              <thead>
                <tr style={{ background:"var(--ml-surface-soft)" }}>
                  {["Property", "Active Meters", "Revenue", "Units Purchased", "Consumption"].map(h => (
                    <th key={h} style={{ padding:"12px 16px", textAlign:"left", fontSize:11, fontWeight:700, color:"var(--ml-text-primary)", textTransform:"uppercase", letterSpacing:"0.06em" }}>{h}</th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {data.propertyBreakdowns.map((p, i) => {
                  const colors = ["#2563EB","#3B82F6","#F2A93B","#1F7A4D","#9A5A0B"];
                  const col = colors[i % colors.length];
                  return (
                    <tr key={i} style={{ borderTop:"1px solid var(--ml-surface-soft)" }}
                      onMouseEnter={e => (e.currentTarget.style.background = "var(--ml-surface-soft)")}
                      onMouseLeave={e => (e.currentTarget.style.background = "transparent")}
                    >
                      <td style={{ padding:"14px 16px" }}>
                        <div style={{ display:"flex", alignItems:"center", gap:10 }}>
                          <div style={{ width:34, height:34, borderRadius:9, background:`${col}18`, border:`1.5px solid ${col}40`, display:"flex", alignItems:"center", justifyContent:"center", flexShrink:0 }}>
                            <Building2 size={15} color={col} />
                          </div>
                          <span style={{ fontWeight:700, fontSize:14, color:"var(--ml-text-primary)" }}>{p.propertyName || "—"}</span>
                        </div>
                      </td>
                      <td style={{ padding:"14px 16px" }}>
                        <span style={{ fontSize:14, fontWeight:700, color:"var(--ml-success)" }}>{p.meterCount || 0}</span>
                      </td>
                      <td style={{ padding:"14px 16px", fontWeight:700, color:"var(--ml-success)", fontSize:14 }}>
                        {formatKes(p.revenue || 0)}
                      </td>
                      <td style={{ padding:"14px 16px", color:"var(--ml-text-primary)", fontWeight:600, fontSize:13 }}>
                        {Number(p.unitsSold || 0).toFixed(2)} m³
                      </td>
                      <td style={{ padding:"14px 16px", color:"var(--ml-amber-text)", fontWeight:600, fontSize:13 }}>
                        {Number(p.consumption || 0).toFixed(2)} m³
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* ── QUICK LINKS ── */}
      <div style={{ display:"grid", gridTemplateColumns:"repeat(auto-fit, minmax(220px, 1fr))", gap:16 }}>
        {[
          { href:"/dashboard/water/meters", icon:<Gauge size={20}/>, label:"Meters Registry", desc:"Register, assign & transfer meters", bg:"linear-gradient(135deg, #0B2545, #12345C)", shadow:"rgba(11,37,69,0.3)" },
          { href:"/dashboard/water/transactions", icon:<CreditCard size={20}/>, label:"Transactions", desc:"M-Pesa purchases & token history", bg:"linear-gradient(135deg, #1F7A4D, #2E8B57)", shadow:"rgba(31,122,77,0.3)" },
          { href:"/dashboard/water/tokens", icon:<Zap size={20}/>, label:"Token Generation", desc:"STS 20-digit token queue", bg:"linear-gradient(135deg, #9A5A0B, #B4690E)", shadow:"rgba(154,90,11,0.3)" },
          { href:"/dashboard/water/qr", icon:<QrCode size={20}/>, label:"QR Scan-to-Pay", desc:"Cryptographic QR sticker management", bg:"linear-gradient(135deg, #9A5A0B, #B4690E)", shadow:"rgba(154,90,11,0.3)" },
          { href:"/dashboard/water/tariffs", icon:<Activity size={20}/>, label:"Tariff Management", desc:"Tiered pricing & rate configuration", bg:"linear-gradient(135deg, #12345C, #0B2545)", shadow:"rgba(11,37,69,0.3)" },
          { href:"/dashboard/water/reconciliation", icon:<RefreshCw size={20}/>, label:"Reconciliation", desc:"M-Pesa callback & token queue", bg:"linear-gradient(135deg, #071A33, #0B2545)", shadow:"rgba(11,37,69,0.3)" },
          { href:"/dashboard/water/consumption", icon:<BarChart2 size={20}/>, label:"Consumption Analytics", desc:"Flow telemetry & usage trends", bg:"linear-gradient(135deg, #1F7A4D, #0B2545)", shadow:"rgba(11,37,69,0.25)" },
          { href:"/dashboard/water/reports", icon:<FileText size={20}/>, label:"Water Reports", desc:"Revenue & utility PDF reports", bg:"linear-gradient(135deg, #0B2545, #12345C)", shadow:"rgba(11,37,69,0.3)" },
        ].map(a => (
          <Link key={a.href} href={a.href} style={{ textDecoration:"none" }}>
            <div style={{ background:"var(--ml-surface-card)", borderRadius:14, padding:20, border:"1px solid var(--ml-border)", transition:"all 0.2s", cursor:"pointer", display:"flex", flexDirection:"column", gap:12 }}
              onMouseEnter={e => { const d = e.currentTarget; d.style.transform="translateY(-2px)"; d.style.boxShadow=`0 8px 24px -4px ${a.shadow}`; d.style.borderColor="transparent"; }}
              onMouseLeave={e => { const d = e.currentTarget; d.style.transform=""; d.style.boxShadow=""; d.style.borderColor="var(--ml-border)"; }}
            >
              <div style={{ width:44, height:44, borderRadius:12, background:a.bg, display:"flex", alignItems:"center", justifyContent:"center", color:"#fff", boxShadow:`0 4px 12px -2px ${a.shadow}` }}>
                {a.icon}
              </div>
              <div>
                <div style={{ fontWeight:800, fontSize:14, color:"var(--ml-text-primary)" }}>{a.label}</div>
                <div style={{ fontSize:12, color:"var(--ml-text-secondary)", marginTop:2 }}>{a.desc}</div>
              </div>
            </div>
          </Link>
        ))}
      </div>
    </div>
  );
}
