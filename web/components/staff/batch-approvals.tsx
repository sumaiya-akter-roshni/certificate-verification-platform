"use client";

import Link from "next/link";
import { useEffect, useEffectEvent, useId, useRef, useState } from "react";
import { dhakaTime, formatNumber } from "@/lib/format";
import type { Problem } from "@/lib/problem";
import { approveBatch, getBatchApproval, listBatches, type Batch, type BatchApproval } from "@/lib/staff-api";
import { useLoad } from "@/lib/use-load";
import { LoadProblem, Loading } from "./load-state";
import { Message } from "./message";
import { Pager } from "./pager";
import { BatchesSkeleton } from "./skeletons";
import { useStaff } from "./staff-frame";

/** How often a card asks how far its approval is. */
const PROGRESS_EVERY_MS = 1500;
/** Failed looks in a row before the card stops asking and says so. */
const LOOKS_BEFORE_STOPPING = 3;

const count = (n: number, one: string, many: string) => `${formatNumber(n)} ${n === 1 ? one : many}`;
const certificates = (n: number) => count(n, "certificate", "certificates");

interface Props {
  page: number;
  pageLink: (page: number) => string;
  /** An approval ended on this page: the certificates it approved are no longer waiting. */
  onEnded: () => void;
}

/**
 * US-14: the uploaded files with certificates waiting for approval. "Approve all" approves each waiting certificate of
 * a file that the Approver did not create, one at a time in the API, each numbered and signed on its own.
 */
export function Batches({ page, pageLink, onEnded }: Props) {
  const { data, problem, reload } = useLoad(`batches/${page}`, () => listBatches(page));
  const section = useRef<HTMLElement>(null);
  // Said once when an approval starts or ends, never at every look; the result also stays on the page.
  const [news, setNews] = useState("");
  const [result, setResult] = useState("");
  // A refused start is said here, not on its card: the card may be gone once the list is loaded again.
  const [error, setError] = useState("");

  const started = (batch: Batch, approval: BatchApproval) => {
    setResult("");
    setError("");
    setNews(`Approving the ${certificates(approval.totalRows)} of ${batch.fileName}.`);
  };
  /** `hasFocus`: the person was on that card, which may now be gone; elsewhere their focus stays where it is. */
  const ended = (batch: Batch, approval: BatchApproval, isMine: boolean, hasFocus: boolean) => {
    const text = endText(batch.fileName, approval, isMine);
    setNews(text);
    setResult(approval.status === "Completed" ? text : "");
    reload();
    onEnded();
    if (hasFocus) {
      section.current?.focus();
    }
  };
  const refused = (batch: Batch, message: string) => {
    setResult("");
    setError(`${batch.fileName}: ${message}`);
    reload();
    section.current?.focus();
  };

  return (
    <section ref={section} tabIndex={-1} aria-labelledby="batches" className="mb-10 outline-none">
      <h2 id="batches" className="text-2xl">Batches</h2>
      <p className="mt-1 mb-4 max-w-3xl text-muted">
        Files that an Issuer uploaded and sent for approval. Approve all the waiting certificates of a file at once: each one is still approved,
        numbered and signed on its own. You cannot approve certificates you created.
      </p>
      <p role="status" className="sr-only">{news}</p>
      {result && <Message kind="success" isLive={false}>{result}</Message>}
      {error && <Message kind="error">{error}</Message>}
      {problem && <LoadProblem problem={problem} onRetry={reload} />}
      {!data && !problem && <Loading><BatchesSkeleton /></Loading>}
      {data && (data.items.length === 0 ? (
        <p className="text-muted">{page > 1 ? "There is nothing on this page." : "No uploaded file is waiting for approval."}</p>
      ) : (
        <ul className="grid gap-4 lg:grid-cols-2">
          {data.items.map((batch) => (
            <li key={batch.id}>
              <BatchCard batch={batch} onStarted={started} onEnded={ended} onRefused={refused} />
            </li>
          ))}
        </ul>
      ))}
      {data && <Pager list={data} pageLink={pageLink} label="Pages of files" />}
    </section>
  );
}

function endText(fileName: string, approval: BatchApproval, isMine: boolean) {
  const { approvedRows: approved, totalRows: total, skippedRows: skipped } = approval;
  if (approval.status === "Failed") {
    return `${fileName}: the approval stopped after ${formatNumber(approved)} of ${certificates(total)}.`;
  }
  const changed = total - approved;
  const creator = isMine ? "that you created" : `created by ${approval.approver ?? "the Approver"}`;
  return [
    `${fileName}: ${certificates(approved)} approved and signed.`,
    changed > 0 && `${count(changed, "was changed meanwhile and is left as it is.", "were changed meanwhile and are left as they are.")}`,
    skipped > 0 && `${formatNumber(skipped)} ${creator} ${skipped === 1 ? "is" : "are"} left for another Approver.`,
  ].filter(Boolean).join(" ");
}

interface CardProps {
  batch: Batch;
  onStarted: (batch: Batch, approval: BatchApproval) => void;
  onEnded: (batch: Batch, approval: BatchApproval, isMine: boolean, hasFocus: boolean) => void;
  /** The API refused to start, for example because another Approver was quicker: the list is loaded again. */
  onRefused: (batch: Batch, message: string) => void;
}

function BatchCard({ batch, onStarted, onEnded, onRefused }: CardProps) {
  const me = useStaff();
  const id = useId();
  const card = useRef<HTMLElement>(null);
  const approveButton = useRef<HTMLButtonElement>(null);
  const isSending = useRef(false);
  const [isAsking, setIsAsking] = useState(false);
  const [isStarting, setIsStarting] = useState(false);
  // The approval as this card last heard of it: the answer of its button, then the looks while it runs.
  const [latest, setLatest] = useState<BatchApproval>();
  const [failedLooks, setFailedLooks] = useState(0);
  const [lookProblem, setLookProblem] = useState<Problem>();

  // The newer of the two: a run started here is newer than the list until the list is loaded again.
  const fromList = batch.approval;
  const approval = latest && (!fromList || Date.parse(latest.startedAt) >= Date.parse(fromList.startedAt)) ? latest : fromList;
  const isRunning = approval?.status === "Approving";
  const isFollowing = isRunning && !lookProblem;
  const approvable = batch.pendingRows - batch.ownRows;
  const hasFocus = () => document.activeElement === document.body || !!card.current?.contains(document.activeElement);
  const tellEnded = useEffectEvent((ended: BatchApproval) => onEnded(batch, ended, ended.approverId === me.id, hasFocus()));

  useEffect(() => {
    if (!isFollowing || !approval) {
      return;
    }
    let isCurrent = true;
    const timer = window.setTimeout(() => {
      void getBatchApproval(batch.id).then((result) => {
        if (!isCurrent) {
          return;
        }
        if (result.ok) {
          setFailedLooks(0);
          setLatest(result.value);
          if (result.value.status !== "Approving") {
            tellEnded(result.value);
          }
        } else if (failedLooks + 1 >= LOOKS_BEFORE_STOPPING || result.problem.status === 403 || result.problem.status === 404) {
          setLookProblem(result.problem); // the card stops asking until the person asks again
        } else {
          setFailedLooks(failedLooks + 1); // the same wait, then the next look
        }
      });
    }, PROGRESS_EVERY_MS);
    return () => {
      isCurrent = false;
      window.clearTimeout(timer);
    };
  }, [batch.id, approval, isFollowing, failedLooks]);

  const start = async () => {
    if (isSending.current) {
      return;
    }
    isSending.current = true;
    setIsStarting(true);
    try {
      const result = await approveBatch(batch.id);
      setIsAsking(false);
      if (!result.ok) {
        setLatest(undefined);
        onRefused(batch, result.problem.message);
        return;
      }
      card.current?.focus();
      setLatest(result.value);
      setFailedLooks(0);
      setLookProblem(undefined); // a look that failed for an earlier run says nothing about this one
      onStarted(batch, result.value);
      if (result.value.status !== "Approving") {
        onEnded(batch, result.value, result.value.approverId === me.id, true); // a small batch can end before the answer
      }
    } finally {
      isSending.current = false;
      setIsStarting(false);
    }
  };

  const cancel = () => {
    setIsAsking(false);
    approveButton.current?.focus();
  };

  return (
    <article
      ref={card} tabIndex={-1} aria-labelledby={`${id}-name`}
      onKeyDown={(event) => {
        if (event.key === "Escape" && isAsking && !isStarting) {
          cancel();
        }
      }}
      className="h-full rounded-xl border border-line bg-paper p-4 outline-none focus-visible:ring-2 focus-visible:ring-action"
    >
      <h3 id={`${id}-name`} className="text-lg font-medium break-all"><bdi>{batch.fileName}</bdi></h3>
      <p className="mt-1 text-sm text-muted">
        Uploaded by {batch.uploadedBy ?? "an account that was removed"} on {dhakaTime(batch.uploadedAt)}
      </p>
      <p className="mt-3 text-xl">{certificates(batch.pendingRows)} waiting</p>
      {batch.ownRows > 0 && (
        <p className="mt-1 text-muted">
          {batch.ownRows === batch.pendingRows
            ? "You created every waiting certificate of this file, so another Approver must approve them."
            : `You created ${formatNumber(batch.ownRows)} of them: another Approver must approve ${batch.ownRows === 1 ? "it" : "them"}.`}
        </p>
      )}

      <div className="mt-3">
        {approval?.status === "Failed" && !isRunning && approvable > 0 && (
          <Message kind="warning" isLive={false}>
            The last approval stopped after {formatNumber(approval.approvedRows)} of {certificates(approval.totalRows)}.{" "}
            {approvable === 1 ? "The other one still waits" : `The other ${formatNumber(approvable)} still wait`}: try again.
          </Message>
        )}
        {isRunning && approval && (
          <div className="mb-3">
            <progress
              aria-label="Approval progress" aria-valuetext={`${formatNumber(approval.approvedRows)} of ${certificates(approval.totalRows)}`}
              max={Math.max(approval.totalRows, 1)} value={approval.approvedRows} className="h-3 w-full accent-[var(--color-action)]"
            />
            <p className="mt-1 text-muted">Approving: {formatNumber(approval.approvedRows)} of {certificates(approval.totalRows)}…</p>
          </div>
        )}
        {lookProblem && isRunning && (
          <div className="mb-3">
            <Message kind="error">{`The progress could not be loaded: ${lookProblem.message}`}</Message>
            <button
              type="button" className="button-outline"
              onClick={() => {
                setFailedLooks(0);
                setLookProblem(undefined);
              }}
            >
              Check again
            </button>
          </div>
        )}
      </div>

      <div className="mt-2 flex flex-wrap gap-2">
        {!isRunning && approvable > 0 && (
          <button
            ref={approveButton} type="button" aria-expanded={isAsking} aria-controls={isAsking ? `${id}-confirm` : undefined}
            onClick={() => setIsAsking(!isAsking)} className="button"
          >
            {approvable === 1 ? "Approve 1 certificate" : `Approve all ${formatNumber(approvable)}`}
          </button>
        )}
        <Link href={`/staff/certificates/?status=PendingApproval&bulkUploadId=${encodeURIComponent(batch.id)}`} className="button-outline">View rows</Link>
      </div>
      {isAsking && !isRunning && (
        <div id={`${id}-confirm`} className="mt-3 rounded-lg border border-line-strong p-3">
          <p className="mb-3">Each certificate is approved, numbered and signed on its own. An issued certificate can only be revoked.</p>
          <div className="flex flex-wrap gap-2">
            <button type="button" onClick={() => void start()} disabled={isStarting} className="button">
              {isStarting ? "Starting…" : `Approve and sign ${certificates(approvable)}`}
            </button>
            <button type="button" onClick={cancel} disabled={isStarting} className="button-outline">Cancel</button>
          </div>
        </div>
      )}
    </article>
  );
}
