import { VerifyForms } from "@/components/verify-forms";
import { RESULT_VIEWS } from "@/components/verify-result";
import type { VerifyResult } from "@/lib/api";

const STEPS = [
  {
    title: "The Board signs",
    text: "Two staff members check every SSC and HSC certificate. Then it gets a digital signature, a QR code and an entry in a ledger that nobody can change later.",
  },
  {
    title: "You check",
    text: "Scan the QR code with a phone camera, or type the numbers printed on the certificate. You need no account.",
  },
  {
    title: "You see the result",
    text: "The system compares the certificate with its signature and with the ledger, and shows the details that the Board signed.",
  },
];

const RESULTS: VerifyResult[] = ["Authentic", "Revoked", "Tampered", "Invalid"];

export default function HomePage() {
  return (
    <>
      <h1 className="text-3xl font-semibold tracking-tight">Check if a certificate is genuine</h1>
      <p className="mt-2 mb-6 text-lg text-muted">
        For employers, universities and everyone who gets an SSC or HSC certificate of Dhaka Education Board. Free, no login, result in seconds.
      </p>
      <VerifyForms />

      <section aria-labelledby="how-it-works" className="mt-12">
        <h2 id="how-it-works" className="scroll-mt-4 text-xl font-semibold">How it works</h2>
        <ol className="mt-4 grid gap-6 sm:grid-cols-3">
          {STEPS.map(({ title, text }, index) => (
            <li key={title}>
              <span aria-hidden="true" className="inline-flex size-8 items-center justify-center rounded-full bg-brand font-semibold text-white">{index + 1}</span>
              <h3 className="mt-2 font-semibold">{title}</h3>
              <p className="mt-1 text-muted">{text}</p>
            </li>
          ))}
        </ol>
      </section>

      <section aria-labelledby="results" className="mt-12">
        <h2 id="results" className="text-xl font-semibold">What the result means</h2>
        <dl className="mt-4 divide-y divide-slate-200 border-y border-slate-200">
          {RESULTS.map((result) => (
            <div key={result} className="grid gap-x-4 gap-y-1 py-3 sm:grid-cols-[9rem_1fr]">
              <dt className="flex items-center gap-2 font-semibold">
                <span aria-hidden="true" className={`inline-flex size-6 shrink-0 items-center justify-center rounded-full border text-sm ${RESULT_VIEWS[result].colors}`}>
                  {RESULT_VIEWS[result].icon}
                </span>
                <span>{result}</span>
              </dt>
              <dd className="text-muted">{RESULT_VIEWS[result].text}</dd>
            </div>
          ))}
        </dl>
      </section>
    </>
  );
}
