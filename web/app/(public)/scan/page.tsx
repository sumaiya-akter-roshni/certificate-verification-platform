import type { Metadata } from "next";
import { QrScanner } from "@/components/qr-scanner";

export const metadata: Metadata = {
  title: "Scan a QR code",
  description: "Scan the QR code of a Dhaka Education Board certificate with a phone, also without internet.",
};

export default function Page() {
  return <QrScanner />;
}
