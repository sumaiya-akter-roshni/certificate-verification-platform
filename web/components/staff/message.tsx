import type { ReactNode } from "react";

const COLORS = {
  success: "border-[#146c43] bg-[#e8f5ee] text-[#0f5132]",
  warning: "border-[#b54708] bg-[#fef4e6] text-[#7a2e0e]",
  error: "border-[#b42318] bg-[#fdecea] text-[#7a1a12]",
};

export type MessageKind = keyof typeof COLORS;

/** An error is read out at once by a screen reader, the others when it is quiet. */
export function Message({ kind, children }: { kind: MessageKind; children: ReactNode }) {
  return (
    <div role={kind === "error" ? "alert" : "status"} className={`mb-4 rounded-lg border px-4 py-3 ${COLORS[kind]}`}>
      {children}
    </div>
  );
}
