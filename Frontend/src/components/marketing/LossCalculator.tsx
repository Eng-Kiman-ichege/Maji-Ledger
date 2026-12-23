"use client";

import { useState } from "react";
import Link from "next/link";
import { BRAND_TOKENS } from "@/lib/marketing/siteConfig";

interface LossCalculatorProps {
  variant: "home" | "utility";
}

function formatKes(value: number): string {
  return `KES ${new Intl.NumberFormat("en-KE").format(Math.round(value))}`;
}

function sliderBackground(value: number, min: number, max: number): string {
  if (max <= min) return "var(--ml-border)";
  const pct = Math.max(0, Math.min(100, ((value - min) / (max - min)) * 100));
  return `linear-gradient(90deg, ${BRAND_TOKENS.amber} ${pct}%, var(--ml-border) ${pct}%)`;
}

export default function LossCalculator({ variant }: LossCalculatorProps) {
  const [units, setUnits] = useState(24);
  const [avgRent, setAvgRent] = useState(15000);
  const [avgWaterBill, setAvgWaterBill] = useState(600);
  const [unitsChased, setUnitsChased] = useState(4);
  const [caretakerHours, setCaretakerHours] = useState(8);

  const handleUnitsChange = (nextUnits: number) => {
    setUnits(nextUnits);
    setUnitsChased((prev) => Math.min(prev, nextUnits));
  };

  const rentLoss = unitsChased * avgRent;
  const waterLoss = unitsChased * avgWaterBill;
  const monthlyLoss = variant === "home" ? unitsChased * (avgRent + avgWaterBill) : waterLoss;
  const yearlyLoss = monthlyLoss * 12;
  const yearlyHours = caretakerHours * 12;

  return (
    <div
      style={{
        display: "grid",
        gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 340px), 1fr))",
        gap: 24,
        alignItems: "stretch",
      }}
    >
      {/* Left: Controls Card */}
      <div
        style={{
          background: BRAND_TOKENS.surfaceCard,
          border: `1px solid ${BRAND_TOKENS.border}`,
          borderRadius: 18,
          padding: "28px 28px",
          display: "flex",
          flexDirection: "column",
          justifyContent: "space-between",
          gap: 24,
        }}
      >
        <div>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "baseline", gap: 12, marginBottom: 10 }}>
            <label htmlFor={`calc-units-${variant}`} style={{ fontSize: 15, fontWeight: 600, color: BRAND_TOKENS.ink }}>
              Units in your building
            </label>
            <span style={{ fontSize: 15, fontWeight: 700, color: BRAND_TOKENS.ink, whiteSpace: "nowrap" }}>
              {units}
            </span>
          </div>
          <input
            id={`calc-units-${variant}`}
            type="range"
            className="ml-slider"
            min={4}
            max={200}
            step={1}
            value={units}
            onChange={(e) => handleUnitsChange(Number(e.target.value))}
            style={{ background: sliderBackground(units, 4, 200) }}
          />
        </div>

        {variant === "home" && (
          <div>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "baseline", gap: 12, marginBottom: 10 }}>
              <label htmlFor="calc-rent-home" style={{ fontSize: 15, fontWeight: 600, color: BRAND_TOKENS.ink }}>
                Average rent per unit (KES / month)
              </label>
              <span style={{ fontSize: 15, fontWeight: 700, color: BRAND_TOKENS.ink, whiteSpace: "nowrap" }}>
                {formatKes(avgRent)}
              </span>
            </div>
            <input
              id="calc-rent-home"
              type="range"
              className="ml-slider"
              min={2000}
              max={60000}
              step={500}
              value={avgRent}
              onChange={(e) => setAvgRent(Number(e.target.value))}
              style={{ background: sliderBackground(avgRent, 2000, 60000) }}
            />
          </div>
        )}

        <div>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "baseline", gap: 12, marginBottom: 10 }}>
            <label htmlFor={`calc-water-${variant}`} style={{ fontSize: 15, fontWeight: 600, color: BRAND_TOKENS.ink }}>
              Average water bill per unit (KES / month)
            </label>
            <span style={{ fontSize: 15, fontWeight: 700, color: BRAND_TOKENS.ink, whiteSpace: "nowrap" }}>
              {formatKes(avgWaterBill)}
            </span>
          </div>
          <input
            id={`calc-water-${variant}`}
            type="range"
            className="ml-slider"
            min={100}
            max={3000}
            step={50}
            value={avgWaterBill}
            onChange={(e) => setAvgWaterBill(Number(e.target.value))}
            style={{ background: sliderBackground(avgWaterBill, 100, 3000) }}
          />
        </div>

        <div>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "baseline", gap: 12, marginBottom: 10 }}>
            <label htmlFor={`calc-chased-${variant}`} style={{ fontSize: 15, fontWeight: 600, color: BRAND_TOKENS.ink }}>
              {variant === "home"
                ? "Units you have to chase each month"
                : "Units you have to chase for water money"}
            </label>
            <span style={{ fontSize: 15, fontWeight: 700, color: BRAND_TOKENS.ink, whiteSpace: "nowrap" }}>
              {unitsChased} of {units} units
            </span>
          </div>
          <input
            id={`calc-chased-${variant}`}
            type="range"
            className="ml-slider"
            min={0}
            max={units}
            step={1}
            value={unitsChased}
            onChange={(e) => setUnitsChased(Number(e.target.value))}
            style={{ background: sliderBackground(unitsChased, 0, units) }}
          />
        </div>

        {variant === "utility" && (
          <div>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "baseline", gap: 12, marginBottom: 10 }}>
              <label htmlFor="calc-hours-utility" style={{ fontSize: 15, fontWeight: 600, color: BRAND_TOKENS.ink }}>
                Caretaker hours on readings &amp; billing / month
              </label>
              <span style={{ fontSize: 15, fontWeight: 700, color: BRAND_TOKENS.ink, whiteSpace: "nowrap" }}>
                {caretakerHours} hrs
              </span>
            </div>
            <input
              id="calc-hours-utility"
              type="range"
              className="ml-slider"
              min={0}
              max={40}
              step={1}
              value={caretakerHours}
              onChange={(e) => setCaretakerHours(Number(e.target.value))}
              style={{ background: sliderBackground(caretakerHours, 0, 40) }}
            />
          </div>
        )}
      </div>

      {/* Right: Output Card */}
      <div
        style={{
          background: BRAND_TOKENS.navy,
          borderRadius: 18,
          padding: "32px 32px",
          color: "#FFFFFF",
          display: "flex",
          flexDirection: "column",
          justifyContent: "space-between",
          gap: 20,
        }}
      >
        <div>
          <div style={{ fontSize: 15, color: BRAND_TOKENS.mutedNavy, marginBottom: 10 }}>
            Every month you&apos;re chasing about
          </div>
          <div
            className="ml-serif"
            style={{
              fontSize: "clamp(38px, 5vw, 52px)",
              fontWeight: 700,
              color: BRAND_TOKENS.amber,
              lineHeight: 1.05,
              letterSpacing: "-0.02em",
              marginBottom: 14,
            }}
          >
            {formatKes(monthlyLoss)}
          </div>

          {variant === "home" ? (
            <>
              <div style={{ fontSize: 15, color: BRAND_TOKENS.mutedNavy, marginBottom: 10 }}>
                Rent: <strong style={{ color: "#FFFFFF" }}>{formatKes(rentLoss)}</strong>
                {" · "}
                Water: <strong style={{ color: "#FFFFFF" }}>{formatKes(waterLoss)}</strong>
              </div>
              <div style={{ fontSize: 16, color: "#FFFFFF" }}>
                That&apos;s <strong style={{ fontWeight: 700 }}>{formatKes(yearlyLoss)}</strong> a year.
              </div>
            </>
          ) : (
            <>
              <div style={{ fontSize: 16, color: BRAND_TOKENS.mutedNavy, lineHeight: 1.55, marginBottom: 16 }}>
                That&apos;s <strong style={{ color: "#FFFFFF" }}>{formatKes(yearlyLoss)}</strong> a year, plus{" "}
                <strong style={{ color: "#FFFFFF" }}>{yearlyHours} hours</strong> of your caretaker&apos;s time.
              </div>
              <div
                style={{
                  borderTop: "1px solid rgba(255,255,255,0.12)",
                  paddingTop: 14,
                  fontSize: 14,
                  color: BRAND_TOKENS.subMutedNavy,
                  lineHeight: 1.5,
                }}
              >
                With prepaid meters, water is paid for before it&apos;s used, so there&apos;s nothing left to chase.
              </div>
            </>
          )}
        </div>

        <div>
          <Link
            href="/get-started"
            style={{
              display: "inline-flex",
              alignItems: "center",
              justifyContent: "center",
              background: BRAND_TOKENS.amber,
              color: BRAND_TOKENS.onAmber,
              fontWeight: 700,
              fontSize: 15,
              padding: "12px 22px",
              borderRadius: 12,
              textDecoration: "none",
              minHeight: 46,
            }}
          >
            Get Started Free
          </Link>
        </div>
      </div>
    </div>
  );
}
