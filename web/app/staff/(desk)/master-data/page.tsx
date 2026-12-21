import type { Metadata } from "next";
import { MasterData } from "@/components/staff/master-data";
import { RoleOnly } from "@/components/staff/staff-frame";

export const metadata: Metadata = { title: "Exams and institutes" };

export default function Page() {
  return (
    <RoleOnly role="SuperAdmin">
      <MasterData />
    </RoleOnly>
  );
}
