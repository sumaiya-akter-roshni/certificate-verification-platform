<!-- Generated: 2026-12-21 | Files scanned: 61 | Token estimate: ~650 -->

# Frontend codemap

The staff site is Blazor with static server rendering: the server makes each page, forms post back, no component uses `@rendermode`, and the portal server calls the API. The public site is Next.js, built to static files; the browser calls the API.

## AdminPortal, for staff (`src/CertVerify.AdminPortal/Components/`)

| Address | Page | Who |
|---|---|---|
| `/login` | `Account/Login.razor`: password, then code or first 2FA set-up | anyone |
| `/` | `Pages/Home.razor` with `LedgerHealthPanel` (Auditor, Super Admin) | any login |
| `/certificates` | `Pages/Certificates/CertificateList.razor` -> `CertificateTable` -> `StatusBadge` | any login |
| `/certificates/new` | `Pages/Certificates/NewDraft.razor` -> `DraftFieldset` | Issuer, Super Admin |
| `/certificates/{id}` | `Pages/Certificates/CertificateDetail.razor` -> `DraftFieldset`, `StatusBadge`: edit, submit, delete, approve, reject | any login; buttons by role |
| `/approvals` | `Pages/Certificates/ApprovalQueue.razor` -> `CertificateTable` | Approver, Super Admin |
| `/certificates/{id}/qr.png`, `/certificate.pdf` | `../Downloads/DownloadEndpoints.cs`: fetches the file from the API | any login; the API checks the role |

`Layout/StaffMenu.cs` also shows links to `bulk-upload`, `audit-log`, `users` and `signing-keys`. Those pages do not exist yet.

### Session

```
login -> cookie .CertVerify.Admin (encrypted; holds the access and refresh tokens)
request -> TokenRefresher (new tokens when under 1 minute is left) -> page -> StaffApi
StaffApi -> BearerTokenHandler adds the access token -> Api
Api answers 401 -> ApiSessionEndedMiddleware: sign out, go to /login?ReturnUrl=...
```

## Public site, for everyone (`web/`)

| Address | Page |
|---|---|
| `/` | `app/page.tsx` -> `components/verify-forms.tsx`: by certificate number, or by exam, roll and registration number |
| `/v/{token}` | `app/v/page.tsx`: the link inside the QR. Checks the signed data after `#`, or the token when there is none |

Both show `components/verify-result.tsx` with one of the four answers. `lib/api.ts` makes the calls.

`src/CertVerify.Api/Site/StaticSite.cs` sends the files from `wwwroot`, one file for every `/v/{token}`, and allows each page's inline scripts by hash. Tests: `web/tests`, `StaticSiteTests`.

The old Blazor `PublicPortal` is still in the solution, but not deployed.

## State, style, scripts of the staff site

- State: none in the browser. It is in the address, the form or the cookie.
- Style: Bootstrap 5.3.3 in `wwwroot/lib`, `wwwroot/app.css`, one `.razor.css` file per component that needs it.
- Own scripts: `wwwroot/nav-menu.js` and `Components/Layout/ReconnectModal.razor.js`.
- Tests: `tests/CertVerify.Portals.Tests`.
