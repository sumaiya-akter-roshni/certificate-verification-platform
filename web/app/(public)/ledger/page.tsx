import type { Metadata } from "next";
import { Suspense } from "react";
import { LedgerRoots } from "@/components/ledger-roots";

export const metadata: Metadata = {
  title: "Daily ledger roots",
  description: "The Merkle root of each finished day of the certificate ledger, to keep and compare later.",
};

export default function Page() {
  return (
    <Suspense>
      <LedgerRoots />
    </Suspense>
  );
}
