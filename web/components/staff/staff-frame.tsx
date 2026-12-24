"use client";

import Link from "next/link";
import { usePathname, useSearchParams } from "next/navigation";
import { createContext, Suspense, useContext, useEffect, type ReactNode } from "react";
import { onSignOutElsewhere, signOut } from "@/lib/session";
import { getProfile, type Role, type StaffProfile } from "@/lib/staff-api";
import { hasRole, MENU, roleName } from "@/lib/staff-roles";
import { useLoad } from "@/lib/use-load";
import { BrandMark } from "../brand-mark";
import { Skeleton } from "../skeleton";
import { LoadProblem, Loading } from "./load-state";
import { MenuSkeleton, PageSkeleton, PersonSkeleton } from "./skeletons";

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

const MENU_PLACE = "flex flex-wrap gap-1 px-3 pb-4 md:mt-4 md:flex-col";
const BAR = "flex flex-wrap items-center justify-end gap-x-4 gap-y-2 border-b border-line bg-white px-4 py-2 md:px-8";

/**
 * The menu and the top bar. The page itself is shown only after the API said who is signed in. Until then, all three show
 * their shape, also in the stored page, so there is something to see before a script runs.
 */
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

  return (
    <StaffContext value={staff ?? null}>
      <div className="flex flex-1 flex-col md:flex-row">
        <aside className="on-dark bg-brand-deep text-white md:w-64 md:shrink-0">
          <div className="md:sticky md:top-0 md:max-h-svh md:overflow-y-auto">
            <Link href="/staff/" className="flex min-h-11 items-center gap-3 px-5 pt-5 pb-3">
              <BrandMark light className="size-8" />
              <span className="text-lg font-medium">DEB Admin</span>
            </Link>
            {staff && (
              <nav aria-label="Main menu" className={MENU_PLACE}>
                {MENU.filter((item) => !item.role || hasRole(staff, item.role)).map(({ href, title }) => (
                  <Link
                    key={href}
                    href={href}
                    aria-current={pathname === href ? "page" : undefined}
                    className="flex min-h-11 items-center gap-3 rounded-lg px-3 text-white/80 transition-colors duration-150 hover:bg-white/10 hover:text-white aria-[current=page]:bg-white/15 aria-[current=page]:font-medium aria-[current=page]:text-white"
                  >
                    <MenuIcon href={href} />
                    {title}
                  </Link>
                ))}
              </nav>
            )}
            {!staff && !problem && <Skeleton className={MENU_PLACE}><MenuSkeleton /></Skeleton>}
          </div>
        </aside>
        <div className="min-w-0 flex-1">
          {staff && (
            <header className={BAR}>
              <span className="flex items-center gap-3">
                <span aria-hidden="true" className="inline-flex size-9 items-center justify-center rounded-full bg-tint font-medium text-brand">
                  {initials(staff.fullName)}
                </span>
                <span className="leading-tight">
                  <span className="block font-medium">{staff.fullName}</span>
                  <span className="block text-sm text-muted">{staff.roles.map(roleName).join(", ")}</span>
                </span>
              </span>
              <button type="button" onClick={() => void signOut().then(toLogin)} className="button-outline">Sign out</button>
            </header>
          )}
          {!staff && !problem && <Skeleton className={BAR}><PersonSkeleton /></Skeleton>}
          <main tabIndex={-1} className="mx-auto max-w-[80rem] px-4 py-6 outline-none md:px-8 md:py-10">
            {/* The key: a page whose script is not here yet shows its own shape at once, and not the page before it. */}
            {staff && <Suspense key={pathname} fallback={<Loading isQuiet><PageSkeleton /></Loading>}>{children}</Suspense>}
            {!staff && !problem && <Loading><PageSkeleton /></Loading>}
            {!staff && problem && <LoadProblem problem={problem} onRetry={reload} />}
          </main>
          {staff && <KeepFocus />}
        </div>
      </div>
    </StaffContext>
  );
}

const initials = (name: string) =>
  name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => Array.from(part)[0]?.toUpperCase())
    .join("");

/** 20 px line icons, one for each menu entry. */
const ICONS: Record<string, string> = {
  "/staff/": "M3.5 3.5h5.5v5.5H3.5zM11 3.5h5.5v5.5H11zM3.5 11h5.5v5.5H3.5zM11 11h5.5v5.5H11z",
  "/staff/certificates/": "M5 2.5h7l3.5 3.5v11.5H5zM12 2.5V6h3.5M7.5 10h5M7.5 13h5",
  "/staff/bulk-uploads/": "M10 13V3.5M6.5 7L10 3.5 13.5 7M3.5 12.5v4h13v-4",
  "/staff/approvals/": "M10 2.5l6 2.5v4.5c0 4-2.6 6.6-6 8-3.4-1.4-6-4-6-8V5zM7.2 10l2 2 3.8-4",
  "/staff/audit-log/": "M4 4.5h12M4 8.5h12M4 12.5h7M14.5 12v3l2 1.2",
  "/staff/accounts/": "M7.5 9a3 3 0 100-6 3 3 0 000 6zM2.5 16.5c.6-2.9 2.6-4.5 5-4.5s4.4 1.6 5 4.5M13 3.3a3 3 0 010 5.4M15 12.3c1.3.6 2.1 2 2.5 4.2",
  "/staff/master-data/": "M3 16.5h14M4.5 16.5V8l5.5-4 5.5 4v8.5M8 16.5v-4h4v4",
};

function MenuIcon({ href }: { href: string }) {
  return (
    <svg viewBox="0 0 20 20" aria-hidden="true" className="size-5 shrink-0">
      <path d={ICONS[href] ?? ICONS["/staff/"]} fill="none" stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}

/** For a page that only one role can use. */
export function RoleOnly({ role, children }: { role: Role; children: ReactNode }) {
  if (hasRole(useStaff(), role)) {
    return children;
  }
  return (
    <>
      <h1 className="text-4xl">You cannot use this page</h1>
      <p className="mt-3">It is for the role {roleName(role)}. <Link href="/staff/" className="link">Back to the dashboard</Link></p>
    </>
  );
}
