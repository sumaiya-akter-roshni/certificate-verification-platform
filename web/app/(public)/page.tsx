import { VerifyForms } from "@/components/verify-forms";

export default function HomePage() {
  return (
    <>
      <h1 className="text-2xl font-semibold">Check if a certificate is genuine</h1>
      <p className="mt-2 mb-6 text-muted">
        Free, no login, result in seconds. Scanning the QR code with a phone camera opens the result directly.
      </p>
      <VerifyForms />
    </>
  );
}
