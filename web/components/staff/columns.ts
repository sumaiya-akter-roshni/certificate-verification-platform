/**
 * The columns of the staff tables: each heading with the usual width of its values. A table takes its headings from here
 * and its skeleton also the width of its bars, so both always show the same columns.
 */
export type Columns = Record<string, string>;

/** Numbers stand at the right side of their column, also the heading. */
export const NUMBER = "ml-auto w-8 origin-right";

const certificate = { Exam: "w-18", Roll: "w-14", Student: "w-24", Institute: "w-38", GPA: "w-8", Status: "w-36", "Created by": "w-18" };
export const CERTIFICATES: Columns = { ...certificate, Created: "w-34" };
export const WAITING: Columns = { ...certificate, Submitted: "w-34" };

export const UPLOADS: Columns = {
  File: "w-36", Uploaded: "w-34", By: "w-24", Rows: NUMBER, Valid: NUMBER, "With problems": NUMBER, Drafts: NUMBER, Status: "w-18",
};
export const PROBLEMS: Columns = { Row: NUMBER, Column: "w-28", Problem: "w-72" };
export const VALID_ROWS: Columns = {
  Row: NUMBER, Exam: "w-18", Institute: "w-48", Roll: "w-14", "Registration no.": "w-22", Group: "w-18", GPA: NUMBER, Student: "w-32",
  "Date of birth": "w-24",
};

export const ACCOUNTS: Columns = { Name: "w-32", Roles: "w-28", State: "w-18", "Last sign-in": "w-34" };
export const INSTITUTES: Columns = { EIIN: "w-14", Name: "w-56", District: "w-20", "For new drafts": "w-12" };
export const AUDIT: Columns = { Time: "w-34", Person: "w-28", "What was done": "w-24", About: "w-34", Details: "w-60", "IP address": "w-22" };
export const KEYS: Columns = {
  "Key ID": "w-24", Algorithm: "w-12", Status: "w-14", Created: "w-24", Retired: "w-6", "Certificates signed": "w-12", "Trusted here": "w-8",
};
