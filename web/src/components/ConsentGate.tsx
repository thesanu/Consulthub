"use client";
import Link from "next/link";
import type { Consent } from "@/lib/types";
import { Alert } from "@/components/ui";

const REQUIRED = ["terms", "privacy", "ai_processing"];

export const missingConsents = (consents: Consent[] | null) =>
  consents ? REQUIRED.filter((t) => !consents.find((c) => c.type === t && c.granted && c.current)) : [];

export function ConsentBanner({ consents }: { consents: Consent[] | null }) {
  if (missingConsents(consents).length === 0) return null;
  return (
    <Alert kind="info">
      Before you can chat with an AI consultant, please review and accept the required consents in{" "}
      <Link href="/settings#consents" className="font-medium underline">Settings</Link>.
    </Alert>
  );
}
