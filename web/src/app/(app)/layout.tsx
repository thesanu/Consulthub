"use client";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { api, authApi } from "@/lib/api";
import type { SubscriptionInfo, User } from "@/lib/types";
import { UserContext } from "@/components/UserContext";
import { Logo } from "@/components/brand/Logo";
import { IconChat, IconClose, IconHome, IconMenu, IconPlans, IconReport, IconSettings, IconShield } from "@/components/brand/Icons";
import { ThemeToggle } from "@/components/ThemeToggle";
import { NotificationsBell } from "@/components/NotificationsBell";
import { CookieSettingsButton } from "@/components/Analytics";
import { COMPANY_NAME, COMPANY_URL } from "@/lib/site";

const links = [
  { href: "/dashboard", label: "Dashboard", icon: IconHome },
  { href: "/chat", label: "Conversations", icon: IconChat },
  { href: "/reports", label: "Reports", icon: IconReport },
  { href: "/plans", label: "Plans", icon: IconPlans },
  { href: "/settings", label: "Settings", icon: IconSettings },
];

const titles: [string, string][] = [["/dashboard", "Dashboard"], ["/consultants", "New conversation"], ["/chat", "Conversations"], ["/reports", "Reports"], ["/plans", "Plans and billing"], ["/settings", "Settings"], ["/admin", "Admin"]];

export default function AppLayout({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  const router = useRouter();
  const [user, setUser] = useState<User | null>(null);
  const [plan, setPlan] = useState<SubscriptionInfo | null>(null);
  const [drawer, setDrawer] = useState(false);

  useEffect(() => {
    api<User>("identity/me").then(setUser).catch(() => undefined);
    api<SubscriptionInfo>("billing/me/subscription").then(setPlan).catch(() => undefined);
  }, []);
  useEffect(() => { setDrawer(false); }, [pathname]);

  async function signOut() {
    await authApi("logout").catch(() => undefined);
    router.replace("/");
    router.refresh();
  }

  if (!user) {
    return (
      <div className="grid min-h-screen lg:grid-cols-[16rem_1fr]" aria-busy="true">
        <div className="hidden border-r border-line bg-surface lg:block" />
        <div className="space-y-4 p-8"><div className="skeleton h-9 w-1/3" /><div className="skeleton h-4 w-1/2" /><div className="grid gap-4 md:grid-cols-3"><div className="skeleton h-32" /><div className="skeleton h-32" /><div className="skeleton h-32" /></div></div>
      </div>
    );
  }

  const items = user.role === "super_admin" ? [...links, { href: "/admin", label: "Admin", icon: IconShield }] : links;
  const title = titles.find(([p]) => pathname.startsWith(p))?.[1] ?? "";
  const initials = user.fullName.split(" ").map((p) => p[0]).slice(0, 2).join("").toUpperCase();

  const sidebar = (
    <nav aria-label="Main" className="flex h-full flex-col">
      <div className="flex items-center justify-between px-5 py-5"><Logo href="/dashboard" /><button className="lg:hidden" onClick={() => setDrawer(false)} aria-label="Close menu"><IconClose /></button></div>
      <ul className="flex-1 space-y-1 px-3">
        {items.map((l) => {
          const active = pathname.startsWith(l.href);
          return (
            <li key={l.href}>
              <Link href={l.href} aria-current={active ? "page" : undefined}
                className={`flex items-center gap-3 rounded-lg px-3 py-2.5 text-sm font-medium transition-colors ${active ? "bg-brand-soft text-brand-ink" : "text-muted hover:bg-brand-soft/60 hover:text-ink"}`}>
                <l.icon />{l.label}
              </Link>
            </li>
          );
        })}
      </ul>
      <div className="space-y-3 p-4">
        {plan && (
          <div className="rounded-xl border border-line bg-surface-2 p-3 text-sm">
            <p className="text-xs uppercase tracking-wide text-muted">Your plan</p>
            <p className="mt-0.5 font-semibold">{plan.planName}</p>
            {plan.planId === "free" && <Link href="/plans" className="mt-2 block rounded-lg bg-brand-gradient px-3 py-1.5 text-center text-xs font-medium text-white">Upgrade</Link>}
          </div>
        )}
        <p className="px-1 text-[11px] leading-snug text-muted">ConsultHub is a product of <a href={COMPANY_URL} target="_blank" rel="noopener noreferrer" className="underline">{COMPANY_NAME}</a></p>
      </div>
    </nav>
  );

  return (
    <UserContext.Provider value={user}>
      <div className="min-h-screen lg:grid lg:grid-cols-[16rem_1fr]">
        <aside className="no-print sticky top-0 hidden h-screen border-r border-line bg-surface lg:block">{sidebar}</aside>
        {drawer && (
          <div className="no-print fixed inset-0 z-50 lg:hidden">
            <button aria-label="Close menu" className="absolute inset-0 bg-black/50" onClick={() => setDrawer(false)} />
            <aside className="absolute inset-y-0 left-0 w-72 bg-surface shadow-card">{sidebar}</aside>
          </div>
        )}

        <div className="min-w-0">
          <header className="no-print sticky top-0 z-30 flex items-center justify-between gap-3 border-b border-line bg-paper/85 px-4 py-3 backdrop-blur md:px-8">
            <div className="flex items-center gap-3">
              <button className="grid h-9 w-9 place-items-center rounded-lg hover:bg-brand-soft lg:hidden" onClick={() => setDrawer(true)} aria-label="Open menu"><IconMenu /></button>
              <p className="text-sm font-medium text-muted">{title}</p>
            </div>
            <div className="flex items-center gap-1">
              <ThemeToggle />
              <NotificationsBell />
              <details className="relative ml-1">
                <summary className="grid h-9 w-9 cursor-pointer list-none place-items-center rounded-full bg-brand-gradient text-xs font-semibold text-white" aria-label="Account menu">{initials}</summary>
                <div className="absolute right-0 mt-2 w-60 rounded-xl border border-line bg-surface p-2 shadow-card">
                  <div className="border-b border-line px-3 py-2"><p className="truncate text-sm font-medium">{user.fullName}</p><p className="truncate text-xs text-muted">{user.email}</p></div>
                  <Link href="/settings" className="mt-1 block rounded-lg px-3 py-2 text-sm hover:bg-brand-soft">Settings</Link>
                  <Link href="/help" className="block rounded-lg px-3 py-2 text-sm hover:bg-brand-soft">Help centre</Link>
                  <button onClick={signOut} className="block w-full rounded-lg px-3 py-2 text-left text-sm hover:bg-brand-soft">Sign out</button>
                </div>
              </details>
            </div>
          </header>

          <main id="main" className="mx-auto max-w-6xl px-4 py-8 md:px-8">{children}</main>
          <footer className="no-print border-t border-line px-4 py-5 text-xs text-muted md:px-8">
            <p className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-2">
              <span>ConsultHub · a product of {COMPANY_NAME}. AI guidance can be wrong: verify important details.</span>
              <span className="flex gap-4"><Link href="/legal/privacy" className="underline">Privacy</Link><Link href="/legal/terms" className="underline">Terms</Link><CookieSettingsButton className="underline" /></span>
            </p>
          </footer>
        </div>
      </div>
    </UserContext.Provider>
  );
}
