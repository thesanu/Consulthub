import Link from "next/link";

/**
 * ConsultHub logo mark (a compass needle inside a rounded square, in the Seema indigo/violet gradient).
 * This is a stand-in drawn in code. To use the official Seema IT Solutions mark, replace the <svg> below
 * (or the whole LogoMark component) with your own LogoMark.tsx; nothing else needs to change.
 */
export function LogoMark({ size = 32, className }: { size?: number; className?: string }) {
  return (
    <svg width={size} height={size} viewBox="0 0 32 32" role="img" aria-label="ConsultHub" className={className}>
      <defs>
        <linearGradient id="chg" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#4f46e5" />
          <stop offset="0.6" stopColor="#7c3aed" />
          <stop offset="1" stopColor="#a855f7" />
        </linearGradient>
      </defs>
      <rect width="32" height="32" rx="9" fill="url(#chg)" />
      <circle cx="16" cy="16" r="9.2" fill="none" stroke="#fff" strokeOpacity="0.55" strokeWidth="1.4" />
      <path d="M16 7.6 19.4 17 16 15.2 12.6 17Z" fill="#fff" />
      <path d="M16 24.4 12.6 15 16 16.8 19.4 15Z" fill="#fff" fillOpacity="0.45" />
    </svg>
  );
}

export function Logo({ href = "/", compact = false, className }: { href?: string; compact?: boolean; className?: string }) {
  return (
    <Link href={href} className={`inline-flex items-center gap-2.5 ${className ?? ""}`} aria-label="ConsultHub home">
      <LogoMark />
      {!compact && (
        <span className="leading-tight">
          <span className="block text-[1.05rem] font-semibold tracking-tight text-ink">Consult<span className="text-brand-ink">Hub</span></span>
          <span className="block text-[0.62rem] font-medium uppercase tracking-[0.14em] text-muted">by Seema IT Solutions</span>
        </span>
      )}
    </Link>
  );
}
