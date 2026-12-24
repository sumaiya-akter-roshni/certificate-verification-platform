"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useState } from "react";
import { dhakaTime } from "@/lib/format";
import { deleteDraft, getCertificate, submitDraft, updateDraft, type Certificate, type DraftFields, type Result } from "@/lib/staff-api";
import { hasRole } from "@/lib/staff-roles";
import { useLoad } from "@/lib/use-load";
import { CertificateDetails } from "./certificate-details";
import { CertificateHistory } from "./certificate-history";
import { DeleteDraft } from "./delete-draft";
import { DraftForm } from "./draft-form";
import { LoadProblem, Loading } from "./load-state";
import { Message, type MessageKind } from "./message";
import { ReviewPanel } from "./review-panel";
import { RevokePanel } from "./revoke-panel";
import { CertificateSkeleton } from "./skeletons";
import { focusPage, useStaff } from "./staff-frame";
import { StatusBadge } from "./status-badge";
import { StudentFiles } from "./student-files";

export function CertificatePage() {
  const id = useSearchParams().get("id") ?? "";
  // The key: nothing of one certificate may stay on the page of the next one.
  return id ? <OneCertificate key={id} id={id} /> : <NotFound />;
}

function OneCertificate({ id }: { id: string }) {
  const staff = useStaff();
  const router = useRouter();
  const { data, problem, reload } = useLoad(id, () => getCertificate(id));
  const [note, setNote] = useState<{ kind: MessageKind; text: string }>();

  if (problem?.status === 404) {
    return <NotFound />;
  }
  if (!data) {
    return problem ? <LoadProblem problem={problem} onRetry={reload} /> : <Loading><CertificateSkeleton /></Loading>;
  }

  const { certificate, etag } = data;
  const isOwn = certificate.createdById === staff.id;
  const canEdit = certificate.status === "Draft" && isOwn;
  const canReview = certificate.status === "PendingApproval" && !isOwn && hasRole(staff, "Approver");
  const canRevoke = certificate.status === "Issued" && hasRole(staff, "Approver");
  const canDownload = certificate.status === "Issued" && (hasRole(staff, "Issuer") || hasRole(staff, "Approver"));

  const show = (kind: MessageKind, text: string) => {
    setNote({ kind, text });
    reload();
    window.scrollTo(0, 0);
    focusPage(); // the button that was used may be gone
  };

  const save = async (fields: DraftFields, sendForApproval: boolean): Promise<Result<null>> => {
    setNote(undefined);
    const saved = await updateDraft(id, etag, fields);
    if (!saved.ok) {
      return saved;
    }
    const sent = sendForApproval ? await submitDraft(id) : undefined;
    if (!sent) {
      show("success", "Draft saved.");
    } else if (sent.ok) {
      show("success", "Sent for approval. An Approver will check it next.");
    } else {
      show("warning", `Saved, but not sent for approval. ${sent.problem.message}`);
    }
    return { ok: true, value: null };
  };

  const remove = async () => {
    const deleted = await deleteDraft(id);
    if (deleted.ok) {
      router.replace("/staff/certificates/?status=Draft");
    }
    return deleted;
  };

  return (
    <>
      <div className="mb-4 flex flex-wrap items-center gap-3">
        <h1 className="text-4xl">{certificate.examName} roll {certificate.rollNo}</h1>
        <StatusBadge status={certificate.status} />
      </div>
      {note && <Message kind={note.kind}>{note.text}</Message>}
      {problem && <LoadProblem problem={problem} onRetry={reload} />}
      {certificate.status === "Draft" && certificate.rejectionReason && (
        <Message kind="warning">
          <strong>Rejected by the Approver:</strong> &quot;{certificate.rejectionReason}&quot; Fix it and submit again.
        </Message>
      )}
      {canEdit ? (
        <>
          {/* The key: after saving, the form starts again from the saved version. */}
          <DraftForm key={etag} draft={certificate} onSave={save} />
          <DeleteDraft onDelete={remove} />
        </>
      ) : (
        <>
          <Explanation certificate={certificate} isOwnForApprover={isOwn && hasRole(staff, "Approver")} />
          {canDownload && <StudentFiles id={id} certificateNo={certificate.certificateNo ?? "certificate"} />}
          {canReview && (
            <ReviewPanel
              id={id}
              onApproved={() => show("success", "Approved and issued. It is signed and written to the ledger.")}
              onRejected={() => show("success", "Rejected and sent back to the Issuer with your reason.")}
            />
          )}
          <CertificateDetails certificate={certificate} />
        </>
      )}
      <CertificateHistory id={id} version={etag} />
      {canRevoke && (
        <RevokePanel
          id={id}
          certificateNo={certificate.certificateNo ?? ""}
          onRevoked={() => show("success", "Revoked. Everyone who checks it now sees that it is no longer valid.")}
        />
      )}
    </>
  );
}

/** Why this certificate cannot be changed. */
function Explanation({ certificate, isOwnForApprover }: { certificate: Certificate; isOwnForApprover: boolean }) {
  if (certificate.status === "Draft") {
    return <p className="mb-4 text-muted">Only {certificate.createdByName}, who created this draft, can change it.</p>;
  }
  if (certificate.status === "PendingApproval") {
    return (
      <p className="mb-4 text-muted">
        Sent for approval on {dhakaTime(certificate.submittedAt)}. It cannot be changed while it waits.
        {isOwnForApprover && " You created this certificate, so another Approver must check it."}
      </p>
    );
  }
  return null;
}

function NotFound() {
  return (
    <>
      <h1 className="text-4xl">Certificate not found</h1>
      <p className="mt-2">It may have been deleted. <Link href="/staff/certificates/" className="link">Back to the list</Link></p>
    </>
  );
}
