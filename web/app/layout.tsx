import type { Metadata } from "next";
import localFont from "next/font/local";
import type { ReactNode } from "react";
import "./globals.css";

// Stored in the project (SIL Open Font License, app/fonts), so the pages load nothing from other sites.
const heading = localFont({ src: "./fonts/newsreader-latin-wght.woff2", variable: "--font-heading", weight: "200 800", display: "swap", adjustFontFallback: "Times New Roman" });
const text = localFont({ src: "./fonts/hanken-grotesk-latin-wght.woff2", variable: "--font-text", weight: "100 900", display: "swap" });

/** Set when the site is built for the internet demo (web/vercel.json, deploy/Dockerfile). It carries the name of a real board, so every page says what it is. */
const isDemo = process.env.NEXT_PUBLIC_DEMO === "1";

export const metadata: Metadata = {
  title: { default: "Certificate Verification · Dhaka Education Board", template: "%s · Dhaka Education Board" },
  description: isDemo
    ? "A student project with made-up data. Not a site of Dhaka Education Board."
    : "Check if an SSC or HSC certificate of Dhaka Education Board is genuine. Free, no login.",
  ...(isDemo && { robots: { index: false, follow: false } }),
};

export default function RootLayout({ children }: { children: ReactNode }) {
  return (
    <html lang="en" className={`${heading.variable} ${text.variable}`}>
      <body className="flex min-h-screen flex-col">
        {isDemo && (
          <p role="note" className="border-b border-amber-300 bg-amber-50 px-4 py-2 text-center text-sm text-amber-950">
            <strong>Demo:</strong> a student project with made-up data. This is not a site of Dhaka Education Board.
          </p>
        )}
        <noscript>
          <p className="border-b border-amber-400 bg-amber-50 p-4">This site needs JavaScript. Please turn it on.</p>
        </noscript>
        {children}
      </body>
    </html>
  );
}
