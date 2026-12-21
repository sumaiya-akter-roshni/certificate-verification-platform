import type { Metadata } from "next";
import { BrandMark } from "@/components/brand-mark";
import { LoginForm } from "@/components/staff/login-form";

export const metadata: Metadata = { title: "Sign in" };

export default function LoginPage() {
  return (
    <main className="grid flex-1 lg:grid-cols-[minmax(0,5fr)_minmax(0,7fr)]">
      <div className="hidden flex-col justify-between gap-12 bg-brand-deep p-12 text-white lg:flex xl:p-16">
        <span className="flex items-center gap-3">
          <BrandMark light />
          <span className="font-medium">Dhaka Education Board</span>
        </span>
        <div>
          <p className="display text-5xl leading-[1.1]">Two people check every certificate before it is signed.</p>
          <p className="mt-5 max-w-[46ch] text-lg text-white/75">
            An Issuer enters the draft, an Approver checks it against the student&apos;s files and signs it. Nobody can approve a draft they entered.
          </p>
        </div>
        <p className="text-sm text-white/65">Sign-ins and every change to a certificate are written to the audit log.</p>
      </div>
      <div className="flex flex-col items-center justify-start gap-8 px-4 py-12 lg:justify-center">
        <span className="flex items-center gap-3 lg:hidden">
          <BrandMark />
          <span className="font-medium">Dhaka Education Board</span>
        </span>
        <LoginForm />
        <p className="max-w-md text-center text-sm text-muted lg:hidden">Sign-ins and every change to a certificate are written to the audit log.</p>
        <a href="/" className="link text-sm">Verify a certificate instead</a>
      </div>
    </main>
  );
}
