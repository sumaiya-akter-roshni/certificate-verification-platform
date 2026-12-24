"use client";

import { actionName, describeDetails } from "@/lib/audit";
import { dhakaTime } from "@/lib/format";
import { getHistory } from "@/lib/staff-api";
import { useLoad } from "@/lib/use-load";
import { LoadProblem, Loading } from "./load-state";
import { HistorySkeleton } from "./skeletons";

/** US-09: who did what to this certificate, oldest first. `version` changes when something was done to it. */
export function CertificateHistory({ id, version }: { id: string; version: string }) {
  const { data, problem, reload } = useLoad(`${id}/${version}`, () => getHistory(id));
  return (
    <section aria-labelledby="history-heading" className="mt-8 max-w-3xl">
      <h2 id="history-heading" className="mb-3 text-2xl">History</h2>
      {problem && <LoadProblem problem={problem} onRetry={reload} />}
      {!data && !problem && <Loading><HistorySkeleton /></Loading>}
      {data?.length === 0 && <p className="text-muted">Nothing is recorded yet.</p>}
      <ol className="ml-1.5 border-l-2 border-line">
        {data?.map(({ occurredAt, userName, action, details }, index) => (
          <li key={index} className="relative pb-5 pl-5 last:pb-0">
            <span aria-hidden="true" className="absolute top-1.5 -left-[7px] size-3 rounded-full border-2 border-white bg-action" />
            <p>
              <span className="font-semibold">{actionName(action)}</span>
              {userName && ` by ${userName}`} <time dateTime={occurredAt} className="text-sm text-muted">· {dhakaTime(occurredAt)}</time>
            </p>
            {describeDetails(details).map((line, index) => (
              <p key={index} className="text-sm break-words text-muted">{line}</p>
            ))}
          </li>
        ))}
      </ol>
    </section>
  );
}
