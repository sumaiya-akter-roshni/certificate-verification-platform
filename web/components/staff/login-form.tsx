"use client";

import { QRCodeSVG } from "qrcode.react";
import { useState, type FormEvent } from "react";
import type { Problem } from "@/lib/problem";
import { confirmCode, getAuthenticatorSetup, login, safeReturnUrl, signOut, type LoginStep } from "@/lib/session";
import { getProfile } from "@/lib/staff-api";
import { useIsReady } from "@/lib/use-is-ready";
import { useIsSlow, WAKING_UP } from "@/lib/use-is-slow";
import { Field, invalid } from "./field";
import { Message } from "./message";

const CODE_FORMAT = /^\d{6}$/;

/** Password first, then the code of the authenticator app. At the first sign-in the app is set up here. */
export function LoginForm() {
  const [step, setStep] = useState<LoginStep>();
  const [setup, setSetup] = useState<{ sharedKey: string; authenticatorUri: string }>();
  const [error, setError] = useState("");
  const [codeErrors, setCodeErrors] = useState<string[]>();
  const [isBusy, setIsBusy] = useState(false);
  const isReady = useIsReady();
  const isSlow = useIsSlow(isBusy);

  const startAgain = (message = "") => {
    setStep(undefined);
    setSetup(undefined);
    setCodeErrors(undefined);
    setError(message);
  };

  const submitPassword = async (form: FormData) => {
    const result = await login(String(form.get("email")).trim(), String(form.get("password")));
    if (!result.ok) {
      setError(result.problem.message);
      return;
    }
    if (result.value.kind === "setup") {
      const keys = await getAuthenticatorSetup(result.value.token);
      if (!keys.ok) {
        setError(keys.problem.message);
        return;
      }
      setSetup(keys.value);
    }
    setStep(result.value);
  };

  const submitCode = async (current: LoginStep, form: FormData) => {
    const code = String(form.get("code")).replace(/\s/g, "");
    if (!CODE_FORMAT.test(code)) {
      setCodeErrors(["The code has 6 digits."]);
      return;
    }
    const result = await confirmCode(current, code);
    if (!result.ok) {
      if (mustStartAgain(result.problem)) {
        startAgain(result.problem.message);
      } else {
        setError(result.problem.message);
      }
      return;
    }
    const profile = await getProfile();
    if (!profile.ok || profile.value.roles.length === 0) {
      await signOut();
      startAgain(profile.ok ? "Your account cannot use the admin portal." : profile.problem.message);
      return;
    }
    // A full page load, so nothing of the login stays in memory. The cookie carries the session over.
    window.location.replace(safeReturnUrl(new URLSearchParams(window.location.search).get("returnUrl")));
    await new Promise<never>(() => undefined);
  };

  const run = (submit: (form: FormData) => Promise<void>) => async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    setError("");
    setCodeErrors(undefined);
    setIsBusy(true);
    try {
      await submit(form);
    } finally {
      setIsBusy(false);
    }
  };

  return (
    <section aria-labelledby="login-title" className="card w-full max-w-md p-6 shadow-[0_18px_40px_-28px_rgb(19_32_30/0.4)] sm:p-8">
      {error && <Message kind="error">{error}</Message>}

      {!step && (
        <>
          <h1 id="login-title" className="mb-4 text-3xl">DEB Staff sign in</h1>
          <form key="password" method="post" onSubmit={run(submitPassword)} className="space-y-4">
            <Field id="email" label="Email">
              <input id="email" name="email" type="email" required autoComplete="username" placeholder="name@deb.gov.bd" className="field" />
            </Field>
            <Field id="password" label="Password">
              <input id="password" name="password" type="password" required autoComplete="current-password" className="field" />
            </Field>
            <button type="submit" disabled={!isReady || isBusy} className="button w-full">Sign in</button>
          </form>
          <p className="mt-4 text-sm text-muted">Wrong password 5 times: the account is locked for 15 minutes.</p>
        </>
      )}

      {step && (
        <>
          <h1 id="login-title" className="text-3xl">
            {step.kind === "code" ? "Two-step verification" : "Set up two-step verification"}
          </h1>
          <p className="mt-2 mb-4 text-muted">
            {step.kind === "code"
              ? "Enter the 6-digit code from your authenticator app."
              : "This is your first sign-in. Scan the QR code with an authenticator app (Google Authenticator, Microsoft Authenticator), then enter the code it shows."}
          </p>
          {setup && (
            <div className="mb-4">
              <QRCodeSVG value={setup.authenticatorUri} level="Q" size={200} marginSize={4} title="QR code for the authenticator app" />
              <p className="mt-2 text-sm text-muted">
                Cannot scan? Type this key: <code className="break-all text-ink">{setup.sharedKey}</code>
              </p>
            </div>
          )}
          <form key="code" method="post" onSubmit={run((form) => submitCode(step, form))} noValidate>
            <Field id="code" label="Code" errors={codeErrors}>
              <input id="code" name="code" autoFocus inputMode="numeric" autoComplete="one-time-code" maxLength={7} className="field text-lg tracking-widest" {...invalid("code", codeErrors)} />
            </Field>
            <button type="submit" disabled={isBusy} className="button mt-4 w-full">{step.kind === "code" ? "Verify" : "Turn on and sign in"}</button>
          </form>
          <button type="button" onClick={() => startAgain()} className="link mt-4 min-h-11 cursor-pointer text-sm">Start again</button>
        </>
      )}

      <div aria-live="polite">{isSlow && <p className="mt-4 text-muted">{WAKING_UP}</p>}</div>
    </section>
  );
}

/** The first step is too old, or the account is locked now. */
const mustStartAgain = ({ status, code }: Problem) => status === 423 || (status === 401 && code !== "invalid-code" && code !== "used-code");
