import { Logo } from "@/components/brand/Logo";
import { ThemeToggle } from "@/components/ThemeToggle";
import { COMPANY_NAME } from "@/lib/site";
import { IconCheck } from "@/components/brand/Icons";

const points = ["Three AI consultants for career, studies and job switches", "A personalised 30-60-90 day roadmap you can print", "Private by design, with consent you control"];

export default function AuthLayout({ children }: { children: React.ReactNode }) {
  return (
    <div className="grid min-h-screen lg:grid-cols-[1fr_1.05fr]">
      <aside className="bg-brand-gradient relative hidden flex-col justify-between overflow-hidden p-12 text-white lg:flex">
        <div className="absolute -right-24 -top-24 h-96 w-96 rounded-full bg-white/10 blur-3xl" aria-hidden />
        <div className="absolute -bottom-32 -left-16 h-96 w-96 rounded-full bg-black/20 blur-3xl" aria-hidden />
        <div className="relative [&_*]:!text-white"><Logo /></div>
        <div className="relative">
          <h2 className="text-4xl font-semibold leading-tight">Know what to do next in your career.</h2>
          <ul className="mt-8 space-y-4">
            {points.map((p) => <li key={p} className="flex items-start gap-3 text-white/90"><span className="mt-0.5 grid h-6 w-6 shrink-0 place-items-center rounded-full bg-white/20"><IconCheck width={14} height={14} /></span>{p}</li>)}
          </ul>
        </div>
        <p className="relative text-sm text-white/75">A product of {COMPANY_NAME}</p>
      </aside>

      <main id="main" className="flex flex-col px-5 py-6">
        <div className="flex items-center justify-between lg:justify-end">
          <div className="lg:hidden"><Logo /></div>
          <ThemeToggle />
        </div>
        <div className="mx-auto flex w-full max-w-md flex-1 flex-col justify-center py-8">
          <div className="rounded-2xl border border-line bg-surface p-7 shadow-card">{children}</div>
          <p className="mt-6 text-center text-xs text-muted">Protected by industry-standard security. See our <a href="/legal/privacy" className="underline">Privacy Policy</a>.</p>
        </div>
      </main>
    </div>
  );
}
