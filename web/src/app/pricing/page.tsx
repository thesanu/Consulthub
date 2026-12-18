import type { Metadata } from "next";
import { PublicShell } from "@/components/site/SiteChrome";
import { PlanCards } from "@/components/site/PlanCards";
import { getPublicPlans } from "@/lib/server/plans";
import { COMPANY_NAME } from "@/lib/site";

export const metadata: Metadata = { title: "Pricing", description: "Start free. Upgrade for more conversations, all consultants and personalised roadmap reports.", alternates: { canonical: "/pricing" } };

export default async function Pricing() {
  const plans = await getPublicPlans();
  return (
    <PublicShell>
      <section className="mx-auto max-w-6xl px-5 py-16">
        <h1 className="text-4xl">Pricing</h1>
        <p className="mb-10 mt-2 max-w-2xl text-muted">Start free. Upgrade when you want more conversations, every consultant and personalised reports. Payments are processed securely by Razorpay.</p>
        <PlanCards plans={plans} />
        <div className="mt-12 grid gap-6 md:grid-cols-3">
          {[["Prepaid, no surprises", "Each plan is paid up front for the period shown. It does not renew automatically."], ["Coupons and trials", "Have a code? Enter it on the Plans page after you sign in."], ["Fair refunds", "See our refund policy for what we cover and how long it takes."]].map(([t, d]) => (
            <div key={t} className="rounded-2xl border border-line bg-surface p-5"><h2 className="text-lg">{t}</h2><p className="mt-1 text-sm text-muted">{d}</p></div>
          ))}
        </div>
        <p className="mt-8 text-sm text-muted">Colleges, schools and organizations: group plans are coming soon. Contact {COMPANY_NAME} to join the waiting list.</p>
      </section>
    </PublicShell>
  );
}
