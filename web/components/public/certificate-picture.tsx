import { BrandMark } from "../brand-mark";
import { SPECIMEN as s } from "./specimen";

const ROWS: [string, string][] = [
  ["Student name", s.studentName],
  ["Father's name", s.fatherName],
  ["Mother's name", s.motherName],
  ["Date of birth", s.dateOfBirth],
  ["Roll / Registration", `${s.rollNo} / ${s.registrationNo}`],
  ["Institution", `${s.institute} (EIIN ${s.eiin})`],
  ["GPA", s.gpa],
  ["Date of issue", s.issuedOn],
];

/** The digital certificate as the Board prints it (CertificatePdf.cs), with made-up details. */
export function CertificatePicture() {
  return (
    <figure
      role="img"
      aria-label="A digital certificate of Dhaka Education Board with made-up details and its QR code, marked Specimen"
      className="enter-settle relative mx-auto w-full max-w-[34rem] rotate-0 rounded-sm bg-white p-3 shadow-[0_1px_2px_rgb(19_32_30/0.06),0_24px_48px_-24px_rgb(19_32_30/0.35)] sm:p-4"
    >
      <div className="border-[1.5px] border-brand px-5 py-6 text-[13px] leading-snug sm:px-8 sm:py-8">
        <span className="absolute top-7 right-7 rotate-6 rounded border-2 border-[#b42318]/70 px-2 py-0.5 text-xs font-semibold tracking-[0.2em] text-[#b42318]/80 uppercase sm:top-9 sm:right-10">
          Specimen
        </span>
        <div className="flex flex-col items-center text-center">
          <BrandMark className="size-8" />
          <p className="mt-2 font-medium">Dhaka Education Board</p>
          <p className="display mt-1 text-2xl text-brand sm:text-[1.7rem]">Digital Academic Certificate</p>
          <p className="mt-1">{s.exam} · {s.group}</p>
          <p className="mt-1">
            <span className="text-muted">Certificate no. </span>
            <span className="font-semibold">{s.certificateNo}</span>
          </p>
        </div>
        <dl className="mt-4 grid grid-cols-[auto_1fr] gap-x-4 gap-y-1.5 border-y border-line py-3">
          {ROWS.map(([label, value]) => (
            <div key={label} className="contents">
              <dt className="text-muted">{label}</dt>
              <dd className="font-medium">{value}</dd>
            </div>
          ))}
        </dl>
        <div className="mt-4 flex items-center gap-4">
          <QrPattern />
          <div>
            <p className="font-semibold">Check that this certificate is genuine</p>
            <p className="mt-1 text-muted">Scan the QR code with a phone camera. It carries the Board&apos;s digital signature.</p>
          </div>
        </div>
      </div>
    </figure>
  );
}

const SIZE = 25;

/** Looks like a QR code and says nothing: the three corner squares, and fixed made-up dots between them. */
function QrPattern() {
  const dots: string[] = [];
  let seed = 417;
  for (let y = 0; y < SIZE; y++) {
    for (let x = 0; x < SIZE; x++) {
      seed = (seed * 1103515245 + 12345) % 2147483648;
      const inCorner = (x < 8 && y < 8) || (x >= SIZE - 8 && y < 8) || (x < 8 && y >= SIZE - 8);
      if (!inCorner && seed % 100 < 47) {
        dots.push(`M${x} ${y}h1v1h-1z`);
      }
    }
  }
  const corner = (x: number, y: number) => `M${x} ${y}h7v7h-7zM${x + 1} ${y + 1}v5h5v-5zM${x + 2} ${y + 2}h3v3h-3z`;
  return (
    <svg viewBox={`-1 -1 ${SIZE + 2} ${SIZE + 2}`} aria-hidden="true" className="size-24 shrink-0 sm:size-28">
      <path d={dots.join("") + corner(0, 0) + corner(SIZE - 7, 0) + corner(0, SIZE - 7)} fillRule="evenodd" className="fill-ink" />
    </svg>
  );
}
