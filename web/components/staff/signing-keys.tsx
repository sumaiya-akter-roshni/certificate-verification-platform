"use client";

import { useEffect, useId, useRef, useState, type FormEvent } from "react";
import { formatDate, formatNumber } from "@/lib/format";
import type { Problem } from "@/lib/problem";
import { listSigningKeys, rotateSigningKey, type SigningKeys as KeyList } from "@/lib/staff-api";
import { useLoad } from "@/lib/use-load";
import { Field, invalid } from "./field";
import { LoadProblem, Loading } from "./load-state";
import { Message } from "./message";

const HEADINGS = ["Key ID", "Algorithm", "Status", "Created", "Retired", "Certificates signed", "Trusted here"];

/** US-25: the Board's signing keys, and the rotation to the key this server holds (wireframe A11). */
export function SigningKeys() {
  const { data, problem, reload } = useLoad("signing-keys", listSigningKeys);
  // The answer of a rotation is the whole new list, so it replaces what was loaded.
  const [rotated, setRotated] = useState<KeyList>();
  const [result, setResult] = useState("");
  const page = useRef<HTMLElement>(null);
  const keys = rotated ?? data;

  const onRotated = (list: KeyList, old: string | undefined) => {
    setRotated(list);
    setResult(`${list.serverKey.kid} is now the active key. New certificates are signed with it${old ? `; the certificates of ${old} stay valid` : ""}.`);
    // The form and its button are gone, so focus stays on the page instead of falling to its top.
    page.current?.focus();
  };

  return (
    <section ref={page} tabIndex={-1} aria-labelledby="signing-keys" className="outline-none">
      <h1 id="signing-keys" className="text-4xl">Signing keys</h1>
      <p className="mt-1 mb-4 max-w-3xl text-muted">
        Every new certificate is signed with the active key. A retired key signs nothing new, and its certificates stay valid while
        this server trusts it. The private key is never stored here and cannot be shown or downloaded.
      </p>

      <p role="status" className="sr-only">{result}</p>
      {result && <Message kind="success" isLive={false}>{result}</Message>}
      {problem && !keys && <LoadProblem problem={problem} onRetry={reload} />}
      {!keys && !problem && <Loading />}
      {keys && (
        <>
          <ServerKey list={keys} />
          <div role="region" aria-label="Keys" tabIndex={0} className="relative overflow-x-auto">
            <table className="w-full border-collapse text-left">
              <thead>
                <tr className="border-b border-line-strong">
                  {HEADINGS.map((heading) => (
                    <th key={heading} scope="col" className="px-3 py-2.5 text-sm font-medium whitespace-nowrap text-muted">{heading}</th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {keys.keys.map((key) => (
                  <tr key={key.kid} className="border-b border-line hover:bg-paper">
                    <th scope="row" className="px-3 py-2 font-mono font-normal">{key.kid}</th>
                    <td className="px-3 py-2">{key.algorithm}</td>
                    <td className="px-3 py-2">{key.status}</td>
                    <td className="px-3 py-2 whitespace-nowrap">{formatDate(key.createdAt)}</td>
                    <td className="px-3 py-2 whitespace-nowrap">{key.retiredAt ? formatDate(key.retiredAt) : "—"}</td>
                    <td className="px-3 py-2 tabular-nums">{formatNumber(key.certificatesSigned)}</td>
                    <td className="px-3 py-2">{key.isTrusted ? "Yes" : <strong className="text-[#b42318]">Not trusted here</strong>}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {keys.serverKey.status === null && (
            <Rotate kid={keys.serverKey.kid} old={keys.keys.find((k) => k.status === "Active")?.kid} onRotated={onRotated} />
          )}
        </>
      )}
    </section>
  );
}

function ServerKey({ list: { serverKey } }: { list: KeyList }) {
  const text =
    serverKey.status === null
      ? `This server holds key ${serverKey.kid}, which is not the active key. Approvals fail until you rotate.`
      : serverKey.status === "Active"
        ? `This server holds key ${serverKey.kid}, the active key. To change it, give the server a new key first (runbook, section 6).`
        : `This server holds key ${serverKey.kid}, which is ${serverKey.status}. A key is never made active again: give the server a new key.`;
  return (
    <div className="mb-4 max-w-3xl">
      {serverKey.status === null ? <Message kind="warning" isLive={false}>{text}</Message> : <p>{text}</p>}
      <p className="text-sm text-muted">
        Fingerprint (SHA-256): <code className="break-all">{serverKey.fingerprint}</code>
      </p>
    </div>
  );
}

function Rotate({ kid, old, onRotated }: { kid: string; old: string | undefined; onRotated: (list: KeyList, old: string | undefined) => void }) {
  const id = useId();
  const [isOpen, setIsOpen] = useState(false);
  const [isBusy, setIsBusy] = useState(false);
  const [problem, setProblem] = useState<Problem>();
  const opener = useRef<HTMLButtonElement>(null);
  const field = useRef<HTMLInputElement>(null);
  const isSending = useRef(false);

  useEffect(() => {
    if (isOpen) {
      field.current?.focus();
    }
  }, [isOpen]);

  const close = () => {
    setIsOpen(false);
    setProblem(undefined);
    opener.current?.focus();
  };

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    // A ref, not the state: two quick presses of Enter come before the next render.
    if (isSending.current) {
      return;
    }
    isSending.current = true;
    setIsBusy(true);
    setProblem(undefined);
    const result = await rotateSigningKey(String(new FormData(event.currentTarget).get("kid") ?? ""));
    isSending.current = false;
    setIsBusy(false);
    if (result.ok) {
      setIsOpen(false);
      onRotated(result.value, old);
    } else {
      setProblem(result.problem);
      // The disabled button lost focus; the field is where the next try starts.
      field.current?.focus();
    }
  };

  const errors = problem?.errors?.kid;
  return (
    <div className="mt-6 max-w-3xl">
      <button
        ref={opener} type="button" aria-expanded={isOpen} aria-controls={isOpen ? `${id}-form` : undefined}
        onClick={() => (isOpen ? close() : setIsOpen(true))} className="button"
      >
        Rotate key…
      </button>
      {isOpen && (
        <form id={`${id}-form`} onSubmit={submit} noValidate onKeyDown={(e) => e.key === "Escape" && !isBusy && close()} className="mt-4 grid gap-4 rounded-xl border border-line bg-paper p-4">
          <p>
            {old ? `${old} is retired and signs nothing new; its certificates stay valid. ` : ""}
            New certificates are signed with {kid}. Do this only after the server was given the new key and the old key was named as trusted.
          </p>
          {problem && !errors && <Message kind="error">{problem.message}</Message>}
          <Field id={`${id}-kid`} label="Type the key ID of the new key" errors={errors}>
            <input ref={field} id={`${id}-kid`} name="kid" maxLength={50} autoComplete="off" spellCheck={false} className="field" {...invalid(`${id}-kid`, errors)} />
          </Field>
          <div className="flex flex-wrap justify-end gap-2">
            <button type="button" onClick={close} disabled={isBusy} className="button-outline">Cancel</button>
            <button type="submit" disabled={isBusy} className="button">{isBusy ? "Rotating…" : `Make ${kid} the active key`}</button>
          </div>
        </form>
      )}
    </div>
  );
}
