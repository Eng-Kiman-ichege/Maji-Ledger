import type { Metadata, Viewport } from "next";
import "./globals.css";
import { AuthProvider } from "@/contexts/AuthContext";
import { ThemeProvider } from "@/contexts/ThemeContext";

export const viewport: Viewport = {
  width: "device-width",
  initialScale: 1,
  maximumScale: 5,
};

export const metadata: Metadata = {
  title: {
    default: "MajiLedger by SpaceKC — Rent, Utilities and Tenants in One Place",
    template: "%s | MajiLedger",
  },
  description:
    "MajiLedger by SpaceKC: prepaid water meters with M-Pesa top-ups, rent collection and tenant management, and bulk SMS & airtime in one place.",
  keywords: ["prepaid water", "water token", "utility billing", "property management", "bulk SMS", "M-Pesa"],
  openGraph: {
    title: "MajiLedger by SpaceKC",
    description: "Rent, utilities and tenants in one place.",
    type: "website",
  },
};

export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <html lang="en" data-theme="light" style={{ colorScheme: "light" }} data-scroll-behavior="smooth" suppressHydrationWarning>
      <body className="antialiased" suppressHydrationWarning>
        <script
          dangerouslySetInnerHTML={{
            __html: `(function(){try{var r=document.documentElement;var t=localStorage.getItem("majiledger_theme");if(t==="dark"){r.dataset.theme="dark";r.classList.add("dark");r.style.colorScheme="dark";}else{r.dataset.theme="light";r.classList.remove("dark");r.style.colorScheme="light";}}catch(e){}})();`,
          }}
        />
        <ThemeProvider>
          <AuthProvider>{children}</AuthProvider>
        </ThemeProvider>
      </body>
    </html>
  );
}
