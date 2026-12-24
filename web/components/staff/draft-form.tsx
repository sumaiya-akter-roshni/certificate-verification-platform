"use client";

import { useState, type ComponentProps, type FormEvent, type ReactNode } from "react";
import type { Problem } from "@/lib/problem";
import { getDraftOptions, type Certificate, type DraftFields, type Result } from "@/lib/staff-api";
import { useLoad } from "@/lib/use-load";
import { Field, invalid } from "./field";
import { LoadProblem, Loading } from "./load-state";
import { Message } from "./message";
import { DraftFormSkeleton } from "./skeletons";

const GROUPS = [
  { value: "Science", label: "Science" },
  { value: "Humanities", label: "Humanities" },
  { value: "BusinessStudies", label: "Business Studies" },
];

interface Props {
  /** The draft to edit; leave it out for a new one. */
  draft?: Certificate;
  /** Saves, and sends for approval if asked. A problem is shown in the form, and what was typed stays. */
  onSave: (fields: DraftFields, sendForApproval: boolean) => Promise<Result<null>>;
}

/** The fields of a certificate (wireframe A4). The API checks every rule, so the messages always match the server. */
export function DraftForm({ draft, onSave }: Props) {
  const { data: options, problem, reload } = useLoad("options", getDraftOptions);
  const [refusal, setRefusal] = useState<Problem>();
  const [isBusy, setIsBusy] = useState(false);

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const { submitter } = event.nativeEvent as SubmitEvent;
    const fields = readFields(new FormData(event.currentTarget));
    setIsBusy(true);
    setRefusal(undefined);
    const result = await onSave(fields, submitter?.getAttribute("value") === "submit");
    setIsBusy(false);
    if (!result.ok) {
      setRefusal(result.problem);
    }
  };

  if (problem) {
    return <LoadProblem problem={problem} onRetry={reload} />;
  }
  if (!options) {
    return <Loading><DraftFormSkeleton /></Loading>;
  }

  const errors: Record<string, string[] | undefined> =
    refusal?.code === "duplicate-roll" ? { rollNo: [refusal.message] } : (refusal?.errors ?? {});
  const hasFieldErrors = Object.keys(errors).length > 0;
  // The list holds the first 100 institutes only. The one of this draft must be in it, or saving would lose it.
  const institutions =
    draft && !options.institutions.some(({ id }) => id === draft.institutionId)
      ? [{ id: draft.institutionId, name: draft.institutionName, eiin: draft.eiin }, ...options.institutions]
      : options.institutions;

  return (
    <form onSubmit={submit} noValidate className="max-w-4xl">
      {refusal && <Message kind="error">{hasFieldErrors ? "Not saved. Please correct the marked fields." : refusal.message}</Message>}
      <fieldset className="mb-6">
        <legend className="mb-2 text-lg font-semibold">Exam</legend>
        <div className="grid gap-4 md:grid-cols-3">
          <Select name="examId" label="Exam and year *" errors={errors.examId} defaultValue={draft?.examId ?? ""}>
            {options.exams.map(({ id, displayName }) => <option key={id} value={id}>{displayName}</option>)}
          </Select>
          <Select name="studentGroup" label="Group *" errors={errors.studentGroup} defaultValue={draft?.studentGroup}>
            {GROUPS.map(({ value, label }) => <option key={value} value={value}>{label}</option>)}
          </Select>
          <Input name="gpa" label="GPA *" errors={errors.gpa} type="number" step="0.01" min="0" max="5" placeholder="0.00 – 5.00" defaultValue={draft?.gpa.toFixed(2)} />
          <Input name="rollNo" label="Roll *" errors={errors.rollNo} inputMode="numeric" defaultValue={draft?.rollNo} />
          <Input name="registrationNo" label="Registration no. *" errors={errors.registrationNo} inputMode="numeric" defaultValue={draft?.registrationNo} />
          <Select name="institutionId" label="Institute *" errors={errors.institutionId} defaultValue={draft?.institutionId}>
            {institutions.map(({ id, name, eiin }) => <option key={id} value={id}>{name} (EIIN {eiin})</option>)}
          </Select>
        </div>
      </fieldset>
      <fieldset className="mb-6">
        <legend className="mb-2 text-lg font-semibold">Student</legend>
        <div className="grid gap-4 md:grid-cols-2">
          <Input name="studentName" label="Student name *" errors={errors.studentName} defaultValue={draft?.studentName} />
          <Input name="dateOfBirth" label="Date of birth *" errors={errors.dateOfBirth} type="date" defaultValue={draft?.dateOfBirth} />
          <Input name="fatherName" label="Father's name *" errors={errors.fatherName} defaultValue={draft?.fatherName} />
          <Input name="motherName" label="Mother's name *" errors={errors.motherName} defaultValue={draft?.motherName} />
        </div>
      </fieldset>
      <div className="flex flex-wrap gap-2">
        <button type="submit" value="save" disabled={isBusy} className="button-outline">Save draft</button>
        <button type="submit" value="submit" disabled={isBusy} className="button">Save and submit for approval</button>
      </div>
    </form>
  );
}

interface InputProps extends ComponentProps<"input"> {
  name: keyof DraftFields;
  label: string;
  errors?: string[];
}

function Input({ name, label, errors, ...input }: InputProps) {
  return (
    <Field id={name} label={label} errors={errors}>
      <input id={name} name={name} autoComplete="off" className="field" {...invalid(name, errors)} {...input} />
    </Field>
  );
}

interface SelectProps {
  name: keyof DraftFields;
  label: string;
  errors?: string[];
  defaultValue?: string;
  children: ReactNode;
}

function Select({ name, label, errors, defaultValue = "", children }: SelectProps) {
  return (
    <Field id={name} label={label} errors={errors}>
      <select id={name} name={name} defaultValue={defaultValue} className="field" {...invalid(name, errors)}>
        <option value="">Choose…</option>
        {children}
      </select>
    </Field>
  );
}

function readFields(form: FormData): DraftFields {
  const text = (name: keyof DraftFields) => String(form.get(name) ?? "").trim();
  return {
    examId: text("examId") || null,
    institutionId: text("institutionId") || null,
    rollNo: text("rollNo"),
    registrationNo: text("registrationNo"),
    studentGroup: text("studentGroup"),
    gpa: text("gpa") ? Number(text("gpa")) : null,
    studentName: text("studentName"),
    fatherName: text("fatherName"),
    motherName: text("motherName"),
    dateOfBirth: text("dateOfBirth") || null,
  };
}
