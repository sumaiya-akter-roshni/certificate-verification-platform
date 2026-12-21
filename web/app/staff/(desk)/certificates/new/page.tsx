import type { Metadata } from "next";
import { NewDraft } from "@/components/staff/new-draft";
import { RoleOnly } from "@/components/staff/staff-frame";

export const metadata: Metadata = { title: "New certificate draft" };

export default function Page() {
  return (
    <RoleOnly role="Issuer">
      <NewDraft />
    </RoleOnly>
  );
}
