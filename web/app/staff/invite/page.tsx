import type { Metadata } from "next";
import { InviteForm } from "@/components/staff/invite-form";

export const metadata: Metadata = { title: "Set your password", referrer: "no-referrer" };

export default function InvitePage() {
  return (
    <main className="flex flex-1 items-start justify-center bg-surface px-4 py-12">
      <InviteForm />
    </main>
  );
}
