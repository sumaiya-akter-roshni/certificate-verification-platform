import type { Metadata } from "next";
import Link from "next/link";
import { PublicFrame } from "@/components/public-frame";

export const metadata: Metadata = { title: "Page not found" };

export default function NotFound() {
  return (
    <PublicFrame>
      <div className="wrap max-w-[56rem] py-20 md:py-28">
        <h1 className="text-5xl">Page not found</h1>
        <p className="mt-4 text-lg text-muted">This page does not exist or has moved.</p>
        <Link href="/" className="button-outline mt-8">Verify a certificate</Link>
      </div>
    </PublicFrame>
  );
}
