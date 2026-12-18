import type { NextConfig } from "next";

const isProd = process.env.NODE_ENV === "production";

// Razorpay Checkout and Google Sign-In load scripts and frames from these hosts.
const csp = [
  "default-src 'self'",
  // Razorpay, Google/Apple/Facebook sign-in, Cloudflare Turnstile and the analytics tools (only started after consent)
  "script-src 'self' 'unsafe-inline' https://checkout.razorpay.com https://accounts.google.com https://appleid.cdn-apple.com https://connect.facebook.net https://challenges.cloudflare.com https://www.googletagmanager.com https://www.clarity.ms https://*.posthog.com",
  "style-src 'self' 'unsafe-inline' https://accounts.google.com",
  "img-src 'self' data: blob: https:",
  "font-src 'self' data:",
  "media-src 'self' blob:",
  "connect-src 'self' https://api.razorpay.com https://lumberjack.razorpay.com https://accounts.google.com https://appleid.apple.com https://graph.facebook.com https://www.google-analytics.com https://*.google-analytics.com https://*.analytics.google.com https://www.googletagmanager.com https://*.clarity.ms https://*.posthog.com https://*.sentry.io https://*.ingest.sentry.io",
  "frame-src https://api.razorpay.com https://checkout.razorpay.com https://accounts.google.com https://appleid.apple.com https://www.facebook.com https://challenges.cloudflare.com",
  "frame-ancestors 'none'",
  "base-uri 'self'",
  "form-action 'self'",
].join("; ");

const nextConfig: NextConfig = {
  output: "standalone",
  poweredByHeader: false,
  async headers() {
    const headers = [
      { key: "X-Content-Type-Options", value: "nosniff" },
      { key: "X-Frame-Options", value: "DENY" },
      { key: "Referrer-Policy", value: "strict-origin-when-cross-origin" },
      { key: "Permissions-Policy", value: "camera=(), microphone=(self), geolocation=()" },
    ];
    if (isProd) headers.push({ key: "Content-Security-Policy", value: csp });
    return [{ source: "/:path*", headers }];
  },
};

export default nextConfig;
