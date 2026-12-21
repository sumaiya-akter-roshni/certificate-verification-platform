import type { VerifyOutcome, VerifyResult } from "@/lib/api";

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

const date = new Intl.DateTimeFormat("en-GB", { day: "numeric", month: "short", year: "numeric", timeZone: "UTC" });
const dhakaTime = new Intl.DateTimeFormat("en-GB", {
  day: "numeric", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit", timeZone: "Asia/Dhaka",
});

const PROBLEMS = {
  "too-many": {
    heading: "Too many checks",
    text: "Too many checks came from your network in the last minute. Wait a minute and try again.",
  },
  failed: {
    heading: "The check did not work",
    text: "There was no answer, so this says nothing about the certificate. Please try again in a minute.",
  },
};

export const headingFor = (outcome: VerifyOutcome) =>
  typeof outcome === "string" ? PROBLEMS[outcome].heading : outcome.result;

/** One verification result. `invalidHint`: what to check when nothing was found; it differs between a QR link and typed details. */
export function VerifyResultView({ outcome, invalidHint }: { outcome: VerifyOutcome; invalidHint: string }) {
  if (typeof outcome === "string") {
    return (
      <div className="rounded-lg border border-amber-400 bg-amber-50 p-4 text-amber-950">
        <h2 className="text-lg font-semibold">{PROBLEMS[outcome].heading}</h2>
        <p>{PROBLEMS[outcome].text}</p>
      </div>
    );
  }

  const view = RESULT_VIEWS[outcome.result];
  const c = outcome.certificate;
  const rows: [string, string][] = c
    ? [
        ["Certificate no.", c.certificateNo],
        ["Name", c.studentName],
        ["Exam", `${c.exam} ${c.year} · ${c.group === "BusinessStudies" ? "Business Studies" : c.group}`],
        ["Institute", `${c.institute} (EIIN ${c.eiin})`],
        ["GPA", c.gpa.toFixed(2)],
        ["Issued on", date.format(new Date(c.issuedAt))],
        ...(outcome.revokedAt ? [["Revoked on", date.format(new Date(outcome.revokedAt))] as [string, string]] : []),
      ]
    : [];

  return (
    <>
      <section aria-labelledby="result-heading" className={`flex gap-4 rounded-xl border-2 px-6 py-5 ${view.colors}`}>
        <span aria-hidden="true" className="text-3xl leading-none font-bold">{view.icon}</span>
        <div>
          <h2 id="result-heading" className="text-2xl font-semibold">{outcome.result}</h2>
          <p className="mt-1">{view.text}{outcome.result === "Invalid" && ` ${invalidHint}`}</p>
        </div>
      </section>

      {rows.length > 0 && (
        <dl className="mt-6 grid gap-x-4 gap-y-1 sm:grid-cols-[1fr_2fr] sm:gap-y-2">
          {rows.map(([label, value]) => (
            <div key={label} className="contents">
              <dt className="font-medium text-muted">{label}</dt>
              <dd className="mb-2 break-words sm:mb-0">{value}</dd>
            </div>
          ))}
        </dl>
      )}

      <p className="mt-4 text-sm text-muted">
        Checked at {dhakaTime.format(new Date(outcome.checkedAt))} (Dhaka time)
        {outcome.keyId && <> · Signed with key <code>{outcome.keyId}</code></>}
      </p>
    </>
  );
}
