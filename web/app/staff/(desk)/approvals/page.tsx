import type { Metadata } from "next";
import { ApprovalQueue } from "@/components/staff/approval-queue";
import { RoleOnly } from "@/components/staff/staff-frame";

export const metadata: Metadata = { title: "Approval queue" };

export default function Page() {
  return (
    <RoleOnly role="Approver">
      <ApprovalQueue />
    </RoleOnly>
  );
}
