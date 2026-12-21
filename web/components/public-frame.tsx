import Link from "next/link";
import type { ReactNode } from "react";

/** Header and footer of the public site. */
export function PublicFrame({ children }: { children: ReactNode }) {
  return (
    <>
      <header className="bg-brand py-3.5 text-white">
        <div className="mx-auto flex max-w-3xl flex-wrap items-center justify-between gap-x-6 gap-y-2 px-4">
          <Link href="/" className="flex items-center gap-3 font-semibold">
            <span aria-hidden="true" className="rounded-md bg-white px-2 py-0.5 font-extrabold tracking-wide text-brand">DEB</span>
            <span>Dhaka Education Board · Certificate Verification</span>
          </Link>
          <nav aria-label="Site" className="flex gap-1 text-sm">
            <Link href="/#how-it-works" className="rounded-md px-2 py-1.5 underline-offset-4 hover:underline">How it works</Link>
            {/* Not a <Link>: the staff pages can stand on another host, so the browser loads them as a new page. */}
            <a href="/staff/login/" className="rounded-md px-2 py-1.5 underline-offset-4 hover:underline">Staff sign in</a>
          </nav>
        </div>
      </header>
      <main className="mx-auto w-full max-w-3xl flex-1 px-4 py-6">{children}</main>
      <footer className="border-t border-slate-200 py-6 text-sm text-muted">
        <div className="mx-auto max-w-3xl px-4">Free to use, no login. Only public certificate fields are shown.</div>
      </footer>
    </>
  );
}
