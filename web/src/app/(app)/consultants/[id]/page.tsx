"use client";
import Link from "next/link";
import { use, useState } from "react";
import { useRouter } from "next/navigation";
import { api, ApiError } from "@/lib/api";
import { useApi } from "@/lib/hooks";
import type { Consent, Consultant, Conversation } from "@/lib/types";
import { Alert, Button, Card, Field, Input, Loading, PageTitle, Select } from "@/components/ui";
import { ConsentBanner, missingConsents } from "@/components/ConsentGate";

export default function StartConversation({ params }: { params: Promise<{ id: string }> }) {
  const { id } = use(params);
  const router = useRouter();
  const consultants = useApi<Consultant[]>("ai/consultants");
  const consents = useApi<Consent[]>("core/consents");
  const [answers, setAnswers] = useState<Record<string, string>>({});
  const [error, setError] = useState<ApiError | null>(null);
  const [busy, setBusy] = useState(false);

  const consultant = consultants.data?.find((c) => c.id === id);
  if (consultants.loading) return <Loading />;
  if (!consultant) return <Alert>That consultant was not found.</Alert>;

  async function start(e: React.FormEvent) {
    e.preventDefault();
    setBusy(true); setError(null);
    try {
      const conversation = await api<Conversation>("ai/conversations", { body: { consultantId: id, intake: answers } });
      router.push(`/chat/${conversation.id}`);
    } catch (err) { setError(err instanceof ApiError ? err : new ApiError(0, "error", "Could not start the conversation.")); setBusy(false); }
  }

  return (
    <div className="mx-auto max-w-2xl space-y-5">
      <PageTitle title={consultant.name} subtitle={consultant.description} />
      <ConsentBanner consents={consents.data} />
      <Card>
        <form onSubmit={start} className="space-y-4">
          <p className="text-sm text-muted">A few quick answers help your consultant give advice that fits you. Don&apos;t share ID numbers or financial account details.</p>
          {error && <Alert>{error.message} {error.status === 402 && <Link href="/plans" className="font-medium underline">See plans</Link>}</Alert>}
          {consultant.intake.map((q) => (
            <Field key={q.id} label={q.label + (q.required ? "" : " (optional)")}>
              {q.type === "select" ? (
                <Select required={q.required} value={answers[q.id] ?? ""} onChange={(e) => setAnswers({ ...answers, [q.id]: e.target.value })}>
                  <option value="">Choose...</option>
                  {q.options?.map((o) => <option key={o} value={o}>{o}</option>)}
                </Select>
              ) : (
                <Input required={q.required} maxLength={500} value={answers[q.id] ?? ""} onChange={(e) => setAnswers({ ...answers, [q.id]: e.target.value })} />
              )}
            </Field>
          ))}
          <Button type="submit" loading={busy} disabled={missingConsents(consents.data).length > 0}>Start conversation</Button>
        </form>
      </Card>
    </div>
  );
}
