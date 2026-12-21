import { NextResponse, type NextRequest } from "next/server";

const isDevelopment = process.env.NODE_ENV === "development";

/**
 * Security headers on every page (docs/09_Security_Checklist.md). Inline scripts run only with this
 * response's nonce; Next.js puts it on its own scripts. Development tools need a little more.
 */
export function proxy(request: NextRequest) {
  const nonce = Buffer.from(crypto.getRandomValues(new Uint8Array(16))).toString("base64");
  const policy = [
    "default-src 'self'",
    `script-src 'self' 'nonce-${nonce}'${isDevelopment ? " 'unsafe-eval'" : ""}`,
    `style-src 'self'${isDevelopment ? " 'unsafe-inline'" : ""}`,
    "img-src 'self' data:",
    `connect-src 'self'${isDevelopment ? " ws://localhost:*" : ""}`,
    "object-src 'none'",
    "base-uri 'self'",
    "form-action 'self'",
    "frame-ancestors 'none'",
  ].join("; ");

  const forwarded = new Headers(request.headers);
  forwarded.set("Content-Security-Policy", policy); // Next.js reads the nonce from here.
  const response = NextResponse.next({ request: { headers: forwarded } });

  response.headers.set("Content-Security-Policy", policy);
  response.headers.set("X-Frame-Options", "DENY");
  response.headers.set("X-Content-Type-Options", "nosniff");
  response.headers.set("Referrer-Policy", "no-referrer");
  response.headers.set("Permissions-Policy", "camera=(), geolocation=(), microphone=()");
  response.headers.set("Cross-Origin-Opener-Policy", "same-origin");

  // Not for localhost: the browser would force HTTPS on every other project there too.
  const host = (request.headers.get("host") ?? "").split(":")[0];
  if (request.headers.get("x-forwarded-proto") === "https" && host !== "localhost") {
    response.headers.set("Strict-Transport-Security", "max-age=31536000");
  }
  return response;
}
