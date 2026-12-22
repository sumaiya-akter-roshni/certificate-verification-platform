import type { Page, Route } from "@playwright/test";

export const ME = "11111111-1111-1111-1111-111111111111";
export const OTHER = "22222222-2222-2222-2222-222222222222";
export const ID = "33333333-3333-3333-3333-333333333333";

export const certificate = {
  id: ID, status: "Draft", examId: "e1", examName: "SSC 2026", institutionId: "i1", institutionName: "Sample School", eiin: "100001",
  rollNo: "123456", registrationNo: "9876543210", studentGroup: "Science", gpa: 4.5, studentName: "Example <b>Student</b>",
  fatherName: "Example Father", motherName: "Example Mother", dateOfBirth: "2009-05-14", createdById: ME, createdByName: "Demo Issuer",
  createdAt: "2026-12-20T20:30:00+00:00", version: 1,
};

export interface Call {
  method: string;
  path: string;
  body: unknown;
  /** The body exactly as it was sent, to compare a file byte by byte. */
  bytes: Buffer | null;
  headers: Record<string, string>;
}

type Answer = { status?: number; json?: unknown; body?: Buffer; headers?: Record<string, string> };

export const problem = (status: number, code: string, title: string, errors?: Record<string, string[]>): Answer => ({
  status,
  json: { type: `https://verify.example/errors/${code}`, title, status, errors },
});

/**
 * The staff API with made-up answers. Every renewal gives a new access token, and only the newest one works.
 * `answers` sets or replaces an answer: "POST /certificates" → what to send.
 */
export async function fakeStaffApi(page: Page, roles: string[], answers: Record<string, Answer | ((call: Call) => Answer | Promise<Answer>)> = {}) {
  const api = { calls: [] as Call[], isSignedIn: true, expiresIn: 900, renewals: 0, answers: { ...answers } };
  const all: typeof answers = {
    "GET /me": { json: { id: ME, fullName: "Demo Person", email: "demo@example.com", roles } },
    "GET /exams": { json: [{ id: "e1", year: 2026, displayName: "SSC 2026" }] },
    "GET /institutions": { json: { items: [{ id: "i1", eiin: "100001", name: "Sample School" }], page: 1, pageSize: 100, totalCount: 1 } },
    "GET /certificates": { json: { items: [], page: 1, pageSize: 20, totalCount: 0 } },
    [`GET /certificates/${ID}/history`]: { json: [] },
    "GET /dashboard/summary": {
      json: {
        certificates: { draft: 0, pendingApproval: 0, issued: 0, revoked: 0 }, verifications: { authentic: 0, revoked: 0, tampered: 0, invalid: 0 },
        recentVerifications: [], ledger: { status: "NotChecked", checkedAt: null },
      },
    },
    "GET /audit-logs": { json: { items: [], page: 1, pageSize: 20, totalCount: 0 } },
    "GET /bulk-uploads/batches": { json: { items: [], page: 1, pageSize: 20, totalCount: 0 } },
  };

  await page.context().route("**/api/v1/**", async (route) => {
    const request = route.request();
    const url = new URL(request.url());
    const path = url.pathname.replace("/api/v1", "");
    const call = { method: request.method(), path: path + url.search, body: readBody(route), bytes: request.postDataBuffer(), headers: request.headers() };
    api.calls.push(call);

    if (path === "/auth/refresh") {
      if (!api.isSignedIn) {
        return send(route, problem(401, "session-expired", "Your session has ended. Please sign in again."));
      }
      api.renewals += 1;
      return send(route, { json: { accessToken: `token-${api.renewals}`, expiresIn: api.expiresIn } });
    }
    if (path === "/auth/logout") {
      api.isSignedIn = false;
      return send(route, { status: 204 });
    }
    if (!path.startsWith("/auth/") && call.headers.authorization !== `Bearer token-${api.renewals}`) {
      return send(route, { status: 401 });
    }
    const answer = api.answers[`${call.method} ${path}`] ?? all[`${call.method} ${path}`];
    return send(route, typeof answer === "function" ? await answer(call) : (answer ?? problem(404, "not-found", `No answer for ${path}`)));
  });
  return api;
}

/** JSON as an object, any other body (a CSV file) as its text. */
function readBody(route: Route): unknown {
  const text = route.request().postData();
  if (!text) {
    return null;
  }
  try {
    return JSON.parse(text) as unknown;
  } catch {
    return text;
  }
}

const send = (route: Route, { status = 200, json, body, headers }: Answer) =>
  route.fulfill({ status, headers, ...(json === undefined ? { body } : { json }) });
