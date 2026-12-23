export default function LandlordLoading() {
  return (
    <div style={{ padding: "24px 8px", display: "flex", flexDirection: "column", gap: 20 }}>
      <style>{`
        @keyframes majiSpin { to { transform: rotate(360deg); } }
        @keyframes majiPulse { 0%, 100% { opacity: 0.55; } 50% { opacity: 0.95; } }
      `}</style>
      <div
        style={{
          display: "flex",
          alignItems: "center",
          gap: 12,
          background: "var(--ml-surface-card)",
          border: "1px solid var(--ml-border)",
          borderRadius: 12,
          padding: "14px 18px",
        }}
      >
        <div
          style={{
            width: 26,
            height: 26,
            borderRadius: "50%",
            border: "3px solid var(--ml-surface-soft)",
            borderTopColor: "var(--ml-text-primary)",
            animation: "majiSpin 0.75s linear infinite",
            flexShrink: 0,
          }}
        />
        <span style={{ fontSize: 13, fontWeight: 700, color: "var(--ml-text-secondary)" }}>Loading portfolio data…</span>
      </div>
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(220px, 1fr))", gap: 16 }}>
        {[1, 2, 3].map((i) => (
          <div
            key={i}
            style={{
              height: 120,
              borderRadius: 14,
              background: "var(--ml-border)",
              animation: "majiPulse 1.4s ease-in-out infinite",
            }}
          />
        ))}
      </div>
    </div>
  );
}
