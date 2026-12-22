"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { DeviceResultView, type NoServer } from "@/components/device-result";
import { headingFor, VerifyResultView } from "@/components/verify-result";
import { verifyByLink, type VerifyOutcome } from "@/lib/api";
import { refreshBoardKeys } from "@/lib/board-keys";
import { keepPagesOffline } from "@/lib/offline-pages";
import { checkOnDevice, type DeviceCheck } from "@/lib/qr-check";
import { useDocumentTitle } from "@/lib/use-document-title";
import { useIsSlow, WAKING_UP } from "@/lib/use-is-slow";

/** The page a QR code opens: /v/{token}. The API sends this one file for every token. */
export default function QrResultPage() {
  const [outcome, setOutcome] = useState<VerifyOutcome>();
  const [device, setDevice] = useState<{ check: Exclude<DeviceCheck, string>; noServer: NoServer }>();
  const isSlow = useIsSlow(!outcome);
  useDocumentTitle(outcome && `${device ? device.check.result : headingFor(outcome)} · Dhaka Education Board`);

  useEffect(() => {
    keepPagesOffline();
    void refreshBoardKeys(); // saved for a later check without internet
  }, []);

  useEffect(() => {
    // Goes up with every check: a slow answer to an earlier link never replaces the newer one.
    let latest = 0;
    const check = async () => {
      const mine = ++latest;
      setOutcome(undefined);
      setDevice(undefined);
      const answer = await verifyByLink(window.location);
      // No answer from the server: the phone checks the signature itself with the keys it saved (US-19).
      const local = (answer === "offline" || answer === "failed") && window.location.hash.length > 1
        ? await checkOnDevice(window.location.hash.slice(1))
        : undefined;
      if (mine === latest) {
        setDevice(typeof local === "object" ? { check: local, noServer: answer as NoServer } : undefined);
        setOutcome(answer);
      }
    };
    void check();
    // Another QR link opened in the same tab may change only the part after "#".
    window.addEventListener("hashchange", check);
    return () => {
      latest++;
      window.removeEventListener("hashchange", check);
    };
  }, []);

  return (
    <div className="wrap max-w-[56rem] py-10 md:py-16">
      <h1 className="sr-only">Verification result</h1>
      <div aria-live="polite">
        {device ? (
          <DeviceResultView check={device.check} noServer={device.noServer} />
        ) : outcome ? (
          <VerifyResultView outcome={outcome} invalidHint="Check that the QR code or link is complete." />
        ) : (
          <div className="card px-6 py-10 text-center text-muted sm:px-8">
            <p className="text-lg">Checking the certificate…</p>
            {isSlow && <p className="mt-2">{WAKING_UP}</p>}
          </div>
        )}
      </div>
      <div className="no-print mt-6 flex flex-wrap gap-3">
        <Link href="/" className="button-outline">Verify another certificate</Link>
      </div>
    </div>
  );
}
