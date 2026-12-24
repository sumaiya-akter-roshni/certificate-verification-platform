"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useState, type FormEvent } from "react";
import type { Problem } from "@/lib/problem";
import { addExam, addInstitution, listExams, listInstitutions, setInstitutionActive, type Institution, type Result } from "@/lib/staff-api";
import { useFilters, withQuery } from "@/lib/use-filters";
import { useLoad } from "@/lib/use-load";
import { INSTITUTES } from "./columns";
import { Field, invalid } from "./field";
import { LoadProblem, Loading } from "./load-state";
import { Message, type MessageKind } from "./message";
import { Pager, readPage } from "./pager";
import { ExamsSkeleton, InstitutesSkeleton } from "./skeletons";

const PAGE = "/staff/master-data/";
const FILTERS = ["search"];

/** What a draft can be made for: exams and institutes (R-13). */
export function MasterData() {
  return (
    <>
      <h1 className="text-4xl">Exams and institutes</h1>
      <p className="mt-1 max-w-3xl text-muted">
        They are part of every signed certificate, so a name or code cannot be changed or deleted later. Check it before you add it.
      </p>
      <Exams />
      <Institutes />
    </>
  );
}

/** Saves a form, empties it when it worked, and keeps what the API says when it did not. */
function useAdding(add: (form: FormData) => Promise<Result<null>>, onAdded: () => void) {
  const [problem, setProblem] = useState<Problem>();
  const [isBusy, setIsBusy] = useState(false);

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const form = event.currentTarget;
    setIsBusy(true);
    setProblem(undefined);
    const result = await add(new FormData(form));
    setIsBusy(false);
    if (result.ok) {
      form.reset();
      onAdded();
    } else {
      setProblem(result.problem);
    }
  };
  const errors = problem?.errors ?? {};
  return { submit, isBusy, errors, message: problem && Object.keys(errors).length === 0 ? problem.message : undefined };
}

function Exams() {
  const { data, problem, reload } = useLoad("exams", listExams);
  const { submit, isBusy, errors, message } = useAdding((form) => addExam(String(form.get("type")), Number(form.get("year")) || null), reload);

  return (
    <section aria-labelledby="exams" className="mt-8">
      <h2 id="exams" className="mb-3 text-2xl">Exams</h2>
      {problem && <LoadProblem problem={problem} onRetry={reload} />}
      {!data && !problem && <Loading><ExamsSkeleton /></Loading>}
      {data && (
        <ul className="flex flex-wrap gap-2">
          {data.map(({ id, displayName }) => <li key={id} className="rounded-md border border-line px-3 py-1">{displayName}</li>)}
        </ul>
      )}
      <form onSubmit={submit} noValidate aria-label="New exam" className="mt-4 rounded-xl border border-line bg-paper p-4">
        {message && <Message kind="error">{message}</Message>}
        <div className="grid items-start gap-4 sm:grid-cols-[10rem_10rem_auto]">
          <Field id="type" label="Exam" errors={errors.type}>
            <select id="type" name="type" className="field" {...invalid("type", errors.type)}>
              <option>SSC</option>
              <option>HSC</option>
            </select>
          </Field>
          <Field id="year" label="Year" errors={errors.year}>
            <input id="year" name="year" inputMode="numeric" maxLength={4} autoComplete="off" className="field" {...invalid("year", errors.year)} />
          </Field>
          <button type="submit" disabled={isBusy} className="button sm:mt-7 sm:justify-self-start">Add the exam</button>
        </div>
      </form>
    </section>
  );
}

function Institutes() {
  const { form, filters, submit: search } = useFilters(FILTERS);
  const page = readPage(useSearchParams().get("page"));
  const { data, problem, reload } = useLoad(`${filters}/${page}`, () => listInstitutions(filters, page));
  const [change, setChange] = useState<{ kind: MessageKind; text: string }>();
  const [changingId, setChangingId] = useState("");
  const { submit, isBusy, errors, message } = useAdding(
    (fields) => addInstitution({ eiin: String(fields.get("eiin")), name: String(fields.get("name")), district: String(fields.get("district")) }),
    reload,
  );

  const setActive = async ({ id, name, isActive }: Institution) => {
    setChangingId(id);
    const result = await setInstitutionActive(id, !isActive);
    setChangingId("");
    setChange(result.ok ? { kind: "success", text: `${name} is ${isActive ? "closed" : "open again"}.` } : { kind: "error", text: result.problem.message });
    reload();
  };

  return (
    <section aria-labelledby="institutes" className="mt-10">
      <h2 id="institutes" className="mb-3 text-2xl">Institutes</h2>
      <form onSubmit={submit} noValidate aria-label="New institute" className="mb-5 rounded-xl border border-line bg-paper p-4">
        {message && <Message kind="error">{message}</Message>}
        <div className="grid items-start gap-4 md:grid-cols-[8rem_2fr_1fr_auto]">
          <Field id="eiin" label="EIIN" errors={errors.eiin}>
            <input id="eiin" name="eiin" inputMode="numeric" maxLength={6} autoComplete="off" className="field" {...invalid("eiin", errors.eiin)} />
          </Field>
          <Field id="name" label="Name" errors={errors.name}>
            <input id="name" name="name" maxLength={200} autoComplete="off" className="field" {...invalid("name", errors.name)} />
          </Field>
          <Field id="district" label="District" errors={errors.district}>
            <input id="district" name="district" maxLength={50} autoComplete="off" className="field" {...invalid("district", errors.district)} />
          </Field>
          <button type="submit" disabled={isBusy} className="button md:mt-7">Add the institute</button>
        </div>
      </form>

      <form ref={form} onSubmit={search((next) => withQuery(PAGE, next), reload)} role="search" aria-label="Find an institute" className="mb-3 flex flex-wrap items-end gap-2">
        <Field id="search" label="Find an institute">
          <input id="search" name="search" type="search" maxLength={100} autoComplete="off" className="field" />
        </Field>
        <button type="submit" className="button-outline">Search</button>
        {filters.size > 0 && <Link href={PAGE} className="button-outline">Clear</Link>}
      </form>

      {change && <Message kind={change.kind}>{change.text}</Message>}
      {problem && <LoadProblem problem={problem} onRetry={reload} />}
      {!data && !problem && <Loading><InstitutesSkeleton /></Loading>}
      {data?.items.length === 0 && <p role="status" className="text-muted">No institutes match.</p>}
      {data && data.items.length > 0 && (
        <div role="region" aria-label="List of institutes" tabIndex={0} className="relative overflow-x-auto">
          <table className="w-full border-collapse text-left">
            <thead>
              <tr className="border-b border-line-strong">
                {Object.keys(INSTITUTES).map((heading) => (
                  <th key={heading} scope="col" className="px-3 py-2.5 text-sm font-medium whitespace-nowrap text-muted">{heading}</th>
                ))}
                <th><span className="sr-only">Close or open</span></th>
              </tr>
            </thead>
            <tbody>
              {data.items.map((institute) => (
                <tr key={institute.id} className="border-b border-line hover:bg-paper">
                  <td className="px-3 py-2">{institute.eiin}</td>
                  <th scope="row" className="px-3 py-2 font-normal">{institute.name}</th>
                  <td className="px-3 py-2">{institute.district}</td>
                  <td className="px-3 py-2">{institute.isActive ? "Open" : "Closed"}</td>
                  <td className="px-3 py-2 text-right">
                    <button
                      type="button" onClick={() => void setActive(institute)} disabled={changingId === institute.id} className="button-outline px-3 py-1"
                      aria-label={institute.isActive ? `Close ${institute.name}` : `Open ${institute.name} again`}
                    >
                      {institute.isActive ? "Close" : "Open again"}
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && <Pager list={data} pageLink={(target) => `${PAGE}?${new URLSearchParams([...filters, ["page", String(target)]])}`} />}
    </section>
  );
}
