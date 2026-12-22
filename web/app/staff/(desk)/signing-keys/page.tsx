import type { Metadata } from "next";
import { SigningKeys } from "@/components/staff/signing-keys";
import { RoleOnly } from "@/components/staff/staff-frame";

export const metadata: Metadata = { title: "Signing keys" };

export default function Page() {
  return (
    <RoleOnly role="SuperAdmin">
      <SigningKeys />
    </RoleOnly>
  );
}
