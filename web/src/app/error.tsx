"use client";
import { useEffect } from "react";
import Link from "next/link";
import { LogoMark } from "@/components/brand/Logo";

export default function Error({ error, reset }: { error: Error & { digest?: string }; reset: () => void }) {
  useEffect(() => { console.error(error); }, [error]);
  return (
    <main id="main" className="mx-auto flex min-h-screen max-w-lg flex-col items-center justify-center px-5 text-center">
      <LogoMark size={48} />
      <h1 className="mt-6 text-3xl">Something went wrong</h1>
      <p className="mt-2 text-muted">We hit an unexpected problem. It has been reported. You can try again, or go back to the home page.{error.digest ? ` (Reference: ${error.digest})` : ""}</p>
      <div className="mt-6 flex gap-3">
        <button onClick={reset} className="rounded-lg bg-brand px-4 py-2 text-sm font-medium text-white hover:bg-brand-hover">Try again</button>
        <Link href="/" className="rounded-lg border border-line px-4 py-2 text-sm font-medium hover:bg-brand-soft">Home</Link>
      </div>
    </main>
  );
}
