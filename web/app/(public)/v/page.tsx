"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { headingFor, VerifyResultView } from "@/components/verify-result";
import { verifyByLink, type VerifyOutcome } from "@/lib/api";
import { useDocumentTitle } from "@/lib/use-document-title";
import { useIsSlow, WAKING_UP } from "@/lib/use-is-slow";

/** The page a QR code opens: /v/{token}. The API sends this one file for every token. */
export default function QrResultPage() {
  const [outcome, setOutcome] = useState<VerifyOutcome>();
  const isSlow = useIsSlow(!outcome);
  useDocumentTitle(outcome && `${headingFor(outcome)} · Dhaka Education Board`);

  useEffect(() => {
    let isCurrent = true;
    const check = async () => {
      setOutcome(undefined);
      const answer = await verifyByLink(window.location);
      if (isCurrent) {
        setOutcome(answer);
      }
    };
    void check();
    // Another QR link opened in the same tab may change only the part after "#".
    window.addEventListener("hashchange", check);
    return () => {
      isCurrent = false;
      window.removeEventListener("hashchange", check);
    };
  }, []);

  return (
    <div className="wrap max-w-[56rem] py-10 md:py-16">
      <h1 className="sr-only">Verification result</h1>
      <div aria-live="polite">
        {outcome ? (
          <VerifyResultView outcome={outcome} invalidHint="Check that the QR code or link is complete." />
        ) : (
          <div className="card px-6 py-10 text-center text-muted sm:px-8">
            <p className="text-lg">Checking the certificate…</p>
            {isSlow && <p className="mt-2">{WAKING_UP}</p>}
          </div>
        )}
      </div>
      <div className="no-print mt-6 flex flex-wrap gap-3">
        {outcome && typeof outcome !== "string" && (
          <button type="button" onClick={() => window.print()} className="button">Print this result</button>
        )}
        <Link href="/" className="button-outline">Verify another certificate</Link>
      </div>
    </div>
  );
}
