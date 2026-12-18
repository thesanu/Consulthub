import { NextResponse } from "next/server";
import { cookies } from "next/headers";
import { ACCESS_COOKIE, GATEWAY_URL } from "@/lib/server/session";

export const dynamic = "force-dynamic";

// Tells the admin page which browser-side integrations were configured when the web app was built.
// Only booleans are returned, never the values. Super admins only.
export async function GET() {
  const token = (await cookies()).get(ACCESS_COOKIE)?.value;
  if (!token) return NextResponse.json({ title: "Please sign in.", status: 401 }, { status: 401 });

  const me = await fetch(`${GATEWAY_URL}/api/identity/me`, { headers: { Authorization: `Bearer ${token}` }, cache: "no-store" }).catch(() => null);
  if (!me?.ok || ((await me.json()) as { role?: string }).role !== "super_admin")
    return NextResponse.json({ title: "Forbidden", status: 403 }, { status: 403 });

  // Literal property access so Next inlines the build-time values.
  return NextResponse.json({
    posthog: Boolean(process.env.NEXT_PUBLIC_POSTHOG_KEY),
    ga4: Boolean(process.env.NEXT_PUBLIC_GA_MEASUREMENT_ID),
    clarity: Boolean(process.env.NEXT_PUBLIC_CLARITY_ID),
    sentry: Boolean(process.env.NEXT_PUBLIC_SENTRY_DSN),
    turnstile: Boolean(process.env.NEXT_PUBLIC_TURNSTILE_SITE_KEY),
    google: Boolean(process.env.NEXT_PUBLIC_GOOGLE_CLIENT_ID),
    apple: Boolean(process.env.NEXT_PUBLIC_APPLE_CLIENT_ID),
    facebook: Boolean(process.env.NEXT_PUBLIC_FACEBOOK_APP_ID),
  });
}
