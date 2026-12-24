"use client";

import { useSearchParams } from "next/navigation";
import { listCertificates } from "@/lib/staff-api";
import { useLoad } from "@/lib/use-load";
import { Batches } from "./batch-approvals";
import { CertificateTable } from "./certificate-table";
import { WAITING } from "./columns";
import { LoadProblem, Loading } from "./load-state";
import { readPage } from "./pager";
import { TableSkeleton } from "./skeletons";

const PAGE = "/staff/approvals/";

export function ApprovalQueue() {
  const query = useSearchParams();
  const page = readPage(query.get("page"));
  const filesPage = readPage(query.get("files"));
  const { data, problem, reload } = useLoad(String(page), () => listCertificates(new URLSearchParams({ status: "PendingApproval" }), page));
  // Each list keeps its own page in the address, so moving through one leaves the other where it was.
  const link = (name: "page" | "files", to: number) => {
    const next = new URLSearchParams([...(filesPage > 1 ? [["files", String(filesPage)]] : []), ...(page > 1 ? [["page", String(page)]] : [])]);
    next.set(name, String(to));
    return `${PAGE}?${next}`;
  };

  return (
    <>
      <h1 className="text-4xl">Approval queue</h1>
      <p className="mt-2 mb-6 text-muted">
        Certificates waiting for a second person to check them. Approve the certificates of an uploaded file all at once, or open one to approve or
        reject it. You cannot decide on certificates you created.
      </p>
      <Batches page={filesPage} pageLink={(to) => link("files", to)} onEnded={reload} />

      <section aria-labelledby="singles">
        <h2 id="singles" className="mb-1 text-2xl">One at a time</h2>
        <p className="mb-4 text-muted">Every waiting certificate, oldest first, also those of uploaded files.</p>
        {problem && <LoadProblem problem={problem} onRetry={reload} />}
        {!data && !problem && <Loading><TableSkeleton columns={WAITING} /></Loading>}
        {data && <CertificateTable rows={data} pageLink={(to) => link("page", to)} emptyText="Nothing is waiting for approval." showSubmitted pagerLabel="Pages of certificates" />}
      </section>
    </>
  );
}
