"use client";
import Link from "next/link";
import { useState } from "react";
import { api } from "@/lib/api";
import { useApi } from "@/lib/hooks";
import type { Conversation } from "@/lib/types";
import { Alert, Button, Input, Loading, PageTitle } from "@/components/ui";
import { relativeTime } from "@/lib/format";

export default function Conversations() {
  const [q, setQ] = useState("");
  const [onlyBookmarked, setOnlyBookmarked] = useState(false);
  const params = new URLSearchParams();
  if (q.trim()) params.set("q", q.trim());
  if (onlyBookmarked) params.set("bookmarked", "true");
  const list = useApi<Conversation[]>(`ai/conversations?${params.toString()}`);
  const [error, setError] = useState<string | null>(null);

  async function remove(id: string) {
    if (!confirm("Delete this conversation and any reports made from it? This cannot be undone.")) return;
    try { await api(`ai/conversations/${id}`, { method: "DELETE" }); await list.reload(); }
    catch (e) { setError(e instanceof Error ? e.message : "Could not delete."); }
  }

  return (
    <div>
      <PageTitle title="Conversations" subtitle="Search, bookmark and revisit your guidance sessions." />
      <div className="mb-4 flex flex-wrap items-center gap-3">
        <Input type="search" placeholder="Search conversations" aria-label="Search conversations" value={q} onChange={(e) => setQ(e.target.value)} className="max-w-xs" />
        <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={onlyBookmarked} onChange={(e) => setOnlyBookmarked(e.target.checked)} /> Bookmarked only</label>
      </div>
      {error && <Alert>{error}</Alert>}
      {list.loading ? <Loading /> : list.data && list.data.length > 0 ? (
        <ul className="divide-y divide-line rounded-xl border border-line bg-surface">
          {list.data.map((c) => (
            <li key={c.id} className="flex items-center justify-between gap-3 px-4 py-3">
              <Link href={`/chat/${c.id}`} className="min-w-0 flex-1">
                <span className="block truncate font-medium">{c.isBookmarked && <span aria-label="Bookmarked" className="mr-1 text-marigold">★</span>}{c.title}</span>
                <span className="text-xs text-muted">{c.consultantId.replace("_", " ")} · {relativeTime(c.updatedAt)}</span>
              </Link>
              <Button variant="ghost" onClick={() => remove(c.id)} aria-label={`Delete ${c.title}`}>Delete</Button>
            </li>
          ))}
        </ul>
      ) : <p className="text-muted">Nothing here yet. <Link href="/dashboard" className="text-brand-ink underline">Start a conversation</Link>.</p>}
    </div>
  );
}
