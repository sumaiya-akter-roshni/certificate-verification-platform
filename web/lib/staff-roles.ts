import type { Role, StaffProfile } from "./staff-api";

/** Hiding a link or button is only for convenience: the API checks the role on every call. Super Admin may do everything. */
export const hasRole = ({ roles }: StaffProfile, role: Role) => roles.includes("SuperAdmin") || roles.includes(role);

export const roleName = (role: Role) => (role === "SuperAdmin" ? "Super Admin" : role);

export interface MenuItem {
  href: string;
  title: string;
  role?: Role;
}

export const MENU: MenuItem[] = [
  { href: "/staff/", title: "Dashboard" },
  { href: "/staff/certificates/", title: "Certificates" },
  { href: "/staff/approvals/", title: "Approval queue", role: "Approver" },
  { href: "/staff/audit-log/", title: "Audit log", role: "Auditor" },
];
