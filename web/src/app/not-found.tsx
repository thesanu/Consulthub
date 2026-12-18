import Link from "next/link";
import { LogoMark } from "@/components/brand/Logo";

export default function NotFound() {
  return (
    <main id="main" className="mx-auto flex min-h-screen max-w-lg flex-col items-center justify-center px-5 text-center">
      <LogoMark size={48} />
      <p className="mt-6 text-sm font-medium uppercase tracking-widest text-brand-ink">404</p>
      <h1 className="mt-1 text-3xl">We couldn&apos;t find that page</h1>
      <p className="mt-2 text-muted">The link may be old or mistyped.</p>
      <div className="mt-6 flex gap-3">
        <Link href="/" className="rounded-lg bg-brand px-4 py-2 text-sm font-medium text-white hover:bg-brand-hover">Home</Link>
        <Link href="/dashboard" className="rounded-lg border border-line px-4 py-2 text-sm font-medium hover:bg-brand-soft">Dashboard</Link>
      </div>
    </main>
  );
}
