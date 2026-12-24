import { usePathname } from "next/navigation";
import { useSyncExternalStore, type ReactNode } from "react";
import { Bone, ButtonSkeleton, FieldSkeleton, Line, times } from "../skeleton";
import { RESULT_VIEWS } from "../verify-result";
import { ACCOUNTS, AUDIT, CERTIFICATES, INSTITUTES, KEYS, NUMBER, PROBLEMS, UPLOADS, WAITING, type Columns } from "./columns";
import { STATUS_LOOKS } from "./status-badge";

/*
 * What the staff pages look like while they load. Every bar and box is as high as what comes in its place, so a page does
 * not jump. The parts come first; a page shows them while it waits for its data. The whole pages are at the end.
 */

// Words have different lengths, and so have the bars of a column.
const LENGTHS = ["", "scale-x-80", "scale-x-90"];

interface TableProps {
  columns: Columns;
  rows?: number;
  /** The column whose cells have a second, smaller line. */
  twoLines?: string;
  /** A button stands at the end of each row. */
  hasButtons?: boolean;
}

export const TableSkeleton = ({ columns, rows = 8, twoLines, hasButtons = false }: TableProps) => (
  <table className="w-full border-collapse text-left">
    <thead>
      <tr className="border-b border-line-strong">
        {Object.entries(columns).map(([heading, bar]) => (
          <th key={heading} className={`px-3 py-2.5 text-sm font-medium whitespace-nowrap text-muted ${bar === NUMBER ? "text-right" : ""}`}>{heading}</th>
        ))}
        {hasButtons && <th />}
      </tr>
    </thead>
    <tbody>
      {times(rows, (row) => (
        <tr key={row} className="border-b border-line">
          {Object.entries(columns).map(([heading, bar]) => (
            <td key={heading} className="px-3 py-2">
              <Line className={`${bar} ${LENGTHS[row % LENGTHS.length]}`} />
              {heading === twoLines && <Line className="h-5 w-40" />}
            </td>
          ))}
          {hasButtons && <td className="px-3 py-2"><ButtonSkeleton className="ml-auto w-20" isOutline /></td>}
        </tr>
      ))}
    </tbody>
  </table>
);

/** What the ledger check says: one line, or with its details as an Auditor sees it. A Super Admin also gets a button. */
export const LedgerSkeleton = ({ hasDetails = false, hasButton = false }: { hasDetails?: boolean; hasButton?: boolean }) => (
  <>
    <div className="rounded-lg border border-line bg-white px-4 py-3">
      <Line className="w-32" />
      {hasDetails && <><Line className="w-full max-w-120" /><Line className="w-1/2 sm:hidden" /></>}
    </div>
    {hasButton && <ButtonSkeleton className="mt-4 w-30" isOutline />}
  </>
);

/** The certificates by status, without their numbers. */
export const TilesSkeleton = () => (
  <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
    {Object.values(STATUS_LOOKS).map(({ label }) => (
      <div key={label} className="rounded-xl border border-line bg-white p-5">
        <Line className="h-10 w-14" />
        <p className="mt-1 flex items-center gap-2 text-muted"><Bone className="size-6 shrink-0 rounded-full" />{label}</p>
      </div>
    ))}
  </div>
);

/** The public checks, without their numbers, and the last five of them. */
export const ChecksSkeleton = () => (
  <div className="grid gap-3 lg:grid-cols-[1fr_2fr]">
    <div className="grid content-start gap-2 rounded-xl border border-line p-4">
      {Object.keys(RESULT_VIEWS).map((result) => (
        <div key={result} className="flex items-center justify-between gap-4">
          <p className="flex items-center gap-2"><Bone className="size-6 shrink-0 rounded-full" />{result}</p>
          <Line className="h-8 w-10" />
        </div>
      ))}
    </div>
    <div className="rounded-xl border border-line p-4">
      <p className="mb-2 font-medium">Last checks</p>
      <div className="divide-y divide-line">
        {times(5, (check) => (
          <div key={check} className="flex flex-wrap items-center gap-x-4 gap-y-1 py-2">
            <span className="flex w-28 items-center gap-2"><Bone className="size-6 shrink-0 rounded-full" /><Line className="flex-1" /></span>
            <span className="flex-1 basis-32"><Line className="w-full max-w-56" /><Line className="w-1/2 sm:hidden" /></span>
            <Line className="h-5 w-30" />
          </div>
        ))}
      </div>
    </div>
  </div>
);

/** Two uploaded files that wait for approval. */
export const BatchesSkeleton = () => (
  <div className="grid gap-4 lg:grid-cols-2">
    {times(2, (batch) => (
      <div key={batch} className="rounded-xl border border-line bg-paper p-4">
        <Line className="h-7 w-40" />
        <div className="mt-1"><Line className="h-5 w-full max-w-72" /><Line className="h-5 w-12 sm:hidden" /></div>
        <Line className="mt-3 h-7 w-52" />
        <div className="mt-3 flex flex-wrap gap-2"><ButtonSkeleton className="w-32" /><ButtonSkeleton className="w-28" isOutline /></div>
      </div>
    ))}
  </div>
);

export const DraftFormSkeleton = () => (
  <div className="max-w-4xl">
    <Line className="mb-2 h-7 w-16" />
    <div className="mb-6 grid gap-4 md:grid-cols-3">{times(6, (field) => <FieldSkeleton key={field} />)}</div>
    <Line className="mb-2 h-7 w-20" />
    <div className="mb-6 grid gap-4 md:grid-cols-2">{times(4, (field) => <FieldSkeleton key={field} />)}</div>
    <div className="flex flex-wrap gap-2"><ButtonSkeleton className="w-28" isOutline /><ButtonSkeleton className="w-64" /></div>
  </div>
);

/** One certificate: its exam, roll and status, then a line for each detail. */
export const CertificateSkeleton = () => (
  <>
    <div className="mb-4 flex flex-wrap items-center gap-3"><Line className="h-10 w-64" /><Bone className="h-6.5 w-24 rounded-full" /></div>
    <div className="max-w-3xl">
      {times(12, (detail) => (
        <div key={detail} className="grid gap-x-4 border-b border-line py-2 sm:grid-cols-[12rem_1fr]">
          <Line className="w-28" />
          <Line className={`w-52 ${LENGTHS[detail % LENGTHS.length]}`} />
        </div>
      ))}
    </div>
  </>
);

export const HistorySkeleton = () => (
  <div className="ml-1.5 border-l-2 border-line">
    {times(2, (event) => (
      <div key={event} className="relative pb-5 pl-5 last:pb-0">
        <Bone className="absolute top-1.5 -left-[7px] size-3 rounded-full" />
        <Line className="w-full max-w-80" />
      </div>
    ))}
  </div>
);

export const ExamsSkeleton = () => (
  <div className="flex flex-wrap gap-2">
    {times(4, (exam) => <span key={exam} className="rounded-md border border-line px-3 py-1"><Line className="w-18" /></span>)}
  </div>
);

export const InstitutesSkeleton = () => <TableSkeleton columns={INSTITUTES} hasButtons />;

export const KeysSkeleton = () => (
  <>
    <div className="mb-4 max-w-3xl">
      <Paragraph lines={2} onPhone={3} />
      {times(3, (line) => <Line key={line} className={`h-5 ${line ? "w-full sm:hidden" : "w-full"}`} />)}
    </div>
    <TableSkeleton columns={KEYS} rows={2} />
  </>
);

/** One uploaded file: its name, what the check counted, what can be done next, and its rows with problems. */
export const UploadSkeleton = () => (
  <>
    <Line className="w-24" />
    <Line className="mt-2 h-10 w-full max-w-72" />
    <Line className="mt-1 mb-5 w-full max-w-96" />
    <div className="mb-6 grid max-w-4xl grid-cols-2 gap-3 sm:grid-cols-3">
      {["Rows", "Valid", "With problems"].map((label) => (
        <div key={label} className="rounded-xl border border-line p-3"><p className="text-sm text-muted">{label}</p><Line className="h-8 w-12" /></div>
      ))}
    </div>
    <div className="mb-6 max-w-3xl rounded-xl border border-line p-4">
      <div className="mb-3"><Paragraph lines={2} onPhone={6} /></div>
      <ButtonSkeleton className="w-36" />
    </div>
    <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
      <span className="flex flex-wrap gap-1"><Bone className="h-9 w-50" /><span className="px-3 py-1.5"><Line className="w-29" /></span></span>
      <ButtonSkeleton className="w-56" isOutline />
    </div>
    <TableSkeleton columns={PROBLEMS} />
  </>
);

/** The words of a menu depend on the person, so they are bars. A phone has them beside each other and shows fewer. */
export const MenuSkeleton = () => (
  <>
    {times(6, (entry) => (
      <span key={entry} className={`min-h-11 items-center gap-3 px-3 ${entry < 3 ? "flex" : "hidden md:flex"}`}>
        <Bone className="size-5 shrink-0" />
        <Line className={entry % 2 ? "w-24" : "w-20"} />
      </span>
    ))}
  </>
);

export const PersonSkeleton = () => (
  <>
    <span className="flex items-center gap-3">
      <Bone className="size-9 rounded-full" />
      <span><Line className="h-5 w-28" /><Line className="h-4.5 w-16" /></span>
    </span>
    <ButtonSkeleton className="w-25" isOutline />
  </>
);

/* The whole pages. Their titles are printed: the address says which page it is. */

/** `button`: the width of the button beside the title. */
const Title = ({ children, button }: { children: string; button?: string }) => (
  <div className="flex flex-wrap items-center justify-between gap-2">
    <p className="display text-4xl">{children}</p>
    {button && <ButtonSkeleton className={button} isOutline />}
  </div>
);

const Heading = ({ children }: { children: string }) => <p className="display mt-8 mb-3 text-2xl">{children}</p>;

/** Some lines of text, the last one shorter; on a phone, the same words take more lines. */
const Paragraph = ({ lines, onPhone }: { lines: number; onPhone: number }) => (
  <div className="max-w-3xl">
    {times(onPhone, (line) => (
      <Line key={line} className={`w-full last:w-3/4 ${line === lines - 1 ? "sm:w-3/4" : ""} ${line < lines ? "" : "sm:hidden"}`} />
    ))}
  </div>
);

/** A form in a box: its fields side by side as on the page, and its button below or, with `isInline`, beside them. */
const FormSkeleton = ({ fields, className, isInline = false }: { fields: number; className: string; isInline?: boolean }) => (
  <div className="rounded-xl border border-line bg-paper p-4">
    <div className={`grid gap-x-4 gap-y-3 ${className}`}>
      {times(fields, (field) => <FieldSkeleton key={field} />)}
      {isInline && <ButtonSkeleton className="w-full md:mt-7 md:w-36" />}
    </div>
    {!isInline && <ButtonSkeleton className="mt-4 w-24" />}
  </div>
);

const LIST = (
  <>
    <Title>Certificates</Title>
    <div className="my-4"><FormSkeleton fields={4} className="md:grid-cols-[2fr_1fr_1fr_2fr]" /></div>
    <div className="mb-4 flex flex-wrap gap-1">
      <Bone className="h-9 w-11" />
      {["w-10", "w-30", "w-12", "w-15"].map((width) => <span key={width} className="px-3 py-1.5"><Line className={width} /></span>)}
    </div>
    <TableSkeleton columns={CERTIFICATES} />
  </>
);

const PAGES: Record<string, ReactNode> = {
  "/staff": (
    <>
      <Title>Dashboard</Title>
      <Line className="mt-1 mb-6 w-44" />
      <LedgerSkeleton />
      <Heading>Certificates by status</Heading>
      <TilesSkeleton />
      <Heading>Public checks, last 7 days</Heading>
      <ChecksSkeleton />
      <Heading>Newest certificates</Heading>
      <TableSkeleton columns={CERTIFICATES} rows={5} />
    </>
  ),
  "/staff/certificates": LIST,
  "/staff/certificates/new": (
    <>
      <div className="mb-4"><Title>New certificate draft</Title></div>
      <DraftFormSkeleton />
    </>
  ),
  "/staff/certificate": <CertificateSkeleton />,
  "/staff/bulk-uploads": (
    <>
      <Title button="w-62">Bulk upload</Title>
      <div className="mt-4 mb-5"><Paragraph lines={2} onPhone={5} /></div>
      <div className="max-w-3xl rounded-xl border border-line bg-paper p-4">
        <div className="rounded-lg border-2 border-dashed border-line p-5">
          <Line className="mx-auto mb-3 w-full max-w-60" />
          <Bone className="mx-auto h-9.5 w-full max-w-64" />
          <Line className="mx-auto mt-3 h-5 w-full max-w-80" />
          <Line className="mx-auto h-5 w-12 sm:hidden" />
        </div>
        <ButtonSkeleton className="mt-4 w-36" />
      </div>
      <Heading>Uploaded files</Heading>
      <TableSkeleton columns={UPLOADS} />
    </>
  ),
  "/staff/approvals": (
    <>
      <Title>Approval queue</Title>
      <div className="mt-2 mb-6"><Paragraph lines={2} onPhone={5} /></div>
      <p className="display text-2xl">Batches</p>
      <div className="mt-1 mb-4"><Paragraph lines={2} onPhone={5} /></div>
      <BatchesSkeleton />
      <p className="display mt-10 mb-1 text-2xl">One at a time</p>
      <div className="mb-4"><Paragraph lines={1} onPhone={2} /></div>
      <TableSkeleton columns={WAITING} />
    </>
  ),
  "/staff/audit-log": (
    <>
      <Title button="w-41">Audit log</Title>
      <div className="mt-4 mb-5"><FormSkeleton fields={5} className="sm:grid-cols-2 xl:grid-cols-5" /></div>
      <TableSkeleton columns={AUDIT} twoLines="Person" />
    </>
  ),
  "/staff/accounts": (
    <>
      <Title button="w-40">Staff accounts</Title>
      <div className="mt-2 mb-4"><Paragraph lines={2} onPhone={3} /></div>
      <TableSkeleton columns={ACCOUNTS} twoLines="Name" hasButtons />
    </>
  ),
  "/staff/master-data": (
    <>
      <Title>Exams and institutes</Title>
      <div className="mt-1"><Paragraph lines={2} onPhone={3} /></div>
      <Heading>Exams</Heading>
      <ExamsSkeleton />
      <div className="mt-4"><FormSkeleton fields={2} className="sm:grid-cols-[10rem_10rem_auto]" isInline /></div>
      <p className="display mt-10 mb-3 text-2xl">Institutes</p>
      <FormSkeleton fields={3} className="md:grid-cols-[8rem_2fr_1fr_auto]" isInline />
      <div className="mt-5 mb-3 flex flex-wrap items-end gap-2">
        <div className="w-55"><FieldSkeleton /></div>
        <ButtonSkeleton className="w-24" isOutline />
      </div>
      <InstitutesSkeleton />
    </>
  ),
  "/staff/signing-keys": (
    <>
      <Title>Signing keys</Title>
      <div className="mt-1 mb-4"><Paragraph lines={2} onPhone={5} /></div>
      <KeysSkeleton />
    </>
  ),
};

const never = () => () => {};
const hasId = () => new URLSearchParams(window.location.search).has("id");

/** The page that was asked for, before it is known who asks. The stored page has its address without the last slash. */
export function PageSkeleton() {
  const path = usePathname().replace(/\/$/, "");
  // Two pages share this address, and a stored page does not know its query: the shape of one upload comes with the script.
  const isOneUpload = useSyncExternalStore(never, hasId, () => false) && path === "/staff/bulk-uploads";
  return isOneUpload ? <UploadSkeleton /> : (PAGES[path] ?? LIST);
}
