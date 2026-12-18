"use client";
import Link from "next/link";
import { useEffect, useState } from "react";
import { api } from "@/lib/api";
import { useApi } from "@/lib/hooks";
import { useUser } from "@/components/UserContext";
import type { Consent, NotificationPrefs, Profile, User } from "@/lib/types";
import { Alert, Button, Card, Field, Input, Loading, PageTitle, Select, Textarea } from "@/components/ui";

const CONSENT_TEXT: Record<string, { title: string; text: string; required: boolean }> = {
  terms: { title: "Terms of Service", text: "I have read and accept the Terms of Service.", required: true },
  privacy: { title: "Privacy Policy", text: "I have read the Privacy Policy and agree to my data being handled as described.", required: true },
  ai_processing: { title: "AI processing", text: "I agree that my messages and profile details are sent to our AI provider to generate guidance.", required: true },
  marketing: { title: "Updates (optional)", text: "Send me occasional product updates and tips.", required: false },
};

const empty: Profile = { ageGroup: null, stage: null, educationLevel: null, institution: null, fieldOfStudy: null, occupation: null, yearsExperience: null, city: null, goals: null, interests: null };

export default function Settings() {
  const user = useUser();
  const me = useApi<User>("identity/me");
  const prefs = useApi<NotificationPrefs>("notifications/preferences");
  const profile = useApi<Profile>("core/profile");
  const consents = useApi<Consent[]>("core/consents");
  const [form, setForm] = useState<Profile>(empty);
  const [saved, setSaved] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [feedback, setFeedback] = useState({ type: "idea", message: "" });
  const [feedbackSent, setFeedbackSent] = useState(false);
  const [phone, setPhone] = useState("");
  const [otp, setOtp] = useState("");
  const [otpSent, setOtpSent] = useState(false);
  const [phoneMsg, setPhoneMsg] = useState<{ kind: "ok" | "error"; text: string } | null>(null);
  const [testSent, setTestSent] = useState(false);

  useEffect(() => { if (profile.data) setForm(profile.data); }, [profile.data]);

  const text = (key: keyof Profile) => (e: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement>) =>
    setForm({ ...form, [key]: e.target.value === "" ? null : e.target.value });

  async function saveProfile(e: React.FormEvent) {
    e.preventDefault(); setError(null); setSaved(null);
    try { await api("core/profile", { method: "PUT", body: { ...form, yearsExperience: form.yearsExperience === null ? null : Number(form.yearsExperience) } }); setSaved("Profile saved."); }
    catch (err) { setError(err instanceof Error ? err.message : "Could not save."); }
  }

  async function setConsent(type: string, granted: boolean) {
    setError(null);
    try { await api("core/consents", { body: { type, granted } }); await consents.reload(); }
    catch (err) { setError(err instanceof Error ? err.message : "Could not save consent."); }
  }

  async function acceptRequired() {
    for (const type of ["terms", "privacy", "ai_processing"]) await setConsent(type, true);
  }

  async function sendFeedback(e: React.FormEvent) {
    e.preventDefault(); setError(null);
    try { await api("core/feedback", { body: feedback }); setFeedbackSent(true); setFeedback({ type: "idea", message: "" }); }
    catch (err) { setError(err instanceof Error ? err.message : "Could not send feedback."); }
  }

  async function sendOtp(e: React.FormEvent) {
    e.preventDefault(); setPhoneMsg(null);
    try { await api("identity/me/phone/send", { body: { phone } }); setOtpSent(true); setPhoneMsg({ kind: "ok", text: "We sent a code by SMS." }); }
    catch (err) { setPhoneMsg({ kind: "error", text: err instanceof Error ? err.message : "Could not send the code." }); }
  }
  async function confirmOtp(e: React.FormEvent) {
    e.preventDefault(); setPhoneMsg(null);
    try { await api("identity/me/phone/verify", { body: { phone, otp } }); setOtpSent(false); setOtp(""); setPhone(""); setPhoneMsg({ kind: "ok", text: "Phone number verified." }); await me.reload(); }
    catch (err) { setPhoneMsg({ kind: "error", text: err instanceof Error ? err.message : "That code did not work." }); }
  }
  async function savePref(change: Partial<NotificationPrefs>) {
    if (!prefs.data) return;
    const next = { ...prefs.data, ...change };
    try { prefs.setData(await api<NotificationPrefs>("notifications/preferences", { method: "PUT", body: { email: next.email, sms: next.sms, push: next.push, whatsApp: next.whatsApp } })); }
    catch (err) { setError(err instanceof Error ? err.message : "Could not save."); }
  }
  async function sendTest() {
    await api("notifications/test", { method: "POST", body: {} }).catch(() => undefined);
    setTestSent(true);
  }

  if (profile.loading || consents.loading) return <Loading />;
  const allRequired = consents.data?.filter((c) => CONSENT_TEXT[c.type]?.required).every((c) => c.granted && c.current);

  return (
    <div className="mx-auto max-w-3xl space-y-8">
      <PageTitle title="Settings" subtitle={`${user.fullName} · ${user.email}`} />
      {error && <Alert>{error}</Alert>}

      <Card>
        <h2 className="text-xl font-semibold">About you</h2>
        <p className="mb-4 mt-1 text-sm text-muted">This helps your consultants give relevant, age-appropriate advice. All fields are optional.</p>
        <form onSubmit={saveProfile} className="grid gap-4 md:grid-cols-2">
          <Field label="Age group">
            <Select value={form.ageGroup ?? ""} onChange={text("ageGroup")}>
              <option value="">Prefer not to say</option><option value="under_18">Under 18</option><option value="18_24">18-24</option><option value="25_34">25-34</option><option value="35_plus">35 and above</option>
            </Select>
          </Field>
          <Field label="Current stage"><Input value={form.stage ?? ""} onChange={text("stage")} maxLength={40} placeholder="e.g. Class 12, 2nd year BCom, working" /></Field>
          <Field label="Education level"><Input value={form.educationLevel ?? ""} onChange={text("educationLevel")} maxLength={80} /></Field>
          <Field label="School / college / company"><Input value={form.institution ?? ""} onChange={text("institution")} maxLength={120} /></Field>
          <Field label="Field of study"><Input value={form.fieldOfStudy ?? ""} onChange={text("fieldOfStudy")} maxLength={120} /></Field>
          <Field label="Occupation"><Input value={form.occupation ?? ""} onChange={text("occupation")} maxLength={120} /></Field>
          <Field label="Years of experience"><Input type="number" min={0} max={60} value={form.yearsExperience ?? ""} onChange={(e) => setForm({ ...form, yearsExperience: e.target.value === "" ? null : Number(e.target.value) })} /></Field>
          <Field label="City"><Input value={form.city ?? ""} onChange={text("city")} maxLength={80} /></Field>
          <div className="md:col-span-2"><Field label="Goals"><Textarea value={form.goals ?? ""} onChange={text("goals")} maxLength={1000} /></Field></div>
          <div className="md:col-span-2"><Field label="Interests"><Input value={form.interests ?? ""} onChange={text("interests")} maxLength={500} /></Field></div>
          <div className="flex items-center gap-3 md:col-span-2"><Button type="submit">Save profile</Button>{saved && <span className="text-sm text-ok">{saved}</span>}</div>
        </form>
      </Card>

      <Card>
        <div id="consents" className="scroll-mt-20">
          <h2 className="text-xl font-semibold">Consents and privacy</h2>
          <p className="mb-4 mt-1 text-sm text-muted">Read our <Link href="/legal/terms" className="underline">Terms</Link> and <Link href="/legal/privacy" className="underline">Privacy Policy</Link>. You can withdraw consent at any time; AI chat needs the first three.</p>
          {!allRequired && <div className="mb-4"><Button onClick={acceptRequired}>Accept the three required consents</Button></div>}
          <ul className="space-y-3">
            {consents.data?.map((c) => (
              <li key={c.type} className="flex items-start gap-3">
                <input id={`c-${c.type}`} type="checkbox" className="mt-1 h-4 w-4" checked={c.granted && c.current} onChange={(e) => setConsent(c.type, e.target.checked)} />
                <label htmlFor={`c-${c.type}`} className="text-sm"><span className="font-medium">{CONSENT_TEXT[c.type]?.title}</span>{CONSENT_TEXT[c.type]?.required && <span className="text-danger"> *</span>}<br /><span className="text-muted">{CONSENT_TEXT[c.type]?.text}</span></label>
              </li>
            ))}
          </ul>
        </div>
      </Card>

      <Card>
        <h2 className="text-xl">Mobile number</h2>
        <p className="mb-4 mt-1 text-sm text-muted">Verify your number to sign in with an SMS code and to receive SMS or WhatsApp alerts.</p>
        {me.data?.phoneVerified && <p className="mb-3 text-sm text-ok">Verified: {me.data.phone}</p>}
        {phoneMsg && <div className="mb-3"><Alert kind={phoneMsg.kind}>{phoneMsg.text}</Alert></div>}
        {!otpSent ? (
          <form onSubmit={sendOtp} className="flex flex-wrap items-end gap-3">
            <div className="min-w-56 flex-1"><Field label={me.data?.phoneVerified ? "Change number" : "Mobile number"} hint="For India enter 10 digits."><Input type="tel" required value={phone} onChange={(e) => setPhone(e.target.value)} placeholder="98765 43210" /></Field></div>
            <Button type="submit" variant="secondary">Send code</Button>
          </form>
        ) : (
          <form onSubmit={confirmOtp} className="flex flex-wrap items-end gap-3">
            <div className="min-w-56 flex-1"><Field label="Code from the SMS"><Input inputMode="numeric" autoComplete="one-time-code" required minLength={4} maxLength={8} value={otp} onChange={(e) => setOtp(e.target.value)} /></Field></div>
            <Button type="submit">Verify</Button>
            <Button type="button" variant="ghost" onClick={() => setOtpSent(false)}>Cancel</Button>
          </form>
        )}
      </Card>

      <Card>
        <h2 className="text-xl">Notifications</h2>
        <p className="mb-4 mt-1 text-sm text-muted">Receipts and security messages are always emailed. Choose where else we may reach you.</p>
        {prefs.data ? (
          <ul className="space-y-3">
            {([["email", "Email", true, "Updates and tips by email."], ["push", "Push notifications", prefs.data.pushAvailable, "On your phone, once you use the mobile app."], ["sms", "SMS", prefs.data.smsAvailable, "Short alerts. Needs a verified mobile number."], ["whatsApp", "WhatsApp", prefs.data.whatsAppAvailable, "Needs a verified mobile number."]] as const).map(([key, label, available, hint]) => (
              <li key={key} className="flex items-start gap-3">
                <input id={`n-${key}`} type="checkbox" className="mt-1 h-4 w-4" checked={prefs.data![key]} disabled={!available} onChange={(e) => savePref({ [key]: e.target.checked })} />
                <label htmlFor={`n-${key}`} className="text-sm"><span className="font-medium">{label}</span>{!available && <span className="ml-2 text-xs text-muted">(not enabled yet)</span>}<br /><span className="text-muted">{hint}</span></label>
              </li>
            ))}
          </ul>
        ) : <Loading />}
        <div className="mt-4 flex items-center gap-3"><Button variant="secondary" onClick={sendTest}>Send me a test notification</Button>{testSent && <span className="text-sm text-ok">Sent. Check the bell and your enabled channels.</span>}</div>
      </Card>

      <Card>
        <h2 className="text-xl font-semibold">Send feedback</h2>
        {feedbackSent ? <p className="mt-3 text-ok">Thank you. We read every message.</p> : (
          <form onSubmit={sendFeedback} className="mt-3 space-y-3">
            <Field label="Type"><Select value={feedback.type} onChange={(e) => setFeedback({ ...feedback, type: e.target.value })}><option value="idea">Idea</option><option value="bug">Something is broken</option><option value="praise">Praise</option><option value="other">Other</option></Select></Field>
            <Field label="Message"><Textarea required minLength={3} maxLength={2000} value={feedback.message} onChange={(e) => setFeedback({ ...feedback, message: e.target.value })} /></Field>
            <Button type="submit">Send</Button>
          </form>
        )}
      </Card>
    </div>
  );
}
