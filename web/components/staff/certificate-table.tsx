import Link from "next/link";
import { dhakaTime } from "@/lib/format";
import type { CertificateRow, PagedList } from "@/lib/staff-api";
import { Pager } from "./pager";
import { StatusBadge } from "./status-badge";

interface Props {
  rows: PagedList<CertificateRow>;
  /** Builds the link to another page of the same list. Without it only these rows are shown. */
  pageLink?: (page: number) => string;
  emptyText: string;
  showSubmitted?: boolean;
  /** The name of the page links, when the page has another list. */
  pagerLabel?: string;
}

export function CertificateTable({ rows, pageLink, emptyText, showSubmitted = false, pagerLabel }: Props) {
  const headings = ["Exam", "Roll", "Student", "Institute", "GPA", "Status", "Created by", showSubmitted ? "Submitted" : "Created"];

  return (
    <>
      {rows.items.length === 0 ? (
        <p className="text-muted">{emptyText}</p>
      ) : (
        <div role="region" aria-label="Certificates" tabIndex={0} className="overflow-x-auto">
          <table className="w-full border-collapse text-left">
            <thead>
              <tr className="border-b border-line-strong">
                {headings.map((heading) => (
                  <th key={heading} scope="col" className="px-3 py-2.5 text-sm font-medium whitespace-nowrap text-muted">{heading}</th>
                ))}
              </tr>
            </thead>
            <tbody>
              {rows.items.map((row) => (
                <tr key={row.id} className="border-b border-line hover:bg-paper">
                  <td className="px-3 py-2 whitespace-nowrap">{row.examName}</td>
                  <td className="px-3 py-2"><Link href={`/staff/certificate/?id=${row.id}`} className="link">{row.rollNo}</Link></td>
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
      {pageLink && <Pager list={rows} pageLink={pageLink} label={pagerLabel} />}
    </>
  );
}
