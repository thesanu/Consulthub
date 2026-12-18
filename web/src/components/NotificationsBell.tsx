"use client";
import Link from "next/link";
import { useCallback, useEffect, useRef, useState } from "react";
import { api } from "@/lib/api";
import type { NotificationList } from "@/lib/types";
import { IconBell } from "@/components/brand/Icons";
import { relativeTime } from "@/lib/format";

export function NotificationsBell() {
  const [data, setData] = useState<NotificationList>({ unread: 0, items: [] });
  const [open, setOpen] = useState(false);
  const box = useRef<HTMLDivElement>(null);

  const load = useCallback(async () => {
    try { setData(await api<NotificationList>("notifications")); } catch { /* the bell is optional: stay quiet if the service is down */ }
  }, []);

  useEffect(() => {
    void load();
    const timer = setInterval(load, 60_000);
    return () => clearInterval(timer);
  }, [load]);

  useEffect(() => {
    if (!open) return;
    const close = (e: MouseEvent) => { if (box.current && !box.current.contains(e.target as Node)) setOpen(false); };
    const esc = (e: KeyboardEvent) => { if (e.key === "Escape") setOpen(false); };
    document.addEventListener("mousedown", close);
    document.addEventListener("keydown", esc);
    return () => { document.removeEventListener("mousedown", close); document.removeEventListener("keydown", esc); };
  }, [open]);

  async function read(id: string) {
    await api(`notifications/${id}/read`, { method: "POST", body: {} }).catch(() => undefined);
    await load();
  }
  async function readAll() {
    await api("notifications/read-all", { method: "POST", body: {} }).catch(() => undefined);
    await load();
  }

  return (
    <div className="relative" ref={box}>
      <button onClick={() => setOpen(!open)} aria-label={`Notifications${data.unread ? `, ${data.unread} unread` : ""}`} aria-expanded={open}
        className="relative grid h-9 w-9 place-items-center rounded-lg text-muted transition-colors hover:bg-brand-soft hover:text-ink">
        <IconBell />
        {data.unread > 0 && <span className="absolute right-1 top-1 grid h-4 min-w-4 place-items-center rounded-full bg-brand px-1 text-[10px] font-semibold text-white">{data.unread > 9 ? "9+" : data.unread}</span>}
      </button>
      {open && (
        <div className="absolute right-0 z-50 mt-2 w-80 max-w-[calc(100vw-2rem)] overflow-hidden rounded-xl border border-line bg-surface shadow-card">
          <div className="flex items-center justify-between border-b border-line px-4 py-2.5">
            <h2 className="text-sm font-semibold">Notifications</h2>
            {data.unread > 0 && <button onClick={readAll} className="text-xs text-brand-ink underline">Mark all read</button>}
          </div>
          <ul className="max-h-96 divide-y divide-line overflow-y-auto">
            {data.items.length === 0 && <li className="px-4 py-8 text-center text-sm text-muted">You&apos;re all caught up.</li>}
            {data.items.map((n) => {
              const body = (
                <div className={`px-4 py-3 text-left ${n.read ? "" : "bg-brand-soft/60"}`}>
                  <p className="text-sm font-medium">{n.title}</p>
                  <p className="mt-0.5 line-clamp-2 text-xs text-muted">{n.body}</p>
                  <p className="mt-1 text-[11px] text-muted">{relativeTime(n.createdAt)}</p>
                </div>
              );
              return (
                <li key={n.id}>
                  {n.link
                    ? <Link href={n.link} onClick={() => { void read(n.id); setOpen(false); }} className="block hover:bg-brand-soft">{body}</Link>
                    : <button onClick={() => read(n.id)} className="block w-full hover:bg-brand-soft">{body}</button>}
                </li>
              );
            })}
          </ul>
        </div>
      )}
    </div>
  );
}
