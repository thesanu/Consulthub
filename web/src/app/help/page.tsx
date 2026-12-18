import type { Metadata } from "next";
import { PublicShell } from "@/components/site/SiteChrome";
import { SUPPORT_EMAIL } from "@/lib/site";

export const metadata: Metadata = { title: "Help centre", description: "Answers about accounts, plans, payments, privacy and safety.", alternates: { canonical: "/help" } };

const sections: { title: string; items: [string, string][] }[] = [
  { title: "Getting started", items: [
    ["How do I start?", "Create a free account, verify your email, accept the consents in Settings, then choose a consultant and answer a few quick questions."],
    ["I did not get the verification email.", "Check spam first. On the sign-in page choose \"Resend verification email\". Emails can take a few minutes."],
    ["Can I sign in with Google, Apple or my phone?", "Yes, where enabled. To sign in with your phone, first add and verify your mobile number in Settings."],
  ]},
  { title: "Plans and billing", items: [
    ["What does each plan include?", "See the Pricing page. Limits reset daily (messages) and monthly (reports)."],
    ["Do plans renew automatically?", "No. Plans are prepaid for the period shown. Buying another plan replaces your current one immediately."],
    ["How do refunds work?", "Read the Refund Policy. Approved refunds go back to your original payment method and usually take 5-7 working days."],
    ["How do I get my invoice?", "Open Plans and scroll to Payment history. Each paid order has an invoice number."],
  ]},
  { title: "Privacy and safety", items: [
    ["Who can see my conversations?", "Only you, plus the systems that process them to generate answers. We do not sell your data. See the Privacy Policy."],
    ["Can I delete my conversations?", "Yes. Delete any conversation or report from its page. Deleting a conversation also deletes reports made from it."],
    ["What if I am struggling emotionally?", "ConsultHub cannot give crisis support. In India you can call Tele-MANAS on 14416 (free, 24x7). If you are in immediate danger, call your local emergency number."],
    ["Is the advice always right?", "No. AI can make mistakes. Verify admissions, exams, fees and jobs with official sources and talk to people you trust."],
  ]},
  { title: "Troubleshooting", items: [
    ["The AI says I reached my limit.", "Daily message limits reset at midnight UTC. You can upgrade on the Plans page."],
    ["My payment went through but the plan is not active.", "Wait a minute and refresh. If it is still missing, email us with the invoice or payment reference."],
    ["Voice does not work.", "Allow microphone access in your browser and check that voice is included in your plan."],
  ]},
];

export default function Help() {
  return (
    <PublicShell>
      <section className="mx-auto max-w-3xl px-5 py-16">
        <h1 className="text-4xl">Help centre</h1>
        <p className="mt-2 text-muted">Quick answers. Still stuck? Email <a className="text-brand-ink underline" href={`mailto:${SUPPORT_EMAIL}`}>{SUPPORT_EMAIL}</a>.</p>
        {sections.map((s) => (
          <div key={s.title} className="mt-10">
            <h2 className="text-2xl">{s.title}</h2>
            <div className="mt-4 divide-y divide-line rounded-2xl border border-line bg-surface">
              {s.items.map(([q, a]) => (
                <details key={q} className="p-5"><summary className="cursor-pointer list-none font-medium marker:hidden">{q}</summary><p className="mt-2 text-sm text-muted">{a}</p></details>
              ))}
            </div>
          </div>
        ))}
      </section>
    </PublicShell>
  );
}
