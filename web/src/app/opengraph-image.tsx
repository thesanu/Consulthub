import { ImageResponse } from "next/og";
import { COMPANY_NAME, SITE_NAME, TAGLINE } from "@/lib/site";

export const alt = `${SITE_NAME}: ${TAGLINE}`;
export const size = { width: 1200, height: 630 };
export const contentType = "image/png";

export default function OgImage() {
  return new ImageResponse(
    (
      <div style={{ width: "100%", height: "100%", display: "flex", flexDirection: "column", justifyContent: "space-between", padding: 72, color: "#fff", background: "linear-gradient(135deg,#1e1b4b 0%,#4f46e5 55%,#7c3aed 100%)" }}>
        <div style={{ display: "flex", fontSize: 36, fontWeight: 700 }}>{SITE_NAME}</div>
        <div style={{ display: "flex", flexDirection: "column" }}>
          <div style={{ display: "flex", fontSize: 76, fontWeight: 800, lineHeight: 1.05, letterSpacing: -2 }}>{TAGLINE}</div>
          <div style={{ display: "flex", marginTop: 24, fontSize: 30, opacity: 0.85 }}>AI guidance and personalised roadmaps for students and professionals</div>
        </div>
        <div style={{ display: "flex", fontSize: 26, opacity: 0.8 }}>A product of {COMPANY_NAME}</div>
      </div>
    ),
    size,
  );
}
