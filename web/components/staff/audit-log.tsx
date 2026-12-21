"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useEffect, useRef, useState, type FormEvent } from "react";
import { ACTIONS, actionName, describeDetails } from "@/lib/audit";
import { dhakaTime, dhakaToday } from "@/lib/format";
import { saveFile } from "@/lib/save-file";
import { getAuditCsv, listAuditEntries, type AuditEntry, type PagedList } from "@/lib/staff-api";
import { useLoad } from "@/lib/use-load";
import { Field, invalid } from "./field";
import { LoadProblem, Loading } from "./load-state";
import { Message } from "./message";
import { Pager, readPage } from "./pager";

const PAGE = "/staff/audit-log/";
const FILTERS = ["user", "action", "from", "to", "certificateNo"];

/** US-24: everything that was done, newest first. The filters stand in the address, so Back and bookmarks work. */
export function AuditLog() {
  const query = useSearchParams();
  const router = useRouter();
  const form = useRef<HTMLFormElement>(null);
  const [exportError, setExportError] = useState("");
  const [isExporting, setIsExporting] = useState(false);

  const filters = pick((name) => query.get(name));
  const page = readPage(query.get("page"));
  const { data, problem, reload } = useLoad(`${filters}/${page}`, () => listAuditEntries(filters, page));

  // The form shows what the address says, also after Back or Clear.
  const filterText = filters.toString();
  useEffect(() => {
    const active = new URLSearchParams(filterText);
    for (const name of FILTERS) {
      (form.current?.elements.namedItem(name) as HTMLInputElement).value = active.get(name) ?? "";
    }
  }, [filterText]);

  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const values = new FormData(event.currentTarget);
    const next = pick((name) => String(values.get(name) ?? ""));
    if (next.toString() === filterText && page === 1) {
      reload();
    } else {
      router.push(`${PAGE}?${next}`);
    }
  };

  const exportCsv = async () => {
    setIsExporting(true);
    setExportError("");
    const file = await getAuditCsv(filters);
    setIsExporting(false);
    if (file.ok) {
      saveFile(file.value, `audit-log-${dhakaToday()}.csv`);
    } else {
      setExportError(file.problem.message);
    }
  };

  const errors = problem?.errors ?? {};
  const isAboutFields = FILTERS.some((name) => errors[name]);

  return (
    <>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold">Audit log</h1>
        <button type="button" onClick={exportCsv} disabled={isExporting || !data} className="button-outline">
          {isExporting ? "Preparing…" : "Download as CSV"}
        </button>
      </div>
      {exportError && <Message kind="error">{exportError}</Message>}

      <form ref={form} onSubmit={submit} noValidate role="search" aria-label="Audit log" className="mb-5 rounded-xl border border-slate-300 bg-slate-50 p-4">
        <div className="grid gap-x-4 gap-y-3 sm:grid-cols-2 xl:grid-cols-5">
          <Field id="user" label="Name or email" errors={errors.user}>
            <input id="user" name="user" maxLength={256} autoComplete="off" className="field" {...invalid("user", errors.user)} />
          </Field>
          <Field id="action" label="What was done" errors={errors.action}>
            <select id="action" name="action" className="field" {...invalid("action", errors.action)}>
              <option value="">Everything</option>
              {Object.entries(ACTIONS).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
            </select>
          </Field>
          <Field id="from" label="From" errors={errors.from}>
            <input id="from" name="from" type="date" className="field" {...invalid("from", errors.from)} />
          </Field>
          <Field id="to" label="To" errors={errors.to}>
            <input id="to" name="to" type="date" className="field" {...invalid("to", errors.to)} />
          </Field>
          <Field id="certificateNo" label="Certificate number" errors={errors.certificateNo}>
            <input id="certificateNo" name="certificateNo" maxLength={30} autoComplete="off" className="field" {...invalid("certificateNo", errors.certificateNo)} />
          </Field>
        </div>
        <div className="mt-4 flex gap-2">
          <button type="submit" className="button">Show</button>
          {filterText && <Link href={PAGE} className="button-outline">Clear</Link>}
        </div>
      </form>

      {problem && !isAboutFields && <LoadProblem problem={problem} onRetry={reload} />}
      {!data && !problem && <Loading />}
      {data && <Entries list={data} />}
      {data && <Pager list={data} pageLink={(target) => `${PAGE}?${new URLSearchParams([...filters, ["page", String(target)]])}`} />}
    </>
  );
}

/** The filters that have a value. */
function pick(value: (name: string) => string | null) {
  return new URLSearchParams(FILTERS.map((name) => [name, value(name)?.trim() ?? ""]).filter(([, text]) => text));
}

function Entries({ list }: { list: PagedList<AuditEntry> }) {
  if (list.items.length === 0) {
    return <p role="status" className="text-muted">No entries match.</p>;
  }
  return (
    <div role="region" aria-label="Entries" tabIndex={0} className="overflow-x-auto">
      <table className="w-full border-collapse text-left align-top">
        <thead>
          <tr className="border-b-2 border-slate-300">
            {["Time", "Person", "What was done", "About", "Details", "IP address"].map((heading) => (
              <th key={heading} scope="col" className="px-3 py-2 font-semibold whitespace-nowrap">{heading}</th>
            ))}
          </tr>
        </thead>
        <tbody>
          {list.items.map((entry) => (
            <tr key={entry.id} className="border-b border-slate-200 align-top hover:bg-slate-50">
              <td className="px-3 py-2 whitespace-nowrap">{dhakaTime(entry.occurredAt)}</td>
              <td className="px-3 py-2">
                {entry.userName ?? "No account"}
                {entry.userEmail && <span className="block text-sm text-muted">{entry.userEmail}</span>}
              </td>
              <td className="px-3 py-2">{actionName(entry.action)}</td>
              <td className="px-3 py-2 whitespace-nowrap"><Subject entry={entry} /></td>
              <td className="max-w-md px-3 py-2 text-sm break-words">
                {describeDetails(entry.details).map((line) => <span key={line} className="block">{line}</span>)}
              </td>
              <td className="px-3 py-2 text-sm">{entry.ipAddress}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

const Subject = ({ entry: { entityType, entityId, certificateNo } }: { entry: AuditEntry }) =>
  entityType === "Certificate" && entityId ? (
    <Link href={`/staff/certificate/?id=${entityId}`} className="text-action underline">{certificateNo ?? "Certificate"}</Link>
  ) : (
    entityType === "AuditLog" ? "Audit log" : entityType
  );
