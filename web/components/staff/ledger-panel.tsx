"use client";

import { useState } from "react";
import { dhakaTime, formatNumber } from "@/lib/format";
import { checkLedger, getLedgerHealth, type LedgerHealth } from "@/lib/staff-api";
import { useLoad } from "@/lib/use-load";
import { LoadProblem, Loading } from "./load-state";
import { Message, type MessageKind } from "./message";
import { LedgerSkeleton } from "./skeletons";

// The job runs every 24 hours; two more hours allow for a slow check or a server that was asleep.
const LATE_AFTER_MS = 26 * 60 * 60 * 1000;

const PROBLEMS: Record<string, string> = {
  MissingEntry: "An entry is missing.",
  BrokenLink: "The entry does not link to the one before it.",
  ChangedEntry: "The entry was changed.",
  CertificateMismatch: "The entry does not agree with its certificate.",
  HistoryRewritten: "The ledger is not the one seen by an earlier check.",
};

/** Ledger health on the dashboard (US-23): green, or red with the first broken entry. */
export function LedgerPanel({ canCheck }: { canCheck: boolean }) {
  const { data: health, problem, reload } = useLoad("ledger", getLedgerHealth);
  const [checkError, setCheckError] = useState("");
  const [isBusy, setIsBusy] = useState(false);

  const checkNow = async () => {
    setIsBusy(true);
    setCheckError("");
    const result = await checkLedger();
    setIsBusy(false);
    if (result.ok) {
      reload();
    } else {
      setCheckError(`The check could not be run. ${result.problem.message}`);
    }
  };

  return (
    <section aria-label="Ledger health" className="max-w-3xl">
      {problem && <LoadProblem problem={problem} onRetry={reload} />}
      {!health && !problem && <Loading><LedgerSkeleton hasDetails hasButton={canCheck} /></Loading>}
      {checkError && <Message kind="error">{checkError}</Message>}
      {health && <Health health={health} />}
      {health && canCheck && (
        <button type="button" onClick={checkNow} disabled={isBusy} className="button-outline">{isBusy ? "Checking…" : "Check now"}</button>
      )}
    </section>
  );
}

function Health({ health }: { health: LedgerHealth }) {
  const { kind, icon, heading, advice } = describe(health);
  const { checkedAt, entriesChecked } = health;
  return (
    <Message kind={kind}>
      <strong><span aria-hidden="true">{icon}</span> {heading}</strong>
      {checkedAt && (
        <p>{entriesChecked === 1 ? "1 entry" : `${formatNumber(entriesChecked)} entries`} good · last checked {dhakaTime(checkedAt)} (Dhaka time)</p>
      )}
      {advice && <p>{advice}</p>}
    </Message>
  );
}

interface Look {
  kind: MessageKind;
  icon: string;
  heading: string;
  advice?: string;
}

function describe({ status, checkedAt, brokenSequence, problem }: LedgerHealth): Look {
  if (status === "Broken") {
    return {
      kind: "error",
      icon: "✕",
      heading: `Ledger broken at entry #${formatNumber(brokenSequence ?? 0)}`,
      advice: `${PROBLEMS[problem ?? ""] ?? ""} Do not change the database; find out who had access.`.trim(),
    };
  }
  if (status === "NotChecked") {
    return { kind: "warning", icon: "!", heading: "The ledger has not been checked yet" };
  }
  const isLate = !!checkedAt && Date.now() - Date.parse(checkedAt) > LATE_AFTER_MS;
  return isLate
    ? { kind: "warning", icon: "!", heading: "Ledger healthy", advice: "The nightly check is late. Make sure the server runs at night." }
    : { kind: "success", icon: "✓", heading: "Ledger healthy" };
}
