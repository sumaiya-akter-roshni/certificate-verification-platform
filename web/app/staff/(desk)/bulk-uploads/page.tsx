import type { Metadata } from "next";
import { BulkUploads } from "@/components/staff/bulk-uploads";
import { RoleOnly } from "@/components/staff/staff-frame";

export const metadata: Metadata = { title: "Bulk upload" };

export default function Page() {
  return (
    <RoleOnly role="Issuer">
      <BulkUploads />
    </RoleOnly>
  );
}
