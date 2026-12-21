"use client";

import Link from "next/link";
import { usePathname, useSearchParams } from "next/navigation";
import { createContext, useContext, useEffect, type ReactNode } from "react";
import { onSignOutElsewhere, signOut } from "@/lib/session";
import { getProfile, type Role, type StaffProfile } from "@/lib/staff-api";
import { hasRole, MENU, roleName } from "@/lib/staff-roles";
import { useLoad } from "@/lib/use-load";
import { LoadProblem, Loading } from "./load-state";

const StaffContext = createContext<StaffProfile | null>(null);

/** Who is signed in. Only for components inside StaffFrame. */
export function useStaff(): StaffProfile {
  const staff = useContext(StaffContext);
  if (!staff) {
    throw new Error("useStaff needs StaffFrame around it.");
  }
  return staff;
}

/** For the keyboard and screen readers: go on at the start of the page. */
export const focusPage = () => document.querySelector("main")?.focus({ preventScroll: true });

/** A list loads again at another address and its links go away, also the one with the focus. */
function KeepFocus() {
  const address = `${usePathname()}?${useSearchParams()}`;
  useEffect(() => {
    if (document.activeElement === document.body) {
      focusPage();
    }
  }, [address]);
  return null;
}

const toLogin = () => window.location.replace("/staff/login/");

/** The menu and the top bar. The page itself is shown only after the API said who is signed in. */
export function StaffFrame({ children }: { children: ReactNode }) {
  const { data: staff, problem, reload } = useLoad("me", getProfile);
  const pathname = usePathname();

  useEffect(() => onSignOutElsewhere(toLogin), []);

  // The Back button can show a page from memory, also after signing out. Load it again, so the session decides.
  useEffect(() => {
    const onShow = (event: PageTransitionEvent) => event.persisted && window.location.reload();
    window.addEventListener("pageshow", onShow);
    return () => window.removeEventListener("pageshow", onShow);
  }, []);

  if (!staff) {
    return <main className="p-6">{problem ? <LoadProblem problem={problem} onRetry={reload} /> : <Loading />}</main>;
  }

  return (
    <StaffContext value={staff}>
      <div className="flex flex-1 flex-col md:flex-row">
        <aside className="bg-brand text-white md:w-56 md:shrink-0">
          <Link href="/staff/" className="block px-4 pt-4 pb-2 text-lg font-semibold">DEB Admin</Link>
          <nav aria-label="Main menu" className="flex flex-wrap gap-1 px-2 pb-3 md:flex-col">
            {MENU.filter((item) => !item.role || hasRole(staff, item.role)).map(({ href, title }) => (
              <Link
                key={href}
                href={href}
                aria-current={pathname === href ? "page" : undefined}
                className="rounded-md px-3 py-2 hover:bg-white/10 aria-[current=page]:bg-white/20 aria-[current=page]:font-semibold"
              >
                {title}
              </Link>
            ))}
          </nav>
        </aside>
        <div className="min-w-0 flex-1">
          <header className="flex flex-wrap items-center justify-end gap-x-4 gap-y-2 border-b border-slate-300 bg-slate-50 px-4 py-2">
            <span>
              {staff.fullName} <span className="text-muted">· {staff.roles.map(roleName).join(", ")}</span>
            </span>
            <button type="button" onClick={() => void signOut().then(toLogin)} className="button-outline px-3 py-1">Sign out</button>
          </header>
          <main tabIndex={-1} className="p-4 outline-none md:p-6">{children}</main>
          <KeepFocus />
        </div>
      </div>
    </StaffContext>
  );
}

/** For a page that only one role can use. */
export function RoleOnly({ role, children }: { role: Role; children: ReactNode }) {
  if (hasRole(useStaff(), role)) {
    return children;
  }
  return (
    <>
      <h1 className="text-2xl font-semibold">You cannot use this page</h1>
      <p className="mt-2">It is for the role {roleName(role)}. <Link href="/staff/" className="text-action underline">Back to the dashboard</Link></p>
    </>
  );
}
