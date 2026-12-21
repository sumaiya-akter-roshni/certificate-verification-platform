"use client";

import Link from "next/link";
import { useState } from "react";
import { createDraft, submitDraft, type DraftFields, type Result } from "@/lib/staff-api";
import { DraftForm } from "./draft-form";
import { Message, type MessageKind } from "./message";
import { StatusBadge } from "./status-badge";

interface Saved {
  id: string;
  kind: MessageKind;
  text: string;
}

export function NewDraft() {
  const [saved, setSaved] = useState<Saved>();

  const save = async (fields: DraftFields, sendForApproval: boolean): Promise<Result<null>> => {
    const created = await createDraft(fields);
    if (!created.ok) {
      return created;
    }
    const done = (kind: MessageKind, text: string) => setSaved({ id: created.value, kind, text });
    const sent = sendForApproval ? await submitDraft(created.value) : undefined;
    if (!sent) {
      done("success", `Draft saved: roll ${fields.rollNo}. You can enter the next one.`);
    } else if (sent.ok) {
      done("success", `Draft saved and sent for approval: roll ${fields.rollNo}. You can enter the next one.`);
    } else {
      done("warning", `Draft saved: roll ${fields.rollNo}, but it was not sent for approval. ${sent.problem.message}`);
    }
    window.scrollTo(0, 0);
    return { ok: true, value: null };
  };

  return (
    <>
      <div className="mb-4 flex items-center gap-3">
        <h1 className="text-2xl font-semibold">New certificate draft</h1>
        <StatusBadge status="Draft" />
      </div>
      {saved && (
        <Message kind={saved.kind}>
          {saved.text} <Link href={`/staff/certificate/?id=${saved.id}`} className="font-medium underline">Open it</Link>
        </Message>
      )}
      {/* A new key empties the form for the next certificate. */}
      <DraftForm key={saved?.id ?? "first"} onSave={save} />
    </>
  );
}
