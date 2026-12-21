"use server";

import { verifyBySearch, type VerifyOutcome } from "@/lib/verify-api";

export interface SearchState {
  outcome?: VerifyOutcome;
  examType: string;
  year: string;
  rollNo: string;
}

/** The exam + roll form. The API checks the values; anything wrong is simply Invalid. */
export async function searchCertificate(_: SearchState, form: FormData): Promise<SearchState> {
  const text = (name: string) => {
    const value = form.get(name);
    return typeof value === "string" ? value.trim().slice(0, 20) : "";
  };
  const search = { examType: text("examType"), year: text("year"), rollNo: text("rollNo") };
  const year = /^\d{4}$/.test(search.year) ? Number(search.year) : null;
  return { ...search, outcome: await verifyBySearch({ ...search, year, registrationNo: text("registrationNo") }) };
}
