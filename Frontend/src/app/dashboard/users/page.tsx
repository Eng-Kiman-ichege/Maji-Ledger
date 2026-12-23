import type { Metadata } from "next";
import { Suspense } from "react";
import UsersClient from "./UsersClient";

export const metadata: Metadata = {
  title: "User Management | MajiLedger",
  description: "Manage system administrators and property owner credentials with property-scoping access.",
};

export default function UsersPage() {
  return (
    <Suspense fallback={<div style={{ padding: "32px 36px", color: "var(--ml-text-secondary)" }}>Loading user management...</div>}>
      <UsersClient />
    </Suspense>
  );
}
