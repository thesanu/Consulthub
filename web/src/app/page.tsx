import Link from "next/link";
import type { Metadata } from "next";
import { PublicShell } from "@/components/site/SiteChrome";
import { PlanCards } from "@/components/site/PlanCards";
import { LinkButton } from "@/components/ui";
import { IconBook, IconChat, IconGlobe, IconMic, IconReport, IconShield } from "@/components/brand/Icons";
import { getPublicPlans } from "@/lib/server/plans";
import { COMPANY_NAME, COMPANY_URL, DESCRIPTION, SITE_NAME, SITE_URL, TAGLINE } from "@/lib/site";

export const metadata: Metadata = { alternates: { canonical: "/" } };

const consultants = [
  { name: "Career Guide", line: "Find a direction that fits your strengths and interests.", who: "Anyone choosing or growing a career", icon: <IconChat /> },
  { name: "Student Guide", line: "Streams, courses, entrance exams and colleges, step by step.", who: "School and college students", icon: <IconBook /> },
  { name: "Job Switch Coach", line: "A realistic plan for your next role, skills and timing.", who: "Working professionals", icon: <IconReport /> },
];

const features = [
  { icon: <IconChat />, title: "Guidance that asks first", text: "Your consultant asks the questions that change the advice, then compares real options with their trade-offs." },
  { icon: <IconReport />, title: "A roadmap you can use", text: "Turn the conversation into a 30-60-90 day plan with specific, checkable steps. Print it or save it as a PDF." },
  { icon: <IconGlobe />, title: "Built for India", text: "Exams, courses, colleges and the job market, with clear notes on what to verify with official sources." },
  { icon: <IconMic />, title: "Talk or type", text: "Prefer speaking? Paid plans include voice conversations and live web research for up-to-date answers." },
  { icon: <IconShield />, title: "Private and careful", text: "Your chats stay yours and you control consent. Sensitive messages get a caring response and pointers to real help, not career advice." },
  { icon: <IconBook />, title: "Honest about limits", text: "No guarantees about admissions, jobs or salaries. We tell you what we cannot confirm." },
];

const faqs = [
  ["Is it really free to start?", "Yes. The Free plan includes the Career Guide with a daily message allowance, no card needed."],
  ["Is this a replacement for a human counsellor?", "No. It is AI guidance for exploring options and planning. For important decisions, speak with parents, teachers or a qualified professional too."],
  ["How is my data used?", "Your messages and profile are used to give you guidance and are processed by our AI provider under your consent. You can delete conversations and reports at any time."],
];

export default async function Home() {
  const plans = await getPublicPlans();
  const jsonLd = {
    "@context": "https://schema.org",
    "@graph": [
      { "@type": "Organization", name: COMPANY_NAME, url: COMPANY_URL },
      { "@type": "WebSite", name: SITE_NAME, url: SITE_URL, description: DESCRIPTION, publisher: { "@type": "Organization", name: COMPANY_NAME } },
    ],
  };

  return (
    <PublicShell>
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: JSON.stringify(jsonLd) }} />

      <section className="relative overflow-hidden">
        <div className="hero-glow absolute inset-0" aria-hidden />
        <div className="grid-fade absolute inset-0" aria-hidden />
        <div className="relative mx-auto grid max-w-6xl gap-12 px-5 pb-20 pt-16 md:grid-cols-[1.1fr_0.9fr] md:items-center md:pt-24">
          <div>
            <p className="inline-flex items-center gap-2 rounded-full border border-line bg-surface px-3 py-1 text-xs font-medium text-muted">
              <span className="h-1.5 w-1.5 rounded-full bg-brand" /> A product of {COMPANY_NAME}
            </p>
            <h1 className="mt-5 text-5xl leading-[1.05] md:text-6xl">{TAGLINE.replace(".", "")}<span className="text-brand-gradient">.</span></h1>
            <p className="mt-5 max-w-xl text-lg text-muted">Talk it through with an AI consultant that asks the right questions, compares real options, and turns the conversation into a roadmap you can act on.</p>
            <div className="mt-8 flex flex-wrap gap-3">
              <LinkButton href="/register" className="bg-brand-gradient px-6 py-3 text-base">Start free</LinkButton>
              <LinkButton href="/pricing" variant="secondary" className="px-6 py-3 text-base">See plans</LinkButton>
            </div>
            <p className="mt-4 text-sm text-muted">No card needed. AI guidance, not guarantees: always verify details with official sources.</p>
          </div>

          <div className="rounded-2xl border border-line bg-surface p-5 shadow-card" aria-label="Example conversation">
            <div className="flex items-center justify-between">
              <p className="text-xs font-medium uppercase tracking-wide text-muted">Student Guide</p>
              <span className="rounded-full bg-ok-soft px-2 py-0.5 text-xs text-ok">Online</span>
            </div>
            <div className="mt-4 space-y-3 text-sm">
              <div className="ml-auto max-w-[85%] rounded-2xl rounded-br-sm bg-brand px-4 py-2.5 text-white">I like biology but not the idea of becoming a doctor. What else is there after Class 12?</div>
              <div className="max-w-[92%] rounded-2xl rounded-bl-sm bg-surface-2 px-4 py-3 text-ink ring-1 ring-line">
                A few paths use biology without medicine: biotechnology, pharmacy, public health and bioinformatics.
                <ul className="mt-2 list-disc pl-5 text-muted"><li>Do you prefer lab work, or data and computers?</li><li>Any budget or city limits?</li></ul>
              </div>
              <div className="rounded-xl border border-dashed border-line px-3 py-2 text-xs text-muted">Ready? Create your 30-60-90 day roadmap →</div>
            </div>
          </div>
        </div>
      </section>

      <section id="consultants" className="border-y border-line bg-surface">
        <div className="mx-auto max-w-6xl px-5 py-16">
          <h2 className="text-3xl">Three consultants, one clear plan</h2>
          <p className="mt-2 max-w-2xl text-muted">Each consultant starts with a few quick questions so the advice fits you.</p>
          <div className="mt-8 grid gap-5 md:grid-cols-3">
            {consultants.map((c) => (
              <div key={c.name} className="rounded-2xl border border-line bg-surface-2 p-6">
                <span className="grid h-10 w-10 place-items-center rounded-xl bg-brand-soft text-brand-ink">{c.icon}</span>
                <h3 className="mt-4 text-xl">{c.name}</h3>
                <p className="mt-1 text-muted">{c.line}</p>
                <p className="mt-4 text-xs font-medium uppercase tracking-wide text-brand-ink">{c.who}</p>
              </div>
            ))}
          </div>
        </div>
      </section>

      <section className="mx-auto max-w-6xl px-5 py-16">
        <h2 className="text-3xl">How it works</h2>
        <ol className="mt-8 grid gap-5 md:grid-cols-3">
          {[["Tell us where you are", "A few quick questions about your studies, interests and goals."], ["Chat with your consultant", "Ask follow-ups, compare options and test ideas, by text or voice."], ["Get your roadmap", "A written plan with next steps you can print or save."]].map(([t, d], i) => (
            <li key={t} className="rounded-2xl border border-line bg-surface p-6">
              <span className="text-brand-gradient text-4xl font-semibold">{i + 1}</span>
              <h3 className="mt-2 text-lg">{t}</h3>
              <p className="mt-1 text-sm text-muted">{d}</p>
            </li>
          ))}
        </ol>
      </section>

      <section className="border-y border-line bg-surface">
        <div className="mx-auto max-w-6xl px-5 py-16">
          <h2 className="text-3xl">Made to be useful and trustworthy</h2>
          <div className="mt-8 grid gap-6 sm:grid-cols-2 lg:grid-cols-3">
            {features.map((f) => (
              <div key={f.title} className="flex gap-4">
                <span className="grid h-10 w-10 shrink-0 place-items-center rounded-xl bg-brand-soft text-brand-ink">{f.icon}</span>
                <div><h3 className="font-semibold">{f.title}</h3><p className="mt-1 text-sm text-muted">{f.text}</p></div>
              </div>
            ))}
          </div>
        </div>
      </section>

      <section id="pricing" className="mx-auto max-w-6xl px-5 py-16">
        <h2 className="text-3xl">Simple pricing</h2>
        <p className="mb-10 mt-2 text-muted">Start free. Upgrade when you want more conversations and personalised reports.</p>
        <PlanCards plans={plans} />
        <p className="mt-4 text-center text-xs text-muted">Plans are prepaid for the period shown and do not renew automatically. Prices include applicable taxes unless stated at checkout.</p>
      </section>

      <section className="border-t border-line bg-surface">
        <div className="mx-auto max-w-3xl px-5 py-16">
          <h2 className="text-3xl">Questions</h2>
          <div className="mt-6 divide-y divide-line rounded-2xl border border-line">
            {faqs.map(([q, a]) => (
              <details key={q} className="group p-5"><summary className="cursor-pointer list-none font-medium marker:hidden">{q}</summary><p className="mt-2 text-sm text-muted">{a}</p></details>
            ))}
          </div>
          <p className="mt-4 text-sm text-muted">More answers in the <Link href="/help" className="text-brand-ink underline">help centre</Link>.</p>
        </div>
      </section>

      <section className="mx-auto max-w-6xl px-5 py-16">
        <div className="bg-brand-gradient rounded-3xl px-8 py-12 text-center text-white">
          <h2 className="text-3xl">Ready for a clearer next step?</h2>
          <p className="mx-auto mt-2 max-w-xl text-white/85">Create a free account and start your first conversation in a minute.</p>
          <Link href="/register" className="mt-6 inline-block rounded-lg bg-white px-6 py-3 text-sm font-semibold text-indigo-700 hover:bg-white/90">Start free</Link>
        </div>
      </section>
    </PublicShell>
  );
}
