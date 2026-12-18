import type { Metadata } from "next";
import { PublicShell } from "@/components/site/SiteChrome";

export const metadata: Metadata = { title: "Privacy Policy", description: "What data is collected and why.", alternates: { canonical: "/legal/privacy" } };

export default function Page() {
  return (
    <PublicShell>
      <article className="mx-auto max-w-3xl px-5 py-16">
        <h1 className="text-4xl">Privacy Policy</h1>
        <p className="mt-4 rounded-xl border border-dashed border-line bg-brand-soft px-4 py-3 text-sm text-brand-ink">
          Template outline, not legal text. Have a lawyer replace each section below with the final wording before launch. Under-18 users and payments make this important.
        </p>
        <div className="mt-8 space-y-8">
          <section><h2 className="text-2xl">Data we collect</h2><p className="mt-2 text-muted">Account details, profile, conversations and reports, payment records (not card numbers), device and usage data.</p></section>
          <section><h2 className="text-2xl">Why and legal basis</h2><p className="mt-2 text-muted">Providing the service, security, payments, support, improving the product, legal compliance. Reference the Digital Personal Data Protection Act, 2023 as applicable.</p></section>
          <section><h2 className="text-2xl">Who processes it</h2><p className="mt-2 text-muted">List processors: hosting, database, AI providers (Anthropic, OpenAI), email/SMS, payments (Razorpay), analytics (only with consent).</p></section>
          <section><h2 className="text-2xl">Children</h2><p className="mt-2 text-muted">Rules for under-18 users, verifiable parental consent, and limits on profiling.</p></section>
          <section><h2 className="text-2xl">Retention and deletion</h2><p className="mt-2 text-muted">How long data is kept and how users delete conversations, reports or their account.</p></section>
          <section><h2 className="text-2xl">Your rights</h2><p className="mt-2 text-muted">Access, correction, deletion, withdrawal of consent, grievance redressal and how to exercise them.</p></section>
          <section><h2 className="text-2xl">Security and breaches</h2><p className="mt-2 text-muted">Measures taken and how incidents are reported.</p></section>
          <section><h2 className="text-2xl">Contact and grievance officer</h2><p className="mt-2 text-muted">Name and email of the grievance officer.</p></section>
        </div>
      </article>
    </PublicShell>
  );
}
