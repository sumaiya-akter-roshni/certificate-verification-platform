import type { Role, StaffProfile } from "./staff-api";

/** Hiding a link or button is only for convenience: the API checks the role on every call. Super Admin may do everything. */
export const hasRole = ({ roles }: StaffProfile, role: Role) => roles.includes("SuperAdmin") || roles.includes(role);

export const roleName = (role: Role) => (role === "SuperAdmin" ? "Super Admin" : role);

/** Every role with what it is for, in the order of the work. */
export const ROLES: { role: Role; task: string }[] = [
  { role: "Issuer", task: "enters certificate drafts" },
  { role: "Approver", task: "checks and signs them" },
  { role: "Auditor", task: "reads the audit log and the ledger" },
  { role: "SuperAdmin", task: "may do everything, also staff accounts" },
];

export interface MenuItem {
  href: string;
  title: string;
  role?: Role;
}

export const MENU: MenuItem[] = [
  { href: "/staff/", title: "Dashboard" },
  { href: "/staff/certificates/", title: "Certificates" },
  { href: "/staff/bulk-uploads/", title: "Bulk upload", role: "Issuer" },
  { href: "/staff/approvals/", title: "Approval queue", role: "Approver" },
  { href: "/staff/audit-log/", title: "Audit log", role: "Auditor" },
  { href: "/staff/accounts/", title: "Staff accounts", role: "SuperAdmin" },
  { href: "/staff/master-data/", title: "Exams and institutes", role: "SuperAdmin" },
  { href: "/staff/signing-keys/", title: "Signing keys", role: "SuperAdmin" },
];
