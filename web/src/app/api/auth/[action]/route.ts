import { NextRequest, NextResponse } from "next/server";
import { cookies } from "next/headers";
import {
  AuthResponse, GATEWAY_URL, REFRESH_COOKIE, clearSession, setSession,
} from "@/lib/server/session";

// Browser -> this route -> gateway. Tokens are put in httpOnly cookies here and never returned to page scripts.
const PASSTHROUGH = new Set([
  "register", "verify-email", "resend-verification", "forgot-password", "reset-password", "phone-send",
]);
// These return tokens, which are moved into httpOnly cookies here and never sent to the page.
const SIGN_IN = new Set(["login", "google", "apple", "facebook", "phone-login"]);
const PATHS: Record<string, string> = { "phone-send": "phone/send", "phone-login": "phone/login" };

async function callGateway(path: string, body: unknown) {
  return fetch(`${GATEWAY_URL}/api/identity/auth/${PATHS[path] ?? path}`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body ?? {}),
    cache: "no-store",
  });
}

function relay(res: Response, text: string) {
  return new NextResponse(text || null, {
    status: res.status,
    headers: { "Content-Type": res.headers.get("content-type") ?? "application/json" },
  });
}

export async function POST(req: NextRequest, ctx: { params: Promise<{ action: string }> }) {
  const { action } = await ctx.params;
  const body = await req.json().catch(() => ({}));

  if (SIGN_IN.has(action)) {
    const res = await callGateway(action, body);
    const text = await res.text();
    if (!res.ok) return relay(res, text);
    const auth = JSON.parse(text) as AuthResponse;
    await setSession(auth);
    return NextResponse.json({ user: auth.user });
  }

  if (action === "logout") {
    const jar = await cookies();
    const refreshToken = jar.get(REFRESH_COOKIE)?.value;
    if (refreshToken) await callGateway("logout", { refreshToken }).catch(() => null);
    await clearSession();
    return new NextResponse(null, { status: 204 });
  }

  if (PASSTHROUGH.has(action)) {
    const res = await callGateway(action, body);
    return relay(res, await res.text());
  }

  return NextResponse.json({ title: "Not found", status: 404 }, { status: 404 });
}
