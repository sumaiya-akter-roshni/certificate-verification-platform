import type { Metadata } from "next";
import Link from "next/link";
import { cache } from "react";
import { headingFor, VerifyResultView } from "@/components/verify-result";
import { verifyByToken } from "@/lib/verify-api";

type Props = { params: Promise<{ token: string }> };

// Title and page share one check, so one visit is logged and counted once.
const check = cache(verifyByToken);

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  return { title: headingFor(await check(decodeURIComponent((await params).token))) };
}

/** The page a QR code opens. */
export default async function QrResultPage({ params }: Props) {
  const outcome = await check(decodeURIComponent((await params).token));
  return (
    <>
      <h1 className="sr-only">Verification result</h1>
      <VerifyResultView outcome={outcome} invalidHint="Check that the QR code or link is complete." />
      <Link href="/verify" className="button-outline mt-4">Verify another certificate</Link>
    </>
  );
}
