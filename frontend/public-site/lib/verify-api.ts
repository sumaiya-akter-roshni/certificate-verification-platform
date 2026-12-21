import "server-only";
import { headers } from "next/headers";

/** Calls the API's public verify endpoints for the visitor (docs/05_API_Design.md section 3). Runs on the server only. */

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

export interface ExamSearch {
  examType: string;
  year: number | null;
  rollNo: string;
  registrationNo: string;
}

/** "too-many": the visitor has made too many checks this minute. */
export type VerifyOutcome = VerifyAnswer | "too-many";

const TIMEOUT_MS = 10_000;

export const verifyByToken = (token: string) => call(`verify/${encodeURIComponent(token)}`);

export const verifyByNumber = (certificateNo: string) => call(`verify?certificateNo=${encodeURIComponent(certificateNo)}`);

/** A POST, so the registration number stays out of URLs and server logs. */
export const verifyBySearch = (search: ExamSearch) =>
  call("verify/search", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(search) });

async function call(path: string, init: RequestInit = {}): Promise<VerifyOutcome> {
  const baseUrl = process.env.API_BASE_URL;
  if (!baseUrl) {
    throw new Error("API_BASE_URL is not set.");
  }

  const response = await fetch(new URL(`/api/v1/public/${path}`, baseUrl), {
    ...init,
    headers: { ...init.headers, ...(await visitorAddress()) },
    cache: "no-store", // A revocation must show at once.
    signal: AbortSignal.timeout(TIMEOUT_MS),
  });
  if (response.status === 429) {
    return "too-many";
  }
  if (!response.ok) {
    throw new Error(`The API answered ${response.status}.`);
  }
  return (await response.json()) as VerifyAnswer;
}

/**
 * Passes on the visitor's IP, so the API limits each visitor and not this site. Nginx overwrites the header
 * with the real address; the last value is the one our own proxy wrote.
 */
async function visitorAddress(): Promise<Record<string, string>> {
  const address = (await headers()).get("x-forwarded-for")?.split(",").at(-1)?.trim();
  return address ? { "X-Forwarded-For": address } : {};
}
