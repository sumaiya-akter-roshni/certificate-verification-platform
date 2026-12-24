import type { Metadata } from "next";
import { Suspense } from "react";
import { LedgerRoots, LedgerRootsSkeleton } from "@/components/ledger-roots";

export const metadata: Metadata = {
  title: "Daily ledger roots",
  description: "The Merkle root of each finished day of the certificate ledger, to keep and compare later.",
};

export default function Page() {
  return (
    <div className="wrap max-w-[64rem] py-10 md:py-16">
      <h1 className="text-4xl md:text-5xl">Daily ledger roots</h1>
      <p className="mt-4 max-w-2xl text-lg text-muted">
        Each day&apos;s issue and revoke events are summarised in one hash, its Merkle root. If the Board ever changed an old
        record, that day&apos;s hash would no longer match. Keep a copy, and compare it later. Days are in Bangladesh time.
      </p>
      {/* The list depends on the address, so the stored page has its shape instead. */}
      <Suspense fallback={<LedgerRootsSkeleton />}>
        <LedgerRoots />
      </Suspense>
    </div>
  );
}
