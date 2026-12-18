"use client";
import { useEffect, useState } from "react";
import { api } from "@/lib/api";
import { useApi } from "@/lib/hooks";
import { useUser } from "@/components/UserContext";
import type { IntegrationItem, Plan } from "@/lib/types";
import { Alert, Badge, Button, Card, Field, Input, Loading, PageTitle, Select, Textarea } from "@/components/ui";
import { rupees, shortDate, usd } from "@/lib/format";

type Tab = "overview" | "users" | "plans" | "coupons" | "orders" | "knowledge" | "integrations" | "feedback";
const TABS: { id: Tab; label: string }[] = [
  { id: "overview", label: "Overview" }, { id: "users", label: "Users" }, { id: "plans", label: "Plans" },
  { id: "coupons", label: "Coupons" }, { id: "orders", label: "Orders" }, { id: "knowledge", label: "Knowledge base" },
  { id: "integrations", label: "Integrations" }, { id: "feedback", label: "Feedback" },
];

export default function Admin() {
  const user = useUser();
  const [tab, setTab] = useState<Tab>("overview");
  if (user.role !== "super_admin") return <Alert>You do not have access to this page.</Alert>;
  return (
    <div>
      <PageTitle title="Admin" subtitle="Users, plans, revenue and AI usage." />
      <div role="tablist" className="mb-6 flex flex-wrap gap-1 border-b border-line">
        {TABS.map((t) => (
          <button key={t.id} role="tab" aria-selected={tab === t.id} onClick={() => setTab(t.id)}
            className={`-mb-px border-b-2 px-4 py-2 text-sm ${tab === t.id ? "border-brand font-medium text-brand-ink" : "border-transparent text-muted hover:text-ink"}`}>{t.label}</button>
        ))}
      </div>
      {tab === "overview" && <Overview />}
      {tab === "users" && <Users />}
      {tab === "plans" && <Plans />}
      {tab === "coupons" && <Coupons />}
      {tab === "orders" && <Orders />}
      {tab === "knowledge" && <Knowledge />}
      {tab === "integrations" && <Integrations />}
      {tab === "feedback" && <FeedbackList />}
    </div>
  );
}

function Table({ head, children }: { head: string[]; children: React.ReactNode }) {
  return (
    <div className="overflow-x-auto rounded-xl border border-line bg-surface">
      <table className="w-full text-left text-sm">
        <thead className="bg-paper text-muted"><tr>{head.map((h) => <th key={h} className="px-4 py-2 font-medium">{h}</th>)}</tr></thead>
        <tbody className="[&>tr]:border-t [&>tr]:border-line">{children}</tbody>
      </table>
    </div>
  );
}

interface Summary {
  activeUsers30d: number; revenuePaise30d: number; refundedPaise30d: number;
  activeSubscriptions: { planId: string; count: number }[];
  usageByModel: { model: string; calls: number; inputTokens: number; outputTokens: number; costMicros: number }[];
  usageByDay: { day: string; calls: number; costMicros: number }[];
}

function Overview() {
  const s = useApi<Summary>("billing/admin/summary");
  if (s.loading) return <Loading />;
  if (s.error || !s.data) return <Alert>{s.error?.message ?? "Could not load."}</Alert>;
  const d = s.data;
  const totalCost = d.usageByModel.reduce((sum, m) => sum + m.costMicros, 0);
  const max = Math.max(1, ...d.usageByDay.map((x) => x.calls));
  const stats = [
    { label: "Active users (30d)", value: String(d.activeUsers30d) },
    { label: "Revenue (30d)", value: rupees(d.revenuePaise30d) },
    { label: "Refunded (30d)", value: rupees(d.refundedPaise30d) },
    { label: "Est. AI cost (30d)", value: usd(totalCost) },
  ];
  return (
    <div className="space-y-6">
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        {stats.map((x) => <Card key={x.label}><p className="text-sm text-muted">{x.label}</p><p className="mt-1 font-serif text-3xl">{x.value}</p></Card>)}
      </div>
      <Card>
        <h2 className="mb-3 text-lg font-semibold">AI calls per day (last 14 days)</h2>
        {d.usageByDay.length === 0 ? <p className="text-sm text-muted">No usage yet.</p> : (
          <div className="flex h-32 items-end gap-1" role="img" aria-label="Bar chart of AI calls per day">
            {d.usageByDay.map((x) => (
              <div key={x.day} className="group flex flex-1 flex-col items-center justify-end" title={`${shortDate(x.day)}: ${x.calls} calls, ${usd(x.costMicros)}`}>
                <div className="w-full rounded-t bg-brand" style={{ height: `${Math.max(4, (x.calls / max) * 100)}%` }} />
              </div>
            ))}
          </div>
        )}
      </Card>
      <div className="grid gap-6 md:grid-cols-2">
        <div><h2 className="mb-2 text-lg font-semibold">Usage by model</h2>
          <Table head={["Model", "Calls", "Tokens in/out", "Est. cost"]}>
            {d.usageByModel.map((m) => <tr key={m.model}><td className="px-4 py-2">{m.model}</td><td className="px-4 py-2">{m.calls}</td><td className="px-4 py-2">{m.inputTokens.toLocaleString()} / {m.outputTokens.toLocaleString()}</td><td className="px-4 py-2">{usd(m.costMicros)}</td></tr>)}
          </Table></div>
        <div><h2 className="mb-2 text-lg font-semibold">Active subscriptions</h2>
          <Table head={["Plan", "Subscribers"]}>
            {d.activeSubscriptions.length === 0 ? <tr><td className="px-4 py-2 text-muted" colSpan={2}>None yet</td></tr> : d.activeSubscriptions.map((p) => <tr key={p.planId}><td className="px-4 py-2 capitalize">{p.planId}</td><td className="px-4 py-2">{p.count}</td></tr>)}
          </Table></div>
      </div>
      <p className="text-xs text-muted">Costs are estimates from token counts and the price table in the code (ConsultHub.Logic ModelPricing). Check your provider invoice for actuals.</p>
    </div>
  );
}

interface AdminUser { id: string; email: string; fullName: string; role: string; emailVerified: boolean; isActive: boolean; createdAt: string; lastLoginAt: string | null }
const ROLES = ["individual", "student", "parent", "college_admin", "organization_admin", "expert", "super_admin"];

function Users() {
  const [q, setQ] = useState("");
  const [page, setPage] = useState(1);
  const list = useApi<{ total: number; page: number; pageSize: number; items: AdminUser[] }>(`identity/admin/users?page=${page}&q=${encodeURIComponent(q)}`);
  const [error, setError] = useState<string | null>(null);

  async function patch(id: string, body: object) {
    setError(null);
    try { await api(`identity/admin/users/${id}`, { method: "PATCH", body }); await list.reload(); }
    catch (e) { setError(e instanceof Error ? e.message : "Update failed."); }
  }

  return (
    <div className="space-y-4">
      {error && <Alert>{error}</Alert>}
      <Input type="search" placeholder="Search by name or email" aria-label="Search users" value={q} onChange={(e) => { setQ(e.target.value); setPage(1); }} className="max-w-sm" />
      {list.loading && !list.data ? <Loading /> : list.data && (
        <>
          <Table head={["User", "Role", "Status", "Joined", "Last login"]}>
            {list.data.items.map((u) => (
              <tr key={u.id}>
                <td className="px-4 py-2"><div className="font-medium">{u.fullName}</div><div className="text-xs text-muted">{u.email}</div></td>
                <td className="px-4 py-2"><Select aria-label={`Role for ${u.email}`} value={u.role} onChange={(e) => patch(u.id, { role: e.target.value })} className="w-44">{ROLES.map((r) => <option key={r} value={r}>{r}</option>)}</Select></td>
                <td className="px-4 py-2"><div className="flex items-center gap-2">{u.isActive ? <Badge tone="brand">Active</Badge> : <Badge tone="warn">Disabled</Badge>}{!u.emailVerified && <Badge>Unverified</Badge>}<Button variant="ghost" onClick={() => patch(u.id, { isActive: !u.isActive })}>{u.isActive ? "Disable" : "Enable"}</Button></div></td>
                <td className="px-4 py-2">{shortDate(u.createdAt)}</td><td className="px-4 py-2">{shortDate(u.lastLoginAt) || "-"}</td>
              </tr>
            ))}
          </Table>
          <div className="flex items-center gap-3 text-sm">
            <Button variant="secondary" disabled={page <= 1} onClick={() => setPage(page - 1)}>Previous</Button>
            <span>Page {list.data.page} of {Math.max(1, Math.ceil(list.data.total / list.data.pageSize))} · {list.data.total} users</span>
            <Button variant="secondary" disabled={page * list.data.pageSize >= list.data.total} onClick={() => setPage(page + 1)}>Next</Button>
          </div>
        </>
      )}
    </div>
  );
}

const CONSULTANTS = ["career", "student", "job_switch"];

function Plans() {
  const plans = useApi<Plan[]>("billing/admin/plans");
  const [editing, setEditing] = useState<Plan | null>(null);
  const [message, setMessage] = useState<{ kind: "ok" | "error"; text: string } | null>(null);

  async function save(e: React.FormEvent) {
    e.preventDefault();
    if (!editing) return;
    try {
      await api(`billing/admin/plans/${editing.id}`, { method: "PUT", body: { name: editing.name, description: editing.description, pricePaise: editing.pricePaise, durationDays: editing.durationDays, entitlements: editing.entitlements, isActive: editing.isActive, sortOrder: editing.sortOrder } });
      setMessage({ kind: "ok", text: "Plan saved." }); setEditing(null); await plans.reload();
    } catch (err) { setMessage({ kind: "error", text: err instanceof Error ? err.message : "Could not save." }); }
  }

  const setEnt = (key: string, value: number | string | string[] | boolean) => editing && setEditing({ ...editing, entitlements: { ...editing.entitlements, [key]: value } });

  return (
    <div className="space-y-4">
      {message && <Alert kind={message.kind}>{message.text}</Alert>}
      {plans.loading ? <Loading /> : (
        <Table head={["Plan", "Price", "Msgs/day", "Reports/mo", "Consultants", "Active", ""]}>
          {plans.data?.map((p) => (
            <tr key={p.id}>
              <td className="px-4 py-2 font-medium">{p.name} <span className="text-xs text-muted">({p.id})</span></td><td className="px-4 py-2">{rupees(p.pricePaise)}</td>
              <td className="px-4 py-2">{p.entitlements.dailyMessages}</td><td className="px-4 py-2">{p.entitlements.monthlyReports}</td><td className="px-4 py-2">{p.entitlements.consultants.join(", ")}</td>
              <td className="px-4 py-2">{p.isActive ? "Yes" : "No"}</td><td className="px-4 py-2"><Button variant="secondary" onClick={() => { setMessage(null); setEditing(p); }}>Edit</Button></td>
            </tr>
          ))}
        </Table>
      )}
      {editing && (
        <Card>
          <h2 className="mb-4 text-lg font-semibold">Edit {editing.name}</h2>
          <form onSubmit={save} className="grid gap-4 md:grid-cols-3">
            <Field label="Name"><Input value={editing.name} onChange={(e) => setEditing({ ...editing, name: e.target.value })} required maxLength={60} /></Field>
            <Field label="Price (rupees)"><Input type="number" min={0} step="0.01" value={editing.pricePaise / 100} onChange={(e) => setEditing({ ...editing, pricePaise: Math.round(Number(e.target.value) * 100) })} /></Field>
            <Field label="Duration (days)"><Input type="number" min={1} value={editing.durationDays} onChange={(e) => setEditing({ ...editing, durationDays: Number(e.target.value) })} /></Field>
            <Field label="Messages per day"><Input type="number" min={0} value={editing.entitlements.dailyMessages} onChange={(e) => setEnt("dailyMessages", Number(e.target.value))} /></Field>
            <Field label="Reports per month"><Input type="number" min={0} value={editing.entitlements.monthlyReports} onChange={(e) => setEnt("monthlyReports", Number(e.target.value))} /></Field>
            <Field label="Max reply tokens"><Input type="number" min={100} value={editing.entitlements.maxReplyTokens} onChange={(e) => setEnt("maxReplyTokens", Number(e.target.value))} /></Field>
            <Field label="History messages sent to AI"><Input type="number" min={2} value={editing.entitlements.historyMessages} onChange={(e) => setEnt("historyMessages", Number(e.target.value))} /></Field>
            <Field label="Chat model"><Input value={editing.entitlements.chatModel} onChange={(e) => setEnt("chatModel", e.target.value)} /></Field>
            <Field label="Report model"><Input value={editing.entitlements.reportModel} onChange={(e) => setEnt("reportModel", e.target.value)} /></Field>
            <fieldset className="md:col-span-2"><legend className="mb-1 text-sm font-medium">Consultants included</legend>
              <div className="flex flex-wrap gap-4">{CONSULTANTS.map((c) => (
                <label key={c} className="flex items-center gap-2 text-sm"><input type="checkbox" checked={editing.entitlements.consultants.includes(c)} onChange={(e) => setEnt("consultants", e.target.checked ? [...editing.entitlements.consultants, c] : editing.entitlements.consultants.filter((x) => x !== c))} />{c}</label>
              ))}</div></fieldset>
            <fieldset className="md:col-span-3"><legend className="mb-1 text-sm font-medium">Premium features</legend>
              <div className="flex flex-wrap gap-6">
                <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={editing.entitlements.webResearch === true} onChange={(e) => setEnt("webResearch", e.target.checked)} />Live web research (needs Tavily)</label>
                <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={editing.entitlements.voice === true} onChange={(e) => setEnt("voice", e.target.checked)} />Voice conversations (needs Deepgram / ElevenLabs)</label>
              </div></fieldset>
            <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={editing.isActive} disabled={editing.id === "free"} onChange={(e) => setEditing({ ...editing, isActive: e.target.checked })} />Active (visible to buy)</label>
            <div className="md:col-span-3"><Field label="Description"><Textarea value={editing.description} onChange={(e) => setEditing({ ...editing, description: e.target.value })} maxLength={300} /></Field></div>
            <div className="flex gap-2 md:col-span-3"><Button type="submit">Save</Button><Button type="button" variant="ghost" onClick={() => setEditing(null)}>Cancel</Button></div>
          </form>
        </Card>
      )}
    </div>
  );
}

interface CouponRow { id: string; code: string; type: string; value: number; maxRedemptions: number; redeemed: number; validTo: string | null; planId: string | null; active: boolean }

function Coupons() {
  const list = useApi<CouponRow[]>("billing/admin/coupons");
  const [form, setForm] = useState({ code: "", type: "Percent", value: 10, maxRedemptions: 0, planId: "" });
  const [error, setError] = useState<string | null>(null);

  async function create(e: React.FormEvent) {
    e.preventDefault(); setError(null);
    try { await api("billing/admin/coupons", { body: { ...form, planId: form.planId || null } }); setForm({ ...form, code: "" }); await list.reload(); }
    catch (err) { setError(err instanceof Error ? err.message : "Could not create."); }
  }
  async function toggle(c: CouponRow) { await api(`billing/admin/coupons/${c.id}`, { method: "PATCH", body: { active: !c.active } }); await list.reload(); }

  return (
    <div className="space-y-4">
      <Card>
        <form onSubmit={create} className="grid items-end gap-3 md:grid-cols-6">
          <Field label="Code"><Input required value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value.toUpperCase() })} /></Field>
          <Field label="Type"><Select value={form.type} onChange={(e) => setForm({ ...form, type: e.target.value })}><option value="Percent">Percent off</option><option value="Fixed">Fixed (paise) off</option><option value="TrialDays">Free trial days</option></Select></Field>
          <Field label="Value"><Input type="number" min={1} required value={form.value} onChange={(e) => setForm({ ...form, value: Number(e.target.value) })} /></Field>
          <Field label="Max uses (0 = unlimited)"><Input type="number" min={0} value={form.maxRedemptions} onChange={(e) => setForm({ ...form, maxRedemptions: Number(e.target.value) })} /></Field>
          <Field label="Only plan (optional)"><Select value={form.planId} onChange={(e) => setForm({ ...form, planId: e.target.value })}><option value="">Any</option><option value="plus">plus</option><option value="pro">pro</option></Select></Field>
          <Button type="submit">Create</Button>
        </form>
        {error && <div className="mt-3"><Alert>{error}</Alert></div>}
      </Card>
      {list.loading ? <Loading /> : (
        <Table head={["Code", "Type", "Value", "Used", "Plan", "Status", ""]}>
          {list.data?.map((c) => (
            <tr key={c.id}><td className="px-4 py-2 font-medium">{c.code}</td><td className="px-4 py-2">{c.type}</td><td className="px-4 py-2">{c.value}</td><td className="px-4 py-2">{c.redeemed}{c.maxRedemptions > 0 ? ` / ${c.maxRedemptions}` : ""}</td><td className="px-4 py-2">{c.planId ?? "any"}</td><td className="px-4 py-2">{c.active ? "Active" : "Off"}</td><td className="px-4 py-2"><Button variant="ghost" onClick={() => toggle(c)}>{c.active ? "Deactivate" : "Activate"}</Button></td></tr>
          ))}
        </Table>
      )}
    </div>
  );
}

interface OrderRow { id: string; userId: string; planId: string; amountPaise: number; provider: string; status: string; couponCode: string | null; invoiceNumber: string | null; createdAt: string }

function Orders() {
  const list = useApi<OrderRow[]>("billing/admin/orders");
  const [error, setError] = useState<string | null>(null);
  async function refund(o: OrderRow) {
    if (!confirm(`Refund ${rupees(o.amountPaise)} and cancel the subscription?`)) return;
    setError(null);
    try { await api(`billing/admin/orders/${o.id}/refund`, { method: "POST", body: {} }); await list.reload(); }
    catch (e) { setError(e instanceof Error ? e.message : "Refund failed."); }
  }
  return (
    <div className="space-y-4">
      {error && <Alert>{error}</Alert>}
      {list.loading ? <Loading /> : (
        <Table head={["Date", "Invoice", "Plan", "Amount", "Provider", "Status", ""]}>
          {list.data?.map((o) => (
            <tr key={o.id}><td className="px-4 py-2">{shortDate(o.createdAt)}</td><td className="px-4 py-2">{o.invoiceNumber ?? "-"}</td><td className="px-4 py-2 capitalize">{o.planId}</td><td className="px-4 py-2">{rupees(o.amountPaise)}{o.couponCode && <span className="text-xs text-muted"> ({o.couponCode})</span>}</td><td className="px-4 py-2">{o.provider}</td><td className="px-4 py-2 capitalize">{o.status}</td><td className="px-4 py-2">{o.status === "paid" && <Button variant="ghost" onClick={() => refund(o)}>Refund</Button>}</td></tr>
          ))}
        </Table>
      )}
    </div>
  );
}

interface FeedbackRow { id: string; email: string | null; type: string; message: string; status: string; createdAt: string }

function FeedbackList() {
  const list = useApi<FeedbackRow[]>("core/admin/feedback");
  async function setStatus(id: string, status: string) { await api(`core/admin/feedback/${id}`, { method: "PATCH", body: { status } }); await list.reload(); }
  if (list.loading) return <Loading />;
  if (!list.data?.length) return <p className="text-muted">No feedback yet.</p>;
  return (
    <ul className="space-y-3">
      {list.data.map((f) => (
        <li key={f.id}><Card>
          <div className="flex flex-wrap items-center justify-between gap-2"><div className="flex items-center gap-2"><Badge>{f.type}</Badge><span className="text-sm text-muted">{f.email ?? "unknown"} · {shortDate(f.createdAt)}</span></div>
            <Select aria-label="Status" value={f.status} onChange={(e) => setStatus(f.id, e.target.value)} className="w-28"><option value="new">new</option><option value="seen">seen</option><option value="done">done</option></Select></div>
          <p className="mt-2 whitespace-pre-wrap">{f.message}</p>
        </Card></li>
      ))}
    </ul>
  );
}

// ----------------------------------------------------------------------------------------------- knowledge base
interface KnowledgeDoc { id: string; title: string; consultantId: string | null; chunkCount: number; embedded: boolean; createdAt: string }

function Knowledge() {
  const list = useApi<{ embeddingsAvailable: boolean; items: KnowledgeDoc[] }>("ai/admin/knowledge");
  const [form, setForm] = useState({ title: "", consultantId: "", text: "" });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function add(e: React.FormEvent) {
    e.preventDefault(); setBusy(true); setError(null);
    try { await api("ai/admin/knowledge", { body: { ...form, consultantId: form.consultantId || null } }); setForm({ title: "", consultantId: "", text: "" }); await list.reload(); }
    catch (err) { setError(err instanceof Error ? err.message : "Could not add."); }
    finally { setBusy(false); }
  }
  async function remove(id: string) {
    if (!confirm("Delete this document?")) return;
    await api(`ai/admin/knowledge/${id}`, { method: "DELETE" }); await list.reload();
  }

  return (
    <div className="space-y-4">
      <Alert kind="info">Add reference text (exam calendars, course guides, college information, career notes). Consultants use the most relevant passages when answering.
        {list.data && !list.data.embeddingsAvailable && " No embedding provider is configured (OpenAI or Voyage key), so matching uses simple keyword search."}</Alert>
      <Card>
        <form onSubmit={add} className="space-y-3">
          {error && <Alert>{error}</Alert>}
          <div className="grid gap-3 md:grid-cols-2">
            <Field label="Title"><Input required minLength={2} maxLength={160} value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} /></Field>
            <Field label="Used by"><Select value={form.consultantId} onChange={(e) => setForm({ ...form, consultantId: e.target.value })}><option value="">All consultants</option><option value="career">Career Guide</option><option value="student">Student Guide</option><option value="job_switch">Job Switch Coach</option></Select></Field>
          </div>
          <Field label="Text" hint="Plain text, up to about 200,000 characters. It is split into passages automatically."><Textarea required minLength={20} rows={8} value={form.text} onChange={(e) => setForm({ ...form, text: e.target.value })} /></Field>
          <Button type="submit" loading={busy}>Add to knowledge base</Button>
        </form>
      </Card>
      {list.loading ? <Loading /> : (
        <Table head={["Title", "Used by", "Passages", "Search", "Added", ""]}>
          {list.data?.items.length === 0 && <tr><td className="px-4 py-3 text-muted" colSpan={6}>Nothing added yet.</td></tr>}
          {list.data?.items.map((d) => (
            <tr key={d.id}><td className="px-4 py-2 font-medium">{d.title}</td><td className="px-4 py-2">{d.consultantId ?? "all"}</td><td className="px-4 py-2">{d.chunkCount}</td><td className="px-4 py-2">{d.embedded ? "Semantic" : "Keyword"}</td><td className="px-4 py-2">{shortDate(d.createdAt)}</td><td className="px-4 py-2"><Button variant="ghost" onClick={() => remove(d.id)}>Delete</Button></td></tr>
          ))}
        </Table>
      )}
    </div>
  );
}

// ----------------------------------------------------------------------------------------------- integrations
type WebFlags = Partial<Record<"posthog" | "ga4" | "clarity" | "sentry" | "turnstile" | "google" | "apple" | "facebook", boolean>>;

// Browser-side switches that must also be set for these integrations to work end to end.
const WEB_FLAG: Record<string, keyof WebFlags> = { posthog: "posthog", ga4: "ga4", clarity: "clarity", turnstile: "turnstile", sentry: "sentry", "google-oauth": "google", "apple-signin": "apple", "facebook-login": "facebook" };

function Integrations() {
  const list = useApi<IntegrationItem[]>("core/admin/integrations");
  const [web, setWeb] = useState<WebFlags>({});
  const [filter, setFilter] = useState<"all" | "setup" | "done" | "later">("all");

  useEffect(() => { fetch("/api/web-integrations").then((r) => (r.ok ? r.json() : {})).then(setWeb).catch(() => undefined); }, []);

  if (list.loading) return <Loading />;
  if (list.error || !list.data) return <Alert>{list.error?.message ?? "Could not load integrations."}</Alert>;

  const state = (i: IntegrationItem) => {
    if (i.status === "NextRound") return "later";
    if (i.status === "NotPlanned") return "later";
    if (i.status === "External") return "external";
    const flag = WEB_FLAG[i.id];
    const backend = i.owner === "web" ? true : i.configured;
    const front = flag ? web[flag] === true : true;
    if (i.problem) return "problem";
    if (backend === null || backend === undefined) return "external";
    return backend && front ? "done" : "setup";
  };

  const rows = list.data.map((i) => ({ i, s: state(i) }));
  const codeReady = rows.filter(({ i }) => i.status === "Implemented" && i.owner !== "infra");
  const doneCount = codeReady.filter(({ s }) => s === "done").length;
  const visible = rows.filter(({ s }) => filter === "all" || (filter === "setup" && (s === "setup" || s === "problem")) || (filter === "done" && s === "done") || (filter === "later" && s === "later"));
  const categories = [...new Set(visible.map(({ i }) => i.category))];

  const badge: Record<string, { label: string; tone: "brand" | "warn" | "neutral" }> = {
    done: { label: "Configured", tone: "brand" }, setup: { label: "Needs setup", tone: "warn" }, problem: { label: "Check service", tone: "warn" },
    later: { label: "Later", tone: "neutral" }, external: { label: "Outside the app", tone: "neutral" },
  };

  return (
    <div className="space-y-6">
      <Card className="flex flex-wrap items-center justify-between gap-4">
        <div><p className="text-sm text-muted">Ready-to-use integrations configured</p><p className="font-serif text-3xl">{doneCount} <span className="text-lg text-muted">of {codeReady.length}</span></p></div>
        <div role="tablist" className="flex flex-wrap gap-1 text-sm">
          {([["all", "All"], ["setup", "Needs setup"], ["done", "Configured"], ["later", "Later / optional"]] as const).map(([id, label]) => (
            <button key={id} role="tab" aria-selected={filter === id} onClick={() => setFilter(id)} className={`rounded-full px-3 py-1 ${filter === id ? "bg-brand text-white" : "bg-brand-soft text-brand-ink hover:opacity-80"}`}>{label}</button>
          ))}
        </div>
      </Card>
      <p className="text-xs text-muted">This page shows names and whether a value is set. Secret values are never displayed. Step-by-step setup is in docs/INTEGRATIONS_CHECKLIST.md.</p>

      {categories.map((c) => (
        <section key={c}>
          <h2 className="mb-2 text-lg">{c}</h2>
          <ul className="divide-y divide-line overflow-hidden rounded-xl border border-line bg-surface">
            {visible.filter(({ i }) => i.category === c).map(({ i, s }) => (
              <li key={i.id} className="grid gap-2 px-4 py-3 md:grid-cols-[1.3fr_1fr_auto] md:items-center">
                <div>
                  <p className="font-medium">{i.name} <Badge tone={i.priority === "High" ? "brand" : "neutral"}>{i.priority}</Badge></p>
                  <p className="text-sm text-muted">{i.purpose}</p>
                  {i.note && <p className="mt-1 text-xs text-muted">{i.note}</p>}
                  {i.problem && <p className="mt-1 text-xs text-danger">{i.problem}</p>}
                </div>
                <p className="text-xs text-muted">{i.envVars.length > 0 ? i.envVars.map((v) => <code key={v} className="mr-1 inline-block rounded bg-brand-soft px-1.5 py-0.5 text-brand-ink">{v}</code>) : "No keys needed"}</p>
                <div className="flex items-center gap-2 md:justify-end"><Badge tone={badge[s].tone}>{badge[s].label}</Badge><a href={i.link} target="_blank" rel="noopener noreferrer" className="text-xs text-brand-ink underline">Open</a></div>
              </li>
            ))}
          </ul>
        </section>
      ))}
    </div>
  );
}
