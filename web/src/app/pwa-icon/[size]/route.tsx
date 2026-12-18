import { ImageResponse } from "next/og";

export const dynamic = "force-static";
export function generateStaticParams() { return [{ size: "192" }, { size: "512" }]; }

export async function GET(_req: Request, ctx: { params: Promise<{ size: string }> }) {
  const { size } = await ctx.params;
  const px = size === "512" ? 512 : 192;
  return new ImageResponse(
    (
      <div style={{ width: "100%", height: "100%", display: "flex", alignItems: "center", justifyContent: "center", background: "linear-gradient(135deg,#4f46e5,#7c3aed 60%,#a855f7)" }}>
        <svg width={px * 0.6} height={px * 0.6} viewBox="0 0 32 32"><circle cx="16" cy="16" r="10.5" fill="none" stroke="#fff" strokeOpacity="0.6" strokeWidth="1.5" /><path d="M16 6.5 20 17 16 15 12 17Z" fill="#fff" /><path d="M16 25.5 12 15 16 17 20 15Z" fill="#fff" fillOpacity="0.5" /></svg>
      </div>
    ),
    { width: px, height: px },
  );
}
