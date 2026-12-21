"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { listCertificates, type CertificateStatus } from "@/lib/staff-api";
import { hasRole } from "@/lib/staff-roles";
import { useLoad } from "@/lib/use-load";
import { CertificateTable } from "./certificate-table";
import { LoadProblem, Loading } from "./load-state";
import { readPage } from "./pager";
import { useStaff } from "./staff-frame";

const LIST = "/staff/certificates/";

const FILTERS: { value: CertificateStatus | ""; label: string }[] = [
  { value: "", label: "All" },
  { value: "Draft", label: "Draft" },
  { value: "PendingApproval", label: "Pending approval" },
  { value: "Issued", label: "Issued" },
  { value: "Revoked", label: "Revoked" },
];

export function CertificateList() {
  const staff = useStaff();
  const query = useSearchParams();
  const status = FILTERS.find(({ value }) => value === query.get("status"))?.value ?? "";
  const page = readPage(query.get("page"));
  const { data, problem, reload } = useLoad(`${status}/${page}`, () => listCertificates(status, page));

  return (
    <>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold">Certificates</h1>
        {hasRole(staff, "Issuer") && <Link href="/staff/certificates/new/" className="button">+ New certificate draft</Link>}
      </div>
      <nav aria-label="Status" className="mb-4 flex flex-wrap gap-1">
        {FILTERS.map(({ value, label }) => (
          <Link
            key={value}
            href={value ? `${LIST}?status=${value}` : LIST}
            aria-current={value === status ? "page" : undefined}
            className="rounded-md px-3 py-1.5 text-action hover:bg-slate-100 aria-[current=page]:bg-action aria-[current=page]:text-white"
          >
            {label}
          </Link>
        ))}
      </nav>
      {problem && <LoadProblem problem={problem} onRetry={reload} />}
      {!data && !problem && <Loading />}
      {data && (
        <CertificateTable
          rows={data}
          pageLink={(target) => `${LIST}?${new URLSearchParams({ ...(status && { status }), page: String(target) })}`}
          emptyText="No certificates with this status."
        />
      )}
    </>
  );
}
