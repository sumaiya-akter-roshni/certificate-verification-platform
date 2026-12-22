import type { VerifyOutcome, VerifyResult } from "@/lib/api";
import { dhakaTime, formatDate } from "@/lib/format";
import { ReceiptActions } from "./receipt-actions";

// \uFE0E: show the sign as text in our colour, not as an emoji.
export const RESULT_VIEWS: Record<VerifyResult, { icon: string; colors: string; text: string }> = {
  Authentic: {
    icon: "✔\uFE0E",
    colors: "border-[#146c43] bg-[#e8f5ee] text-[#0f5132]",
    text: "This certificate was issued by Dhaka Education Board and has not been changed.",
  },
  Revoked: {
    icon: "⚠\uFE0E",
    colors: "border-[#b54708] bg-[#fef4e6] text-[#7a2e0e]",
    text: "This certificate was issued by Dhaka Education Board but has been revoked. It is no longer valid.",
  },
  Tampered: {
    icon: "✖\uFE0E",
    colors: "border-[#b42318] bg-[#fdecea] text-[#7a1a12]",
    text: "This certificate does not match what the Board signed. Do not accept it, and report it to the Board.",
  },
  Invalid: {
    icon: "?",
    colors: "border-[#667085] bg-[#f2f4f7] text-[#344054]",
    text: "No certificate of Dhaka Education Board matches these details.",
  },
};

const PROBLEMS = {
  "too-many": {
    heading: "Too many checks",
    text: "Too many checks came from your network in the last minute. Wait a minute and try again.",
  },
  offline: {
    heading: "No internet",
    text: "The Board's server could not be reached, so this says nothing about the certificate. Connect to the internet and try again.",
  },
  failed: {
    heading: "The check did not work",
    text: "There was no answer, so this says nothing about the certificate. Please try again in a minute.",
  },
};

export const groupName = (group: string) => (group === "BusinessStudies" ? "Business Studies" : group);

export const headingFor = (outcome: VerifyOutcome) =>
  typeof outcome === "string" ? PROBLEMS[outcome].heading : outcome.result;

/** One verification result. `invalidHint`: what to check when nothing was found; it differs between a QR link and typed details. */
export function VerifyResultView({ outcome, invalidHint }: { outcome: VerifyOutcome; invalidHint: string }) {
  if (typeof outcome === "string") {
    return (
      <div className="rounded-xl border border-amber-400 bg-amber-50 p-5 text-amber-950">
        <h2 className="font-sans text-lg font-medium tracking-normal">{PROBLEMS[outcome].heading}</h2>
        <p className="mt-1">{PROBLEMS[outcome].text}</p>
      </div>
    );
  }

  const view = RESULT_VIEWS[outcome.result];
  const c = outcome.certificate;
  const rows: [string, string][] = c
    ? [
        ["Certificate no.", c.certificateNo],
        ["Name", c.studentName],
        ["Exam", `${c.exam} ${c.year} · ${groupName(c.group)}`],
        ["Institute", `${c.institute} (EIIN ${c.eiin})`],
        ["GPA", c.gpa.toFixed(2)],
        ["Issued on", formatDate(c.issuedAt)],
        ...(outcome.revokedAt ? [["Revoked on", formatDate(outcome.revokedAt)] as [string, string]] : []),
      ]
    : [];

  return (
    <article className="receipt overflow-hidden rounded-xl border border-line bg-white">
      <section aria-labelledby="result-heading" className={`flex gap-4 border-b-2 px-6 py-6 sm:px-8 ${view.colors}`}>
        <span aria-hidden="true" className="inline-flex size-12 shrink-0 items-center justify-center rounded-full border-2 border-current text-2xl leading-none font-bold">
          {view.icon}
        </span>
        <div>
          <h2 id="result-heading" className="text-4xl leading-tight">{outcome.result}</h2>
          <p className="mt-1 text-[17px]">{view.text}{outcome.result === "Invalid" && ` ${invalidHint}`}</p>
        </div>
      </section>

      {rows.length > 0 && (
        <dl className="px-6 py-2 sm:px-8">
          {rows.map(([label, value]) => (
            <div key={label} className="grid gap-x-6 gap-y-0.5 border-t border-line py-3 first:border-t-0 sm:grid-cols-[11rem_1fr] sm:items-baseline">
              <dt className="text-sm font-medium text-muted">{label}</dt>
              <dd className="text-lg break-words">{value}</dd>
            </div>
          ))}
        </dl>
      )}

      <p className="border-t border-line bg-paper px-6 py-4 text-sm text-muted sm:px-8">
        Checked at {dhakaTime(outcome.checkedAt)} (Dhaka time)
        {outcome.keyId && <> · Signed with key <code className="font-mono text-ink">{outcome.keyId}</code></>}
      </p>
      {c && <ReceiptActions answer={outcome} certificateNo={c.certificateNo} />}
    </article>
  );
}
