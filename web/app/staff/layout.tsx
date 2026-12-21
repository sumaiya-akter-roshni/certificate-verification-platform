import type { Metadata } from "next";
import type { ReactNode } from "react";

export const metadata: Metadata = {
  title: { default: "DEB Admin", template: "%s · DEB Admin" },
  description: "For the staff of Dhaka Education Board.",
  robots: { index: false },
};

export default function StaffLayout({ children }: { children: ReactNode }) {
  return children;
}
