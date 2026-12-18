"use client";
import ReactMarkdown from "react-markdown";
import remarkGfm from "remark-gfm";

// react-markdown does not render raw HTML, so model output cannot inject markup or scripts.
export function Markdown({ children }: { children: string }) {
  return (
    <div className="prose-ch">
      <ReactMarkdown remarkPlugins={[remarkGfm]}>{children}</ReactMarkdown>
    </div>
  );
}
