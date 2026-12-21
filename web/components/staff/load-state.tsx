import type { Problem } from "@/lib/problem";
import { Message } from "./message";

export const Loading = () => <p role="status" className="text-muted">Loading…</p>;

export function LoadProblem({ problem, onRetry }: { problem: Problem; onRetry: () => void }) {
  return (
    <>
      <Message kind="error">{problem.message}</Message>
      <button type="button" onClick={onRetry} className="button-outline">Try again</button>
    </>
  );
}
