"use client";
import { useEffect, useState } from "react";
import Link from "next/link";

declare global {
  interface Window {
    dataLayer?: unknown[];
    gtag?: (...args: unknown[]) => void;
    clarity?: ((...args: unknown[]) => void) & { q?: unknown[] };
  }
}

const KEY = "ch_consent"; // "all" | "essential"
const OPEN_EVENT = "ch:open-consent";

const POSTHOG_KEY = process.env.NEXT_PUBLIC_POSTHOG_KEY;
const POSTHOG_HOST = process.env.NEXT_PUBLIC_POSTHOG_HOST ?? "https://us.i.posthog.com";
const GA_ID = process.env.NEXT_PUBLIC_GA_MEASUREMENT_ID;
const CLARITY_ID = process.env.NEXT_PUBLIC_CLARITY_ID;

let loaded = false;

function addScript(src: string) {
  const s = document.createElement("script");
  s.async = true;
  s.src = src;
  document.head.appendChild(s);
}

/** Starts analytics tools. Called only after the visitor chose "Accept all". */
async function startAnalytics() {
  if (loaded) return;
  loaded = true;

  if (POSTHOG_KEY) {
    const posthog = (await import("posthog-js")).default;
    posthog.init(POSTHOG_KEY, {
      api_host: POSTHOG_HOST,
      capture_pageview: "history_change",
      person_profiles: "identified_only",
      session_recording: { maskAllInputs: true, maskTextSelector: "[data-private]" },
    });
  }

  if (GA_ID) {
    window.dataLayer = window.dataLayer || [];
    window.gtag = function gtag(...args: unknown[]) { window.dataLayer?.push(args); };
    window.gtag("js", new Date());
    window.gtag("config", GA_ID, { anonymize_ip: true });
    addScript(`https://www.googletagmanager.com/gtag/js?id=${encodeURIComponent(GA_ID)}`);
  }

  if (CLARITY_ID) {
    const stub = function clarity(...args: unknown[]) { (stub.q = stub.q || []).push(args); } as NonNullable<Window["clarity"]>;
    window.clarity = window.clarity || stub;
    addScript(`https://www.clarity.ms/tag/${encodeURIComponent(CLARITY_ID)}`);
  }
}

const hasAnalytics = Boolean(POSTHOG_KEY || GA_ID || CLARITY_ID);

/** Cookie banner. Nothing but essential cookies is used until the visitor accepts analytics. */
export function CookieConsent() {
  const [open, setOpen] = useState(false);

  useEffect(() => {
    let stored: string | null = null;
    try { stored = localStorage.getItem(KEY); } catch { /* storage blocked */ }
    if (stored === "all") void startAnalytics();
    else if (stored === null && hasAnalytics) setOpen(true);

    const reopen = () => setOpen(true);
    window.addEventListener(OPEN_EVENT, reopen);
    return () => window.removeEventListener(OPEN_EVENT, reopen);
  }, []);

  function choose(value: "all" | "essential") {
    try { localStorage.setItem(KEY, value); } catch { /* the choice just lasts for this visit */ }
    setOpen(false);
    if (value === "all") void startAnalytics();
    else if (loaded) window.location.reload(); // withdrawing consent stops tools that are already running
  }

  if (!open) return null;
  return (
    <div role="dialog" aria-label="Cookie preferences" className="no-print fixed inset-x-3 bottom-3 z-50 mx-auto max-w-2xl rounded-2xl border border-line bg-surface p-4 shadow-card md:p-5">
      <p className="text-sm text-ink"><strong>Your privacy choices.</strong> We use essential cookies to keep you signed in. With your permission we also use analytics to improve the product. Chats and forms are never recorded.{" "}
        <Link href="/legal/cookies" className="text-brand-ink underline">Cookie policy</Link></p>
      <div className="mt-3 flex flex-wrap gap-2">
        <button onClick={() => choose("all")} className="rounded-lg bg-brand px-4 py-2 text-sm font-medium text-white hover:bg-brand-hover">Accept analytics</button>
        <button onClick={() => choose("essential")} className="rounded-lg border border-line px-4 py-2 text-sm font-medium text-ink hover:bg-brand-soft">Essential only</button>
      </div>
    </div>
  );
}

export function CookieSettingsButton({ className }: { className?: string }) {
  if (!hasAnalytics) return null;
  return <button type="button" className={className} onClick={() => window.dispatchEvent(new Event(OPEN_EVENT))}>Cookie settings</button>;
}
