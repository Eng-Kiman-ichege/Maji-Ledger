"use client";

import { useEffect } from "react";
import { useRouter } from "next/navigation";
import { useAuth } from "@/contexts/AuthContext";
import { Droplets } from "lucide-react";

interface Props {
  /** If set, only users with one of these roles can view this content */
  allowedRoles?: string[];
  children: React.ReactNode;
}

export default function AuthGuard({ allowedRoles, children }: Props) {
  const { user, isLoading, isManager, activeSuite } = useAuth();
  const router = useRouter();

  useEffect(() => {
    if (isLoading) return;

    if (!user) {
      router.replace("/login");
      return;
    }

    if (allowedRoles && !allowedRoles.includes(user.role)) {
      // Redirect to the role-appropriate dashboard
      if (user.role === "Owner" && !isManager) {
        router.replace(activeSuite === "water" ? "/dashboard/landlord/water" : "/dashboard/landlord");
      } else if (user.role === "Tenant") {
        router.replace(activeSuite === "water" ? "/dashboard/tenant/water" : "/dashboard/tenant");
      } else {
        router.replace(activeSuite === "water" ? "/dashboard/water" : "/dashboard");
      }
    }
  }, [user, isLoading, router, allowedRoles, isManager, activeSuite]);

  if (isLoading || !user) {
    return (
      <div
        style={{
          minHeight: "100vh",
          display: "flex",
          alignItems: "center",
          justifyContent: "center",
          background: "var(--ml-surface-tint)",
        }}
      >
        <div style={{ textAlign: "center", color: "var(--ml-text-secondary)" }}>
          <Droplets size={36} color="#F2A93B" />
          <p style={{ marginTop: 12, fontSize: 14 }}>Verifying your session...</p>
        </div>
      </div>
    );
  }

  if (allowedRoles && !allowedRoles.includes(user.role)) {
    return null; // redirect in progress
  }

  return <>{children}</>;
}
