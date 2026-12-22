import type { ReactNode } from "react";

const COLORS = {
  success: "border-[#146c43] bg-[#e8f5ee] text-[#0f5132]",
  warning: "border-[#b54708] bg-[#fef4e6] text-[#7a2e0e]",
  error: "border-[#b42318] bg-[#fdecea] text-[#7a1a12]",
};

export type MessageKind = keyof typeof COLORS;

/**
 * An error is read out at once by a screen reader, the others when it is quiet. `isLive={false}` for a message that a
 * lasting line of the page reads out instead, so it is not heard twice.
 */
export function Message({ kind, children, isLive = true }: { kind: MessageKind; children: ReactNode; isLive?: boolean }) {
  return (
    <div role={isLive ? (kind === "error" ? "alert" : "status") : undefined} className={`mb-4 rounded-lg border px-4 py-3 ${COLORS[kind]}`}>
      {children}
    </div>
  );
}
