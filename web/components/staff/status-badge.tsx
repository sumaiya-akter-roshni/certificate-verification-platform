import type { CertificateStatus } from "@/lib/staff-api";

export const STATUS_LOOKS: Record<CertificateStatus, { label: string; icon: string; colors: string }> = {
  Draft: { label: "Draft", icon: "✎", colors: "border-line-strong bg-surface text-ink" },
  PendingApproval: { label: "Pending approval", icon: "…", colors: "border-[#b54708] bg-[#fef4e6] text-[#7a2e0e]" },
  Issued: { label: "Issued", icon: "✓", colors: "border-[#146c43] bg-[#e8f5ee] text-[#0f5132]" },
  Revoked: { label: "Revoked", icon: "✕", colors: "border-[#b42318] bg-[#fdecea] text-[#7a1a12]" },
};

export function StatusBadge({ status }: { status: CertificateStatus }) {
  const { label, icon, colors } = STATUS_LOOKS[status];
  return (
    <span className={`inline-block rounded-full border px-2.5 py-0.5 text-sm font-medium whitespace-nowrap ${colors}`}>
      <span aria-hidden="true">{icon}</span> {label}
    </span>
  );
}
