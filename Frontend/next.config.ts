import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // Browser requests to /api/* are proxied dynamically at runtime by
  // src/app/api/[...path]/route.ts using BACKEND_INTERNAL_URL so changes in
  // Vercel environment variables take effect without rebuilding.
  turbopack: {
    rules: {
      "*.css": {
        loaders: ["@tailwindcss/turbopack"],
        as: "*.css",
      },
    },
  },
};

export default nextConfig;
