import { NextRequest, NextResponse } from "next/server";

export const dynamic = "force-dynamic";

export function GET(req: NextRequest) {
  const country = req.headers.get("x-vercel-ip-country")?.trim().toUpperCase() || null;
  const region = req.headers.get("x-vercel-ip-country-region")?.trim() || null;
  const cityRaw = req.headers.get("x-vercel-ip-city");
  let city: string | null = null;
  if (cityRaw) {
    try {
      city = decodeURIComponent(cityRaw);
    } catch {
      city = cityRaw;
    }
  }

  return NextResponse.json(
    { country, region, city },
    {
      headers: {
        "Cache-Control": "no-store",
      },
    }
  );
}
