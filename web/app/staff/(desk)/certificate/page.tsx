import type { Metadata } from "next";
import { CertificatePage } from "@/components/staff/certificate-page";

export const metadata: Metadata = { title: "Certificate" };

export default function Page() {
  return <CertificatePage />;
}
