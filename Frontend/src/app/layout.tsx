import type { Metadata, Viewport } from "next";
import "./globals.css";
import { AuthProvider } from "@/contexts/AuthContext";

export const viewport: Viewport = {
  width: "device-width",
  initialScale: 1,
  maximumScale: 5,
};

export const metadata: Metadata = {
  title: {
    default: "PropertyLedger & MajiLedger — Utility Management & Property Operations",
    template: "%s | MajiLedger",
  },
  description:
    "MajiLedger & PropertyLedger enable tenants to buy prepaid water tokens via mobile payment, while giving property owners full visibility into their portfolio and utility management.",
  keywords: ["prepaid water", "water token", "utility management", "property management", "M-Pesa"],
  openGraph: {
    title: "PropertyLedger & MajiLedger",
    description: "Smart utility management and property operations platform by Space KC.",
    type: "website",
  },
};

export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <html lang="en" data-scroll-behavior="smooth">
      <body className="antialiased" suppressHydrationWarning>
        <AuthProvider>{children}</AuthProvider>
      </body>
    </html>
  );
}
