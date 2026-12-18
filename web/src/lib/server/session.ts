import "server-only";
import { cookies } from "next/headers";

export const ACCESS_COOKIE = "ch_access";
export const REFRESH_COOKIE = "ch_refresh";
export const GATEWAY_URL = process.env.GATEWAY_URL ?? "http://localhost:8080";

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
  user: { id: string; email: string; fullName: string; role: string; emailVerified: boolean; createdAt: string };
}

// Tokens live only in httpOnly cookies, so page scripts can never read them.
function cookieOptions(expires: Date) {
  return {
    httpOnly: true,
    sameSite: "lax" as const,
    secure: process.env.COOKIE_SECURE === "true",
    path: "/",
    expires,
  };
}

export async function setSession(auth: AuthResponse) {
  const jar = await cookies();
  jar.set(ACCESS_COOKIE, auth.accessToken, cookieOptions(new Date(auth.accessTokenExpiresAt)));
  jar.set(REFRESH_COOKIE, auth.refreshToken, cookieOptions(new Date(auth.refreshTokenExpiresAt)));
}

export async function clearSession() {
  const jar = await cookies();
  jar.delete(ACCESS_COOKIE);
  jar.delete(REFRESH_COOKIE);
}

// Refresh tokens rotate, so parallel requests must share one refresh call instead of racing each other.
const inflight = new Map<string, Promise<AuthResponse | null>>();

export function refreshSession(refreshToken: string): Promise<AuthResponse | null> {
  const existing = inflight.get(refreshToken);
  if (existing) return existing;

  const promise = (async () => {
    try {
      const res = await fetch(`${GATEWAY_URL}/api/identity/auth/refresh`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ refreshToken }),
        cache: "no-store",
      });
      return res.ok ? ((await res.json()) as AuthResponse) : null;
    } catch {
      return null;
    }
  })();

  inflight.set(refreshToken, promise);
  setTimeout(() => inflight.delete(refreshToken), 15_000);
  return promise;
}
