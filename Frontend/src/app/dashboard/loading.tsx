export default function DashboardLoading() {
  return (
    <div style={{ padding: "36px 28px", maxWidth: 1400, margin: "0 auto" }}>
      <style>{`
        @keyframes majiSpin { to { transform: rotate(360deg); } }
        @keyframes majiPulse { 0%, 100% { opacity: 0.55; } 50% { opacity: 0.95; } }
      `}</style>

      {/* Top status bar */}
      <div
        style={{
          display: "flex",
          alignItems: "center",
          gap: 14,
          background: "var(--ml-surface-card)",
          border: "1px solid var(--ml-border)",
          borderRadius: 14,
          padding: "18px 22px",
          marginBottom: 24,
          boxShadow: "0 2px 10px rgba(15, 23, 42, 0.04)",
        }}
      >
        <div
          style={{
            width: 34,
            height: 34,
            borderRadius: "50%",
            border: "3px solid var(--ml-surface-soft)",
            borderTopColor: "var(--ml-accent-link)",
            animation: "majiSpin 0.75s linear infinite",
            flexShrink: 0,
          }}
        />
        <div>
          <div style={{ fontSize: 15, fontWeight: 700, color: "var(--ml-text-primary)" }}>Loading module…</div>
          <div style={{ fontSize: 12, color: "var(--ml-text-secondary)", marginTop: 2 }}>
            Fetching live records and preparing view…
          </div>
        </div>
      </div>

      {/* Skeleton cards */}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(220px, 1fr))", gap: 16, marginBottom: 24 }}>
        {[1, 2, 3, 4].map((i) => (
          <div
            key={i}
            style={{
              height: 110,
              borderRadius: 14,
              background: "var(--ml-border)",
              animation: "majiPulse 1.4s ease-in-out infinite",
            }}
          />
        ))}
      </div>

      <div
        style={{
          height: 260,
          borderRadius: 14,
          background: "var(--ml-border)",
          animation: "majiPulse 1.4s ease-in-out infinite",
        }}
      />
    </div>
  );
}
