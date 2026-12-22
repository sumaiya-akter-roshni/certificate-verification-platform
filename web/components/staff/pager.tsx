import Link from "next/link";
import { formatNumber } from "@/lib/format";
import type { PagedList } from "@/lib/staff-api";

/**
 * Links to the page before and after this one. `pageLink` builds the address of another page of the same list.
 * `label` names the links when a page has more than one list.
 */
export function Pager({ list: { page, pageSize, totalCount }, pageLink, label = "Pages" }: { list: PagedList<unknown>; pageLink: (page: number) => string; label?: string }) {
  const pageCount = Math.max(1, Math.ceil(totalCount / pageSize));
  if (pageCount === 1 && page === 1) {
    return null;
  }
  return (
    <nav aria-label={label} className="mt-4 flex items-center gap-3">
      {page > 1 && <Link href={pageLink(Math.min(page - 1, pageCount))} className="button-outline px-3 py-1">Previous</Link>}
      <span className="text-muted">Page {page} of {pageCount} · {formatNumber(totalCount)} {totalCount === 1 ? "record" : "records"}</span>
      {page < pageCount && <Link href={pageLink(page + 1)} className="button-outline px-3 py-1">Next</Link>}
    </nav>
  );
}

/** The page number in the address; anything else than 1, 2, 3… (not 1e2 or 0x10) is page 1. */
export function readPage(value: string | null) {
  const page = /^\d{1,6}$/.test(value ?? "") ? Number(value) : 0;
  return page > 0 ? page : 1;
}
