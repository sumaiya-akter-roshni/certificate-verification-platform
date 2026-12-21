<!-- Updated: 2026-12-22 -->

# Frontend codemap

All pages are in one Next.js app, `web/`, built to static files that the API sends. The browser calls the API. The pages decide nothing: the API checks the login, the role and every rule.

## Staff pages (`web/app/staff/`, `web/components/staff/`)

| Address | Component | Who |
|---|---|---|
| `/staff/login/` | `login-form.tsx`: password, then code or first 2FA set-up | anyone |
| `/staff/` | `dashboard.tsx` with `ledger-panel.tsx` (Auditor, Super Admin) | any login |
| `/staff/certificates/` | `certificate-list.tsx` -> `certificate-table.tsx` -> `status-badge.tsx` | any login |
| `/staff/certificates/new/` | `new-draft.tsx` -> `draft-form.tsx` | Issuer, Super Admin |
| `/staff/certificate/?id={id}` | `certificate-page.tsx` -> `draft-form.tsx`, `delete-draft.tsx`, `review-panel.tsx`, `student-files.tsx`, `certificate-details.tsx` | any login; buttons by role |
| `/staff/approvals/` | `approval-queue.tsx` -> `certificate-table.tsx` | Approver, Super Admin |

`staff-frame.tsx` is around every staff page except the login: it loads who is signed in (`useStaff()`), and shows the menu (`lib/staff-roles.ts`) and "Sign out".

### Session (`web/lib/session.ts`)

```
login -> access token (15 minutes) in memory, refresh token (7 days) in a cookie that scripts cannot read
call  -> staffFetch: new access token when under 1 minute is left, or after a 401 -> Api
renew -> one tab at a time (navigator.locks), because a refresh token works only once
refused -> /staff/login/?returnUrl=...      no answer -> message with "Try again", the session stays
sign out -> every open tab goes to the login page
```

`lib/staff-api.ts` has one function per endpoint. Each gives the value, or the API's problem with its messages per field.

## Public site, for everyone (`web/`)

| Address | Page |
|---|---|
| `/` | `app/(public)/page.tsx` -> `components/verify-forms.tsx`: by certificate number, or by exam, roll and registration number |
| `/v/{token}` | `app/(public)/v/page.tsx`: the link inside the QR. Checks the signed data after `#`, or the token when there is none |

Both show `components/verify-result.tsx` with one of the four answers. `lib/api.ts` makes the calls.

`src/CertVerify.Api/Site/StaticSite.cs` sends the files from `wwwroot`, one file for every `/v/{token}`, and allows each page's inline scripts by hash. Tests: `web/tests`, `StaticSiteTests`.

## State, style, tests

- State: in the address, the form or the memory of the page. Nothing in browser storage.
- Style: Tailwind CSS; colours and buttons in `app/globals.css`.
- Tests: `web/tests` (Playwright, with made-up API answers), `StaticSiteTests`, `SessionTests`.

The old Blazor `AdminPortal` and `PublicPortal` are still in the solution, but not deployed. A later pull request deletes them.
