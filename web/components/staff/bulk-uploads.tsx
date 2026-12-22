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
import { LoadProblem, Loading } from "./load-state";
import { Message } from "./message";
import { Pager, readPage } from "./pager";

const PAGE = "/staff/bulk-uploads/";
/** Columns of numbers, right-aligned under their headings. */
const NUMBERS = new Set(["Row", "Rows", "Valid", "With problems", "GPA"]);
const CHOOSE = "Choose an .xlsx or .csv file.";
const TOO_LARGE = "The file is larger than 10 MB. Split it into smaller files.";
/** An address with a page past the end of its list. */
const NOTHING_HERE = "There is nothing on this page.";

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
  const isSending = useRef(false);
  const isShown = useRef(true);
  const [file, setFile] = useState<File>();
  // A new object for each refusal, so the same message twice moves the focus again.
  const [error, setError] = useState<{ text: string }>();
  const [isBusy, setBusy] = useState(false);
  const [isOver, setOver] = useState(false);

  useEffect(() => {
    isShown.current = true;
    // A file dropped beside the drop zone would make the browser leave the page to open it.
    const keepPage = (event: globalThis.DragEvent) => {
      if (!event.defaultPrevented && event.dataTransfer?.types.includes("Files")) {
        event.preventDefault();
        event.dataTransfer.dropEffect = "none";
      }
    };
    window.addEventListener("dragover", keepPage);
    window.addEventListener("drop", keepPage);
    return () => {
      isShown.current = false;
      window.removeEventListener("dragover", keepPage);
      window.removeEventListener("drop", keepPage);
    };
  }, []);

  // After the state is drawn: while the file is sent, the field is disabled and cannot take the focus.
  useEffect(() => {
    if (error) {
      input.current?.focus();
    }
  }, [error]);

  const choose = (chosen: File | undefined) => {
    setFile(chosen);
    setError(undefined);
  };
  const refuse = (text: string) => setError({ text });

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    // A second press before the busy button is drawn, Enter twice for example, must not send the file again.
    if (isSending.current) {
      return;
    }
    if (!file || !fileKind(file.name)) {
      return refuse(CHOOSE);
    }
    if (file.size > MAX_UPLOAD_BYTES) {
      return refuse(TOO_LARGE);
    }
    isSending.current = true;
    setBusy(true);
    const sent = await uploadFile(file);
    if (!isShown.current) {
      return; // the Issuer went to another page meanwhile; the upload is in the list
    }
    if (sent.ok) {
      router.push(`${PAGE}?id=${encodeURIComponent(sent.value.id)}`); // stays busy until the upload's page opens
      return;
    }
    isSending.current = false;
    setBusy(false);
    refuse(sent.problem.errors.file?.join(" ") ?? sent.problem.message);
  };

  const drop = (event: DragEvent) => {
    event.preventDefault();
    setOver(false);
    const dropped = event.dataTransfer.files[0];
    if (!dropped || isSending.current) {
      return;
    }
    choose(dropped);
    if (input.current) {
      const one = new DataTransfer();
      one.items.add(dropped);
      input.current.files = one.files; // the field shows the dropped file, and only that one
    }
  };

  return (
    <form onSubmit={(event) => void submit(event)} noValidate aria-label="Upload a file" className="max-w-3xl rounded-xl border border-line bg-paper p-4">
      <div
        onDragOver={(event) => {
          event.preventDefault();
          event.dataTransfer.dropEffect = "copy";
          setOver(true);
        }}
        onDragLeave={(event) => {
          if (!event.currentTarget.contains(event.relatedTarget as Node | null)) {
            setOver(false); // not when the pointer only moves onto the text inside
          }
        }}
        onDrop={drop}
        className={`rounded-lg border-2 border-dashed p-5 text-center ${isOver ? "border-action bg-surface" : "border-line-strong"}`}
      >
        <label htmlFor="file" className="mb-3 block font-medium">Drop the file here, or choose it</label>
        <input
          ref={input} id="file" name="file" type="file" accept=".xlsx,.csv" disabled={isBusy}
          onChange={(event) => choose(event.target.files?.[0])}
          aria-invalid={error ? true : undefined}
          aria-describedby={error ? "file-error file-hint" : "file-hint"}
          className="mx-auto block max-w-full text-sm file:mr-3 file:rounded-md file:border file:border-line-strong file:bg-white file:px-3 file:py-2 file:text-ink"
        />
        <p id="file-hint" className="mt-3 text-sm break-all text-muted">{file ? <bdi>{file.name}</bdi> : "An .xlsx or .csv file of up to 10 MB and 10,000 rows."}</p>
      </div>
      {error && <p id="file-error" className="mt-2 text-sm text-[#b42318]">{error.text}</p>}
      <button type="submit" disabled={isBusy} className="button mt-4">{isBusy ? "Checking…" : "Check the file"}</button>
      <p role="status" className="sr-only">{isBusy ? "Checking the file…" : ""}</p>
    </form>
  );
}

function UploadList({ list }: { list: PagedList<BulkUpload> }) {
  if (list.items.length === 0) {
    return <p role="status" className="text-muted">{list.totalCount === 0 ? "No files uploaded yet." : NOTHING_HERE}</p>;
  }
  return (
    <Table label="Uploads" headings={["File", "Uploaded", "By", "Rows", "Valid", "With problems", "Status"]}>
      {list.items.map((upload) => (
        <tr key={upload.id} className="border-b border-line align-top hover:bg-paper">
          <td className="px-3 py-2"><Link href={`${PAGE}?id=${encodeURIComponent(upload.id)}`} className="link break-all"><bdi>{upload.fileName}</bdi></Link></td>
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
      <h1 className="mt-2 text-4xl break-all"><bdi>{upload.fileName}</bdi></h1>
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
        upload.totalRows > 0 && <Message kind="success">No problems: every row can become a draft.</Message>
      ) : (
        <nav aria-label="Rows to show" className="mb-4 flex flex-wrap gap-1">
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
      {data.items.length === 0 ? (
        <p role="status" className="text-muted">{NOTHING_HERE}</p>
      ) : (
        <Table label="Problems" headings={["Row", "Column", "Problem"]}>
          {data.items.map((mistake: RowProblem, index) => (
            <tr key={`${mistake.rowNumber}-${mistake.column}-${index}`} className="border-b border-line align-top hover:bg-paper">
              <td className="px-3 py-2 text-right">{mistake.rowNumber}</td>
              <td className="px-3 py-2">{mistake.column}</td>
              <td className="max-w-xl px-3 py-2 break-words">{mistake.message}</td>
            </tr>
          ))}
        </Table>
      )}
      <Pager list={data} pageLink={pageLink} />
    </>
  );
}

function Rows({ id, page, pageLink }: { id: string; page: number; pageLink: (page: number) => string }) {
  const { data, problem, reload } = useLoad(`${id}/rows/${page}`, () => listUploadRows(id, page));
  if (!data) {
    return problem ? <LoadProblem problem={problem} onRetry={reload} /> : <Loading />;
  }
  if (data.totalCount === 0) {
    return <p role="status" className="text-muted">No row can become a draft yet.</p>;
  }
  if (data.items.length === 0) {
    return (
      <>
        <p role="status" className="text-muted">{NOTHING_HERE}</p>
        <Pager list={data} pageLink={pageLink} />
      </>
    );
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
