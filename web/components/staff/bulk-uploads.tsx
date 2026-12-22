"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useEffect, useRef, useState, type DragEvent, type FormEvent, type ReactNode } from "react";
import { dhakaTime, formatDate, formatNumber } from "@/lib/format";
import {
  fileKind, getUpload, getUploadErrorReport, getUploadTemplate, importUpload, listUploadProblems, listUploadRows, listUploads, MAX_UPLOAD_BYTES,
  submitUpload, uploadFile, type BulkUpload, type BulkUploadStatus, type PagedList, type RowProblem, type UploadRow,
} from "@/lib/staff-api";
import type { Problem } from "@/lib/problem";
import { useDownload } from "@/lib/use-download";
import { useLoad } from "@/lib/use-load";
import { LoadProblem, Loading } from "./load-state";
import { Message } from "./message";
import { Pager, readPage } from "./pager";
import { useStaff } from "./staff-frame";

const PAGE = "/staff/bulk-uploads/";
/** Columns of numbers, right-aligned under their headings. */
const NUMBERS = new Set(["Row", "Rows", "Valid", "With problems", "Drafts", "GPA"]);
const CHOOSE = "Choose an .xlsx or .csv file.";
const TOO_LARGE = "The file is larger than 10 MB. Split it into smaller files.";
/** An address with a page past the end of its list. */
const NOTHING_HERE = "There is nothing on this page.";
/** How often the page asks for the counts while the drafts are made. */
const PROGRESS_EVERY_MS = 1500;
/** Failed looks at the counts in a row before the page stops asking and says so. */
const LOOKS_BEFORE_STOPPING = 3;

const STATUS_NAMES: Record<BulkUploadStatus, string> = {
  Validating: "Being checked",
  Previewed: "Checked",
  Importing: "Importing",
  Completed: "Imported",
  Failed: "Import stopped",
};

const count = (n: number, one: string, many: string) => `${formatNumber(n)} ${n === 1 ? one : many}`;
const drafts = (n: number) => count(n, "draft", "drafts");
/** The name of the upload without its extension, as the API names its error report. */
const reportName = (fileName: string) => `${fileName.replace(/\.(xlsx|csv)$/i, "") || "upload"}-errors.csv`;

/**
 * US-12: upload a filled-in template; every row is checked like a draft typed by hand, and nothing is saved as a draft yet.
 * US-13: the Issuer who uploaded it makes drafts of its valid rows, follows the import and sends the drafts for approval.
 */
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
    <Table label="Uploads" headings={["File", "Uploaded", "By", "Rows", "Valid", "With problems", "Drafts", "Status"]}>
      {list.items.map((upload) => (
        <tr key={upload.id} className="border-b border-line align-top hover:bg-paper">
          <td className="px-3 py-2"><Link href={`${PAGE}?id=${encodeURIComponent(upload.id)}`} className="link break-all"><bdi>{upload.fileName}</bdi></Link></td>
          <td className="px-3 py-2 whitespace-nowrap">{dhakaTime(upload.uploadedAt)}</td>
          <td className="px-3 py-2">{upload.uploadedBy ?? "No account"}</td>
          <td className="px-3 py-2 text-right">{formatNumber(upload.totalRows)}</td>
          <td className="px-3 py-2 text-right">{formatNumber(upload.validRows)}</td>
          <td className="px-3 py-2 text-right">{formatNumber(upload.invalidRows)}</td>
          <td className="px-3 py-2 text-right">{formatNumber(upload.importedRows)}</td>
          <td className="px-3 py-2 whitespace-nowrap">{STATUS_NAMES[upload.status] ?? upload.status}</td>
        </tr>
      ))}
    </Table>
  );
}

function OneUpload({ id }: { id: string }) {
  const query = useSearchParams();
  const { data: loaded, problem, reload } = useLoad(id, () => getUpload(id));
  // The upload as the import last told it: the answer of a button, then the counts asked for while it runs.
  const [latest, setLatest] = useState<BulkUpload>();
  const [failedLooks, setFailedLooks] = useState(0);
  const [lookProblem, setLookProblem] = useState<Problem>();
  const upload = latest ?? loaded;
  const isFollowing = upload?.status === "Importing" && !lookProblem;

  useEffect(() => {
    if (!isFollowing) {
      return;
    }
    let isCurrent = true;
    const timer = window.setTimeout(() => {
      void getUpload(id).then((result) => {
        if (!isCurrent) {
          return;
        }
        if (result.ok) {
          setFailedLooks(0);
          setLatest(result.value);
        } else if (failedLooks + 1 >= LOOKS_BEFORE_STOPPING || result.problem.status === 403 || result.problem.status === 404) {
          setLookProblem(result.problem); // the page stops asking until the person asks again
        } else {
          setFailedLooks(failedLooks + 1); // the same wait, then the next look
        }
      });
    }, PROGRESS_EVERY_MS);
    return () => {
      isCurrent = false;
      window.clearTimeout(timer);
    };
  }, [id, isFollowing, upload, failedLooks]);

  if (problem?.status === 404 && !upload) {
    return <NotFound />;
  }
  if (!upload) {
    return problem ? <LoadProblem problem={problem} onRetry={reload} /> : <Loading />;
  }

  const problems = upload.invalidRows + upload.skippedRows;
  const show = query.get("show") === "rows" || problems === 0 ? "rows" : "problems";
  const page = readPage(query.get("page"));
  const link = (target: "problems" | "rows", to = 1) =>
    `${PAGE}?${new URLSearchParams([["id", id], ...(target === "rows" ? [["show", "rows"]] : []), ...(to > 1 ? [["page", String(to)]] : [])])}`;
  const hasImport = upload.status === "Importing" || upload.status === "Completed" || upload.status === "Failed";
  // The lists are loaded again when an import ends, which removed valid rows and added the reasons of skipped ones,
  // and not at every look at the counts.
  const listVersion = upload.status === "Completed" || upload.status === "Failed" ? upload.status : "open";
  // Said once when the import starts or ends while the page is open, never at every look.
  const news = latest && loaded && latest.status !== loaded.status ? importNews(latest) : "";

  return (
    <>
      <p role="status" className="sr-only">{news}</p>
      <Link href={PAGE} className="link">All uploads</Link>
      <h1 className="mt-2 text-4xl break-all"><bdi>{upload.fileName}</bdi></h1>
      <p className="mt-1 mb-5 text-muted">
        Uploaded by {upload.uploadedBy ?? "an account that was removed"} on {dhakaTime(upload.uploadedAt)}
        {" · "}<span className="font-medium text-ink">{STATUS_NAMES[upload.status] ?? upload.status}</span>
      </p>

      <dl className={`mb-6 grid max-w-4xl grid-cols-2 gap-3 ${hasImport ? "sm:grid-cols-3 lg:grid-cols-5" : "sm:grid-cols-3"}`}>
        <Count label="Rows" value={upload.totalRows} />
        <Count label="Valid" value={upload.validRows} />
        <Count label="With problems" value={upload.invalidRows} />
        {hasImport && <Count label="Drafts made" value={upload.importedRows} />}
        {hasImport && <Count label="Skipped" value={upload.skippedRows} />}
      </dl>

      {lookProblem && (
        <div className="mb-6 max-w-3xl">
          <Message kind="error">{`The counts could not be loaded: ${lookProblem.message}`}</Message>
          <button
            type="button" className="button-outline"
            onClick={() => {
              setFailedLooks(0);
              setLookProblem(undefined);
            }}
          >
            Check again
          </button>
        </div>
      )}
      <ImportPanel upload={upload} onChange={setLatest} />

      {problems === 0 ? (
        upload.totalRows > 0 && upload.status === "Previewed" && <Message kind="success">No problems: every row can become a draft.</Message>
      ) : (
        <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
          <nav aria-label="Rows to show" className="flex flex-wrap gap-1">
            {([["problems", `Rows with problems (${formatNumber(problems)})`], ["rows", `Valid rows (${formatNumber(upload.validRows)})`]] as const).map(([target, label]) => (
              <Link
                key={target} href={link(target)} aria-current={target === show ? "page" : undefined}
                className="rounded-md px-3 py-1.5 text-action hover:bg-surface aria-[current=page]:bg-action aria-[current=page]:text-white"
              >
                {label}
              </Link>
            ))}
          </nav>
          <ReportButton upload={upload} />
        </div>
      )}
      {show === "problems"
        ? <Problems key={listVersion} id={id} page={page} pageLink={(to) => link("problems", to)} />
        : <Rows key={listVersion} id={id} page={page} upload={upload} pageLink={(to) => link("rows", to)} />}
    </>
  );
}

function importNews(upload: BulkUpload) {
  switch (upload.status) {
    case "Importing":
      return "The drafts are being made.";
    case "Completed":
      return `${drafts(upload.importedRows)} made.`;
    case "Failed":
      return "The import stopped on an error.";
    default:
      return "";
  }
}

/** The reasons of the preview and of the import as a CSV file for Excel. */
function ReportButton({ upload }: { upload: BulkUpload }) {
  const report = useDownload();
  return (
    <div>
      <button
        type="button" disabled={report.isBusy} className="button-outline"
        onClick={() => void report.download(() => getUploadErrorReport(upload.id), reportName(upload.fileName))}
      >
        {report.isBusy ? "Preparing…" : "Download the reasons (.csv)"}
      </button>
      {report.error && <p role="alert" className="mt-1 text-sm text-[#b42318]">{report.error}</p>}
    </div>
  );
}

/**
 * What can be done with the valid rows now: make drafts of them (only the uploader), follow the import, then send the
 * drafts for approval. A button works once while its request is on its way, also when it is pressed twice. After a
 * button, the focus goes to this section, because the button itself is gone.
 */
function ImportPanel({ upload, onChange }: { upload: BulkUpload; onChange: (upload: BulkUpload) => void }) {
  const me = useStaff();
  const panel = useRef<HTMLElement>(null);
  const [error, setError] = useState("");
  const [isStarting, setIsStarting] = useState(false);
  const isRunning = useRef(false);
  const isMine = upload.uploadedById === me.id;

  const start = async () => {
    if (isRunning.current) {
      return;
    }
    isRunning.current = true;
    setIsStarting(true);
    setError("");
    try {
      const result = await importUpload(upload.id);
      if (result.ok) {
        onChange(result.value);
        panel.current?.focus();
        return;
      }
      setError(result.problem.message);
      if (result.problem.status === 409) {
        // Started in another tab, or finished: show the file as it is now.
        const now = await getUpload(upload.id);
        if (now.ok) {
          onChange(now.value);
        }
      }
    } finally {
      isRunning.current = false;
      setIsStarting(false);
    }
  };

  if (upload.status === "Previewed" && upload.validRows === 0) {
    return null;
  }
  if (upload.status === "Previewed" && !isMine) {
    return <p className="mb-6 max-w-3xl text-muted">Only {upload.uploadedBy ?? "the person who uploaded it"} can make drafts of this file.</p>;
  }
  if (upload.status === "Validating") {
    return null;
  }
  const startButton = (label: string) => (
    <button type="button" onClick={() => void start()} disabled={isStarting} className="button">
      {isStarting ? "Starting…" : label}
    </button>
  );
  const done = upload.importedRows + upload.skippedRows;
  const rows = count(upload.validRows, "row", "rows");

  return (
    <section
      ref={panel} tabIndex={-1} aria-label="Import"
      className={`mb-6 max-w-3xl outline-none ${upload.status === "Previewed" ? "rounded-xl border border-line p-4" : ""}`}
    >
      {error && <Message kind="error">{error}</Message>}
      {upload.status === "Previewed" && (
        <>
          <p className="mb-3">
            Make a draft of each valid row. {upload.invalidRows > 0 && "Rows with problems are left out: correct them in the file and upload it again. "}
            The drafts can still be checked and edited before they are sent for approval.
          </p>
          {startButton(`Make ${drafts(upload.validRows)}`)}
        </>
      )}
      {upload.status === "Importing" && (
        <>
          <progress
            aria-label="Import progress" aria-valuetext={`${formatNumber(done)} of ${rows}`}
            max={Math.max(upload.validRows, 1)} value={done} className="h-3 w-full accent-[var(--color-action)]"
          />
          <p className="mt-1 text-muted">Making drafts: {formatNumber(done)} of {rows}…</p>
        </>
      )}
      {upload.status === "Completed" && <Imported upload={upload} isMine={isMine} onSent={() => panel.current?.focus()} />}
      {upload.status === "Failed" && (
        <>
          <Message kind="error">
            {upload.importedRows === 0
              ? "The import stopped on an error before any draft was made. Start it again."
              : `The import stopped on an error. ${drafts(upload.importedRows)} made so far ${upload.importedRows === 1 ? "is" : "are"} kept; start it again to make the others.`}
          </Message>
          {isMine && startButton("Start the import again")}
        </>
      )}
    </section>
  );
}

function Imported({ upload, isMine, onSent }: { upload: BulkUpload; isMine: boolean; onSent: () => void }) {
  const [sent, setSent] = useState<number>();
  const [error, setError] = useState("");
  const [isSending, setIsSending] = useState(false);
  const isRunning = useRef(false);

  const send = async () => {
    if (isRunning.current) {
      return;
    }
    isRunning.current = true;
    setIsSending(true);
    setError("");
    try {
      const result = await submitUpload(upload.id);
      if (result.ok) {
        setSent(result.value);
        onSent();
      } else {
        setError(result.problem.message);
      }
    } finally {
      isRunning.current = false;
      setIsSending(false);
    }
  };

  const skipped = upload.skippedRows;
  return (
    <>
      {/* The lasting line of the page says this when the import ends while the page is open. */}
      <Message kind="success" isLive={false}>
        {drafts(upload.importedRows)} made.
        {skipped > 0 && ` ${count(skipped, "row was", "rows were")} skipped: ${skipped === 1 ? "its reason is" : "their reasons are"} below.`}
      </Message>
      {error && <Message kind="error">{error}</Message>}
      {/* On the page before the answer, so the answer is read out. */}
      <div role="status">
        {sent !== undefined && (sent > 0 ? (
          <Message kind="success" isLive={false}>
            {drafts(sent)} sent for approval.{" "}
            <Link href="/staff/certificates/?status=PendingApproval" className="link">See them in the list of certificates</Link>
          </Message>
        ) : (
          <Message kind="warning" isLive={false}>No draft of this file was left to send.</Message>
        ))}
      </div>
      {sent === undefined && isMine && upload.importedRows > 0 && (
        <button type="button" onClick={() => void send()} disabled={isSending} className="button">
          {isSending ? "Sending…" : "Send the drafts for approval"}
        </button>
      )}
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

function Rows({ id, page, upload, pageLink }: { id: string; page: number; upload: BulkUpload; pageLink: (page: number) => string }) {
  const { data, problem, reload } = useLoad(`${id}/rows/${page}`, () => listUploadRows(id, page));
  if (!data) {
    return problem ? <LoadProblem problem={problem} onRetry={reload} /> : <Loading />;
  }
  if (data.totalCount === 0) {
    const imported = upload.status === "Completed" && upload.skippedRows === 0
      ? "Every valid row is a draft now."
      : "Every valid row is a draft now, or skipped with its reason under Rows with problems.";
    return <p role="status" className="text-muted">{upload.importedRows + upload.skippedRows > 0 ? imported : "No row can become a draft yet."}</p>;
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
