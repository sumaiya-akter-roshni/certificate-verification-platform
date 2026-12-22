/** The audit log in words. The names of actions and fields come from the API; an unknown name is shown as it is. */

export const ACTIONS: Record<string, string> = {
  Login: "Signed in",
  LoginFailed: "Sign-in failed",
  Logout: "Signed out",
  TwoFactorEnabled: "Two-step sign-in turned on",
  RefreshTokenReused: "Session used twice",
  Create: "Created",
  Update: "Edited",
  Delete: "Deleted",
  Submit: "Sent for approval",
  Approve: "Approved and issued",
  Reject: "Rejected",
  Revoke: "Revoked",
  Download: "QR or PDF downloaded",
  BulkUpload: "File uploaded",
  Import: "Import of a file started",
  ImportCompleted: "Import of a file finished",
  ApproveBatch: "Approval of a whole file started",
  ApproveBatchCompleted: "Approval of a whole file finished",
  ApproveBatchFailed: "Approval of a whole file stopped",
  KeyRotation: "Signing key changed",
  LedgerCheck: "Ledger checked",
  Export: "Audit log exported",
};

export const actionName = (action: string) => ACTIONS[action] ?? action;

const ENTITIES: Record<string, string> = {
  AuditLog: "Audit log",
  BulkUpload: "Bulk upload",
  Institution: "Institute",
  SigningKey: "Signing key",
  User: "Staff account",
};

export const entityName = (entityType: string) => ENTITIES[entityType] ?? entityType;

const FIELDS: Record<string, string> = {
  exam: "Exam",
  examId: "Exam",
  institutionId: "Institute",
  rollNo: "Roll",
  registrationNo: "Registration no.",
  studentGroup: "Group",
  gpa: "GPA",
  studentName: "Student name",
  fatherName: "Father's name",
  motherName: "Mother's name",
  dateOfBirth: "Date of birth",
  certificateNo: "Certificate no.",
  kid: "Signing key",
  ledgerSequence: "Ledger entry",
  reason: "Reason",
  resubmitted: "Sent again",
  file: "File",
  fileName: "File",
  totalRows: "Rows",
  validRows: "Valid rows",
  invalidRows: "Rows with problems",
  rows: "Rows",
  imported: "Drafts made",
  skipped: "Skipped",
  approved: "Approved",
  total: "Certificates",
  invalid: "Rows with problems",
  bulkUploadId: "Bulk upload",
  rowNumber: "Row in the file",
  email: "Email",
  roles: "Roles",
  isActive: "Active",
  passwordSet: "Password set",
  invitedAgain: "Invited again",
  eiin: "EIIN",
  name: "Name",
  isHealthy: "Healthy",
  entriesChecked: "Entries checked",
  brokenSequence: "Broken entry",
  user: "Name or email",
  action: "Action",
  from: "From",
  to: "To",
};

/** One line for each detail, for example "Reason: Wrong GPA". */
export function describeDetails(details: Record<string, unknown> | null | undefined): string[] {
  return Object.entries(details ?? {}).flatMap(([name, value]) => {
    if (value === null || value === undefined) {
      return [];
    }
    if (name === "changes") {
      return describeDetails(value as Record<string, unknown>);
    }
    return [`${FIELDS[name] ?? name}: ${valueText(name, value)}`];
  });
}

function valueText(name: string, value: unknown): string {
  if (typeof value === "boolean") {
    return value ? "yes" : "no";
  }
  if (typeof value === "object") {
    const { from, to } = value as { from?: unknown; to?: unknown };
    // The two IDs say nothing to a person.
    return name.endsWith("Id") ? "changed" : from === undefined ? JSON.stringify(value) : `${from} → ${to}`;
  }
  return String(value);
}
