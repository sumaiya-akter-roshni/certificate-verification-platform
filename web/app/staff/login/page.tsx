import type { Metadata } from "next";
import { LoginForm } from "@/components/staff/login-form";

export const metadata: Metadata = { title: "Sign in" };

export default function LoginPage() {
  return (
    <main className="flex flex-1 items-start justify-center bg-slate-100 px-4 py-12">
      <LoginForm />
    </main>
  );
}
