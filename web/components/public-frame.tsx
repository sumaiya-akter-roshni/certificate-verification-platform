import Link from "next/link";
import type { ReactNode } from "react";
import { BrandMark } from "./brand-mark";

/** Header and footer of the public site. */
export function PublicFrame({ children }: { children: ReactNode }) {
  return (
    <>
      <header className="border-b border-line bg-paper/95">
        <div className="wrap flex flex-wrap items-center justify-between gap-x-8 gap-y-1 py-3">
          <Link href="/" className="flex min-h-11 items-center gap-3">
            <BrandMark />
            <span className="leading-tight">
              <span className="block font-medium">Certificate Verification</span>
              <span className="block text-sm text-muted">Dhaka Education Board</span>
            </span>
          </Link>
          <nav aria-label="Site" className="no-print -mx-3 flex flex-wrap gap-x-1">
            <Link href="/scan/" className="nav-link">Scan a QR</Link>
            <Link href="/#how-it-works" className="nav-link">How it works</Link>
            <Link href="/ledger/" className="nav-link">Ledger roots</Link>
            {/* Not a <Link>: the staff pages can stand on another host, so the browser loads them as a new page. */}
            <a href="/staff/login/" className="nav-link">Staff sign in</a>
          </nav>
        </div>
      </header>
      <main className="flex-1">{children}</main>
      <footer className="no-print on-dark bg-brand-deep text-white">
        <div className="wrap grid gap-8 py-12 md:grid-cols-[1fr_auto] md:items-end">
          <div>
            <div className="flex items-center gap-3">
              <BrandMark light />
              <span className="font-medium">Certificate Verification · Dhaka Education Board</span>
            </div>
            <p className="mt-4 max-w-xl text-white/80">
              Free to use, no login. Only public certificate fields are shown, and the registration number you type is never kept.
            </p>
          </div>
          <nav aria-label="Footer" className="-mx-3 flex flex-wrap gap-1">
            <Link href="/" className="nav-link text-white">Verify a certificate</Link>
            <Link href="/scan/" className="nav-link text-white">Scan a QR</Link>
            <Link href="/#how-it-works" className="nav-link text-white">How it works</Link>
            <Link href="/ledger/" className="nav-link text-white">Ledger roots</Link>
          </nav>
        </div>
      </footer>
    </>
  );
}
