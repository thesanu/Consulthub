import { NextRequest, NextResponse } from "next/server";

// Cheap gate: signed-out visitors are sent to the login page. Real authorisation happens in the API services.
export function middleware(req: NextRequest) {
  if (!req.cookies.get("ch_refresh")) {
    const url = req.nextUrl.clone();
    url.pathname = "/login";
    url.search = `?next=${encodeURIComponent(req.nextUrl.pathname + req.nextUrl.search)}`;
    return NextResponse.redirect(url);
  }
  return NextResponse.next();
}

export const config = {
  matcher: ["/dashboard/:path*", "/chat/:path*", "/consultants/:path*", "/reports/:path*", "/settings/:path*", "/admin/:path*"],
};
