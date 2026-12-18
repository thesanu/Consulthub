"use client";
import { useEffect, useRef, useState } from "react";
import { authApi } from "@/lib/api";

declare global {
  interface Window {
    google?: {
      accounts: {
        id: {
          initialize: (config: { client_id: string; callback: (r: { credential: string }) => void }) => void;
          renderButton: (el: HTMLElement, options: Record<string, unknown>) => void;
        };
      };
    };
  }
}

const CLIENT_ID = process.env.NEXT_PUBLIC_GOOGLE_CLIENT_ID;

/** "Continue with Google". Renders nothing unless NEXT_PUBLIC_GOOGLE_CLIENT_ID is configured. */
export function GoogleButton({ role, onSuccess, onError }: { role?: string; onSuccess: () => void; onError: (message: string) => void }) {
  const ref = useRef<HTMLDivElement>(null);
  const [ready, setReady] = useState(false);

  useEffect(() => {
    if (!CLIENT_ID) return;
    if (window.google) { setReady(true); return; }
    const script = document.createElement("script");
    script.src = "https://accounts.google.com/gsi/client";
    script.async = true;
    script.onload = () => setReady(true);
    document.head.appendChild(script);
  }, []);

  useEffect(() => {
    if (!ready || !CLIENT_ID || !ref.current || !window.google) return;
    window.google.accounts.id.initialize({
      client_id: CLIENT_ID,
      callback: async ({ credential }) => {
        try {
          await authApi("google", { idToken: credential, role });
          onSuccess();
        } catch (e) {
          onError(e instanceof Error ? e.message : "Google sign-in failed.");
        }
      },
    });
    window.google.accounts.id.renderButton(ref.current, { theme: "outline", size: "large", text: "continue_with", width: 320 });
  }, [ready, role, onSuccess, onError]);

  if (!CLIENT_ID) return null;
  return <div ref={ref} className="flex justify-center" />;
}
