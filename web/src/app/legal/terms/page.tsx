import type { Metadata } from "next";
import { PublicShell } from "@/components/site/SiteChrome";

export const metadata: Metadata = { title: "Terms of Service", description: "The rules for using the service.", alternates: { canonical: "/legal/terms" } };

export default function Page() {
  return (
    <PublicShell>
      <article className="mx-auto max-w-3xl px-5 py-16">
        <h1 className="text-4xl">Terms of Service</h1>
        <p className="mt-4 rounded-xl border border-dashed border-line bg-brand-soft px-4 py-3 text-sm text-brand-ink">
          Template outline, not legal text. Have a lawyer replace each section below with the final wording before launch. Under-18 users and payments make this important.
        </p>
        <div className="mt-8 space-y-8">
          <section><h2 className="text-2xl">Who we are</h2><p className="mt-2 text-muted">State the legal entity operating the service (Seema IT Solutions), registered address and contact details.</p></section>
          <section><h2 className="text-2xl">The service</h2><p className="mt-2 text-muted">Describe the AI guidance service, that it is informational, not professional (career, legal, medical, financial) advice, and may be inaccurate.</p></section>
          <section><h2 className="text-2xl">Accounts and age</h2><p className="mt-2 text-muted">Minimum age, parental consent for under-18 users, accuracy of information and account security.</p></section>
          <section><h2 className="text-2xl">Acceptable use</h2><p className="mt-2 text-muted">No misuse, no attempts to break or overload the service, no sharing of others&apos; personal data, no unlawful content.</p></section>
          <section><h2 className="text-2xl">Plans, payments and refunds</h2><p className="mt-2 text-muted">Prepaid periods, no automatic renewal, taxes, coupons and a link to the Refund Policy.</p></section>
          <section><h2 className="text-2xl">Intellectual property</h2><p className="mt-2 text-muted">Ownership of the service and of user content; licence to process content to provide the service.</p></section>
          <section><h2 className="text-2xl">Liability and governing law</h2><p className="mt-2 text-muted">Limitation of liability, governing law and jurisdiction in India.</p></section>
          <section><h2 className="text-2xl">Changes and contact</h2><p className="mt-2 text-muted">How changes are announced and how to reach you.</p></section>
        </div>
      </article>
    </PublicShell>
  );
}
