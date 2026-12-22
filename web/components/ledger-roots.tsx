"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useEffect, useState } from "react";
import { listLedgerRoots, MAX_ROOTS_PAGE, type DailyRoot, type RootsPage } from "@/lib/api";
import { formatDate, formatNumber } from "@/lib/format";
import { saveFile } from "@/lib/save-file";
import { readPage } from "./staff/pager";

const PAGE_SIZE = 20;

/** "size" in the address is for tests and for people who want more days at once; anything odd is the default. */
function readSize(value: string | null) {
  const size = /^\d{1,3}$/.test(value ?? "") ? Number(value) : 0;
  return size >= 1 && size <= MAX_ROOTS_PAGE ? size : PAGE_SIZE;
}

/** US-26, wireframe P4: each finished day's Merkle root, so anyone can keep a copy and see if history was rewritten. */
export function LedgerRoots() {
  const query = useSearchParams();
  const page = readPage(query.get("page"));
  const size = readSize(query.get("size"));
  const [loaded, setLoaded] = useState<{ key: string; list: RootsPage | null }>();
  const [isSaving, setIsSaving] = useState(false);
  const key = `${page}/${size}`;

  useEffect(() => {
    let isCurrent = true;
    void listLedgerRoots(page, size).then((list) => {
      if (isCurrent) {
        setLoaded({ key, list });
      }
    });
    return () => {
      isCurrent = false;
    };
  }, [key, page, size]);

  const current = loaded?.key === key ? loaded : undefined;
  const list = current?.list;
  const pageCount = list ? Math.max(1, Math.ceil(list.totalCount / list.pageSize)) : 1;
  const link = (to: number) => `/ledger/?page=${to}${size === PAGE_SIZE ? "" : `&size=${size}`}`;

  const downloadAll = async () => {
    setIsSaving(true);
    try {
      const days: DailyRoot[] = [];
      for (let n = 1; ; n++) {
        const part = await listLedgerRoots(n, MAX_ROOTS_PAGE);
        if (!part) {
          return;
        }
        days.push(...part.items);
        if (part.items.length === 0 || days.length >= part.totalCount) {
          break;
        }
      }
      const lines = [
        "date,events,merkle_root,first_sequence,last_sequence",
        ...days.map((d) => [d.day, d.entryCount, d.rootHash, d.firstSequence, d.lastSequence].join(",")),
      ];
      saveFile(new Blob([lines.join("\n") + "\n"], { type: "text/csv" }), "ledger-roots.csv");
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <div className="wrap max-w-[64rem] py-10 md:py-16">
      <h1 className="text-4xl md:text-5xl">Daily ledger roots</h1>
      <p className="mt-4 max-w-2xl text-lg text-muted">
        Each day&apos;s issue and revoke events are summarised in one hash, its Merkle root. If the Board ever changed an old
        record, that day&apos;s hash would no longer match. Keep a copy, and compare it later. Days are in Bangladesh time.
      </p>

      <div className="mt-6 flex flex-wrap gap-3">
        {list && list.totalCount > 0 && (
          <button type="button" onClick={downloadAll} disabled={isSaving} className="button">
            {isSaving ? "Preparing…" : "Download all (CSV)"}
          </button>
        )}
        {/* A plain link: the list is served by the API, not by these pages. */}
        <a href="/.well-known/certificate-keys" className="button-outline">Public keys (JSON)</a>
      </div>

      <div aria-live="polite" className="mt-8">
        {!current && <p className="text-muted">Loading the ledger roots…</p>}
        {current && !list && (
          <p role="alert" className="rounded-xl border border-amber-400 bg-amber-50 p-5 text-amber-950">
            The list could not be loaded. Please try again in a minute.
          </p>
        )}
        {list && list.items.length === 0 && (
          <p className="card p-6 text-muted">No day has been finished yet. A day&apos;s root is published after the day ends.</p>
        )}
        {list && list.items.length > 0 && (
          <>
            <div className="overflow-x-auto rounded-xl border border-line bg-white">
              <table className="w-full text-left">
                <caption className="sr-only">Merkle root of each finished day, newest first</caption>
                <thead className="border-b border-line text-sm text-muted">
                  <tr>
                    <th scope="col" className="px-4 py-3 font-medium">Date</th>
                    <th scope="col" className="px-4 py-3 text-right font-medium">Events</th>
                    <th scope="col" className="px-4 py-3 font-medium">Merkle root (SHA-256)</th>
                  </tr>
                </thead>
                <tbody>
                  {list.items.map((d) => (
                    <tr key={d.day} className="border-t border-line first:border-t-0">
                      <td className="px-4 py-3 whitespace-nowrap">{formatDate(d.day)}</td>
                      <td className="px-4 py-3 text-right tabular-nums">{formatNumber(d.entryCount)}</td>
                      <td className="px-4 py-3"><code className="font-mono text-sm break-all">{d.rootHash}</code></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            {pageCount > 1 && (
              <nav aria-label="Pages of days" className="mt-4 flex flex-wrap items-center gap-3">
                {page > 1 && <Link href={link(page - 1)} className="button-outline px-3 py-1">Newer days</Link>}
                <span className="text-muted">Page {page} of {pageCount} · {formatNumber(list.totalCount)} {list.totalCount === 1 ? "day" : "days"}</span>
                {page < pageCount && <Link href={link(page + 1)} className="button-outline px-3 py-1">Older days</Link>}
              </nav>
            )}
          </>
        )}
      </div>
    </div>
  );
}
