import type { Metadata } from "next";
import { PublicShell } from "@/components/site/SiteChrome";

export const metadata: Metadata = { title: "Cookie Policy", description: "How cookies and similar technologies are used.", alternates: { canonical: "/legal/cookies" } };

export default function Page() {
  return (
    <PublicShell>
      <article className="mx-auto max-w-3xl px-5 py-16">
        <h1 className="text-4xl">Cookie Policy</h1>
        <p className="mt-4 rounded-xl border border-dashed border-line bg-brand-soft px-4 py-3 text-sm text-brand-ink">
          Template outline, not legal text. Have a lawyer replace each section below with the final wording before launch. Under-18 users and payments make this important.
        </p>
        <div className="mt-8 space-y-8">
          <section><h2 className="text-2xl">Essential cookies</h2><p className="mt-2 text-muted">Sign-in session cookies (httpOnly), security and theme preference. Always on.</p></section>
          <section><h2 className="text-2xl">Analytics (optional)</h2><p className="mt-2 text-muted">PostHog, Google Analytics and Microsoft Clarity, only after you choose Accept analytics. Chats, forms and documents are not recorded.</p></section>
          <section><h2 className="text-2xl">Your choices</h2><p className="mt-2 text-muted">Use Cookie settings in the footer to change your decision at any time.</p></section>
          <section><h2 className="text-2xl">Third parties</h2><p className="mt-2 text-muted">Razorpay (payments) and sign-in providers may set their own cookies when you use them.</p></section>
        </div>
      </article>
    </PublicShell>
  );
}
