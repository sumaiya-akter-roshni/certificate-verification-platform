"use client";

import { useState, type FormEvent } from "react";
import type { Problem } from "@/lib/problem";
import { approve, reject, type Result } from "@/lib/staff-api";
import { Field, invalid } from "./field";
import { Message } from "./message";

interface Props {
  id: string;
  onApproved: () => void;
  onRejected: () => void;
}

/** The second person's decision. The API refuses a decision on a certificate you created yourself. */
export function ReviewPanel({ id, onApproved, onRejected }: Props) {
  const [problem, setProblem] = useState<Problem>();
  const [isBusy, setIsBusy] = useState(false);

  const decide = async (decision: Promise<Result<null>>, onDone: () => void) => {
    setIsBusy(true);
    setProblem(undefined);
    const result = await decision;
    setIsBusy(false);
    if (result.ok) {
      onDone();
    } else {
      setProblem(result.problem);
    }
  };

  const submitReject = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    void decide(reject(id, String(new FormData(event.currentTarget).get("reason"))), onRejected);
  };

  const reasonErrors = problem?.errors.reason;

  return (
    <section aria-labelledby="review-heading" className="mb-6 max-w-4xl rounded-xl border border-slate-300 p-4">
      <h2 id="review-heading" className="text-lg font-semibold">Check and decide</h2>
      <p className="mt-1 mb-4 text-muted">
        Compare every field with the tabulation sheet. Approving signs the certificate and gives it a number; it cannot be changed after that.
      </p>
      {problem && !reasonErrors && <Message kind="error">{problem.message}</Message>}
      <div className="grid items-start gap-6 md:grid-cols-[auto_1fr]">
        <button type="button" onClick={() => void decide(approve(id), onApproved)} disabled={isBusy} className="button-success">Approve and issue</button>
        <form onSubmit={submitReject} noValidate>
          <Field id="reason" label="Reason for rejecting *" errors={reasonErrors}>
            <textarea id="reason" name="reason" rows={2} maxLength={500} placeholder="For example: GPA does not match the tabulation sheet." className="field" {...invalid("reason", reasonErrors)} />
          </Field>
          <button type="submit" disabled={isBusy} className="button-danger mt-2">Reject and send back</button>
        </form>
      </div>
    </section>
  );
}
