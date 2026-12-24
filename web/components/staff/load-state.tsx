import type { ReactNode } from "react";
import type { Problem } from "@/lib/problem";
import { useIsSlow, WAKING_UP } from "@/lib/use-is-slow";
import { Skeleton } from "../skeleton";
import { Message } from "./message";

/**
 * Something is loading: its shape for the eye, one word for a screen reader. After some seconds it also says why it takes
 * long, once on a page (globals.css). `isQuiet` is for a wait that has nothing to do with the server.
 */
export function Loading({ children, isQuiet = false }: { children: ReactNode; isQuiet?: boolean }) {
  const isSlow = useIsSlow(!isQuiet);
  return (
    <>
      <div role="status">
        <span className="sr-only">Loading…</span>
        {isSlow && <p className="waking-up mb-4 text-muted">{WAKING_UP}</p>}
      </div>
      <Skeleton>{children}</Skeleton>
    </>
  );
}

export function LoadProblem({ problem, onRetry }: { problem: Problem; onRetry: () => void }) {
  return (
    <>
      <Message kind="error">{problem.message}</Message>
      <button type="button" onClick={onRetry} className="button-outline">Try again</button>
    </>
  );
}
