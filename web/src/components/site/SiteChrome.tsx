import Link from "next/link";
import { Logo } from "@/components/brand/Logo";
import { ThemeToggle } from "@/components/ThemeToggle";
import { CookieSettingsButton } from "@/components/Analytics";
import { COMPANY_NAME, COMPANY_URL, SITE_NAME } from "@/lib/site";
import { LinkButton } from "@/components/ui";

const nav = [
  { href: "/#consultants", label: "Consultants" },
  { href: "/pricing", label: "Pricing" },
  { href: "/help", label: "Help" },
  { href: "/about", label: "About" },
];

export function SiteHeader() {
  return (
    <header className="sticky top-0 z-40 border-b border-line bg-paper/85 backdrop-blur supports-[backdrop-filter]:bg-paper/70">
      <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-5 py-3">
        <Logo />
        <nav aria-label="Main" className="hidden items-center gap-1 text-sm md:flex">
          {nav.map((n) => <Link key={n.href} href={n.href} className="rounded-lg px-3 py-2 text-muted transition-colors hover:bg-brand-soft hover:text-ink">{n.label}</Link>)}
        </nav>
        <div className="flex items-center gap-2">
          <ThemeToggle />
          <Link href="/login" className="hidden rounded-lg px-3 py-2 text-sm text-muted hover:text-ink sm:block">Sign in</Link>
          <LinkButton href="/register" className="hidden sm:inline-flex">Get started</LinkButton>
          <details className="relative md:hidden">
            <summary className="grid h-9 w-9 cursor-pointer list-none place-items-center rounded-lg text-ink hover:bg-brand-soft" aria-label="Open menu">
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" aria-hidden><path d="M4 7h16M4 12h16M4 17h16" /></svg>
            </summary>
            <div className="absolute right-0 mt-2 w-52 rounded-xl border border-line bg-surface p-2 shadow-card">
              {nav.map((n) => <Link key={n.href} href={n.href} className="block rounded-lg px-3 py-2 text-sm hover:bg-brand-soft">{n.label}</Link>)}
              <Link href="/login" className="block rounded-lg px-3 py-2 text-sm hover:bg-brand-soft">Sign in</Link>
              <Link href="/register" className="mt-1 block rounded-lg bg-brand px-3 py-2 text-center text-sm font-medium text-white">Get started</Link>
            </div>
          </details>
        </div>
      </div>
    </header>
  );
}

export function SiteFooter() {
  const year = new Date().getFullYear();
  const cols = [
    { title: "Product", links: [["Consultants", "/#consultants"], ["Pricing", "/pricing"], ["Help centre", "/help"], ["Sign in", "/login"]] },
    { title: "Company", links: [["About", "/about"], [COMPANY_NAME, COMPANY_URL]] },
    { title: "Legal", links: [["Terms of Service", "/legal/terms"], ["Privacy Policy", "/legal/privacy"], ["Cookie Policy", "/legal/cookies"], ["Refund Policy", "/legal/refunds"]] },
  ];
  return (
    <footer className="border-t border-line bg-surface-2">
      <div className="mx-auto grid max-w-6xl gap-8 px-5 py-12 md:grid-cols-[1.4fr_repeat(3,1fr)]">
        <div>
          <Logo />
          <p className="mt-3 max-w-xs text-sm text-muted">AI guidance and personalised roadmaps for students and professionals.</p>
        </div>
        {cols.map((c) => (
          <div key={c.title}>
            <h2 className="text-sm font-semibold">{c.title}</h2>
            <ul className="mt-3 space-y-2 text-sm text-muted">
              {c.links.map(([label, href]) => (
                <li key={label}>{href.startsWith("http")
                  ? <a href={href} target="_blank" rel="noopener noreferrer" className="hover:text-ink">{label}</a>
                  : <Link href={href} className="hover:text-ink">{label}</Link>}</li>
              ))}
            </ul>
          </div>
        ))}
      </div>
      <div className="border-t border-line">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-3 px-5 py-5 text-xs text-muted">
          <p>© {year} {SITE_NAME}, a product of <a href={COMPANY_URL} target="_blank" rel="noopener noreferrer" className="font-medium text-ink hover:underline">{COMPANY_NAME}</a>. All rights reserved.</p>
          <p className="flex items-center gap-4">AI-generated guidance is for information only and is not professional advice. <CookieSettingsButton className="underline hover:text-ink" /></p>
        </div>
      </div>
    </footer>
  );
}

export function PublicShell({ children }: { children: React.ReactNode }) {
  return (<><SiteHeader /><main id="main">{children}</main><SiteFooter /></>);
}
