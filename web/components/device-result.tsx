import type { DeviceCheck } from "@/lib/qr-check";
import { dhakaTime, formatDate } from "@/lib/format";
import { groupName, RESULT_VIEWS } from "./verify-result";

type Checked = Exclude<DeviceCheck, string>;

/** Why the server did not check it: no internet at all, or no usable answer. */
export type NoServer = "offline" | "failed";

const NOTES: Record<NoServer, string> = {
  offline: "You are offline. Revocation not checked. Connect to the internet to check it.",
  failed: "The Board's server did not answer. Revocation not checked. Try again in a minute to check it.",
};

const TEXTS = {
  Authentic: "The Board's signature is valid. This phone checked it with the Board's saved keys.",
  Tampered: "The QR data was changed, or it was not signed by the Board. Do not accept this certificate.",
};

/** A QR checked on this device (wireframe M2): only the signature, so revocation stays unknown. */
export function DeviceResultView({ check, noServer }: { check: Checked; noServer: NoServer }) {
  const view = RESULT_VIEWS[check.result];
  const c = check.certificate;
  const rows: [string, string][] = [
    ["Certificate no.", c.no],
    ["Name", c.name],
    ["Exam", `${c.exam} ${c.year} · ${groupName(c.grp)}`],
    ["Institute", `EIIN ${c.inst}`],
    ["GPA", c.gpa],
    ["Issued on", /^\d{4}-\d{2}-\d{2}$/.test(c.iss) && !Number.isNaN(Date.parse(c.iss)) ? formatDate(c.iss) : c.iss],
  ];

  return (
    <article className="overflow-hidden rounded-xl border border-line bg-white">
      <section aria-labelledby="device-result-heading" className={`flex gap-4 border-b-2 px-6 py-6 sm:px-8 ${view.colors}`}>
        <span aria-hidden="true" className="inline-flex size-12 shrink-0 items-center justify-center rounded-full border-2 border-current text-2xl leading-none font-bold">
          {view.icon}
        </span>
        <div>
          <h2 id="device-result-heading" className="text-4xl leading-tight">{check.result}</h2>
          <p className="mt-1 text-[17px]">{TEXTS[check.result]}</p>
        </div>
      </section>

      {check.result === "Authentic" && (
        <>
          <p className="border-b border-amber-300 bg-amber-50 px-6 py-3 font-medium text-amber-950 sm:px-8">{NOTES[noServer]}</p>
          <dl className="px-6 py-2 sm:px-8">
            {rows.map(([label, value]) => (
              <div key={label} className="grid gap-x-6 gap-y-0.5 border-t border-line py-3 first:border-t-0 sm:grid-cols-[11rem_1fr] sm:items-baseline">
                <dt className="text-sm font-medium text-muted">{label}</dt>
                <dd className="text-lg break-words">{value}</dd>
              </div>
            ))}
          </dl>
        </>
      )}

      <p className="border-t border-line bg-paper px-6 py-4 text-sm text-muted sm:px-8">
        Checked on this device at {dhakaTime(new Date().toISOString())} (Dhaka time) · Key <code className="font-mono text-ink">{check.kid}</code>
      </p>
    </article>
  );
}
