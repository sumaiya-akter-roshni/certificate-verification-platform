import type { Metadata } from "next";
import { StaffAccounts } from "@/components/staff/staff-accounts";
import { RoleOnly } from "@/components/staff/staff-frame";

export const metadata: Metadata = { title: "Staff accounts" };

export default function Page() {
  return (
    <RoleOnly role="SuperAdmin">
      <StaffAccounts />
    </RoleOnly>
  );
}
