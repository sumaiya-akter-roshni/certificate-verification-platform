"use client";

import { useState, type FormEvent } from "react";
import type { Problem } from "@/lib/problem";
import { revoke } from "@/lib/staff-api";
import { Dialog } from "./dialog";
import { Field, invalid } from "./field";
import { Message } from "./message";

interface Props {
  id: string;
  certificateNo: string;
  onRevoked: () => void;
}

/** US-22: ends the validity of an issued certificate. The API asks for the number again, so the wrong one is not revoked by accident. */
export function RevokePanel(props: Props) {
  const [isAsking, setIsAsking] = useState(false);
  return (
    <section aria-labelledby="revoke-heading" className="mt-10 max-w-4xl border-t border-slate-300 pt-4">
      <h2 id="revoke-heading" className="font-semibold text-[#b42318]">No longer valid?</h2>
      <p className="mt-1 mb-3 text-muted">After revoking, every check of this certificate shows Revoked. It stays in the ledger.</p>
      <button type="button" onClick={() => setIsAsking(true)} className="button-danger">Revoke this certificate</button>
      {isAsking && <RevokeDialog {...props} onClose={() => setIsAsking(false)} />}
    </section>
  );
}

function RevokeDialog({ id, certificateNo, onRevoked, onClose }: Props & { onClose: () => void }) {
  const [problem, setProblem] = useState<Problem>();
  const [isBusy, setIsBusy] = useState(false);

  const submit = (close: () => void) => async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    setIsBusy(true);
    setProblem(undefined);
    const result = await revoke(id, String(form.get("reason")), String(form.get("confirmCertificateNo")));
    setIsBusy(false);
    if (result.ok) {
      close();
      onRevoked();
    } else {
      setProblem(result.problem);
    }
  };

  const errors = problem?.errors ?? {};
  const isAboutFields = !!errors.reason || !!errors.confirmCertificateNo;

  return (
    <Dialog title={`Revoke ${certificateNo}?`} onClose={onClose} isBusy={isBusy}>
      {(close) => (
        <form onSubmit={submit(close)} noValidate className="grid gap-4">
          <p><strong>This cannot be undone.</strong> If it was a mistake, the student needs a new certificate.</p>
          {problem && !isAboutFields && <Message kind="error">{problem.message}</Message>}
          <Field id="revoke-reason" label="Reason (only staff can see it) *" errors={errors.reason}>
            <textarea id="revoke-reason" name="reason" rows={3} maxLength={500} className="field" {...invalid("revoke-reason", errors.reason)} />
          </Field>
          <Field id="revoke-number" label="Type the certificate number to confirm *" errors={errors.confirmCertificateNo}>
            <input
              id="revoke-number" name="confirmCertificateNo" maxLength={30} autoComplete="off" spellCheck={false} placeholder={certificateNo}
              className="field" {...invalid("revoke-number", errors.confirmCertificateNo)}
            />
          </Field>
          <div className="flex flex-wrap justify-end gap-2">
            <button type="button" onClick={close} disabled={isBusy} className="button-outline">Cancel</button>
            <button type="submit" disabled={isBusy} className="button-danger">{isBusy ? "Revoking…" : "Revoke for good"}</button>
          </div>
        </form>
      )}
    </Dialog>
  );
}
