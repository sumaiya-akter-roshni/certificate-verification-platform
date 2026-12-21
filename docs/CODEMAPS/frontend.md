<!-- Generated: 2026-12-21 | Files scanned: 61 | Token estimate: ~650 -->

# Frontend codemap

Two Blazor sites with static server rendering: the server makes each page, forms post back, and no component uses `@rendermode`. The browser never calls the API; the portal server does.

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

## PublicPortal, for everyone (`src/CertVerify.PublicPortal/Components/`)

| Address | Page |
|---|---|
| `/` | `Pages/Home.razor`: search by certificate number (GET), or by exam, roll and registration number (POST) |
| `/v/{token}` | `Pages/Verify/VerifyResultPage.razor`: the link inside the QR |

Both show `Verify/VerifyResultView.razor` with one of the four answers. `Api/VerifyApi.cs` makes the calls.

The QR link ends with `#` and the signature. Browsers never send that part, so this page checks the token only.

## State, style, scripts

- State: none in the browser. It is in the address, the form or the cookie.
- Style: Bootstrap 5.3.3 in `wwwroot/lib`, `wwwroot/app.css`, one `.razor.css` file per component that needs it.
- Own scripts: `wwwroot/nav-menu.js` and `Components/Layout/ReconnectModal.razor.js`.
- Tests: `tests/CertVerify.Portals.Tests`.
