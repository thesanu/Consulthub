"use client";
import Link from "next/link";
import { Suspense, useCallback, useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { authApi } from "@/lib/api";
import { Alert, Button, Field, Input } from "@/components/ui";
import { SocialLogin } from "@/components/SocialLogin";
import { TurnstileWidget, needsCaptcha } from "@/components/Turnstile";

function LoginForm() {
  const router = useRouter();
  const params = useSearchParams();
  const rawNext = params.get("next");
  const next = rawNext && rawNext.startsWith("/") && !rawNext.startsWith("//") ? rawNext : "/dashboard";

  const [mode, setMode] = useState<"password" | "phone">("password");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [phone, setPhone] = useState("");
  const [otp, setOtp] = useState("");
  const [codeSent, setCodeSent] = useState(false);
  const [captcha, setCaptcha] = useState<string | null>(null);
  const [captchaKey, setCaptchaKey] = useState(0);
  const [error, setError] = useState<string | null>(null);
  const [info, setInfo] = useState<string | null>(null);
  const [needsVerification, setNeedsVerification] = useState(false);
  const [busy, setBusy] = useState(false);

  const done = useCallback(() => { router.replace(next); router.refresh(); }, [router, next]);
  const failed = (err: unknown, fallback: string) => {
    setError(err instanceof Error ? err.message : fallback);
    setCaptcha(null); setCaptchaKey((k) => k + 1); // a Turnstile token works once
  };
  const captchaReady = !needsCaptcha || captcha !== null;

  async function submitPassword(e: React.FormEvent) {
    e.preventDefault();
    setBusy(true); setError(null); setInfo(null); setNeedsVerification(false);
    try { await authApi("login", { email, password, turnstileToken: captcha }); done(); }
    catch (err) { setNeedsVerification((err as { code?: string }).code === "email_not_verified"); failed(err, "Could not sign in."); }
    finally { setBusy(false); }
  }

  async function sendCode(e: React.FormEvent) {
    e.preventDefault();
    setBusy(true); setError(null); setInfo(null);
    try { await authApi("phone-send", { phone, turnstileToken: captcha }); setCodeSent(true); setInfo("If that number is registered, a code is on its way."); setCaptcha(null); setCaptchaKey((k) => k + 1); }
    catch (err) { failed(err, "Could not send the code."); }
    finally { setBusy(false); }
  }

  async function submitCode(e: React.FormEvent) {
    e.preventDefault();
    setBusy(true); setError(null);
    try { await authApi("phone-login", { phone, otp }); done(); }
    catch (err) { setError(err instanceof Error ? err.message : "Could not sign in."); }
    finally { setBusy(false); }
  }

  async function resend() {
    try { await authApi("resend-verification", { email, turnstileToken: captcha }); setInfo("If your account needs verification, a new email is on its way."); }
    catch (err) { failed(err, "Could not resend."); }
  }

  return (
    <>
      <h1 className="text-2xl">Welcome back</h1>
      <p className="mt-1 text-sm text-muted">Sign in to continue your guidance.</p>

      <div role="tablist" className="mt-5 grid grid-cols-2 gap-1 rounded-lg bg-surface-2 p-1 text-sm ring-1 ring-line">
        {(["password", "phone"] as const).map((m) => (
          <button key={m} role="tab" aria-selected={mode === m} onClick={() => { setMode(m); setError(null); setInfo(null); }}
            className={`rounded-md px-3 py-1.5 font-medium transition-colors ${mode === m ? "bg-surface text-ink shadow-sm" : "text-muted hover:text-ink"}`}>
            {m === "password" ? "Email" : "Mobile number"}
          </button>
        ))}
      </div>

      <div className="mt-5 space-y-4">
        {error && <Alert>{error}</Alert>}
        {info && <Alert kind="ok">{info}</Alert>}
        {needsVerification && <button type="button" onClick={resend} className="text-sm text-brand-ink underline">Resend verification email</button>}
      </div>

      {mode === "password" ? (
        <form onSubmit={submitPassword} className="mt-4 space-y-4">
          <Field label="Email"><Input type="email" autoComplete="email" required value={email} onChange={(e) => setEmail(e.target.value)} /></Field>
          <Field label="Password"><Input type="password" autoComplete="current-password" required value={password} onChange={(e) => setPassword(e.target.value)} /></Field>
          <TurnstileWidget key={captchaKey} onToken={setCaptcha} />
          <Button type="submit" loading={busy} disabled={!captchaReady} className="w-full">Sign in</Button>
          <div className="text-right"><Link href="/forgot-password" className="text-sm text-brand-ink underline">Forgot password?</Link></div>
        </form>
      ) : !codeSent ? (
        <form onSubmit={sendCode} className="mt-4 space-y-4">
          <Field label="Mobile number" hint="For India enter 10 digits. The number must already be verified on your account (Settings)."><Input type="tel" autoComplete="tel" required value={phone} onChange={(e) => setPhone(e.target.value)} placeholder="98765 43210" /></Field>
          <TurnstileWidget key={captchaKey} onToken={setCaptcha} />
          <Button type="submit" loading={busy} disabled={!captchaReady} className="w-full">Send code</Button>
        </form>
      ) : (
        <form onSubmit={submitCode} className="mt-4 space-y-4">
          <Field label="Code from the SMS"><Input inputMode="numeric" autoComplete="one-time-code" required minLength={4} maxLength={8} value={otp} onChange={(e) => setOtp(e.target.value)} /></Field>
          <Button type="submit" loading={busy} className="w-full">Verify and sign in</Button>
          <button type="button" onClick={() => { setCodeSent(false); setOtp(""); }} className="text-sm text-brand-ink underline">Use a different number</button>
        </form>
      )}

      <div className="mt-5"><SocialLogin onSuccess={done} onError={setError} /></div>
      <p className="mt-6 text-center text-sm text-muted">New here? <Link href="/register" className="text-brand-ink underline">Create an account</Link></p>
    </>
  );
}

export default function LoginPage() {
  return <Suspense><LoginForm /></Suspense>;
}
