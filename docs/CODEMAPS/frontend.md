<!-- Last updated: 2026-12-24, commit 4d4d7d2 -->

# Frontend codemap

All pages are in one Next.js app, `web/`, built to static files (`output: "export"`) that the API sends. The browser calls the API. The pages decide nothing: the API checks the login, the role and every rule. The Blazor portals are gone.

## Staff pages (`web/app/staff/`, `web/components/staff/`)

| Address | Component | Who |
|---|---|---|
| `/staff/login/` | `login-form.tsx`: password, then code or first 2FA set-up | anyone |
| `/staff/invite/` | `invite-form.tsx`: a new person sets a password and the 2FA code from the link they were given | anyone with the link |
| `/staff/` | `dashboard.tsx`: counts, recent public checks, and `ledger-panel.tsx` for Auditor and Super Admin | any login |
| `/staff/certificates/` | `certificate-list.tsx` (search, status tabs, exam and institute filters; for an Issuer the upload template) -> `certificate-table.tsx` -> `status-badge.tsx` | any login |
| `/staff/certificates/new/` | `new-draft.tsx` -> `draft-form.tsx` | Issuer, Super Admin |
| `/staff/certificate/?id={id}` | `certificate-page.tsx` -> `certificate-details.tsx`, `student-files.tsx` (QR and PDF downloads), `draft-form.tsx`, `delete-draft.tsx`, `review-panel.tsx`, `revoke-panel.tsx`, `certificate-history.tsx` | any login; buttons by role |
| `/staff/approvals/`, `?files=` `?page=` | `approval-queue.tsx` -> `batch-approvals.tsx` (each uploaded file with waiting certificates: approve all of them, with a question first and a progress bar), `certificate-table.tsx` (every waiting certificate, one at a time) | Approver, Super Admin |
| `/staff/audit-log/` | `audit-log.tsx` (filters, paging, CSV export) | Auditor, Super Admin |
| `/staff/accounts/` | `staff-accounts.tsx` (list, invite, roles, switch on or off, invite again) | Super Admin |
| `/staff/master-data/` | `master-data.tsx` (exams and institutes) | Super Admin |
| `/staff/bulk-uploads/`, `?id={id}` | `bulk-uploads.tsx`: the template, the upload form with a drop zone, the list of uploads; one upload with its counts, the reasons by row and column, and the valid rows; the uploader makes the drafts, follows the import with a progress bar, downloads the reasons as CSV and sends the drafts for approval | Issuer, Super Admin |

`staff-frame.tsx` is around every staff page except the login and the invitation: it loads who is signed in (`useStaff()`), and shows the menu (`lib/staff-roles.ts`) and "Sign out". The menu shows only the pages that exist and that the person may use. Until it knows the person, it shows the shape of the menu, the top bar and the page.

### Session (`web/lib/session.ts`)

```
login -> access token (15 minutes) in memory, refresh token (7 days) in a cookie that scripts cannot read
call  -> staffFetch: new access token when under 1 minute is left, or after a 401 -> Api
renew -> one tab at a time (navigator.locks), because a refresh token works only once
refused -> /staff/login/?returnUrl=...      no answer -> message with "Try again", the session stays
sign out -> every open tab goes to the login page
```

`lib/staff-api.ts` has one function per endpoint. Each gives the value, or the API's problem with its messages per field. Files that need the access token (PDF, QR, audit CSV, upload template) go through `lib/use-download.ts`, which saves them with `lib/save-file.ts`.

## While a page loads

A page that waits shows its own shape: titles and headings are printed, and a grey bar stands where a value will come. After 5 seconds it also says that the server is waking up (`lib/use-is-slow.ts`).

| File | What it is |
|---|---|
| `components/skeleton.tsx` | The parts: `Line` (a line of text), `Bone` (a box), `ButtonSkeleton`, `FieldSkeleton`, and `Skeleton` around them, which hides them from screen readers |
| `components/staff/skeletons.tsx` | The shape of each part of the staff pages and, in `PAGES`, of each whole page by its address |
| `components/staff/columns.ts` | The columns of every staff table, for the table and for its shape |
| `components/staff/load-state.tsx` | `Loading`: a shape, with "Loading…" for screen readers and the text about waking up. When several parts of a page wait, only the first one shows that text (`app/globals.css`) |
| `components/result-skeleton.tsx` | The place of a result while a certificate is checked. It has none of the four result colours |

- The stored files have the shapes too, so there is something to see before a script runs. Next.js does not support `loading.js` for static files, so `staff-frame.tsx` chooses the shape with `usePathname()`.
- A new staff page also needs an entry in `PAGES`, and a new table column also needs a line in `columns.ts`.
- Sizes are classes, because the security policy allows no `style` attributes.

## Public site, for everyone (`web/`)

| Address | Page |
|---|---|
| `/` | `app/(public)/page.tsx`: the forms in `components/verify-forms.tsx` (by certificate number and registration number, or by exam, roll and registration number) beside a picture of the certificate with made-up details (`components/public/certificate-picture.tsx`, `specimen.ts`); a live demo that computes the SHA-256 fingerprint in the browser (`components/public/fingerprint-demo.tsx`); how it works; what each result means. A "Staff sign in" link is in `components/public-frame.tsx` |
| `/v/{token}` | `app/(public)/v/page.tsx`: the link inside the QR. Sends the whole link, with the signed data after `#`, to the API; without signed data it checks the token |

Both show `components/verify-result.tsx` with one of the four answers. `lib/api.ts` makes the public calls.

`src/CertVerify.Api/Site/StaticSite.cs` sends the files from `wwwroot`, one file for every page, and allows each page's inline scripts by hash.

## State, style, tests

- State: in the address, the form or the memory of the page. The access token is only in memory; nothing is kept in browser storage.
- Style: Tailwind CSS. One design in `app/globals.css`: teal ink on paper, one radius scale, the button, field, link and card classes, focus rings, and motion that stops when the system asks for reduced motion. Green, amber, red and grey mean the four results only.
- Fonts: Newsreader (headings) and Hanken Grotesk (text), stored in `app/fonts/` with their SIL Open Font License files and loaded with `next/font/local`, so the pages load nothing from other sites. `components/brand-mark.tsx` draws the seal.
- Tests: `web/tests/*.spec.ts` (Playwright, in Chromium, Firefox and WebKit, with made-up API answers in `fake-staff-api.ts`): one file for each part of the site, `slow-loading.spec.ts` (forms before the scripts are there) and `skeleton.spec.ts` (what every page shows while it loads). Server side: `tests/CertVerify.Api.IntegrationTests/Site/StaticSiteTests.cs` and `tests/CertVerify.Api.IntegrationTests/Auth/SessionTests.cs`.
