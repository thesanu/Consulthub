import type { MetadataRoute } from "next";
import { SITE_URL } from "@/lib/site";

export default function robots(): MetadataRoute.Robots {
  return {
    rules: [{ userAgent: "*", allow: ["/", "/pricing", "/about", "/help", "/legal/"], disallow: ["/api/", "/dashboard", "/chat", "/reports", "/settings", "/admin", "/consultants"] }],
    sitemap: `${SITE_URL}/sitemap.xml`,
  };
}
