import type { Metadata } from "next";
import { AuditLog } from "@/components/staff/audit-log";
import { RoleOnly } from "@/components/staff/staff-frame";

export const metadata: Metadata = { title: "Audit log" };

export default function Page() {
  return (
    <RoleOnly role="Auditor">
      <AuditLog />
    </RoleOnly>
  );
}
