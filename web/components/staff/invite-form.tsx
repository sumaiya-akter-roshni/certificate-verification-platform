"use client";

import Link from "next/link";
import { useState, useSyncExternalStore, type FormEvent } from "react";
import type { Problem } from "@/lib/problem";
import { acceptInvite } from "@/lib/session";
import { Bone, FieldSkeleton, Line } from "../skeleton";
import { Field } from "./field";
import { Loading } from "./load-state";
import { Message } from "./message";

const onHashChange = (listener: () => void) => {
  window.addEventListener("hashchange", listener);
  return () => window.removeEventListener("hashchange", listener);
};

/** US-01: an invited person sets the first password. The token is after the # of the link, so it is never sent with the page request. */
export function InviteForm() {
  const token = useSyncExternalStore(onHashChange, () => window.location.hash.slice(1), () => undefined);
  const [problem, setProblem] = useState<Problem>();
  const [isBusy, setIsBusy] = useState(false);
  const [isDone, setIsDone] = useState(false);

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const password = String(new FormData(event.currentTarget).get("password"));
    setIsBusy(true);
    setProblem(undefined);
    const result = await acceptInvite(token ?? "", password);
    setIsBusy(false);
    if (result.ok) {
      setIsDone(true);
      window.history.replaceState(null, "", window.location.pathname); // used up, so it need not stay in the history
    } else {
      setProblem(result.problem);
    }
  };

  const errors = problem?.errors.password;

  return (
    <section aria-labelledby="invite-title" className="w-full max-w-md rounded-xl border border-line bg-white p-6">
      <h1 id="invite-title" className="mb-4 text-3xl">Set your password</h1>
      {isDone && (
        <>
          <Message kind="success">Your password is saved.</Message>
          <p className="mb-4">Sign in now. The first time, you also connect an authenticator app on your phone.</p>
          <Link ref={(link) => link?.focus()} href="/staff/login/" className="button block text-center">Sign in</Link>
        </>
      )}
      {!isDone && token === undefined && (
        <Loading>
          <FieldSkeleton />
          <div className="mt-2"><Line className="h-5 w-full" /><Line className="h-5 w-1/2" /></div>
          <Bone className="mt-4 h-11 w-full rounded-lg" />
        </Loading>
      )}
      {!isDone && token === "" && <Message kind="error">This link is not complete. Open the whole link that you got, or ask a Super Admin for a new one.</Message>}
      {!isDone && token && (
        <form onSubmit={submit} noValidate>
          {problem && !errors && <Message kind="error">{problem.message}</Message>}
          <Field id="password" label="New password" errors={errors}>
            <input id="password" name="password" type="password" autoComplete="new-password" className="field" aria-invalid={!!errors} aria-describedby="password-rules password-error" />
          </Field>
          <p id="password-rules" className="mt-2 text-sm text-muted">At least 10 characters, with a capital letter, a small letter, a digit and a sign.</p>
          <button type="submit" disabled={isBusy} className="button mt-4 w-full">{isBusy ? "Saving…" : "Save the password"}</button>
        </form>
      )}
    </section>
  );
}
