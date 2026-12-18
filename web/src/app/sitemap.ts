import type { MetadataRoute } from "next";
import { SITE_URL } from "@/lib/site";

export default function sitemap(): MetadataRoute.Sitemap {
  const paths = ["", "/pricing", "/about", "/help", "/login", "/register", "/legal/terms", "/legal/privacy", "/legal/cookies", "/legal/refunds"];
  return paths.map((p) => ({ url: `${SITE_URL}${p}`, changeFrequency: p === "" ? "weekly" : "monthly", priority: p === "" ? 1 : 0.6 }));
}
