import type { VerifyResult } from "./api";
import { noAnswer, readProblem, type Problem } from "./problem";
import { SignedOutError, staffFetch } from "./session";

/** The staff endpoints (docs/05_API_Design.md). The API checks the role and every rule; pages only show the answer. */

export type Role = "SuperAdmin" | "Issuer" | "Approver" | "Auditor";
export type CertificateStatus = "Draft" | "PendingApproval" | "Issued" | "Revoked";

export interface StaffProfile {
  id: string;
  fullName: string;
  email: string;
  roles: Role[];
}

export interface PagedList<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface CertificateRow {
  id: string;
  certificateNo?: string;
  status: CertificateStatus;
  examName: string;
  rollNo: string;
  studentName: string;
  institutionName: string;
  gpa: number;
  createdByName: string;
  createdAt: string;
  submittedAt?: string;
}

export interface DraftFields {
  examId: string | null;
  institutionId: string | null;
  rollNo: string;
  registrationNo: string;
  studentGroup: string;
  gpa: number | null;
  studentName: string;
  fatherName: string;
  motherName: string;
  dateOfBirth: string | null;
}

export interface Certificate extends DraftFields {
  id: string;
  certificateNo?: string;
  status: CertificateStatus;
  examName: string;
  institutionId: string;
  institutionName: string;
  eiin: string;
  gpa: number;
  dateOfBirth: string;
  rejectionReason?: string;
  createdById: string;
  createdByName: string;
  createdAt: string;
  submittedAt?: string;
  issuedAt?: string;
  approvedByName?: string;
  keyId?: string;
}

/** A certificate and its ETag, which an edit sends back so nobody overwrites a newer version. */
export interface LoadedCertificate {
  certificate: Certificate;
  etag: string;
}

export interface HistoryItem {
  occurredAt: string;
  userName?: string | null;
  action: string;
  details?: Record<string, unknown> | null;
}

export interface AuditEntry extends HistoryItem {
  id: number;
  userEmail?: string | null;
  entityType: string;
  entityId?: string | null;
  certificateNo?: string | null;
  ipAddress?: string | null;
}

export type VerificationMethod = "Qr" | "CertificateNo" | "RollSearch";

export interface DashboardSummary {
  certificates: { draft: number; pendingApproval: number; issued: number; revoked: number };
  /** Public checks of the last 7 days. */
  verifications: { authentic: number; revoked: number; tampered: number; invalid: number };
  recentVerifications: { verifiedAt: string; result: VerifyResult; method: VerificationMethod; certificateNo?: string | null }[];
  ledger: { status: LedgerHealth["status"]; checkedAt?: string | null };
}

export interface StaffMember {
  id: string;
  fullName: string;
  email: string;
  roles: Role[];
  state: "Invited" | "Active" | "Off";
  lastLoginAt?: string | null;
}

/** The token sets the password of the invited person, once. The API never shows it again. */
export interface Invite {
  id: string;
  inviteToken: string;
  expiresAt: string;
}

export interface Institution {
  id: string;
  eiin: string;
  name: string;
  district: string;
  isActive: boolean;
}

export interface ExamOption {
  id: string;
  year: number;
  displayName: string;
}

export interface InstitutionOption {
  id: string;
  eiin: string;
  name: string;
}

export interface LedgerHealth {
  status: "NotChecked" | "Healthy" | "Broken";
  checkedAt?: string;
  entriesChecked: number;
  brokenSequence?: number;
  problem?: string;
}

export type BulkUploadStatus = "Validating" | "Previewed" | "Importing" | "Completed" | "Failed";

/**
 * One uploaded file and what the check found (US-12). While it is imported (US-13), importedRows and skippedRows grow
 * to validRows together.
 */
export interface BulkUpload {
  id: string;
  fileName: string;
  status: BulkUploadStatus;
  totalRows: number;
  validRows: number;
  invalidRows: number;
  importedRows: number;
  skippedRows: number;
  uploadedAt: string;
  completedAt?: string | null;
  uploadedById: string;
  uploadedBy?: string | null;
}

/** One wrong cell. The row number counts as in Excel: the headings are row 1. The column is the heading of the file. */
export type BatchApprovalStatus = "Approving" | "Completed" | "Failed";

/**
 * One "approve all" of an uploaded file (US-14). While it runs, approvedRows grows to totalRows; skippedRows are the
 * waiting certificates that the Approver created, which they may not approve.
 */
export interface BatchApproval {
  id: string;
  bulkUploadId: string;
  status: BatchApprovalStatus;
  totalRows: number;
  approvedRows: number;
  skippedRows: number;
  startedAt: string;
  completedAt: string | null;
  approverId: string;
  approver: string | null;
}

/** An uploaded file with certificates waiting for approval. ownRows: the ones the reader created. approval: its newest "approve all". */
export interface Batch {
  id: string;
  fileName: string;
  uploadedBy: string | null;
  uploadedAt: string;
  pendingRows: number;
  ownRows: number;
  approval: BatchApproval | null;
}

export interface RowProblem {
  rowNumber: number;
  column: string;
  message: string;
}

/** A row that can become a draft, with the names of its exam and institute. */
export interface UploadRow {
  rowNumber: number;
  exam: string;
  eiin: string;
  institution: string;
  rollNo: string;
  registrationNo: string;
  studentGroup: string;
  gpa: number;
  studentName: string;
  fatherName: string;
  motherName: string;
  dateOfBirth: string;
}

export const PAGE_SIZE = 20;

export type Result<T> = { ok: true; value: T } | { ok: false; problem: Problem };

export const getProfile = () => read<StaffProfile>("/me");

/** `filters`: status, search, examId and institutionId, as they stand in the address of the page. */
export const listCertificates = (filters: URLSearchParams, page: number, pageSize = PAGE_SIZE) =>
  read<PagedList<CertificateRow>>(`/certificates?${new URLSearchParams([["page", String(page)], ["pageSize", String(pageSize)], ...filters])}`);

export const getDashboard = () => read<DashboardSummary>("/dashboard/summary");

export const getCertificate = (id: string) =>
  call<LoadedCertificate>(certificatePath(id), {}, async (response) => ({
    certificate: (await response.json()) as Certificate,
    etag: response.headers.get("ETag") ?? "",
  }));

/** The dropdowns of the draft form and the search. Institutes: the first 100 by name, until search while typing is built. */
export async function getDraftOptions(): Promise<Result<{ exams: ExamOption[]; institutions: InstitutionOption[] }>> {
  const [exams, institutions] = await Promise.all([
    listExams(),
    read<PagedList<InstitutionOption>>("/institutions?pageSize=100"),
  ]);
  if (!exams.ok) {
    return exams;
  }
  return institutions.ok ? { ok: true, value: { exams: exams.value, institutions: institutions.value.items } } : institutions;
}

export const createDraft = (draft: DraftFields) => call("/certificates", json("POST", draft), async (r) => ((await r.json()) as { id: string }).id);

/** Gives the new ETag. */
export const updateDraft = (id: string, etag: string, draft: DraftFields) =>
  call(certificatePath(id), json("PUT", draft, { "If-Match": etag }), async (r) => r.headers.get("ETag") ?? "");

export const deleteDraft = (id: string) => call(certificatePath(id), { method: "DELETE" }, nothing);
export const submitDraft = (id: string) => call(certificatePath(id, "/submit"), { method: "POST" }, nothing);
export const approve = (id: string) => call(certificatePath(id, "/approve"), { method: "POST" }, nothing);
export const reject = (id: string, reason: string) => call(certificatePath(id, "/reject"), json("POST", { reason }), nothing);
export const revoke = (id: string, reason: string, confirmCertificateNo: string) =>
  call(certificatePath(id, "/revoke"), json("POST", { reason, confirmCertificateNo }), nothing);

export const getHistory = (id: string) => read<HistoryItem[]>(certificatePath(id, "/history"));

export const getQrImage = (id: string, size: number) => call(certificatePath(id, `/qr.png?size=${size}`), {}, (r) => r.blob());
export const getPdf = (id: string) => call(certificatePath(id, "/certificate.pdf"), {}, (r) => r.blob());

export const getLedgerHealth = () => read<LedgerHealth>("/ledger/health");
export const checkLedger = () => call("/ledger/check", { method: "POST" }, async (r) => (await r.json()) as LedgerHealth);

/** `filters`: user, action, from, to and certificateNo, as they stand in the address of the page. */
export const listAuditEntries = (filters: URLSearchParams, page: number) =>
  read<PagedList<AuditEntry>>(`/audit-logs?${new URLSearchParams([...filters, ["page", String(page)], ["pageSize", String(PAGE_SIZE)]])}`);

export const getAuditCsv = (filters: URLSearchParams) => call(`/audit-logs.csv?${filters}`, {}, (r) => r.blob());
export const getUploadTemplate = () => call("/bulk-uploads/template", {}, (r) => r.blob());
/**
 * The file is the whole body. Its type comes from its name, because Windows calls a .csv file an Excel file.
 * It is read into memory first (10 MB at most): a file that was moved or changed after it was chosen fails here,
 * with a message, and not as a network error. (Playwright's WebKit also shows a test only such a body.)
 */
export async function uploadFile(file: File): Promise<Result<BulkUpload>> {
  let body: ArrayBuffer;
  try {
    body = await file.arrayBuffer();
  } catch {
    return { ok: false, problem: { status: 0, code: "", message: "The file could not be read. Choose it again.", errors: {} } };
  }
  return call(
    `/bulk-uploads?${new URLSearchParams({ fileName: file.name })}`,
    { method: "POST", headers: { "Content-Type": UPLOAD_TYPES[fileKind(file.name) ?? ""] ?? "application/octet-stream" }, body },
    async (r) => (await r.json()) as BulkUpload,
  );
}
export const listUploads = (page: number) => read<PagedList<BulkUpload>>(`/bulk-uploads?page=${page}&pageSize=${PAGE_SIZE}`);
export const getUpload = (id: string) => read<BulkUpload>(uploadPath(id));
export const listUploadProblems = (id: string, page: number) => read<PagedList<RowProblem>>(uploadPath(id, `/errors?page=${page}&pageSize=${PAGE_SIZE}`));
export const listUploadRows = (id: string, page: number) => read<PagedList<UploadRow>>(uploadPath(id, `/rows?page=${page}&pageSize=${PAGE_SIZE}`));
export const getUploadErrorReport = (id: string) => call(uploadPath(id, "/errors.csv"), {}, (r) => r.blob());
/** Starts the import; the answer is the upload as it starts. */
export const importUpload = (id: string) => call(uploadPath(id, "/import"), { method: "POST" }, async (r) => (await r.json()) as BulkUpload);
export const listBatches = (page: number) => read<PagedList<Batch>>(`/bulk-uploads/batches?page=${page}&pageSize=${PAGE_SIZE}`);
/** Starts "approve all"; the answer is the approval as it starts. */
export const approveBatch = (id: string) => call(uploadPath(id, "/approve"), { method: "POST" }, async (r) => (await r.json()) as BatchApproval);
export const getBatchApproval = (id: string) => read<BatchApproval>(uploadPath(id, "/approval"));
/** Sends every draft of a finished import for approval; the answer is how many were sent. */
export const submitUpload = (id: string) =>
  call(uploadPath(id, "/submit"), { method: "POST" }, async (r) => ((await r.json()) as { submitted: number }).submitted);

/** The kinds of file the API reads, by the end of the name; anything else is undefined. */
export const fileKind = (name: string) => /\.(xlsx|csv)$/i.exec(name)?.[1]?.toLowerCase() as "xlsx" | "csv" | undefined;
export const MAX_UPLOAD_BYTES = 10 * 1024 * 1024;
const UPLOAD_TYPES: Record<string, string> = { xlsx: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", csv: "text/csv" };

export const listExams = () => read<ExamOption[]>("/exams");
export const addExam = (type: string, year: number | null) => call("/exams", json("POST", { type, year }), nothing);

/** All institutes, also the closed ones. `filters`: search. */
export const listInstitutions = (filters: URLSearchParams, page: number) =>
  read<PagedList<Institution>>(`/institutions?${new URLSearchParams([...filters, ["includeInactive", "true"], ["page", String(page)], ["pageSize", String(PAGE_SIZE)]])}`);

export const addInstitution = (fields: { eiin: string; name: string; district: string }) => call("/institutions", json("POST", fields), nothing);
export const setInstitutionActive = (id: string, isActive: boolean) =>
  call(`/institutions/${encodeURIComponent(id)}`, json("PATCH", { isActive }), nothing);

export type SigningKeyStatus = "Active" | "Retired" | "Compromised";

/** `isTrusted: false`: this server would show every certificate of the key as Tampered. */
export interface SigningKey {
  kid: string;
  algorithm: string;
  status: SigningKeyStatus;
  createdAt: string;
  retiredAt: string | null;
  certificatesSigned: number;
  isTrusted: boolean;
}

/** `serverKey.status` is null while the key this server holds is not in the list yet. */
export interface SigningKeys {
  keys: SigningKey[];
  serverKey: { kid: string; fingerprint: string; status: SigningKeyStatus | null };
}

export const listSigningKeys = () => read<SigningKeys>("/signing-keys");
export const rotateSigningKey = (kid: string) => call("/signing-keys/rotate", json("POST", { kid }), async (r) => (await r.json()) as SigningKeys);

export const listStaff = (page: number) => read<PagedList<StaffMember>>(`/users?page=${page}&pageSize=${PAGE_SIZE}`);
export const inviteStaff = (fields: { fullName: string; email: string; roles: string[] }) =>
  call("/users", json("POST", fields), async (r) => (await r.json()) as Invite);
export const changeStaff = (id: string, change: { roles?: string[]; isActive?: boolean }) => call(staffPath(id), json("PATCH", change), nothing);
export const inviteStaffAgain = (id: string) => call(staffPath(id, "/invite"), { method: "POST" }, async (r) => (await r.json()) as Invite);

const uploadPath = (id: string, rest = "") => `/bulk-uploads/${encodeURIComponent(id)}${rest}`;
const staffPath = (id: string, rest = "") => `/users/${encodeURIComponent(id)}${rest}`;

const certificatePath = (id: string, rest = "") => `/certificates/${encodeURIComponent(id)}${rest}`;

const json = (method: string, body: object, headers: Record<string, string> = {}): RequestInit => ({
  method,
  headers: { ...headers, "Content-Type": "application/json" },
  body: JSON.stringify(body),
});

const nothing = async () => null;

const read = <T>(path: string) => call(path, {}, async (response) => (await response.json()) as T);

async function call<T>(path: string, init: RequestInit, readAnswer: (response: Response) => Promise<T>): Promise<Result<T>> {
  try {
    const response = await staffFetch(path, init);
    return response.ok ? { ok: true, value: await readAnswer(response) } : { ok: false, problem: await readProblem(response) };
  } catch (error) {
    if (error instanceof SignedOutError) {
      // Leaving the page also clears everything this tab holds in memory.
      const { pathname, search } = window.location;
      window.location.replace(`/staff/login/?returnUrl=${encodeURIComponent(pathname + search)}`);
      return new Promise<never>(() => undefined);
    }
    console.error(error);
    return { ok: false, problem: noAnswer };
  }
}
