"use client";

import { useState } from "react";
import type { Result } from "@/lib/staff-api";
import { Message } from "./message";

/** Two clicks, because a deleted draft cannot come back. */
export function DeleteDraft({ onDelete }: { onDelete: () => Promise<Result<null>> }) {
  const [isAsking, setIsAsking] = useState(false);
  const [isBusy, setIsBusy] = useState(false);
  const [error, setError] = useState("");

  const remove = async () => {
    setIsBusy(true);
    const result = await onDelete();
    if (!result.ok) {
      setError(result.problem.message);
      setIsBusy(false);
      setIsAsking(false);
    }
  };

  return (
    <section aria-labelledby="delete-heading" className="mt-10 max-w-4xl border-t border-slate-300 pt-4">
      <h2 id="delete-heading" className="mb-2 font-semibold text-[#b42318]">Delete this draft</h2>
      {error && <Message kind="error">{error}</Message>}
      {isAsking ? (
        <>
          <p className="mb-3">The draft is removed for good. The audit log keeps a record that it was deleted.</p>
          <div className="flex flex-wrap gap-2">
            <button type="button" onClick={remove} disabled={isBusy} className="button-danger">Yes, delete this draft</button>
            <button type="button" onClick={() => setIsAsking(false)} disabled={isBusy} className="button-outline">Cancel</button>
          </div>
        </>
      ) : (
        <button type="button" onClick={() => setIsAsking(true)} className="button-danger">Delete draft</button>
      )}
    </section>
  );
}
