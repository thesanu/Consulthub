"use client";
import { useEffect } from "react";

const DSN = process.env.NEXT_PUBLIC_SENTRY_DSN;

/** Browser error tracking. No personal data is attached (no cookies, IPs or user details). Does nothing without a DSN. */
export function SentryInit() {
  useEffect(() => {
    if (!DSN) return;
    void import("@sentry/browser").then((Sentry) => {
      Sentry.init({
        dsn: DSN,
        environment: process.env.NODE_ENV,
        tracesSampleRate: 0.1,
        beforeSend(event) {
          if (event.request) { delete event.request.cookies; delete event.request.headers; }
          return event;
        },
      });
    });
  }, []);
  return null;
}
