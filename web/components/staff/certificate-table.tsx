import Link from "next/link";
import { dhakaTime } from "@/lib/format";
import type { CertificateRow, PagedList } from "@/lib/staff-api";
import { StatusBadge } from "./status-badge";

interface Props {
  rows: PagedList<CertificateRow>;
  /** Builds the link to another page of the same list. */
  pageLink: (page: number) => string;
  emptyText: string;
  showSubmitted?: boolean;
}

export function CertificateTable({ rows, pageLink, emptyText, showSubmitted = false }: Props) {
  const { items, page, pageSize, totalCount } = rows;
  const pageCount = Math.max(1, Math.ceil(totalCount / pageSize));
  const headings = ["Exam", "Roll", "Student", "Institute", "GPA", "Status", "Created by", showSubmitted ? "Submitted" : "Created"];

  return (
    <>
      {items.length === 0 ? (
        <p className="text-muted">{emptyText}</p>
      ) : (
        <div role="region" aria-label="Certificates" tabIndex={0} className="overflow-x-auto">
          <table className="w-full border-collapse text-left">
            <thead>
              <tr className="border-b-2 border-slate-300">
                {headings.map((heading) => (
                  <th key={heading} scope="col" className="px-3 py-2 font-semibold whitespace-nowrap">{heading}</th>
                ))}
              </tr>
            </thead>
            <tbody>
              {items.map((row) => (
                <tr key={row.id} className="border-b border-slate-200 hover:bg-slate-50">
                  <td className="px-3 py-2 whitespace-nowrap">{row.examName}</td>
                  <td className="px-3 py-2"><Link href={`/staff/certificate/?id=${row.id}`} className="text-action underline">{row.rollNo}</Link></td>
                  <td className="px-3 py-2">{row.studentName}</td>
                  <td className="px-3 py-2">{row.institutionName}</td>
                  <td className="px-3 py-2">{row.gpa.toFixed(2)}</td>
                  <td className="px-3 py-2"><StatusBadge status={row.status} /></td>
                  <td className="px-3 py-2">{row.createdByName}</td>
                  <td className="px-3 py-2 whitespace-nowrap">{dhakaTime(showSubmitted ? row.submittedAt : row.createdAt)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {(pageCount > 1 || page > 1) && (
        <nav aria-label="Pages" className="mt-4 flex items-center gap-3">
          {page > 1 && <Link href={pageLink(Math.min(page - 1, pageCount))} className="button-outline px-3 py-1">Previous</Link>}
          <span className="text-muted">Page {page} of {pageCount} · {totalCount} records</span>
          {page < pageCount && <Link href={pageLink(page + 1)} className="button-outline px-3 py-1">Next</Link>}
        </nav>
      )}
    </>
  );
}

/** The page number in the address; anything else than 1, 2, 3… is page 1. */
export function readPage(value: string | null) {
  const page = Number(value);
  return Number.isInteger(page) && page > 0 ? page : 1;
}
