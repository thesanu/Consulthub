import { NextRequest, NextResponse } from "next/server";
import { cookies } from "next/headers";
import {
  ACCESS_COOKIE, AuthResponse, GATEWAY_URL, REFRESH_COOKIE, clearSession, refreshSession, setSession,
} from "@/lib/server/session";

// Authenticated pass-through to the API gateway: /api/gw/ai/conversations -> {gateway}/api/ai/conversations.
// Adds the bearer token from the cookie, refreshes it once on 401, and streams responses (chat uses SSE).
const PUBLIC_PATHS = new Set(["billing/plans"]);
export const dynamic = "force-dynamic";

async function handle(req: NextRequest, ctx: { params: Promise<{ path: string[] }> }) {
  const { path } = await ctx.params;
  const joined = path.join("/");

  // Login and token endpoints are only reachable through /api/auth so tokens stay in cookies.
  if (joined.startsWith("identity/auth/") || joined.includes("/internal/") || joined.includes("..")) {
    return NextResponse.json({ title: "Not found", status: 404 }, { status: 404 });
  }

  const url = `${GATEWAY_URL}/api/${path.map(encodeURIComponent).join("/")}${req.nextUrl.search}`;
  const jar = await cookies();
  let access = jar.get(ACCESS_COOKIE)?.value;
  const refresh = jar.get(REFRESH_COOKIE)?.value;
  let refreshed: AuthResponse | null = null;

  if (!access && refresh) {
    refreshed = await refreshSession(refresh);
    access = refreshed?.accessToken;
  }
  if (!access && !PUBLIC_PATHS.has(joined)) {
    if (refresh) await clearSession();
    return NextResponse.json({ title: "Please sign in.", status: 401, code: "unauthenticated" }, { status: 401 });
  }

  const hasBody = req.method !== "GET" && req.method !== "HEAD";
  const body = hasBody ? await req.arrayBuffer() : undefined;
  const call = (token?: string) =>
    fetch(url, {
      method: req.method,
      headers: {
        ...(hasBody ? { "Content-Type": req.headers.get("content-type") ?? "application/json" } : {}),
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
      },
      body,
      cache: "no-store",
      signal: req.signal,
    });

  let res = await call(access);
  if (res.status === 401 && refresh && !refreshed) {
    refreshed = await refreshSession(refresh);
    if (refreshed) res = await call(refreshed.accessToken);
  }

  if (refreshed) await setSession(refreshed);
  else if (res.status === 401 && refresh) await clearSession();

  const headers = new Headers();
  for (const name of ["content-type", "x-correlation-id", "retry-after"]) {
    const value = res.headers.get(name);
    if (value) headers.set(name, value);
  }
  if ((res.headers.get("content-type") ?? "").includes("text/event-stream")) {
    headers.set("Cache-Control", "no-cache, no-transform");
    headers.set("X-Accel-Buffering", "no");
  }
  return new Response(res.status === 204 ? null : res.body, { status: res.status, headers });
}

export { handle as GET, handle as POST, handle as PUT, handle as PATCH, handle as DELETE };
