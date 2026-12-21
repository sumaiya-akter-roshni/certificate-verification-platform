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
  if (response.status === 429) {
    return { status: 429, code: "", message: "Too many attempts. Wait a minute and try again.", errors: {} };
  }
  const body: { type?: string; title?: string; errors?: Record<string, string[]> } = await response.json().catch(() => ({}));
  const isServerFault = response.status >= 500 && !body.type?.includes("/errors/");
  return {
    status: response.status,
    code: body.type?.split("/").at(-1) ?? "",
    message: (!isServerFault && body.title) || GENERIC,
    errors: body.errors ?? {},
  };
}

/** No answer at all. */
export const noAnswer: Problem = { status: 0, code: "", message: "The server did not answer. Please try again.", errors: {} };
