"use client";
import Link from "next/link";
import { use } from "react";
import { useRouter } from "next/navigation";
import { api } from "@/lib/api";
import { useApi } from "@/lib/hooks";
import type { Report } from "@/lib/types";
import { Alert, Button, Loading } from "@/components/ui";
import { Markdown } from "@/components/Markdown";
import { shortDate } from "@/lib/format";

export default function ReportPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = use(params);
  const router = useRouter();
  const report = useApi<Report>(`ai/reports/${id}`);

  async function remove() {
    if (!confirm("Delete this report?")) return;
    await api(`ai/reports/${id}`, { method: "DELETE" });
    router.replace("/reports");
  }

  if (report.loading) return <Loading />;
  if (report.error || !report.data) return <Alert>{report.error?.message ?? "Report not found."}</Alert>;

  return (
    <div className="mx-auto max-w-3xl">
      <div className="no-print mb-4 flex flex-wrap items-center justify-between gap-2">
        <Link href="/reports" className="text-sm text-brand-ink underline">All reports</Link>
        <div className="flex gap-2">
          <Button onClick={() => window.print()}>Print / Save as PDF</Button>
          <Button variant="ghost" onClick={remove}>Delete</Button>
        </div>
      </div>
      <article data-private data-clarity-mask="true" className="print-page rounded-xl border border-line bg-surface p-6 md:p-10">
        <p className="mb-4 text-xs uppercase tracking-wide text-muted">Generated {shortDate(report.data.createdAt)} · AI-generated guidance, verify important details</p>
        <Markdown>{report.data.markdown}</Markdown>
      </article>
    </div>
  );
}
