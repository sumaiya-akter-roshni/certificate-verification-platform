"use client";

import { useSearchParams } from "next/navigation";
import { listCertificates } from "@/lib/staff-api";
import { useLoad } from "@/lib/use-load";
import { CertificateTable } from "./certificate-table";
import { LoadProblem, Loading } from "./load-state";
import { readPage } from "./pager";

export function ApprovalQueue() {
  const page = readPage(useSearchParams().get("page"));
  const { data, problem, reload } = useLoad(String(page), () => listCertificates(new URLSearchParams({ status: "PendingApproval" }), page));

  return (
    <>
      <h1 className="text-2xl font-semibold">Approval queue</h1>
      <p className="mt-2 mb-4 text-muted">
        Certificates waiting for a second person to check them, oldest first. Open one to approve or reject it. You cannot decide on certificates you created.
      </p>
      {problem && <LoadProblem problem={problem} onRetry={reload} />}
      {!data && !problem && <Loading />}
      {data && <CertificateTable rows={data} pageLink={(target) => `/staff/approvals/?page=${target}`} emptyText="Nothing is waiting for approval." showSubmitted />}
    </>
  );
}
