"use client";

import { Fragment, useEffect, useId, useState } from "react";
import { SPECIMEN } from "./specimen";

/** The details the fingerprint is made of, in a fixed order (simplified: the real one also covers the other fields). */
const detailsWith = (gpa: string) =>
  [SPECIMEN.certificateNo, SPECIMEN.studentName, SPECIMEN.exam, SPECIMEN.group, SPECIMEN.rollNo, gpa].join("|");

/** The SHA-256 fingerprint as hex; null when this browser cannot compute it (it offers SHA-256 only on a secure page). */
async function sha256(text: string): Promise<string | null> {
  try {
    const digest = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(text));
    return Array.from(new Uint8Array(digest), (byte) => byte.toString(16).padStart(2, "0")).join("");
  } catch {
    return null;
  }
}

/** Change the GPA by one digit and watch the fingerprint change: then the Board's signature no longer fits. */
export function FingerprintDemo() {
  const id = useId();
  const [gpa, setGpa] = useState(SPECIMEN.gpa);
  const [signed, setSigned] = useState<string | null>();
  const [current, setCurrent] = useState<string | null>();
  // The result line speaks only after someone changed the GPA, not on its own when the page opens.
  const [isEdited, setIsEdited] = useState(false);

  useEffect(() => {
    void sha256(detailsWith(SPECIMEN.gpa)).then(setSigned);
  }, []);

  // A slower answer for an older GPA must not replace the newer one. Until the new one is there, the last one stays:
  // that is a few milliseconds, and the result line does not flicker or speak on every key.
  useEffect(() => {
    let isCurrent = true;
    void sha256(detailsWith(gpa.trim())).then((hash) => isCurrent && setCurrent(hash));
    return () => {
      isCurrent = false;
    };
  }, [gpa]);

  const canHash = signed !== null && current !== null;
  const state = !signed || !current ? "waiting" : current === signed ? "fits" : "changed";

  return (
    <div className="card p-6 sm:p-8">
      <label htmlFor={id} className="font-medium">GPA on the certificate</label>
      <input
        id={id}
        value={gpa}
        onChange={(event) => {
          setGpa(event.target.value);
          setIsEdited(true);
        }}
        aria-describedby={`${id}-hint`}
        inputMode="decimal"
        maxLength={4}
        autoComplete="off"
        className="field max-w-40 font-display text-2xl tabular-nums"
      />
      <p id={`${id}-hint`} className="mt-2 text-sm text-muted">Try 4.88 or 4.93.</p>

      {canHash ? (
        <dl className="mt-6 grid gap-4">
          <Hash label="Fingerprint the Board signed" value={signed} />
          <Hash label="Fingerprint of what you see now" value={current} other={signed} />
        </dl>
      ) : (
        <p className="mt-6 text-muted">This browser computes fingerprints only on a secure (https) page.</p>
      )}

      {canHash && (
        <p aria-live={isEdited ? "polite" : "off"} className={`mt-6 flex min-h-14 items-start gap-3 rounded-lg border px-4 py-3 ${LOOKS[state].colors}`}>
          <span aria-hidden="true" className="font-bold">{LOOKS[state].icon}</span>
          <span>{LOOKS[state].text}</span>
        </p>
      )}
    </div>
  );
}

const LOOKS = {
  waiting: { icon: "…", colors: "border-line bg-paper text-muted", text: "Computing the fingerprints…" },
  fits: { icon: "✔\uFE0E", colors: "border-[#146c43] bg-[#e8f5ee] text-[#0f5132]", text: "The fingerprints are the same, so the signature fits." },
  changed: {
    icon: "✖\uFE0E",
    colors: "border-[#b42318] bg-[#fdecea] text-[#7a1a12]",
    text: "One digit changed the whole fingerprint. The signature no longer fits, and a check shows Tampered.",
  },
};

/** A fingerprint, with every character that differs from `other` underlined. */
function Hash({ label, value, other }: { label: string; value?: string | null; other?: string | null }) {
  return (
    <div>
      <dt className="text-sm font-medium text-muted">{label}</dt>
      <dd className="mt-1 rounded-lg bg-surface px-3 py-2 font-mono text-[13px] leading-relaxed text-ink">
        {value
          ? Array.from(value, (char, index) => (
              <Fragment key={index}>
                {index > 0 && index % 8 === 0 && " "}
                {other && other[index] !== char ? <span className="text-[#b42318] underline">{char}</span> : char}
              </Fragment>
            ))
          : "…"}
        {value && other && <span className="sr-only"> ({differing(value, other)} of 64 characters differ)</span>}
      </dd>
    </div>
  );
}

const differing = (value: string, other: string) => Array.from(value).filter((char, index) => other[index] !== char).length;
