"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { getDraftOptions, listCertificates, type CertificateStatus } from "@/lib/staff-api";
import { hasRole } from "@/lib/staff-roles";
import { useFilters, withQuery } from "@/lib/use-filters";
import { useLoad } from "@/lib/use-load";
import { CertificateTable } from "./certificate-table";
import { Field, invalid } from "./field";
import { LoadProblem, Loading } from "./load-state";
import { readPage } from "./pager";
import { useStaff } from "./staff-frame";

const LIST = "/staff/certificates/";
const FILTERS = ["search", "examId", "institutionId"];

const TABS: { value: CertificateStatus | ""; label: string }[] = [
  { value: "", label: "All" },
  { value: "Draft", label: "Draft" },
  { value: "PendingApproval", label: "Pending approval" },
  { value: "Issued", label: "Issued" },
  { value: "Revoked", label: "Revoked" },
];

export function CertificateList() {
  const staff = useStaff();
  const query = useSearchParams();
  const { data: options, problem: optionsProblem } = useLoad("options", getDraftOptions);
  const { form, filters, submit } = useFilters(FILTERS, !!options);
  const status = TABS.find(({ value }) => value === query.get("status"))?.value ?? "";
  const page = readPage(query.get("page"));

  const withStatus = (value: string, rest: URLSearchParams) => new URLSearchParams([...(value ? [["status", value]] : []), ...rest]);
  const active = withStatus(status, filters);
  const { data, problem, reload } = useLoad(`${active}/${page}`, () => listCertificates(active, page));

  const errors = problem?.errors ?? {};
  const optionErrors = optionsProblem && ["The choices could not be loaded."];

  return (
    <>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold">Certificates</h1>
        {hasRole(staff, "Issuer") && <Link href="/staff/certificates/new/" className="button">+ New certificate draft</Link>}
      </div>

      <form
        ref={form} onSubmit={submit((next) => withQuery(LIST, withStatus(status, next)), reload)} noValidate role="search" aria-label="Certificates"
        className="mb-4 rounded-xl border border-slate-300 bg-slate-50 p-4"
      >
        <div className="grid gap-x-4 gap-y-3 md:grid-cols-[2fr_1fr_2fr]">
          <Field id="search" label="Number, name, roll or registration" errors={errors.search}>
            <input id="search" name="search" type="search" maxLength={150} autoComplete="off" className="field" {...invalid("search", errors.search)} />
          </Field>
          <Field id="examId" label="Exam" errors={optionErrors}>
            <select id="examId" name="examId" className="field" {...invalid("examId", optionErrors)}>
              <option value="">All exams</option>
              {options?.exams.map(({ id, displayName }) => <option key={id} value={id}>{displayName}</option>)}
            </select>
          </Field>
          <Field id="institutionId" label="Institute" errors={optionErrors}>
            <select id="institutionId" name="institutionId" className="field" {...invalid("institutionId", optionErrors)}>
              <option value="">All institutes</option>
              {options?.institutions.map(({ id, eiin, name }) => <option key={id} value={id}>{name} ({eiin})</option>)}
            </select>
          </Field>
        </div>
        <div className="mt-4 flex gap-2">
          <button type="submit" className="button">Search</button>
          {filters.size > 0 && <Link href={withQuery(LIST, withStatus(status, new URLSearchParams()))} className="button-outline">Clear</Link>}
        </div>
      </form>

      <nav aria-label="Status" className="mb-4 flex flex-wrap gap-1">
        {TABS.map(({ value, label }) => (
          <Link
            key={value}
            href={withQuery(LIST, withStatus(value, filters))}
            aria-current={value === status ? "page" : undefined}
            className="rounded-md px-3 py-1.5 text-action hover:bg-slate-100 aria-[current=page]:bg-action aria-[current=page]:text-white"
          >
            {label}
          </Link>
        ))}
      </nav>
      {problem && !errors.search && <LoadProblem problem={problem} onRetry={reload} />}
      {!data && !problem && <Loading />}
      {data && (
        <CertificateTable
          rows={data}
          pageLink={(target) => `${LIST}?${new URLSearchParams([...active, ["page", String(target)]])}`}
          emptyText={filters.size > 0 ? "No certificates match." : "No certificates with this status."}
        />
      )}
    </>
  );
}
