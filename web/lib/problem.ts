/** What the API says when it refuses a call (docs/05_API_Design.md). Its titles are written for the user. */
export interface Problem {
  status: number;
  /** The last part of the problem's type, for example "duplicate-roll". */
  code: string;
  message: string;
  /** Messages by field name, for example { gpa: ["Enter the GPA."] }. */
  errors: Record<string, string[]>;
}

const GENERIC = "Something went wrong. Please try again.";

export async function readProblem(response: Response): Promise<Problem> {
  // A body that is not JSON, or is JSON null, counts as no body.
  const body: { type?: string; title?: string; errors?: Record<string, string[]> } = (await response.json().catch(() => null)) ?? {};
  const isOwnProblem = !!body.type?.includes("/errors/");
  if (response.status === 429 && !isOwnProblem) {
    // The rate limit of the server answers without a body. An endpoint's own 429 (an upload) says why.
    return { status: 429, code: "", message: "Too many attempts. Wait a minute and try again.", errors: {} };
  }
  const isServerFault = response.status >= 500 && !isOwnProblem;
  return {
    status: response.status,
    code: body.type?.split("/").at(-1) ?? "",
    message: (!isServerFault && body.title) || GENERIC,
    errors: body.errors ?? {},
  };
}

/** No answer at all. */
export const noAnswer: Problem = { status: 0, code: "", message: "The server did not answer. Please try again.", errors: {} };
