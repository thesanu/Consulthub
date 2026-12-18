"use client";
import Link from "next/link";
import { Suspense, useEffect, useRef, useState } from "react";
import { useSearchParams } from "next/navigation";
import { authApi } from "@/lib/api";
import { Alert, Loading } from "@/components/ui";

function Verify() {
  const token = useSearchParams().get("token");
  const [state, setState] = useState<"working" | "ok" | "error">(token ? "working" : "error");
  const [message, setMessage] = useState(token ? "" : "This verification link is missing its token.");
  const started = useRef(false);

  useEffect(() => {
    if (!token || started.current) return;
    started.current = true; // links are single-use, so verify exactly once
    authApi("verify-email", { token })
      .then(() => setState("ok"))
      .catch((e) => { setState("error"); setMessage(e instanceof Error ? e.message : "Verification failed."); });
  }, [token]);

  return (
    <>
      <h1 className="text-2xl font-semibold">Email verification</h1>
      <div className="mt-4 space-y-4">
        {state === "working" && <Loading label="Verifying..." />}
        {state === "ok" && <Alert kind="ok">Your email is verified. You can sign in now.</Alert>}
        {state === "error" && <Alert>{message}</Alert>}
        <Link href="/login" className="text-sm text-brand-ink underline">Go to sign in</Link>
      </div>
    </>
  );
}

export default function VerifyEmailPage() {
  return <Suspense><Verify /></Suspense>;
}
