"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { getDraftOptions, getUploadTemplate, listCertificates, type CertificateStatus } from "@/lib/staff-api";
import { hasRole } from "@/lib/staff-roles";
import { useDownload } from "@/lib/use-download";
import { useFilters, withQuery } from "@/lib/use-filters";
import { useLoad } from "@/lib/use-load";
import { CertificateTable } from "./certificate-table";
import { CERTIFICATES } from "./columns";
import { Field, invalid } from "./field";
import { LoadProblem, Loading } from "./load-state";
import { Message } from "./message";
import { readPage } from "./pager";
import { TableSkeleton } from "./skeletons";
import { useStaff } from "./staff-frame";

const LIST = "/staff/certificates/";
const FILTERS = ["search", "examId", "year", "institutionId"];
/** The id of an upload, as the approval queue links to its rows (US-14). Anything else is ignored. */
const UPLOAD_ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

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
  const { data: options, problem: optionsProblem, reload: reloadOptions } = useLoad("options", getDraftOptions);
  const { form, filters, submit } = useFilters(FILTERS, !!options);
  const status = TABS.find(({ value }) => value === query.get("status"))?.value ?? "";
  const page = readPage(query.get("page"));
  const template = useDownload();

  // The status and the file stay outside the form: the tabs and the approval queue set them, and a search keeps them.
  const upload = UPLOAD_ID.test(query.get("bulkUploadId") ?? "") ? query.get("bulkUploadId") : null;
  const withStatus = (value: string, rest: URLSearchParams, file = upload) =>
    new URLSearchParams([...(value ? [["status", value]] : []), ...(file ? [["bulkUploadId", file]] : []), ...rest]);
  const active = withStatus(status, filters);
  const { data, problem, reload } = useLoad(`${active}/${page}`, () => listCertificates(active, page));

  const errors = problem?.errors ?? {};
  const years = [...new Set(options?.exams.map((exam) => exam.year))].map((year) => ({ id: String(year) }));

  return (
    <>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-4xl">Certificates</h1>
        {hasRole(staff, "Issuer") && (
          <div className="flex flex-wrap gap-2">
            {/* US-11 and US-12: the columns of a bulk upload, and where the filled-in file goes. */}
            <button type="button" disabled={template.isBusy} onClick={() => void template.download(getUploadTemplate, "certificate-upload-template.xlsx")} className="button-outline">
              {template.isBusy ? "Preparing…" : "Download the upload template"}
            </button>
            <Link href="/staff/bulk-uploads/" className="button-outline">Upload a file</Link>
            <Link href="/staff/certificates/new/" className="button">+ New certificate draft</Link>
          </div>
        )}
      </div>
      {template.error && <Message kind="error">{template.error}</Message>}

      <form
        ref={form} onSubmit={submit((next) => withQuery(LIST, withStatus(status, next)), reload)} noValidate role="search" aria-label="Find certificates"
        className="mb-4 rounded-xl border border-line bg-paper p-4"
      >
        <div className="grid gap-x-4 gap-y-3 md:grid-cols-[2fr_1fr_1fr_2fr]">
          <Field id="search" label="Number, name, roll or registration" errors={errors.search}>
            <input id="search" name="search" type="search" maxLength={150} autoComplete="off" className="field" {...invalid("search", errors.search)} />
          </Field>
          <Field id="examId" label="Exam">
            <select id="examId" name="examId" className="field">
              <option value="">All exams</option>
              {options?.exams.map(({ id, displayName }) => <option key={id} value={id}>{displayName}</option>)}
              <Unlisted id={filters.get("examId")} listed={options?.exams} />
            </select>
          </Field>
          <Field id="year" label="Year">
            <select id="year" name="year" className="field">
              <option value="">All years</option>
              {years.map(({ id }) => <option key={id}>{id}</option>)}
              <Unlisted id={filters.get("year")} listed={years} />
            </select>
          </Field>
          <Field id="institutionId" label="Institute">
            <select id="institutionId" name="institutionId" className="field">
              <option value="">All institutes</option>
              {options?.institutions.map(({ id, eiin, name }) => <option key={id} value={id}>{name} ({eiin})</option>)}
              <Unlisted id={filters.get("institutionId")} listed={options?.institutions} />
            </select>
          </Field>
        </div>
        <div className="mt-4 flex gap-2">
          <button type="submit" className="button">Search</button>
          {filters.size > 0 && <Link href={withQuery(LIST, withStatus(status, new URLSearchParams()))} className="button-outline">Clear</Link>}
        </div>
      </form>

      {optionsProblem && <LoadProblem problem={optionsProblem} onRetry={reloadOptions} />}
      {upload && (
        <p className="mb-4 flex flex-wrap items-center gap-x-3 gap-y-1 rounded-lg border border-line bg-paper px-4 py-3">
          <span>Only the certificates of one uploaded file.</span>
          <Link href={withQuery(LIST, withStatus(status, filters, null))} className="link">Show all certificates</Link>
        </p>
      )}
      <nav aria-label="Status" className="mb-4 flex flex-wrap gap-1">
        {TABS.map(({ value, label }) => (
          <Link
            key={value}
            href={withQuery(LIST, withStatus(value, filters))}
            aria-current={value === status ? "page" : undefined}
            className="rounded-md px-3 py-1.5 text-action hover:bg-surface aria-[current=page]:bg-action aria-[current=page]:text-white"
          >
            {label}
          </Link>
        ))}
      </nav>
      {problem && !errors.search && <LoadProblem problem={problem} onRetry={reload} />}
      {!data && !problem && <Loading><TableSkeleton columns={CERTIFICATES} /></Loading>}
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

/** The address can ask for something that is not among the choices, for example a closed institute. A search must keep it. */
const Unlisted = ({ id, listed = [] }: { id: string | null; listed?: { id: string }[] }) =>
  id && !listed.some((item) => item.id === id) ? <option value={id}>The chosen one</option> : null;
