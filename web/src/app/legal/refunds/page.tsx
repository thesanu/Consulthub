import type { Metadata } from "next";
import { PublicShell } from "@/components/site/SiteChrome";

export const metadata: Metadata = { title: "Refund Policy", description: "When and how refunds are issued.", alternates: { canonical: "/legal/refunds" } };

export default function Page() {
  return (
    <PublicShell>
      <article className="mx-auto max-w-3xl px-5 py-16">
        <h1 className="text-4xl">Refund Policy</h1>
        <p className="mt-4 rounded-xl border border-dashed border-line bg-brand-soft px-4 py-3 text-sm text-brand-ink">
          Template outline, not legal text. Have a lawyer replace each section below with the final wording before launch. Under-18 users and payments make this important.
        </p>
        <div className="mt-8 space-y-8">
          <section><h2 className="text-2xl">Eligibility</h2><p className="mt-2 text-muted">State the window (for example 7 days from purchase) and conditions (for example limited usage of the paid plan).</p></section>
          <section><h2 className="text-2xl">How to request</h2><p className="mt-2 text-muted">Email support with your invoice number. Refunds are reviewed by the team.</p></section>
          <section><h2 className="text-2xl">How refunds are paid</h2><p className="mt-2 text-muted">Back to the original payment method, usually in 5-7 working days after approval.</p></section>
          <section><h2 className="text-2xl">What happens to your plan</h2><p className="mt-2 text-muted">An approved refund ends the paid plan and returns the account to Free.</p></section>
          <section><h2 className="text-2xl">Failed or duplicate payments</h2><p className="mt-2 text-muted">If money was deducted but the plan is not active, contact support; duplicates are refunded.</p></section>
        </div>
      </article>
    </PublicShell>
  );
}
