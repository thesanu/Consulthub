import { ImageResponse } from "next/og";

export const size = { width: 64, height: 64 };
export const contentType = "image/png";

export default function Icon() {
  return new ImageResponse(
    (
      <div style={{ width: "100%", height: "100%", display: "flex", alignItems: "center", justifyContent: "center", borderRadius: 14, background: "linear-gradient(135deg,#4f46e5,#7c3aed 60%,#a855f7)" }}>
        <svg width="40" height="40" viewBox="0 0 32 32"><path d="M16 5 21 17 16 14.5 11 17Z" fill="#fff" /><path d="M16 27 11 15 16 17.5 21 15Z" fill="#fff" fillOpacity="0.55" /></svg>
      </div>
    ),
    size,
  );
}
