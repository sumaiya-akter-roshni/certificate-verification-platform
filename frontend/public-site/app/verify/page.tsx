import type { Metadata } from "next";
import Link from "next/link";
import { VerifyResultView } from "@/components/verify-result";
import { verifyByNumber } from "@/lib/verify-api";
import { ExamSearchForm } from "./exam-search-form";

export const metadata: Metadata = { title: "Verify a certificate" };

type Props = { searchParams: Promise<Record<string, string | string[] | undefined>> };

const dhakaYear = () => Number(new Intl.DateTimeFormat("en", { year: "numeric", timeZone: "Asia/Dhaka" }).format(new Date()));

export default async function VerifyPage({ searchParams }: Props) {
  const query = await searchParams;
  const byRoll = query.by === "roll";
  const certificateNo = !byRoll && typeof query.certificateNo === "string" ? query.certificateNo.trim() : "";
  const outcome = certificateNo ? await verifyByNumber(certificateNo) : null;

  return (
    <>
      <h1 className="text-2xl font-semibold">Check if a certificate is genuine</h1>
      <p className="mt-2 mb-6 text-muted">
        Free, no login, result in seconds. Scanning the QR code with a phone camera opens the result directly.
      </p>

      <nav aria-label="Ways to verify" className="flex gap-1 border-b border-slate-300">
        <Tab href="/verify" active={!byRoll}>Certificate number</Tab>
        <Tab href="/verify?by=roll" active={byRoll}>Exam + roll</Tab>
      </nav>

      <div className="rounded-b-lg border border-t-0 border-slate-300 p-5">
        {byRoll ? (
          <ExamSearchForm thisYear={dhakaYear()} />
        ) : (
          <form method="get" action="/verify">
            <label className="font-medium">
              Certificate number
              <input name="certificateNo" required maxLength={32} placeholder="DEB-2026-0000001" defaultValue={certificateNo} autoComplete="off" className="field" />
            </label>
            <p className="mt-1 text-sm text-muted">Printed on the certificate under the title.</p>
            <button type="submit" className="button mt-4">Verify</button>
          </form>
        )}
      </div>

      {outcome && (
        <div className="mt-6">
          <VerifyResultView outcome={outcome} invalidHint="Check the certificate number." />
        </div>
      )}
    </>
  );
}

function Tab({ href, active, children }: { href: string; active: boolean; children: string }) {
  return (
    <Link
      href={href}
      aria-current={active ? "page" : undefined}
      className={`-mb-px rounded-t-md border px-4 py-2 ${active ? "border-slate-300 border-b-white font-medium" : "border-transparent text-action hover:border-slate-200"}`}
    >
      {children}
    </Link>
  );
}
