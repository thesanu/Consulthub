// Browser-side helper for calling the API through the Next.js proxy (/api/gw/...).
export class ApiError extends Error {
  status: number;
  code: string;
  constructor(status: number, code: string, message: string) {
    super(message);
    this.status = status;
    this.code = code;
  }
}

async function toError(res: Response): Promise<ApiError> {
  let code = "error";
  let message = "Something went wrong. Please try again.";
  try {
    const problem = await res.json();
    code = problem.code ?? code;
    message = problem.title ?? problem.detail ?? message;
    if (problem.errors && typeof problem.errors === "object") {
      message = Object.values(problem.errors as Record<string, string[]>).flat().join(" ") || message;
    }
  } catch {
    /* non-JSON error body */
  }
  if (res.status === 429) message = "Too many requests. Please wait a moment and try again.";
  return new ApiError(res.status, code, message);
}

export async function api<T = void>(path: string, options: { method?: string; body?: unknown } = {}): Promise<T> {
  const res = await fetch(`/api/gw/${path}`, {
    method: options.method ?? (options.body !== undefined ? "POST" : "GET"),
    headers: options.body !== undefined ? { "Content-Type": "application/json" } : undefined,
    body: options.body !== undefined ? JSON.stringify(options.body) : undefined,
  });
  if (res.status === 401 && typeof window !== "undefined") {
    const next = encodeURIComponent(window.location.pathname);
    window.location.href = `/login?next=${next}`;
    throw new ApiError(401, "unauthenticated", "Please sign in.");
  }
  if (!res.ok) throw await toError(res);
  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}

/** Auth endpoints (cookies are set by the server route, tokens never reach this code). */
export async function authApi<T = void>(action: string, body?: unknown): Promise<T> {
  const res = await fetch(`/api/auth/${action}`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body ?? {}),
  });
  if (!res.ok) throw await toError(res);
  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}

export interface StreamHandlers {
  onDelta: (text: string) => void;
  onDone: (info: { messageId?: string }) => void;
  onError: (message: string) => void;
}

/** Sends a chat message and reads the server-sent-event reply as it is generated. */
export async function streamMessage(conversationId: string, content: string, handlers: StreamHandlers, signal?: AbortSignal, research = false) {
  const res = await fetch(`/api/gw/ai/conversations/${conversationId}/messages`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ content, research }),
    signal,
  });
  if (res.status === 401) {
    window.location.href = `/login?next=${encodeURIComponent(window.location.pathname)}`;
    return;
  }
  if (!res.ok || !res.body) throw await toError(res);

  const reader = res.body.getReader();
  const decoder = new TextDecoder();
  let buffer = "";
  for (;;) {
    const { done, value } = await reader.read();
    if (done) break;
    buffer += decoder.decode(value, { stream: true });
    let boundary: number;
    while ((boundary = buffer.indexOf("\n\n")) >= 0) {
      const raw = buffer.slice(0, boundary);
      buffer = buffer.slice(boundary + 2);
      const line = raw.split("\n").find((l) => l.startsWith("data:"));
      if (!line) continue;
      try {
        const evt = JSON.parse(line.slice(5).trim());
        if (evt.type === "delta") handlers.onDelta(evt.text ?? "");
        else if (evt.type === "done") handlers.onDone({ messageId: evt.messageId });
        else if (evt.type === "error") handlers.onError(evt.message ?? "The AI service is unavailable.");
      } catch {
        /* ignore a malformed event */
      }
    }
  }
}

/** Uploads a recording and returns the transcript (voice input). */
export async function transcribe(blob: Blob): Promise<string> {
  const res = await fetch("/api/gw/ai/voice/transcribe", { method: "POST", headers: { "Content-Type": blob.type || "audio/webm" }, body: blob });
  if (res.status === 401) { window.location.href = `/login?next=${encodeURIComponent(window.location.pathname)}`; return ""; }
  if (!res.ok) throw await toError(res);
  return ((await res.json()) as { text: string }).text;
}

/** Fetches spoken audio for a reply (voice output). */
export async function speak(text: string): Promise<Blob> {
  const res = await fetch("/api/gw/ai/voice/speak", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ text }) });
  if (!res.ok) throw await toError(res);
  return res.blob();
}
