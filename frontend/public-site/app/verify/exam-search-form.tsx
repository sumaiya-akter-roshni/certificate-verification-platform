"use client";

import { useActionState } from "react";
import { VerifyResultView } from "@/components/verify-result";
import { searchCertificate } from "./actions";

export function ExamSearchForm({ thisYear }: { thisYear: number }) {
  const [state, search, isChecking] = useActionState(searchCertificate, { examType: "SSC", year: "", rollNo: "" });

  return (
    <>
      <form action={search}>
        <div className="grid gap-4 sm:grid-cols-2">
          <label className="font-medium">
            Exam
            <select key={state.examType} name="examType" required defaultValue={state.examType} className="field">
              <option>SSC</option>
              <option>HSC</option>
            </select>
          </label>
          <label className="font-medium">
            Year
            <input name="year" type="number" required min={1990} max={thisYear} defaultValue={state.year} className="field" />
          </label>
          <label className="font-medium">
            Roll
            <input name="rollNo" required inputMode="numeric" pattern="\d{1,20}" maxLength={20} autoComplete="off" defaultValue={state.rollNo} className="field" />
          </label>
          <label className="font-medium">
            Registration number
            <input name="registrationNo" required inputMode="numeric" pattern="\d{1,20}" maxLength={20} autoComplete="off" className="field" />
          </label>
        </div>
        <p className="mt-2 text-sm text-muted">For privacy, the result never says which detail was wrong.</p>
        <button type="submit" disabled={isChecking} className="button mt-4">{isChecking ? "Checking…" : "Verify"}</button>
      </form>
      {state.outcome && (
        <div className="mt-6">
          <VerifyResultView outcome={state.outcome} invalidHint="Check the exam, year, roll and registration number." />
        </div>
      )}
    </>
  );
}
