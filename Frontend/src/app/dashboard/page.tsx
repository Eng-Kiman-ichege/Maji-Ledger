import type { Metadata } from "next";
import { Suspense } from "react";
import DashboardOverviewClient from "./DashboardOverviewClient";

export const metadata: Metadata = {
  title: "Dashboard | MajiLedger",
  description:
    "MajiLedger management dashboard — live overview of properties, meters, payments, and tokens.",
};

export default function DashboardPage() {
  return (
    <Suspense fallback={<div style={{ padding: 32, color: "var(--ml-text-secondary)" }}>Loading overview...</div>}>
      <DashboardOverviewClient />
    </Suspense>
  );
}
