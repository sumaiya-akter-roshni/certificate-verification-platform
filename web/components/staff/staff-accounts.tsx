"use client";

import { useSearchParams } from "next/navigation";
import { useRef, useState, type FormEvent, type ReactNode } from "react";
import { dhakaTime } from "@/lib/format";
import type { Problem } from "@/lib/problem";
import { changeStaff, inviteStaff, inviteStaffAgain, listStaff, type Invite, type Result, type Role, type StaffMember } from "@/lib/staff-api";
import { roleName, ROLES } from "@/lib/staff-roles";
import { useLoad } from "@/lib/use-load";
import { ACCOUNTS } from "./columns";
import { Dialog } from "./dialog";
import { Field, invalid } from "./field";
import { LoadProblem, Loading } from "./load-state";
import { Message } from "./message";
import { Pager, readPage } from "./pager";
import { TableSkeleton } from "./skeletons";
import { useStaff } from "./staff-frame";

/** US-01: a Super Admin invites staff, changes their roles and switches accounts off. */
export function StaffAccounts() {
  const me = useStaff();
  const page = readPage(useSearchParams().get("page"));
  const { data, problem, reload } = useLoad(String(page), () => listStaff(page));
  const [open, setOpen] = useState<StaffMember | "new">();

  return (
    <>
      <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-4xl">Staff accounts</h1>
        <button type="button" onClick={() => setOpen("new")} className="button">+ Invite a person</button>
      </div>
      <p className="mb-4 max-w-3xl text-muted">Nobody can change their own account, so there is always a Super Admin. An account is never deleted, because the audit log names it.</p>

      {problem && <LoadProblem problem={problem} onRetry={reload} />}
      {!data && !problem && <Loading><TableSkeleton columns={ACCOUNTS} twoLines="Name" hasButtons /></Loading>}
      {data && (
        <div role="region" aria-label="Accounts" tabIndex={0} className="relative overflow-x-auto">
          <table className="w-full border-collapse text-left">
            <thead>
              <tr className="border-b border-line-strong">
                {Object.keys(ACCOUNTS).map((heading) => (
                  <th key={heading} scope="col" className="px-3 py-2.5 text-sm font-medium whitespace-nowrap text-muted">{heading}</th>
                ))}
                <th><span className="sr-only">Change</span></th>
              </tr>
            </thead>
            <tbody>
              {data.items.map((member) => (
                <tr key={member.id} className="border-b border-line hover:bg-paper">
                  <th scope="row" className="px-3 py-2 font-normal">
                    {member.fullName}
                    <span className="block text-sm text-muted">{member.email}</span>
                  </th>
                  <td className="px-3 py-2">{member.roles.map(roleName).join(", ")}</td>
                  <td className="px-3 py-2"><StateBadge state={member.state} /></td>
                  <td className="px-3 py-2 whitespace-nowrap">{member.lastLoginAt ? dhakaTime(member.lastLoginAt) : "Never"}</td>
                  <td className="px-3 py-2 text-right">
                    {member.id === me.id ? (
                      <span className="text-sm text-muted">You</span>
                    ) : (
                      <button type="button" onClick={() => setOpen(member)} aria-label={`Change ${member.fullName}`} className="button-outline px-3 py-1">Change</button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && <Pager list={data} pageLink={(target) => `/staff/accounts/?page=${target}`} />}

      {open === "new" && <InviteDialog onSaved={reload} onClose={() => setOpen(undefined)} />}
      {open && open !== "new" && <ChangeDialog member={open} onSaved={reload} onClose={() => setOpen(undefined)} />}
    </>
  );
}

const STATES: Record<StaffMember["state"], { icon: string; colors: string }> = {
  Active: { icon: "✓", colors: "border-[#146c43] bg-[#e8f5ee] text-[#0f5132]" },
  Invited: { icon: "…", colors: "border-[#b54708] bg-[#fef4e6] text-[#7a2e0e]" },
  Off: { icon: "✕", colors: "border-line-strong bg-surface text-ink" },
};

const StateBadge = ({ state }: { state: StaffMember["state"] }) => (
  <span className={`inline-block rounded-full border px-2.5 py-0.5 text-sm font-medium whitespace-nowrap ${STATES[state].colors}`}>
    <span aria-hidden="true">{STATES[state].icon}</span> {state}
  </span>
);

interface DialogProps {
  onSaved: () => void;
  onClose: () => void;
}

/** Runs one call at a time and keeps what the API says when it refuses. */
function useSaving(onSaved: () => void) {
  const [problem, setProblem] = useState<Problem>();
  const [isBusy, setIsBusy] = useState(false);

  const save = async <T,>(call: Promise<Result<T>>): Promise<T | undefined> => {
    setIsBusy(true);
    setProblem(undefined);
    const result = await call;
    setIsBusy(false);
    if (!result.ok) {
      setProblem(result.problem);
      return undefined;
    }
    onSaved();
    return result.value;
  };
  return { problem, isBusy, save };
}

function InviteDialog({ onSaved, onClose }: DialogProps) {
  const { problem, isBusy, save } = useSaving(onSaved);
  const [invite, setInvite] = useState<Invite>();

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    setInvite(await save(inviteStaff({ fullName: String(form.get("fullName")), email: String(form.get("email")).trim(), roles: readRoles(form) })));
  };

  const errors = problem?.code === "email-taken" ? { email: [problem.message] } : (problem?.errors ?? {});

  return (
    <Dialog title="Invite a person" onClose={onClose} isBusy={isBusy}>
      {(close) => invite ? <InviteLink invite={invite} onDone={close} /> : (
        <form onSubmit={submit} noValidate className="grid gap-4">
          {problem && Object.keys(errors).length === 0 && <Message kind="error">{problem.message}</Message>}
          <Field id="fullName" label="Full name" errors={errors.fullName}>
            <input id="fullName" name="fullName" maxLength={150} autoComplete="off" className="field" {...invalid("fullName", errors.fullName)} />
          </Field>
          <Field id="email" label="Email" errors={errors.email}>
            <input id="email" name="email" type="email" maxLength={256} autoComplete="off" className="field" {...invalid("email", errors.email)} />
          </Field>
          <RoleChoice errors={errors.roles} />
          <div className="flex flex-wrap justify-end gap-2">
            <button type="button" onClick={close} disabled={isBusy} className="button-outline">Cancel</button>
            <button type="submit" disabled={isBusy} className="button">{isBusy ? "Saving…" : "Create the invitation"}</button>
          </div>
        </form>
      )}
    </Dialog>
  );
}

function ChangeDialog({ member, onSaved, onClose }: DialogProps & { member: StaffMember }) {
  const { problem, isBusy, save } = useSaving(onSaved);
  const [invite, setInvite] = useState<Invite>();
  const isOff = member.state === "Off";

  const change = async (close: () => void, fields: { roles?: string[]; isActive?: boolean }) => {
    if ((await save(changeStaff(member.id, fields))) !== undefined) {
      close();
    }
  };
  const submit = (close: () => void) => (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    void change(close, { roles: readRoles(new FormData(event.currentTarget)) });
  };

  return (
    <Dialog title={member.fullName} onClose={onClose} isBusy={isBusy}>
      {(close) => invite ? <InviteLink invite={invite} onDone={close} /> : (
        <>
          <p className="-mt-2 mb-4 text-muted">{member.email}</p>
          {problem && !problem.errors.roles && <Message kind="error">{problem.message}</Message>}
          <form onSubmit={submit(close)} noValidate>
            <RoleChoice errors={problem?.errors.roles} selected={member.roles} />
            <button type="submit" disabled={isBusy} className="button mt-3">Save the roles</button>
          </form>
          {!isOff && (
            <Section title="Lost password or phone?" text="A new invitation ends the old password, the old authenticator app and every session of this person.">
              <button type="button" disabled={isBusy} onClick={async () => setInvite(await save(inviteStaffAgain(member.id)))} className="button-outline">
                Make a new invitation
              </button>
            </Section>
          )}
          <Section
            title={isOff ? "This account is off" : "Does not work here any more?"}
            text={isOff ? "This person cannot sign in." : "This person is signed out at once and cannot sign in. You can switch the account on again."}
          >
            <button type="button" disabled={isBusy} onClick={() => void change(close, { isActive: isOff })} className={isOff ? "button-outline" : "button-danger"}>
              {isOff ? "Switch the account on" : "Switch the account off"}
            </button>
          </Section>
          <div className="mt-6 flex justify-end">
            <button type="button" onClick={close} disabled={isBusy} className="button-outline">Close</button>
          </div>
        </>
      )}
    </Dialog>
  );
}

const Section = ({ title, text, children }: { title: string; text: string; children: ReactNode }) => (
  <section className="mt-5 border-t border-line pt-4">
    <h3 className="font-medium">{title}</h3>
    <p className="mt-1 mb-3 text-muted">{text}</p>
    {children}
  </section>
);

const readRoles = (form: FormData) => form.getAll("roles").map(String);

function RoleChoice({ errors, selected = [] }: { errors?: string[]; selected?: Role[] }) {
  return (
    <fieldset {...invalid("roles", errors)}>
      <legend className="font-medium">Roles</legend>
      {ROLES.map(({ role, task }) => (
        <label key={role} className="mt-2 flex items-baseline gap-2">
          <input type="checkbox" name="roles" value={role} defaultChecked={selected.includes(role)} />
          <span>{roleName(role)} <span className="text-muted">{task}</span></span>
        </label>
      ))}
      {errors && <p id="roles-error" className="mt-1 text-sm text-[#b42318]">{errors.join(" ")}</p>}
    </fieldset>
  );
}

/** The system sends no email to staff, so the Super Admin passes the link on. */
function InviteLink({ invite, onDone }: { invite: Invite; onDone: () => void }) {
  const input = useRef<HTMLInputElement>(null);
  const [isCopied, setIsCopied] = useState(false);

  const copy = async () => {
    input.current?.select();
    try {
      await navigator.clipboard.writeText(input.current?.value ?? "");
      setIsCopied(true);
    } catch {
      setIsCopied(false); // not allowed by the browser: the link is selected, so it can be copied by hand
    }
  };

  return (
    <>
      <Message kind="success">The invitation is ready. It is shown only now.</Message>
      <Field id="invite-link" label="Invitation link">
        <input id="invite-link" ref={input} readOnly autoFocus value={`${window.location.origin}/staff/invite/#${invite.inviteToken}`} className="field" />
      </Field>
      <p className="mt-2 mb-4 text-muted">
        Give it only to this person: whoever opens it first sets the password. It works once, until {dhakaTime(invite.expiresAt)} (Dhaka time).
      </p>
      <div className="flex flex-wrap justify-end gap-2">
        <button type="button" onClick={copy} className="button-outline">{isCopied ? "Copied" : "Copy the link"}</button>
        <button type="button" onClick={onDone} className="button">Done</button>
      </div>
      <p role="status" className="sr-only">{isCopied ? "The link is copied." : ""}</p>
    </>
  );
}
