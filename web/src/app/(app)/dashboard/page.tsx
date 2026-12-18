"use client";
import Link from "next/link";
import { useUser } from "@/components/UserContext";
import { useApi } from "@/lib/hooks";
import type { Consent, Consultant, Conversation, SubscriptionInfo } from "@/lib/types";
import { Badge, Card, Loading, PageTitle } from "@/components/ui";
import { ConsentBanner } from "@/components/ConsentGate";
import { relativeTime } from "@/lib/format";

export default function Dashboard() {
  const user = useUser();
  const consultants = useApi<Consultant[]>("ai/consultants");
  const subscription = useApi<SubscriptionInfo>("billing/me/subscription");
  const consents = useApi<Consent[]>("core/consents");
  const conversations = useApi<Conversation[]>("ai/conversations");

  const sub = subscription.data;
  const used = sub?.usage.messagesToday ?? 0;
  const limit = sub?.entitlements.dailyMessages ?? 0;
  const pct = limit > 0 ? Math.min(100, Math.round((used / limit) * 100)) : 0;

  return (
    <div className="space-y-8">
      <PageTitle title={`Hello, ${user.fullName.split(" ")[0]}`} subtitle="Pick a consultant to start, or continue where you left off." />
      <ConsentBanner consents={consents.data} />

      {sub && (
        <Card className="flex flex-wrap items-center justify-between gap-4">
          <div>
            <p className="text-sm text-muted">Your plan</p>
            <p className="text-lg font-semibold">{sub.planName} {sub.expiresAt && sub.status === "active" && <span className="text-sm font-normal text-muted">until {new Date(sub.expiresAt).toLocaleDateString("en-IN")}</span>}</p>
          </div>
          <div className="min-w-56 flex-1">
            <div className="flex justify-between text-sm"><span>Messages today</span><span>{used} / {limit}</span></div>
            <div className="mt-1 h-2 overflow-hidden rounded-full bg-ink/10" role="progressbar" aria-valuenow={used} aria-valuemax={limit} aria-label="Messages used today">
              <div className={`h-full ${pct >= 90 ? "bg-danger" : "bg-brand"}`} style={{ width: `${pct}%` }} />
            </div>
          </div>
          {sub.planId === "free" && <Link href="/plans" className="text-sm font-medium text-brand-ink underline">Upgrade</Link>}
        </Card>
      )}

      <section>
        <h2 className="mb-3 text-xl font-semibold">Your consultants</h2>
        {consultants.loading ? <Loading /> : (
          <div className="grid gap-4 md:grid-cols-3">
            {consultants.data?.map((c) => {
              const included = sub?.entitlements.consultants.includes(c.id) ?? true;
              return (
                <Link key={c.id} href={included ? `/consultants/${c.id}` : "/plans"}
                  className="group rounded-xl border border-line border-l-4 border-l-brand bg-surface p-5 transition-shadow hover:shadow-md">
                  <div className="flex items-start justify-between gap-2">
                    <h3 className="text-lg font-semibold group-hover:text-brand-ink">{c.name}</h3>
                    {!included && <Badge tone="warn">Upgrade</Badge>}
                  </div>
                  <p className="mt-1 text-sm font-medium text-brand-ink">{c.tagline}</p>
                  <p className="mt-2 text-sm text-muted">{c.description}</p>
                </Link>
              );
            })}
          </div>
        )}
      </section>

      <section>
        <div className="mb-3 flex items-baseline justify-between"><h2 className="text-xl font-semibold">Recent conversations</h2><Link href="/chat" className="text-sm text-brand-ink underline">See all</Link></div>
        {conversations.loading ? <Loading /> : conversations.data && conversations.data.length > 0 ? (
          <ul className="divide-y divide-line rounded-xl border border-line bg-surface">
            {conversations.data.slice(0, 5).map((c) => (
              <li key={c.id}><Link href={`/chat/${c.id}`} className="flex items-center justify-between gap-3 px-4 py-3 hover:bg-paper"><span className="truncate">{c.title}</span><span className="shrink-0 text-xs text-muted">{relativeTime(c.updatedAt)}</span></Link></li>
            ))}
          </ul>
        ) : <p className="text-muted">No conversations yet. Choose a consultant above to begin.</p>}
      </section>
    </div>
  );
}
