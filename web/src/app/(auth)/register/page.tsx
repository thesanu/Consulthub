"use client";
import Link from "next/link";
import { useCallback, useState } from "react";
import { useRouter } from "next/navigation";
import { authApi } from "@/lib/api";
import { Alert, Button, Field, Input, Select } from "@/components/ui";
import { SocialLogin } from "@/components/SocialLogin";
import { TurnstileWidget, needsCaptcha } from "@/components/Turnstile";

export default function RegisterPage() {
  const router = useRouter();
  const [form, setForm] = useState({ fullName: "", email: "", password: "", role: "student" });
  const [captcha, setCaptcha] = useState<string | null>(null);
  const [captchaKey, setCaptchaKey] = useState(0);
  const [error, setError] = useState<string | null>(null);
  const [done, setDone] = useState(false);
  const [busy, setBusy] = useState(false);
  const set = (key: string) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) => setForm({ ...form, [key]: e.target.value });
  const signedIn = useCallback(() => { router.replace("/dashboard"); router.refresh(); }, [router]);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setBusy(true); setError(null);
    try { await authApi("register", { ...form, turnstileToken: captcha }); setDone(true); }
    catch (err) { setError(err instanceof Error ? err.message : "Could not create the account."); setCaptcha(null); setCaptchaKey((k) => k + 1); }
    finally { setBusy(false); }
  }

  if (done) {
    return (
      <>
        <h1 className="text-2xl">Check your email</h1>
        <p className="mt-3 text-muted">If <strong className="text-ink">{form.email}</strong> can be registered, we have sent a link to verify it. Open the link, then sign in.</p>
        <Link href="/login" className="mt-6 inline-block text-sm text-brand-ink underline">Go to sign in</Link>
      </>
    );
  }

  return (
    <>
      <h1 className="text-2xl">Create your account</h1>
      <p className="mt-1 text-sm text-muted">Free to start. No card needed.</p>
      <form onSubmit={submit} className="mt-6 space-y-4">
        {error && <Alert>{error}</Alert>}
        <Field label="Full name"><Input required minLength={2} maxLength={100} autoComplete="name" value={form.fullName} onChange={set("fullName")} /></Field>
        <Field label="Email"><Input type="email" required autoComplete="email" value={form.email} onChange={set("email")} /></Field>
        <Field label="Password" hint="At least 10 characters with a letter and a number. Passwords found in known data breaches are not accepted."><Input type="password" required minLength={10} autoComplete="new-password" value={form.password} onChange={set("password")} /></Field>
        <Field label="I am a">
          <Select value={form.role} onChange={set("role")}>
            <option value="student">Student</option>
            <option value="individual">Working professional / individual</option>
            <option value="parent">Parent or guardian</option>
          </Select>
        </Field>
        <TurnstileWidget key={captchaKey} onToken={setCaptcha} />
        <Button type="submit" loading={busy} disabled={needsCaptcha && captcha === null} className="w-full">Create account</Button>
        <p className="text-xs text-muted">By continuing you agree to our <Link href="/legal/terms" className="underline">Terms</Link> and <Link href="/legal/privacy" className="underline">Privacy Policy</Link>. You will confirm your consents after signing in.</p>
      </form>
      <div className="mt-5"><SocialLogin role={form.role} onSuccess={signedIn} onError={setError} /></div>
      <p className="mt-6 text-center text-sm text-muted">Already registered? <Link href="/login" className="text-brand-ink underline">Sign in</Link></p>
    </>
  );
}
