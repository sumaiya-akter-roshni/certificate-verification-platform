"use client";

import { useState, type FormEvent, type ReactNode } from "react";
import { verifyByNumber, verifyBySearch, type VerifyOutcome } from "@/lib/api";
import { useIsReady } from "@/lib/use-is-ready";
import { useIsSlow, WAKING_UP } from "@/lib/use-is-slow";
import { VerifyResultView } from "./verify-result";

const WAYS = {
  number: { label: "Certificate number", invalidHint: "Check the certificate number and the registration number." },
  roll: { label: "Exam + roll", invalidHint: "Check the exam, year, roll and registration number." },
};
type Way = keyof typeof WAYS;

/** The two ways to check a certificate without its QR code. */
export function VerifyForms() {
  const [way, setWay] = useState<Way>("number");
  const [outcome, setOutcome] = useState<VerifyOutcome>();
  const [isChecking, setIsChecking] = useState(false);
  const isReady = useIsReady();
  const isSlow = useIsSlow(isChecking);

  const choose = (next: Way) => {
    setWay(next);
    setOutcome(undefined);
  };

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const text = (name: string) => String(form.get(name) ?? "").trim();
    setOutcome(undefined);
    setIsChecking(true);
    const answer = await (way === "number"
      ? verifyByNumber({ certificateNo: text("certificateNo"), registrationNo: text("registrationNo") })
      : verifyBySearch({
          examType: text("examType"),
          year: Number(text("year")),
          rollNo: text("rollNo"),
          registrationNo: text("registrationNo"),
        }));
    setOutcome(answer);
    setIsChecking(false);
  };

  return (
    <>
      <div role="group" aria-label="Ways to verify" className="flex gap-1 border-b border-slate-300">
        {(Object.keys(WAYS) as Way[]).map((key) => (
          <button
            key={key}
            type="button"
            aria-pressed={way === key}
            disabled={isChecking}
            onClick={() => choose(key)}
            className={`-mb-px cursor-pointer rounded-t-md border px-4 py-2 ${way === key ? "border-slate-300 border-b-white font-medium" : "border-transparent text-action hover:border-slate-200"}`}
          >
            {WAYS[key].label}
          </button>
        ))}
      </div>

      <form key={way} method="post" onSubmit={submit} className="rounded-b-lg border border-t-0 border-slate-300 p-5">
        {way === "number" ? <NumberFields /> : <RollFields />}
        <button type="submit" disabled={!isReady || isChecking} className="button mt-4">{isChecking ? "Checking…" : "Verify"}</button>
      </form>

      <div aria-live="polite" className="mt-6">
        {isSlow && <p className="text-muted">{WAKING_UP}</p>}
        {outcome && <VerifyResultView outcome={outcome} invalidHint={WAYS[way].invalidHint} />}
      </div>
    </>
  );
}

const digits = { required: true, inputMode: "numeric", pattern: "\\d{1,20}", maxLength: 20, autoComplete: "off", className: "field" } as const;

function NumberFields() {
  return (
    <>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="Certificate number">
          <input name="certificateNo" required maxLength={32} placeholder="DEB-2026-0000001" autoComplete="off" className="field" />
        </Field>
        <Field label="Registration number">
          <input name="registrationNo" {...digits} />
        </Field>
      </div>
      <p className="mt-2 text-sm text-muted">Both are printed on the certificate. For privacy, the result never says which one was wrong.</p>
    </>
  );
}

function RollFields() {
  return (
    <>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="Exam">
          <select name="examType" required className="field">
            <option>SSC</option>
            <option>HSC</option>
          </select>
        </Field>
        <Field label="Year">
          <input name="year" type="number" required min={1990} max={new Date().getFullYear()} className="field" />
        </Field>
        <Field label="Roll">
          <input name="rollNo" {...digits} />
        </Field>
        <Field label="Registration number">
          <input name="registrationNo" {...digits} />
        </Field>
      </div>
      <p className="mt-2 text-sm text-muted">For privacy, the result never says which detail was wrong.</p>
    </>
  );
}

function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <label className="block font-medium">
      {label}
      {children}
    </label>
  );
}
