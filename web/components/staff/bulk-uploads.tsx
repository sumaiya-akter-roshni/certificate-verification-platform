"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useEffect, useRef, useState, type DragEvent, type FormEvent, type ReactNode } from "react";
import { dhakaTime, formatDate, formatNumber } from "@/lib/format";
import {
  fileKind, getUpload, getUploadTemplate, listUploadProblems, listUploadRows, listUploads, MAX_UPLOAD_BYTES, uploadFile,
  type BulkUpload, type BulkUploadStatus, type PagedList, type RowProblem, type UploadRow,
} from "@/lib/staff-api";
import { useDownload } from "@/lib/use-download";
import { useLoad } from "@/lib/use-load";
import { invalid } from "./field";
import { LoadProblem, Loading } from "./load-state";
import { Message } from "./message";
import { Pager, readPage } from "./pager";

const PAGE = "/staff/bulk-uploads/";
/** Columns of numbers, right-aligned under their headings. */
const NUMBERS = new Set(["Row", "Rows", "Valid", "With problems", "GPA"]);
const CHOOSE = "Choose an .xlsx or .csv file.";
const TOO_LARGE = "The file is larger than 10 MB. Split it into smaller files.";

const STATUS_NAMES: Record<BulkUploadStatus, string> = {
  Validating: "Being checked",
  Previewed: "Checked",
  Importing: "Importing",
  Completed: "Imported",
  Failed: "Failed",
};

/** US-12: upload a filled-in template; every row is checked like a draft typed by hand, and nothing is saved as a draft yet. */
export function BulkUploads() {
  const id = useSearchParams().get("id") ?? "";
  // The key: nothing of one upload may stay on the page of the next one.
  return id ? <OneUpload key={id} id={id} /> : <UploadDesk />;
}

function UploadDesk() {
  const page = readPage(useSearchParams().get("page"));
  const { data, problem, reload } = useLoad(String(page), () => listUploads(page));
  const template = useDownload();

  return (
    <>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-4xl">Bulk upload</h1>
        <button type="button" disabled={template.isBusy} onClick={() => void template.download(getUploadTemplate, "certificate-upload-template.xlsx")} className="button-outline">
          {template.isBusy ? "Preparing…" : "Download the template (.xlsx)"}
        </button>
      </div>
      {template.error && <Message kind="error">{template.error}</Message>}
      <p className="mb-5 max-w-3xl text-muted">
        Fill in the template, one student a row, and upload it here. Every row is checked with the same rules as a draft typed by hand,
        so you see each problem with its row and column before anything is saved as a draft.
      </p>
      <UploadForm />

      <h2 className="mt-8 mb-3 text-2xl">Uploaded files</h2>
      {problem && <LoadProblem problem={problem} onRetry={reload} />}
      {!data && !problem && <Loading />}
      {data && <UploadList list={data} />}
      {data && <Pager list={data} pageLink={(target) => `${PAGE}?page=${target}`} />}
    </>
  );
}

function UploadForm() {
  const router = useRouter();
  const input = useRef<HTMLInputElement>(null);
  const [file, setFile] = useState<File>();
  const [error, setError] = useState<string>();
  const [isBusy, setBusy] = useState(false);
  const [isOver, setOver] = useState(false);

  const choose = (chosen: File | undefined) => {
    setFile(chosen);
    setError(undefined);
  };

  // After the state is drawn: while the file is sent, the field is disabled and cannot take the focus.
  useEffect(() => {
    if (error) {
      input.current?.focus();
    }
  }, [error]);

  const refuse = (message: string) => setError(message);

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (!file || !fileKind(file.name)) {
      return refuse(CHOOSE);
    }
    if (file.size > MAX_UPLOAD_BYTES) {
      return refuse(TOO_LARGE);
    }
    setBusy(true);
    const sent = await uploadFile(file);
    setBusy(false);
    if (sent.ok) {
      router.push(`${PAGE}?id=${encodeURIComponent(sent.value.id)}`);
    } else {
      refuse(sent.problem.errors.file?.join(" ") ?? sent.problem.message);
    }
  };

  const drop = (event: DragEvent) => {
    event.preventDefault();
    setOver(false);
    const dropped = event.dataTransfer.files[0];
    if (dropped) {
      choose(dropped);
      if (input.current) {
        input.current.files = event.dataTransfer.files; // so the field shows the dropped file, too
      }
    }
  };

  return (
    <form onSubmit={(event) => void submit(event)} noValidate aria-label="Upload a file" className="max-w-3xl rounded-xl border border-line bg-paper p-4">
      <div
        onDragOver={(event) => {
          event.preventDefault();
          setOver(true);
        }}
        onDragLeave={() => setOver(false)}
        onDrop={drop}
        className={`rounded-lg border-2 border-dashed p-5 text-center ${isOver ? "border-action bg-surface" : "border-line-strong"}`}
      >
        <p className="mb-3 font-medium">Drop the file here, or choose it</p>
        <label htmlFor="file" className="sr-only">File to check</label>
        <input
          ref={input} id="file" name="file" type="file" accept=".xlsx,.csv" disabled={isBusy}
          onChange={(event) => choose(event.target.files?.[0])}
          className="mx-auto block max-w-full text-sm file:mr-3 file:rounded-md file:border file:border-line-strong file:bg-white file:px-3 file:py-2 file:text-ink"
          {...invalid("file", error ? [error] : undefined)}
        />
        <p className="mt-3 text-sm text-muted">{file ? <span>{file.name}</span> : "An .xlsx or .csv file of up to 10 MB and 10,000 rows."}</p>
      </div>
      {error && <p id="file-error" className="mt-2 text-sm text-[#b42318]">{error}</p>}
      <button type="submit" disabled={isBusy} className="button mt-4">{isBusy ? "Checking…" : "Check the file"}</button>
    </form>
  );
}

function UploadList({ list }: { list: PagedList<BulkUpload> }) {
  if (list.items.length === 0) {
    return <p role="status" className="text-muted">No files uploaded yet.</p>;
  }
  return (
    <Table label="Uploads" headings={["File", "Uploaded", "By", "Rows", "Valid", "With problems", "Status"]}>
      {list.items.map((upload) => (
        <tr key={upload.id} className="border-b border-line align-top hover:bg-paper">
          <td className="px-3 py-2"><Link href={`${PAGE}?id=${encodeURIComponent(upload.id)}`} className="link break-all">{upload.fileName}</Link></td>
          <td className="px-3 py-2 whitespace-nowrap">{dhakaTime(upload.uploadedAt)}</td>
          <td className="px-3 py-2">{upload.uploadedBy ?? "No account"}</td>
          <td className="px-3 py-2 text-right">{formatNumber(upload.totalRows)}</td>
          <td className="px-3 py-2 text-right">{formatNumber(upload.validRows)}</td>
          <td className="px-3 py-2 text-right">{formatNumber(upload.invalidRows)}</td>
          <td className="px-3 py-2 whitespace-nowrap">{STATUS_NAMES[upload.status] ?? upload.status}</td>
        </tr>
      ))}
    </Table>
  );
}

function OneUpload({ id }: { id: string }) {
  const query = useSearchParams();
  const { data: upload, problem, reload } = useLoad(id, () => getUpload(id));

  if (problem?.status === 404) {
    return <NotFound />;
  }
  if (!upload) {
    return problem ? <LoadProblem problem={problem} onRetry={reload} /> : <Loading />;
  }

  const show = query.get("show") === "rows" || upload.invalidRows === 0 ? "rows" : "problems";
  const page = readPage(query.get("page"));
  const link = (target: "problems" | "rows", to = 1) =>
    `${PAGE}?${new URLSearchParams([["id", id], ...(target === "rows" ? [["show", "rows"]] : []), ...(to > 1 ? [["page", String(to)]] : [])])}`;

  return (
    <>
      <Link href={PAGE} className="link">All uploads</Link>
      <h1 className="mt-2 text-4xl break-all">{upload.fileName}</h1>
      <p className="mt-1 mb-5 text-muted">
        Uploaded by {upload.uploadedBy ?? "an account that was removed"} on {dhakaTime(upload.uploadedAt)}
        {" · "}<span className="font-medium text-ink">{STATUS_NAMES[upload.status] ?? upload.status}</span>
      </p>

      <dl className="mb-6 grid max-w-3xl grid-cols-3 gap-3">
        <Count label="Rows" value={upload.totalRows} />
        <Count label="Valid" value={upload.validRows} />
        <Count label="With problems" value={upload.invalidRows} />
      </dl>

      {upload.invalidRows === 0 ? (
        <Message kind="success">No problems: every row can become a draft.</Message>
      ) : (
        <nav aria-label="Show" className="mb-4 flex flex-wrap gap-1">
          {([["problems", `Rows with problems (${formatNumber(upload.invalidRows)})`], ["rows", `Valid rows (${formatNumber(upload.validRows)})`]] as const).map(([target, label]) => (
            <Link
              key={target} href={link(target)} aria-current={target === show ? "page" : undefined}
              className="rounded-md px-3 py-1.5 text-action hover:bg-surface aria-[current=page]:bg-action aria-[current=page]:text-white"
            >
              {label}
            </Link>
          ))}
        </nav>
      )}
      {show === "problems" ? <Problems id={id} page={page} pageLink={(to) => link("problems", to)} /> : <Rows id={id} page={page} pageLink={(to) => link("rows", to)} />}
    </>
  );
}

function Problems({ id, page, pageLink }: { id: string; page: number; pageLink: (page: number) => string }) {
  const { data, problem, reload } = useLoad(`${id}/errors/${page}`, () => listUploadProblems(id, page));
  if (!data) {
    return problem ? <LoadProblem problem={problem} onRetry={reload} /> : <Loading />;
  }
  return (
    <>
      <Table label="Problems" headings={["Row", "Column", "Problem"]}>
        {data.items.map((mistake: RowProblem, index) => (
          <tr key={`${mistake.rowNumber}-${index}`} className="border-b border-line align-top hover:bg-paper">
            <td className="px-3 py-2 text-right">{mistake.rowNumber}</td>
            <td className="px-3 py-2">{mistake.column}</td>
            <td className="px-3 py-2">{mistake.message}</td>
          </tr>
        ))}
      </Table>
      <Pager list={data} pageLink={pageLink} />
    </>
  );
}

function Rows({ id, page, pageLink }: { id: string; page: number; pageLink: (page: number) => string }) {
  const { data, problem, reload } = useLoad(`${id}/rows/${page}`, () => listUploadRows(id, page));
  if (!data) {
    return problem ? <LoadProblem problem={problem} onRetry={reload} /> : <Loading />;
  }
  if (data.items.length === 0) {
    return <p role="status" className="text-muted">No row can become a draft yet.</p>;
  }
  return (
    <>
      <Table label="Valid rows" headings={["Row", "Exam", "Institute", "Roll", "Registration no.", "Group", "GPA", "Student", "Date of birth"]}>
        {data.items.map((row: UploadRow) => (
          <tr key={row.rowNumber} className="border-b border-line align-top hover:bg-paper">
            <td className="px-3 py-2 text-right">{row.rowNumber}</td>
            <td className="px-3 py-2 whitespace-nowrap">{row.exam}</td>
            <td className="min-w-56 px-3 py-2">{row.institution} ({row.eiin})</td>
            <td className="px-3 py-2">{row.rollNo}</td>
            <td className="px-3 py-2">{row.registrationNo}</td>
            <td className="px-3 py-2">{row.studentGroup === "BusinessStudies" ? "Business Studies" : row.studentGroup}</td>
            <td className="px-3 py-2 text-right">{row.gpa.toFixed(2)}</td>
            <td className="px-3 py-2">{row.studentName}</td>
            <td className="px-3 py-2 whitespace-nowrap">{formatDate(row.dateOfBirth)}</td>
          </tr>
        ))}
      </Table>
      <Pager list={data} pageLink={pageLink} />
    </>
  );
}

const Count = ({ label, value }: { label: string; value: number }) => (
  <div className="rounded-xl border border-line p-3">
    <dt className="text-sm text-muted">{label}</dt>
    <dd className="text-2xl font-medium">{formatNumber(value)}</dd>
  </div>
);

function Table({ label, headings, children }: { label: string; headings: string[]; children: ReactNode }) {
  return (
    <div role="region" aria-label={label} tabIndex={0} className="overflow-x-auto">
      <table className="w-full border-collapse text-left align-top">
        <thead>
          <tr className="border-b border-line-strong">
            {headings.map((heading) => (
              <th key={heading} scope="col" className={`px-3 py-2.5 text-sm font-medium whitespace-nowrap text-muted ${NUMBERS.has(heading) ? "text-right" : ""}`}>{heading}</th>
            ))}
          </tr>
        </thead>
        <tbody>{children}</tbody>
      </table>
    </div>
  );
}

const NotFound = () => (
  <>
    <h1 className="mb-3 text-4xl">This upload does not exist</h1>
    <Link href={PAGE} className="link">All uploads</Link>
  </>
);
