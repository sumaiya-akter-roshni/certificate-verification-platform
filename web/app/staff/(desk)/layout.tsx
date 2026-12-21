import type { ReactNode } from "react";
import { StaffFrame } from "@/components/staff/staff-frame";

/** Every staff page except the login page. */
export default function DeskLayout({ children }: { children: ReactNode }) {
  return <StaffFrame>{children}</StaffFrame>;
}
