import { CertificatePicture } from "@/components/public/certificate-picture";
import { FingerprintDemo } from "@/components/public/fingerprint-demo";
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
      <section className="wrap grid items-center gap-12 py-10 md:py-16 lg:min-h-[calc(100svh-4.5rem)] lg:grid-cols-[minmax(0,1.05fr)_minmax(0,0.95fr)] lg:gap-16">
        <div>
          <h1 className="enter-rise max-w-[14ch] text-[2.6rem] leading-[1.05] sm:text-6xl xl:text-7xl">Check if a certificate is genuine</h1>
          <p className="enter-up mt-5 max-w-[52ch] text-lg text-muted sm:text-xl">
            For employers, universities and everyone who gets an SSC or HSC certificate of Dhaka Education Board. Free, no login, result in seconds.
          </p>
          <div className="enter-up enter-step-1 mt-8">
            <VerifyForms />
          </div>
        </div>
        <CertificatePicture />
      </section>

      <section aria-labelledby="fingerprint" className="border-y border-line bg-surface">
        <div className="wrap grid gap-10 py-20 md:py-24 lg:grid-cols-[minmax(0,0.9fr)_minmax(0,1.1fr)] lg:gap-16">
          <div>
            <h2 id="fingerprint" className="text-4xl sm:text-5xl">The fingerprint of a certificate</h2>
            <p className="mt-5 max-w-[56ch] text-lg text-muted">
              When the Board issues a certificate, it computes a fingerprint of its details with SHA-256 and signs that fingerprint with its private key.
              Every check computes the fingerprint again from what it is shown.
            </p>
            <p className="mt-4 max-w-[56ch] text-lg text-muted">
              A forger can copy the layout, the seal and the QR code. They cannot make a new signature, because only the Board holds the key.
            </p>
          </div>
          <FingerprintDemo />
        </div>
      </section>

      <section aria-labelledby="how-it-works" className="wrap py-20 md:py-24">
        <h2 id="how-it-works" className="scroll-mt-6 text-4xl sm:text-5xl">How it works</h2>
        <ol className="mt-10 grid gap-x-10 gap-y-8 md:grid-cols-3">
          {STEPS.map(({ title, text }, index) => (
            <li key={title} className="border-t border-line-strong pt-6">
              <span aria-hidden="true" className="display text-5xl text-brand">{index + 1}</span>
              <h3 className="mt-4 text-xl font-medium">{title}</h3>
              <p className="mt-2 text-muted">{text}</p>
            </li>
          ))}
        </ol>
      </section>

      <section aria-labelledby="results" className="border-t border-line bg-white">
        <div className="wrap py-20 md:py-24">
          <h2 id="results" className="text-4xl sm:text-5xl">What the result means</h2>
          <dl className="mt-10 grid gap-4 sm:grid-cols-2">
            {RESULTS.map((result) => (
              <div key={result} className="rounded-xl border border-line p-6">
                <dt className="flex items-center gap-3 text-xl font-medium">
                  <span aria-hidden="true" className={`inline-flex size-9 shrink-0 items-center justify-center rounded-full border text-base ${RESULT_VIEWS[result].colors}`}>
                    {RESULT_VIEWS[result].icon}
                  </span>
                  <span>{result}</span>
                </dt>
                <dd className="mt-3 text-muted">{RESULT_VIEWS[result].text}</dd>
              </div>
            ))}
          </dl>
        </div>
      </section>
    </>
  );
}
