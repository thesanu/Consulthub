"use client";
import Link from "next/link";
import { useApi } from "@/lib/hooks";
import type { Report } from "@/lib/types";
import { Loading, PageTitle } from "@/components/ui";
import { shortDate } from "@/lib/format";

export default function Reports() {
  const reports = useApi<Report[]>("ai/reports");
  return (
    <div>
      <PageTitle title="Your reports" subtitle="Personalised roadmaps from your conversations." />
      {reports.loading ? <Loading /> : reports.data && reports.data.length > 0 ? (
        <ul className="divide-y divide-line rounded-xl border border-line bg-surface">
          {reports.data.map((r) => (
            <li key={r.id}><Link href={`/reports/${r.id}`} className="flex items-center justify-between gap-3 px-4 py-3 hover:bg-paper"><span className="truncate font-medium">{r.title}</span><span className="shrink-0 text-xs text-muted">{shortDate(r.createdAt)}</span></Link></li>
          ))}
        </ul>
      ) : <p className="text-muted">No reports yet. Chat with a consultant, then choose <strong>Create my report</strong> (included in paid plans).</p>}
    </div>
  );
}
