/** Every call to the API (docs/05_API_Design.md). Pages and API have the same address, so no CORS is needed. */

export type VerifyResult = "Authentic" | "Revoked" | "Invalid" | "Tampered";

export interface PublicCertificate {
  certificateNo: string;
  studentName: string;
  exam: string;
  year: number;
  group: string;
  institute: string;
  eiin: string;
  gpa: number;
  issuedAt: string;
}

export interface VerifyAnswer {
  result: VerifyResult;
  checkedAt: string;
  certificate?: PublicCertificate;
  revokedAt?: string;
  keyId?: string;
}

export interface NumberSearch {
  certificateNo: string;
  registrationNo: string;
}

export interface ExamSearch {
  examType: string;
  year: number;
  rollNo: string;
  registrationNo: string;
}

/**
 * "too-many": too many checks this minute. "offline": no server could be reached. "failed": no usable answer.
 * In the last two cases nothing is known about the certificate.
 */
export type VerifyOutcome = VerifyAnswer | "too-many" | "offline" | "failed";

/** Long enough for the free host to wake up, which takes about a minute. Vercel itself gives up after two (ADR-0020). */
export const TIMEOUT_MS = 100_000;

/** Both searches are a POST, so the registration number stays out of addresses and server logs. */
export const verifyByNumber = (search: NumberSearch) => verify("verify/number", search);
export const verifyBySearch = (search: ExamSearch) => verify("verify/search", search);

/**
 * A QR link is {site}/v/{token}#{signed data}. With the signed data the whole link is checked, so a changed
 * QR code shows Tampered. A link without it is checked by its token.
 */
export function verifyByLink(link: Location): Promise<VerifyOutcome> {
  if (link.hash.length > 1) {
    return verifyByQr(link.href);
  }
  return verifyByToken(link.pathname.split("/")[2] ?? "");
}

/** What a QR holds: the whole link, or the signed data alone. */
export const verifyByQr = (payload: string) => verify("verify/qr", { payload });

export const verifyByToken = (token: string) => verify(`verify/${token || "-"}`);

async function verify(path: string, body?: object): Promise<VerifyOutcome> {
  try {
    const response = await fetch(`/api/v1/public/${path}`, {
      ...(body && { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) }),
      cache: "no-store",
      signal: AbortSignal.timeout(TIMEOUT_MS),
    });
    if (response.status === 429) {
      return "too-many";
    }
    if (!response.ok) {
      console.error(`The API answered ${response.status}.`);
      return "failed";
    }
    return (await response.json()) as VerifyAnswer;
  } catch (error) {
    console.error("The API could not be reached.", error);
    // fetch fails with a TypeError only when no server answers at all; a timeout or a broken answer is "failed".
    return error instanceof TypeError ? "offline" : "failed";
  }
}

export interface DailyRoot {
  day: string;
  rootHash: string;
  firstSequence: number;
  lastSequence: number;
  entryCount: number;
}

export interface RootsPage {
  items: DailyRoot[];
  page: number;
  pageSize: number;
  totalCount: number;
}

/** The most days the API gives in one page. */
export const MAX_ROOTS_PAGE = 100;

/** US-26: the published Merkle root of each finished day, newest first. Null when there is no answer. */
export async function listLedgerRoots(page: number, pageSize: number): Promise<RootsPage | null> {
  try {
    const response = await fetch(`/api/v1/public/ledger/roots?page=${page}&pageSize=${pageSize}`, {
      cache: "no-store",
      signal: AbortSignal.timeout(TIMEOUT_MS),
    });
    if (!response.ok) {
      console.error(`The API answered ${response.status}.`);
      return null;
    }
    return (await response.json()) as RootsPage;
  } catch (error) {
    console.error("The API could not be reached.", error);
    return null;
  }
}
