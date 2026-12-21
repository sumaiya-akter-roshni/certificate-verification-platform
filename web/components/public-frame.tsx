import Link from "next/link";
import type { ReactNode } from "react";

/** Header and footer of the public site. */
export function PublicFrame({ children }: { children: ReactNode }) {
  return (
    <>
      <header className="bg-brand py-3.5 text-white">
        <div className="mx-auto max-w-3xl px-4">
          <Link href="/" className="flex items-center gap-3 font-semibold">
            <span aria-hidden="true" className="rounded-md bg-white px-2 py-0.5 font-extrabold tracking-wide text-brand">DEB</span>
            <span>Dhaka Education Board · Certificate Verification</span>
          </Link>
        </div>
      </header>
      <main className="mx-auto w-full max-w-3xl flex-1 px-4 py-6">{children}</main>
      <footer className="py-8 text-sm text-muted">
        <div className="mx-auto max-w-3xl px-4">Free to use, no login. Only public certificate fields are shown.</div>
      </footer>
    </>
  );
}
