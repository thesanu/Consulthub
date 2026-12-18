"use client";
import { useEffect, useRef, useState } from "react";
import { authApi } from "@/lib/api";
import { GoogleButton } from "@/components/GoogleButton";

declare global {
  interface Window {
    AppleID?: {
      auth: {
        init: (config: Record<string, unknown>) => void;
        signIn: () => Promise<{ authorization: { id_token: string }; user?: { name?: { firstName?: string; lastName?: string } } }>;
      };
    };
    FB?: {
      init: (config: Record<string, unknown>) => void;
      login: (cb: (r: { authResponse?: { accessToken: string } }) => void, options: Record<string, unknown>) => void;
    };
  }
}

const APPLE_ID = process.env.NEXT_PUBLIC_APPLE_CLIENT_ID;
const FACEBOOK_ID = process.env.NEXT_PUBLIC_FACEBOOK_APP_ID;
const GOOGLE_ID = process.env.NEXT_PUBLIC_GOOGLE_CLIENT_ID;

export const hasSocialLogin = Boolean(APPLE_ID || FACEBOOK_ID || GOOGLE_ID);

function loadScript(src: string, id: string): Promise<void> {
  return new Promise((resolve, reject) => {
    if (document.getElementById(id)) return resolve();
    const s = document.createElement("script");
    s.id = id; s.src = src; s.async = true;
    s.onload = () => resolve();
    s.onerror = () => reject(new Error("Could not load the sign-in provider."));
    document.head.appendChild(s);
  });
}

const buttonClass = "flex w-full items-center justify-center gap-2 rounded-lg border border-line bg-surface px-4 py-2.5 text-sm font-medium text-ink transition-colors hover:bg-brand-soft disabled:opacity-50";

export function SocialLogin({ role, onSuccess, onError }: { role?: string; onSuccess: () => void; onError: (message: string) => void }) {
  const [busy, setBusy] = useState<"apple" | "facebook" | null>(null);
  const ready = useRef({ apple: false, facebook: false });

  useEffect(() => {
    if (APPLE_ID) {
      loadScript("https://appleid.cdn-apple.com/appleauth/static/jsapi/appleid/1/en_US/appleid.auth.js", "apple-js").then(() => {
        window.AppleID?.auth.init({ clientId: APPLE_ID, scope: "name email", redirectURI: window.location.origin, usePopup: true });
        ready.current.apple = true;
      }).catch(() => undefined);
    }
    if (FACEBOOK_ID) {
      loadScript("https://connect.facebook.net/en_US/sdk.js", "facebook-js").then(() => {
        window.FB?.init({ appId: FACEBOOK_ID, version: "v20.0", cookie: false });
        ready.current.facebook = true;
      }).catch(() => undefined);
    }
  }, []);

  async function apple() {
    if (!window.AppleID || !ready.current.apple) return onError("Apple sign-in is still loading. Please try again in a moment.");
    setBusy("apple");
    try {
      const result = await window.AppleID.auth.signIn();
      const name = [result.user?.name?.firstName, result.user?.name?.lastName].filter(Boolean).join(" ");
      await authApi("apple", { idToken: result.authorization.id_token, fullName: name || undefined, role });
      onSuccess();
    } catch (e) {
      // Closing the Apple window is not an error worth showing.
      const message = e instanceof Error ? e.message : "";
      if (!/popup_closed|user_cancelled|canceled/i.test(JSON.stringify(e) + message)) onError(message || "Apple sign-in failed.");
    } finally { setBusy(null); }
  }

  function facebook() {
    if (!window.FB || !ready.current.facebook) return onError("Facebook sign-in is still loading. Please try again in a moment.");
    setBusy("facebook");
    window.FB.login((response) => {
      const token = response.authResponse?.accessToken;
      if (!token) { setBusy(null); return; }
      authApi("facebook", { accessToken: token, role })
        .then(onSuccess)
        .catch((e) => onError(e instanceof Error ? e.message : "Facebook sign-in failed."))
        .finally(() => setBusy(null));
    }, { scope: "public_profile,email" });
  }

  if (!hasSocialLogin) return null;
  return (
    <div className="space-y-3">
      <div className="relative py-1 text-center text-xs text-muted"><span className="relative z-10 bg-surface px-3">or continue with</span><span className="absolute inset-x-0 top-1/2 h-px bg-line" aria-hidden /></div>
      <GoogleButton role={role} onSuccess={onSuccess} onError={onError} />
      {APPLE_ID && (
        <button type="button" onClick={apple} disabled={busy !== null} className={buttonClass}>
          <svg width="18" height="18" viewBox="0 0 24 24" fill="currentColor" aria-hidden><path d="M16.4 12.6c0-2.3 1.9-3.4 2-3.5-1.1-1.6-2.8-1.8-3.4-1.8-1.4-.1-2.8.9-3.5.9s-1.8-.8-3-.8c-1.5 0-3 .9-3.8 2.3-1.6 2.8-.4 6.9 1.2 9.2.8 1.1 1.7 2.4 2.9 2.3 1.2 0 1.6-.7 3-.7s1.8.7 3 .7c1.2 0 2.1-1.1 2.8-2.2.9-1.3 1.2-2.5 1.3-2.6-.1 0-2.5-1-2.5-3.8ZM14.2 5.9c.6-.8 1.1-1.8 1-2.9-.9 0-2 .6-2.7 1.4-.6.7-1.1 1.8-1 2.8 1 .1 2-.5 2.7-1.3Z" /></svg>
          Continue with Apple
        </button>
      )}
      {FACEBOOK_ID && (
        <button type="button" onClick={facebook} disabled={busy !== null} className={buttonClass}>
          <svg width="18" height="18" viewBox="0 0 24 24" fill="#1877f2" aria-hidden><path d="M24 12a12 12 0 1 0-13.9 11.9v-8.4H7.1V12h3V9.4c0-3 1.8-4.700 4.500-4.700 1.300 0 2.700.2 2.700.2v3h-1.500c-1.500 0-2 .9-2 1.900V12h3.400l-.5 3.500h-2.900v8.400A12 12 0 0 0 24 12Z" /></svg>
          Continue with Facebook
        </button>
      )}
    </div>
  );
}
