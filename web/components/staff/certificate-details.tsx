import { dhakaTime, formatDate } from "@/lib/format";
import type { Certificate } from "@/lib/staff-api";

export function CertificateDetails({ certificate: c }: { certificate: Certificate }) {
  const rows = [
    ["Certificate no.", c.certificateNo ?? "Given at approval"],
    ...(c.issuedAt ? [["Issued", `${dhakaTime(c.issuedAt)} by ${c.approvedByName}`], ["Signed with key", c.keyId]] : []),
    ["Exam", c.examName],
    ["Group", c.studentGroup === "BusinessStudies" ? "Business Studies" : c.studentGroup],
    ["Roll", c.rollNo],
    ["Registration no.", c.registrationNo],
    ["GPA", c.gpa.toFixed(2)],
    ["Institute", `${c.institutionName} (EIIN ${c.eiin})`],
    ["Student name", c.studentName],
    ["Father's name", c.fatherName],
    ["Mother's name", c.motherName],
    ["Date of birth", formatDate(c.dateOfBirth)],
    ["Created by", `${c.createdByName}, ${dhakaTime(c.createdAt)}`],
  ];

  return (
    <dl className="max-w-3xl">
      {rows.map(([label, value]) => (
        <div key={label} className="grid gap-x-4 border-b border-slate-200 py-2 sm:grid-cols-[12rem_1fr]">
          <dt className="font-semibold">{label}</dt>
          <dd className="break-words">{value}</dd>
        </div>
      ))}
    </dl>
  );
}
