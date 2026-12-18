"use client";
import Link from "next/link";
import { Suspense, useState } from "react";
import { useSearchParams } from "next/navigation";
import { authApi } from "@/lib/api";
import { Alert, Button, Field, Input } from "@/components/ui";

function ResetForm() {
  const token = useSearchParams().get("token") ?? "";
  const [password, setPassword] = useState("");
  const [done, setDone] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setBusy(true); setError(null);
    try { await authApi("reset-password", { token, newPassword: password }); setDone(true); }
    catch (err) { setError(err instanceof Error ? err.message : "Could not reset the password."); }
    finally { setBusy(false); }
  }

  if (!token) return <Alert>This reset link is missing its token. Request a new one.</Alert>;
  if (done) return <div className="space-y-4"><Alert kind="ok">Password updated. You can sign in now.</Alert><Link href="/login" className="text-sm text-brand-ink underline">Go to sign in</Link></div>;

  return (
    <>
      <h1 className="text-2xl font-semibold">Choose a new password</h1>
      <form onSubmit={submit} className="mt-6 space-y-4">
        {error && <Alert>{error}</Alert>}
        <Field label="New password" hint="At least 10 characters with a letter and a number."><Input type="password" required minLength={10} autoComplete="new-password" value={password} onChange={(e) => setPassword(e.target.value)} /></Field>
        <Button type="submit" loading={busy} className="w-full">Update password</Button>
      </form>
    </>
  );
}

export default function ResetPasswordPage() {
  return <Suspense><ResetForm /></Suspense>;
}
