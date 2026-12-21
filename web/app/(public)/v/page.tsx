"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { headingFor, VerifyResultView } from "@/components/verify-result";
import { verifyByLink, type VerifyOutcome } from "@/lib/api";

/** The page a QR code opens: /v/{token}. The API sends this one file for every token. */
export default function QrResultPage() {
  const [outcome, setOutcome] = useState<VerifyOutcome>();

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
    <>
      {/* React puts it into the head. Setting document.title by hand loses against Next.js, which sets its own title later. */}
      {outcome && <title>{`${headingFor(outcome)} · Dhaka Education Board`}</title>}
      <h1 className="sr-only">Verification result</h1>
      <div aria-live="polite">
        {outcome ? (
          <VerifyResultView outcome={outcome} invalidHint="Check that the QR code or link is complete." />
        ) : (
          <p className="py-8 text-muted">Checking the certificate…</p>
        )}
      </div>
      <Link href="/" className="button-outline mt-4">Verify another certificate</Link>
    </>
  );
}
