import Link from "next/link";
import type { Plan } from "@/lib/types";
import { rupees } from "@/lib/format";
import { IconCheck } from "@/components/brand/Icons";

const CONSULTANT_NAMES: Record<string, string> = { career: "Career Guide", student: "Student Guide", job_switch: "Job Switch Coach" };

export function PlanCards({ plans }: { plans: Plan[] }) {
  const featured = plans.find((p) => p.id === "plus")?.id;
  return (
    <div className="grid gap-5 md:grid-cols-3">
      {plans.map((p) => {
        const e = p.entitlements;
        const highlight = p.id === featured;
        const features = [
          `${e.dailyMessages} messages per day`,
          e.monthlyReports > 0 ? `${e.monthlyReports} personalised reports per month` : "Reports not included",
          e.consultants.length > 1 ? "All 3 AI consultants" : `${CONSULTANT_NAMES[e.consultants[0]] ?? "1 consultant"} only`,
          ...(e.webResearch ? ["Live web research"] : []),
          ...(e.voice ? ["Voice conversations"] : []),
        ];
        return (
          <div key={p.id} className={`relative flex flex-col rounded-2xl border p-6 ${highlight ? "border-brand bg-surface shadow-card ring-1 ring-brand" : "border-line bg-surface"}`}>
            {highlight && <span className="absolute -top-3 left-6 rounded-full bg-brand-gradient px-3 py-0.5 text-xs font-medium text-white">Most popular</span>}
            <h3 className="text-xl">{p.name}</h3>
            <p className="mt-3 text-4xl font-semibold tracking-tight">{p.pricePaise === 0 ? "Free" : rupees(p.pricePaise)}{p.pricePaise > 0 && <span className="text-sm font-normal text-muted"> / {p.durationDays} days</span>}</p>
            <p className="mt-2 text-sm text-muted">{p.description}</p>
            <ul className="mt-5 space-y-2 text-sm">
              {features.map((f) => <li key={f} className="flex items-start gap-2"><IconCheck width={18} height={18} className="mt-0.5 shrink-0 text-brand-ink" />{f}</li>)}
            </ul>
            <Link href={p.pricePaise === 0 ? "/register" : `/plans`} className={`mt-6 rounded-lg px-4 py-2.5 text-center text-sm font-medium ${highlight ? "bg-brand text-white hover:bg-brand-hover" : "border border-line hover:bg-brand-soft"}`}>
              {p.pricePaise === 0 ? "Start free" : "Choose " + p.name}
            </Link>
          </div>
        );
      })}
    </div>
  );
}
