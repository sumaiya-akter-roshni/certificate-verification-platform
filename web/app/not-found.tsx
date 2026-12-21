import type { Metadata } from "next";
import Link from "next/link";
import { PublicFrame } from "@/components/public-frame";

export const metadata: Metadata = { title: "Page not found" };

export default function NotFound() {
  return (
    <PublicFrame>
      <h1 className="text-2xl font-semibold">Page not found</h1>
      <p className="mt-2 text-muted">This page does not exist or has moved.</p>
      <Link href="/" className="button-outline mt-4">Verify a certificate</Link>
    </PublicFrame>
  );
}
