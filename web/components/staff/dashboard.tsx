"use client";

import Link from "next/link";
import type { ReactNode } from "react";
import { RESULT_VIEWS } from "@/components/verify-result";
import type { VerifyResult } from "@/lib/api";
import { dhakaTime, formatNumber } from "@/lib/format";
import { getDashboard, listCertificates, type CertificateStatus, type DashboardSummary, type VerificationMethod } from "@/lib/staff-api";
import { hasRole } from "@/lib/staff-roles";
import { useLoad } from "@/lib/use-load";
import { Skeleton } from "../skeleton";
import { CertificateTable } from "./certificate-table";
import { CERTIFICATES } from "./columns";
import { LedgerPanel } from "./ledger-panel";
import { LoadProblem, Loading } from "./load-state";
import { Message } from "./message";
import { ChecksSkeleton, LedgerSkeleton, TableSkeleton, TilesSkeleton } from "./skeletons";
import { useStaff } from "./staff-frame";
import { STATUS_LOOKS } from "./status-badge";

const NEWEST = 5;

const METHODS: Record<VerificationMethod, string> = {
  Qr: "QR code",
  CertificateNo: "Certificate number",
  RollSearch: "Exam and roll",
};

const LEDGER = {
  Healthy: { kind: "success", icon: "✓", text: "Ledger healthy" },
  NotChecked: { kind: "warning", icon: "!", text: "Ledger not checked yet" },
  Broken: { kind: "error", icon: "✕", text: "Ledger broken. Tell an Auditor or a Super Admin." },
} as const;

/** The first staff page (US-27): what is waiting, what the public checked, and if the ledger is good. */
export function Dashboard() {
  const staff = useStaff();
  const { data: summary, problem, reload } = useLoad("dashboard", getDashboard);
  const newest = useLoad("newest", () => listCertificates(new URLSearchParams(), 1, NEWEST));

  return (
    <>
      <div className="mb-6 flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-4xl">Dashboard</h1>
          <p className="mt-1 text-muted">Welcome, {staff.fullName}.</p>
        </div>
        <div className="flex flex-wrap gap-2">
          {hasRole(staff, "Approver") && <Link href="/staff/approvals/" className="button-outline">Open the approval queue</Link>}
          {hasRole(staff, "Issuer") && <Link href="/staff/certificates/new/" className="button">+ New certificate draft</Link>}
        </div>
      </div>

      {hasRole(staff, "Auditor") && <LedgerPanel canCheck={hasRole(staff, "SuperAdmin")} />}
      {!hasRole(staff, "Auditor") && summary && <LedgerLine status={summary.ledger.status} />}
      {!hasRole(staff, "Auditor") && !summary && !problem && <Skeleton><LedgerSkeleton /></Skeleton>}

      {problem && <LoadProblem problem={problem} onRetry={reload} />}
      {(summary || !problem) && (
        <>
          <Section title="Certificates by status">
            {summary ? (
              <ul className="grid grid-cols-2 gap-3 lg:grid-cols-4">
                <StatusTile status="Draft" count={summary.certificates.draft} />
                <StatusTile status="PendingApproval" count={summary.certificates.pendingApproval} />
                <StatusTile status="Issued" count={summary.certificates.issued} />
                <StatusTile status="Revoked" count={summary.certificates.revoked} />
              </ul>
            ) : (
              <Loading><TilesSkeleton /></Loading>
            )}
          </Section>
          <Section title="Public checks, last 7 days">
            {summary ? <Checks {...summary} /> : <Skeleton><ChecksSkeleton /></Skeleton>}
          </Section>
        </>
      )}

      <Section title="Newest certificates">
        {newest.problem && <LoadProblem problem={newest.problem} onRetry={newest.reload} />}
        {!newest.data && !newest.problem && <Loading><TableSkeleton columns={CERTIFICATES} rows={NEWEST} /></Loading>}
        {newest.data && <CertificateTable rows={newest.data} emptyText="No certificates yet." />}
      </Section>
    </>
  );
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  const id = title.toLowerCase().replace(/\W+/g, "-");
  return (
    <section aria-labelledby={id} className="mt-8">
      <h2 id={id} className="mb-3 text-2xl">{title}</h2>
      {children}
    </section>
  );
}

function LedgerLine({ status }: { status: DashboardSummary["ledger"]["status"] }) {
  const { kind, icon, text } = LEDGER[status];
  return <Message kind={kind}><strong><span aria-hidden="true">{icon}</span> {text}</strong></Message>;
}

function StatusTile({ status, count }: { status: CertificateStatus; count: number }) {
  const { icon, label, colors } = STATUS_LOOKS[status];
  return (
    <li>
      <Link href={`/staff/certificates/?status=${status}`} className="block h-full rounded-xl border border-line bg-white p-5 transition-[border-color,transform] duration-150 hover:-translate-y-0.5 hover:border-action motion-reduce:hover:translate-y-0">
        <span className="display block text-4xl tabular-nums">{formatNumber(count)}</span>
        <span className="mt-1 flex items-center gap-2 text-muted">
          <span aria-hidden="true" className={`inline-flex size-6 shrink-0 items-center justify-center rounded-full border text-sm ${colors}`}>{icon}</span>
          {label}
        </span>
      </Link>
    </li>
  );
}

/** Tampered means somebody showed a changed certificate, so the last checks stand beside the numbers. */
function Checks({ verifications, recentVerifications }: DashboardSummary) {
  const counts: [VerifyResult, number][] = [
    ["Authentic", verifications.authentic],
    ["Revoked", verifications.revoked],
    ["Tampered", verifications.tampered],
    ["Invalid", verifications.invalid],
  ];
  return (
    <div className="grid gap-3 lg:grid-cols-[1fr_2fr]">
      <dl className="grid content-start gap-2 rounded-xl border border-line p-4">
        {counts.map(([result, count]) => (
          <div key={result} className="flex items-center justify-between gap-4">
            <dt><ResultLabel result={result} /></dt>
            <dd className="display text-2xl tabular-nums">{formatNumber(count)}</dd>
          </div>
        ))}
      </dl>
      <div className="rounded-xl border border-line p-4">
        <h3 className="mb-2 font-medium">Last checks</h3>
        {recentVerifications.length === 0 && <p className="text-muted">Nobody has checked a certificate yet.</p>}
        <ul className="divide-y divide-line">
          {recentVerifications.map(({ verifiedAt, result, method, certificateNo }, index) => (
            <li key={`${verifiedAt}-${index}`} className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1 py-2">
              <ResultLabel result={result} />
              <span className="flex-1">{METHODS[method]} · {certificateNo ?? "no match"}</span>
              <span className="text-sm text-muted">{dhakaTime(verifiedAt)}</span>
            </li>
          ))}
        </ul>
      </div>
    </div>
  );
}

const ResultLabel = ({ result }: { result: VerifyResult }) => (
  <span className="inline-flex w-28 items-center gap-2">
    <span aria-hidden="true" className={`inline-flex size-6 shrink-0 items-center justify-center rounded-full border text-sm ${RESULT_VIEWS[result].colors}`}>
      {RESULT_VIEWS[result].icon}
    </span>
    {result}
  </span>
);
