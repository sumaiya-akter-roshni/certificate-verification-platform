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

export interface ExamOption {
  id: string;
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

export const PAGE_SIZE = 20;

export type Result<T> = { ok: true; value: T } | { ok: false; problem: Problem };

export const getProfile = () => read<StaffProfile>("/me");

export const listCertificates = (status: CertificateStatus | "", page: number) => {
  const query = new URLSearchParams({ page: String(page), pageSize: String(PAGE_SIZE), ...(status && { status }) });
  return read<PagedList<CertificateRow>>(`/certificates?${query}`);
};

export const getCertificate = (id: string) =>
  call<LoadedCertificate>(certificatePath(id), {}, async (response) => ({
    certificate: (await response.json()) as Certificate,
    etag: response.headers.get("ETag") ?? "",
  }));

/** The lists of the draft form. Institutes: the first 100 by name, until search while typing is built. */
export async function getDraftOptions(): Promise<Result<{ exams: ExamOption[]; institutions: InstitutionOption[] }>> {
  const [exams, institutions] = await Promise.all([
    read<ExamOption[]>("/exams"),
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
