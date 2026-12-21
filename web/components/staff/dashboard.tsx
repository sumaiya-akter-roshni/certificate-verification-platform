"use client";

import Link from "next/link";
import { hasRole } from "@/lib/staff-roles";
import { LedgerPanel } from "./ledger-panel";
import { useStaff } from "./staff-frame";

export function Dashboard() {
  const staff = useStaff();
  return (
    <>
      <h1 className="text-2xl font-semibold">Dashboard</h1>
      <p className="mt-2 mb-4">Welcome, {staff.fullName}.</p>
      <div className="mb-6 flex flex-wrap gap-2">
        {hasRole(staff, "Issuer") && <Link href="/staff/certificates/new/" className="button">+ New certificate draft</Link>}
        {hasRole(staff, "Approver") && <Link href="/staff/approvals/" className="button-outline">Open the approval queue</Link>}
      </div>
      {hasRole(staff, "Auditor") && <LedgerPanel canCheck={hasRole(staff, "SuperAdmin")} />}
    </>
  );
}
