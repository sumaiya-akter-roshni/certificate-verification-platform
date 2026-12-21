import type { Metadata } from "next";
import { CertificateList } from "@/components/staff/certificate-list";

export const metadata: Metadata = { title: "Certificates" };

export default function Page() {
  return <CertificateList />;
}
