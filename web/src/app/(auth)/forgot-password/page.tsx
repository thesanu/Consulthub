"use client";
import Link from "next/link";
import { useState } from "react";
import { TurnstileWidget, needsCaptcha } from "@/components/Turnstile";
import { authApi } from "@/lib/api";
import { Alert, Button, Field, Input } from "@/components/ui";

export default function ForgotPasswordPage() {
  const [email, setEmail] = useState("");
  const [sent, setSent] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [captcha, setCaptcha] = useState<string | null>(null);
  const [captchaKey, setCaptchaKey] = useState(0);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setBusy(true); setError(null);
    try { await authApi("forgot-password", { email, turnstileToken: captcha }); setSent(true); }
    catch (err) { setError(err instanceof Error ? err.message : "Something went wrong."); setCaptcha(null); setCaptchaKey((k) => k + 1); }
    finally { setBusy(false); }
  }

  return (
    <>
      <h1 className="text-2xl font-semibold">Reset your password</h1>
      {sent ? (
        <div className="mt-4 space-y-4"><Alert kind="ok">If an account exists for that address, a reset link is on its way.</Alert><Link href="/login" className="text-sm text-brand-ink underline">Back to sign in</Link></div>
      ) : (
        <form onSubmit={submit} className="mt-6 space-y-4">
          {error && <Alert>{error}</Alert>}
          <Field label="Email"><Input type="email" required autoComplete="email" value={email} onChange={(e) => setEmail(e.target.value)} /></Field>
          <TurnstileWidget key={captchaKey} onToken={setCaptcha} />
          <Button type="submit" loading={busy} disabled={needsCaptcha && captcha === null} className="w-full">Send reset link</Button>
        </form>
      )}
    </>
  );
}
