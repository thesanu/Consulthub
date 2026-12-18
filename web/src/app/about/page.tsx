import type { Metadata } from "next";
import { PublicShell } from "@/components/site/SiteChrome";
import { COMPANY_NAME, COMPANY_URL, SITE_NAME } from "@/lib/site";

export const metadata: Metadata = { title: "About", description: `${SITE_NAME} is built and operated by ${COMPANY_NAME}.`, alternates: { canonical: "/about" } };

export default function About() {
  return (
    <PublicShell>
      <section className="mx-auto max-w-3xl px-5 py-16">
        <h1 className="text-4xl">About {SITE_NAME}</h1>
        <p className="mt-4 text-lg text-muted">{SITE_NAME} helps students and professionals decide what to do next, with AI consultants that ask good questions and turn the answers into a plan.</p>
        <h2 className="mt-10 text-2xl">Built by {COMPANY_NAME}</h2>
        <p className="mt-3 text-muted">{SITE_NAME} is a product of <a className="text-brand-ink underline" href={COMPANY_URL} target="_blank" rel="noopener noreferrer">{COMPANY_NAME}</a>, a software company building web and business applications. It is designed, built and operated by the same team, so the product and the support behind it stay close together.</p>
        <p className="mt-6 rounded-xl bg-brand-soft px-4 py-3 text-sm text-brand-ink">Editable content: replace the company paragraph above with your official description, address and registration details (edit <code>web/src/app/about/page.tsx</code> and <code>web/src/lib/site.ts</code>).</p>
        <h2 className="mt-10 text-2xl">What we believe</h2>
        <ul className="mt-3 list-disc space-y-2 pl-5 text-muted">
          <li>Good guidance starts with good questions, not generic lists.</li>
          <li>AI should be honest about what it cannot confirm and never promise outcomes.</li>
          <li>Your information is yours: clear consent, easy deletion, no selling of data.</li>
        </ul>
      </section>
    </PublicShell>
  );
}
