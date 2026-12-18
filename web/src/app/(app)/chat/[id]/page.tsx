"use client";
import Link from "next/link";
import { use, useEffect, useRef, useState } from "react";
import { useRouter } from "next/navigation";
import { ApiError, api, speak, streamMessage, transcribe } from "@/lib/api";
import { useApi } from "@/lib/hooks";
import type { ConversationDetail, Report, SubscriptionInfo } from "@/lib/types";
import { Alert, Button, Loading } from "@/components/ui";
import { Markdown } from "@/components/Markdown";
import { IconGlobe, IconMic, IconSend, IconSpeaker } from "@/components/brand/Icons";

interface Draft { role: "user" | "assistant"; content: string }

const hostOf = (url: string) => { try { return new URL(url).hostname.replace(/^www\./, ""); } catch { return url; } };

export default function Chat({ params }: { params: Promise<{ id: string }> }) {
  const { id } = use(params);
  const router = useRouter();
  const detail = useApi<ConversationDetail>(`ai/conversations/${id}`);
  const sub = useApi<SubscriptionInfo>("billing/me/subscription");
  const voiceStatus = useApi<{ transcription: boolean; speech: boolean }>(sub.data?.entitlements.voice ? "ai/voice/status" : null);

  const [input, setInput] = useState("");
  const [research, setResearch] = useState(false);
  const [pending, setPending] = useState<Draft[]>([]);
  const [sending, setSending] = useState(false);
  const [error, setError] = useState<ApiError | null>(null);
  const [reportBusy, setReportBusy] = useState(false);
  const [recording, setRecording] = useState(false);
  const [transcribing, setTranscribing] = useState(false);
  const [speakingId, setSpeakingId] = useState<string | null>(null);
  const bottom = useRef<HTMLDivElement>(null);
  const abort = useRef<AbortController | null>(null);
  const recorder = useRef<MediaRecorder | null>(null);
  const audio = useRef<HTMLAudioElement | null>(null);

  useEffect(() => () => { abort.current?.abort(); audio.current?.pause(); }, []);
  useEffect(() => { bottom.current?.scrollIntoView({ behavior: "smooth", block: "end" }); }, [pending, detail.data?.messages.length]);

  if (detail.loading && !detail.data) return <Loading />;
  if (detail.error) return <Alert>{detail.error.message}</Alert>;
  if (!detail.data) return null;
  const { conversation, messages } = detail.data;

  const canResearch = sub.data?.entitlements.webResearch === true;
  const canMic = sub.data?.entitlements.voice === true && voiceStatus.data?.transcription === true;
  const canSpeak = sub.data?.entitlements.voice === true && voiceStatus.data?.speech === true;

  async function send(e: React.FormEvent) {
    e.preventDefault();
    const text = input.trim();
    if (!text || sending) return;
    setInput(""); setError(null); setSending(true);
    setPending([{ role: "user", content: text }, { role: "assistant", content: "" }]);
    abort.current = new AbortController();
    try {
      await streamMessage(id, text, {
        onDelta: (delta) => setPending((p) => p.map((m, i) => (i === p.length - 1 ? { ...m, content: m.content + delta } : m))),
        onDone: () => undefined,
        onError: (message) => setError(new ApiError(502, "ai_unavailable", message)),
      }, abort.current.signal, research && canResearch);
    } catch (err) {
      if ((err as Error).name !== "AbortError") setError(err instanceof ApiError ? err : new ApiError(0, "error", "Could not send your message."));
    } finally {
      await detail.reload();
      setPending([]); setSending(false);
    }
  }

  async function toggleMic() {
    if (recording) { recorder.current?.stop(); return; }
    setError(null);
    try {
      const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
      const chunks: Blob[] = [];
      const rec = new MediaRecorder(stream);
      recorder.current = rec;
      rec.ondataavailable = (ev) => { if (ev.data.size > 0) chunks.push(ev.data); };
      rec.onstop = async () => {
        stream.getTracks().forEach((t) => t.stop());
        setRecording(false); setTranscribing(true);
        try {
          const text = await transcribe(new Blob(chunks, { type: rec.mimeType || "audio/webm" }));
          if (text) setInput((cur) => (cur ? cur + " " : "") + text);
          else setError(new ApiError(0, "empty", "We could not hear anything. Please try again."));
        } catch (err) { setError(err instanceof ApiError ? err : new ApiError(0, "error", "Voice input failed.")); }
        finally { setTranscribing(false); }
      };
      rec.start();
      setRecording(true);
    } catch {
      setError(new ApiError(0, "mic_denied", "Microphone access was blocked. Allow it in your browser settings to use voice."));
    }
  }

  async function play(messageId: string, text: string) {
    if (speakingId === messageId) { audio.current?.pause(); setSpeakingId(null); return; }
    setSpeakingId(messageId); setError(null);
    try {
      const blob = await speak(text.replace(/[#*_`>]/g, "").slice(0, 1400));
      audio.current?.pause();
      const el = new Audio(URL.createObjectURL(blob));
      audio.current = el;
      el.onended = () => setSpeakingId(null);
      await el.play();
    } catch (err) { setSpeakingId(null); setError(err instanceof ApiError ? err : new ApiError(0, "error", "Voice output failed.")); }
  }

  async function rate(messageId: string, current: number, value: number) {
    await api(`ai/messages/${messageId}/feedback`, { body: { value: current === value ? 0 : value } }).catch(() => undefined);
    await detail.reload();
  }
  async function toggleBookmark() {
    await api(`ai/conversations/${id}/bookmark`, { body: { value: !conversation.isBookmarked } }).catch(() => undefined);
    await detail.reload();
  }
  async function makeReport() {
    setReportBusy(true); setError(null);
    try {
      const report = await api<Report>(`ai/conversations/${id}/report`, { method: "POST", body: {} });
      router.push(`/reports/${report.id}`);
    } catch (err) { setError(err instanceof ApiError ? err : new ApiError(0, "error", "Could not create the report.")); setReportBusy(false); }
  }

  const shown: (Draft & { id?: string; feedback?: number; sources?: { title: string; url: string }[] | null })[] = [...messages, ...pending];
  const upgrade = error?.status === 402;
  const consent = error?.code === "consent_required";

  return (
    <div className="mx-auto flex max-w-3xl flex-col">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <div className="min-w-0">
          <Link href="/chat" className="text-sm text-brand-ink underline">All conversations</Link>
          <h1 className="truncate text-2xl">{conversation.title}</h1>
        </div>
        <div className="flex gap-2">
          <Button variant="secondary" onClick={toggleBookmark} aria-pressed={conversation.isBookmarked}>{conversation.isBookmarked ? "★ Bookmarked" : "☆ Bookmark"}</Button>
          <Button onClick={makeReport} loading={reportBusy} disabled={messages.length < 2}>Create my report</Button>
        </div>
      </div>

      <div className="space-y-4 pb-4" aria-live="polite" data-private data-clarity-mask="true">
        {shown.length === 0 && <p className="rounded-xl bg-brand-soft px-4 py-3 text-sm text-brand-ink">Say hello and tell your consultant what you would like help with.</p>}
        {shown.map((m, i) => (
          <div key={m.id ?? `p${i}`} className={m.role === "user" ? "ml-auto max-w-[85%]" : "max-w-[95%]"}>
            {m.role === "user" ? (
              <div className="whitespace-pre-wrap rounded-2xl rounded-br-sm bg-brand px-4 py-2.5 text-white">{m.content}</div>
            ) : (
              <div className="rounded-2xl rounded-bl-sm border border-line bg-surface px-4 py-3">
                {m.content ? <Markdown>{m.content}</Markdown> : <span className="text-muted">Thinking...</span>}
                {m.sources && m.sources.length > 0 && (
                  <div className="mt-3 border-t border-line pt-2">
                    <p className="text-xs font-medium text-muted">Sources</p>
                    <ol className="mt-1 space-y-0.5 text-xs">
                      {m.sources.map((s, n) => <li key={s.url}><span className="text-muted">[W{n + 1}] </span><a href={s.url} target="_blank" rel="noopener noreferrer nofollow" className="text-brand-ink underline">{s.title || hostOf(s.url)}</a> <span className="text-muted">({hostOf(s.url)})</span></li>)}
                    </ol>
                  </div>
                )}
                {m.id && (
                  <div className="mt-2 flex items-center gap-1 text-sm">
                    <button onClick={() => rate(m.id!, m.feedback ?? 0, 1)} aria-pressed={m.feedback === 1} aria-label="Helpful" className={`rounded px-2 py-0.5 ${m.feedback === 1 ? "bg-ok-soft" : "hover:bg-brand-soft"}`}>👍</button>
                    <button onClick={() => rate(m.id!, m.feedback ?? 0, -1)} aria-pressed={m.feedback === -1} aria-label="Not helpful" className={`rounded px-2 py-0.5 ${m.feedback === -1 ? "bg-danger-soft" : "hover:bg-brand-soft"}`}>👎</button>
                    {canSpeak && <button onClick={() => play(m.id!, m.content)} aria-label={speakingId === m.id ? "Stop reading aloud" : "Read aloud"} aria-pressed={speakingId === m.id} className={`ml-1 rounded px-2 py-1 ${speakingId === m.id ? "bg-brand-soft text-brand-ink" : "text-muted hover:bg-brand-soft"}`}><IconSpeaker width={16} height={16} /></button>}
                  </div>
                )}
              </div>
            )}
          </div>
        ))}
        <div ref={bottom} />
      </div>

      {error && (
        <div className="mb-3"><Alert>
          {error.message}{" "}
          {upgrade && <Link href="/plans" className="font-medium underline">See plans</Link>}
          {consent && <Link href="/settings#consents" className="font-medium underline">Open settings</Link>}
        </Alert></div>
      )}

      <form onSubmit={send} className="sticky bottom-0 -mx-1 space-y-2 bg-paper px-1 py-3">
        {canResearch && (
          <label className="inline-flex cursor-pointer items-center gap-2 rounded-full border border-line bg-surface px-3 py-1 text-xs text-muted hover:text-ink">
            <input type="checkbox" checked={research} onChange={(e) => setResearch(e.target.checked)} className="h-3.5 w-3.5" />
            <IconGlobe width={14} height={14} /> Search the web for current information
          </label>
        )}
        <div className="flex items-end gap-2">
          {canMic && (
            <button type="button" onClick={toggleMic} disabled={transcribing} aria-pressed={recording} aria-label={recording ? "Stop recording" : "Record a voice message"}
              className={`grid h-11 w-11 shrink-0 place-items-center rounded-lg border ${recording ? "animate-pulse border-danger bg-danger-soft text-danger" : "border-line bg-surface text-muted hover:text-ink"}`}>
              <IconMic />
            </button>
          )}
          <textarea
            value={input} onChange={(e) => setInput(e.target.value)} rows={2} maxLength={4000} required
            placeholder={transcribing ? "Transcribing..." : recording ? "Listening... press the mic to stop" : "Type your message..."} aria-label="Your message"
            onKeyDown={(e) => { if (e.key === "Enter" && !e.shiftKey) { e.preventDefault(); e.currentTarget.form?.requestSubmit(); } }}
            className="min-h-11 flex-1 resize-none rounded-lg border border-line bg-surface px-3 py-2 text-sm focus:border-brand"
          />
          <Button type="submit" loading={sending} disabled={!input.trim()} aria-label="Send" className="h-11"><IconSend width={18} height={18} /><span className="hidden sm:inline">Send</span></Button>
        </div>
      </form>
      <p className="text-center text-xs text-muted">AI guidance can be wrong. Verify important details with official sources.</p>
    </div>
  );
}
