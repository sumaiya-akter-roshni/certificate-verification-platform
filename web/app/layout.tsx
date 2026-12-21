import type { Metadata } from "next";
import Link from "next/link";
import type { ReactNode } from "react";
import "./globals.css";

export const metadata: Metadata = {
  title: { default: "Certificate Verification · Dhaka Education Board", template: "%s · Dhaka Education Board" },
  description: "Check if an SSC or HSC certificate of Dhaka Education Board is genuine. Free, no login.",
};

export default function RootLayout({ children }: { children: ReactNode }) {
  return (
    <html lang="en">
      <body className="flex min-h-screen flex-col bg-white text-slate-900">
        <header className="bg-brand py-3.5 text-white">
          <div className="mx-auto max-w-3xl px-4">
            <Link href="/" className="flex items-center gap-3 font-semibold">
              <span aria-hidden="true" className="rounded-md bg-white px-2 py-0.5 font-extrabold tracking-wide text-brand">DEB</span>
              <span>Dhaka Education Board · Certificate Verification</span>
            </Link>
          </div>
        </header>
        <main className="mx-auto w-full max-w-3xl flex-1 px-4 py-6">
          <noscript>
            <p className="mb-4 rounded-lg border border-amber-400 bg-amber-50 p-4">This site needs JavaScript. Please turn it on.</p>
          </noscript>
          {children}
        </main>
        <footer className="py-8 text-sm text-muted">
          <div className="mx-auto max-w-3xl px-4">Free to use, no login. Only public certificate fields are shown.</div>
        </footer>
      </body>
    </html>
  );
}
