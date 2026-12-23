# Security Checklist

**Project:** Secure Digital Certificate Verification Platform
**Document:** 09 — Security checklist
**Last checked against the code:** 22 December 2026
**Based on:** [01_SRS_and_User_Stories.md](01_SRS_and_User_Stories.md) (NFR-SEC-01 to 06), [03_System_Architecture.md](03_System_Architecture.md) section 8

Each rule below was checked in the code on 22 December 2026. "Test" names the automated test that fails if the rule is broken later. The tests live in `tests/CertVerify.Api.IntegrationTests` unless the name says otherwise.

---

## 1. Results

| Requirement | Result | How it works | Test |
|---|---|---|---|
| **NFR-SEC-01** HTTPS only | Done | HTTP is redirected to HTTPS. HSTS tells browsers to use HTTPS only for one year (not sent in development or for `localhost`). | `ApiSecurityTests` |
| **NFR-SEC-02** No secrets in code | Done | Secrets come from user-secrets or environment variables. The API does not start without a JWT key. The git history was searched for keys, passwords and tokens: nothing found. | — |
| **NFR-SEC-03** Server-side validation, no SQL injection | Done | FluentValidation on every draft; the public search checks its fields. All queries go through EF Core; the two raw SQL commands take only parameters. JSON bodies are limited to 1 MB. | `CreateDraftTests`, `VerifyManualTests`, `ApiSecurityTests` |
| **NFR-SEC-04** Rate limits | Done | Per visitor IP and minute (an IPv6 /64 block counts as one visitor): public verify and public ledger 30, login and 2FA 10, refresh and logout 60, everything together 600. Over the limit: `429` with `Retry-After`. | `ApiSecurityTests`, `LoginTests`, `VerifyByTokenTests` |
| **NFR-SEC-05** Errors hide details | Done | The API answers with Problem Details and no exception text. The pages show one plain sentence; the details are only in the server log. | `A_crash_shows_no_internal_detail` |
| **NFR-SEC-06** Security headers and anti-forgery | Done | Section 2. The staff API needs the access token in a header, and another site cannot send that. Only refresh and logout work with a cookie alone: it is `__Host-`, `Secure`, `HttpOnly` and `SameSite=Strict`, and requests from another site are refused. | `StaticSiteTests`, `SessionTests`, `LoginTests` |

Other points that were checked:

| Point | Result |
|---|---|
| Every API endpoint needs a login, except a fixed list | Done. `Every_endpoint_needs_a_login_except_the_listed_ones` fails if a new endpoint is left open by mistake. |
| A key added to the database cannot sign certificates | Done. The API trusts its own key and the older ones named in `Signing:TrustedFingerprints`, a setting outside the database. Anything signed with another key shows Tampered (`ForgedKeyTests`). |
| A revoked certificate cannot be made genuine again in the database | Done. Every public check compares number, hash and status with the ledger entries of the certificate (`IssuedRecord.AgreesWithLedger`, used by `VerifyCertificateHandler`). The changed-database cases are in `ChangedDatabaseTests`. **Known limit:** if the ledger entry is deleted too, only the nightly check finds it. |
| Login does not tell which emails exist | Mostly. An unknown email gives the same answer and costs the same password check as a wrong password. **Known limit:** after 5 wrong passwords a real account answers "Account locked" (FR-AUTH-05, API design 2.1), and an unknown email does not. We keep it so that staff know why they cannot sign in; the limit of 10 tries a minute slows down guessing. |
| Login cannot send the user to another site | Done. Only staff pages of this site are accepted as `returnUrl` (`web/tests/staff-session.spec.ts`). |
| Scripts cannot take the long session | Done. The refresh token (7 days) is in a cookie that scripts cannot read. The access token (15 minutes) is only in the memory of the page, never in browser storage. **Known limit:** a script that runs inside our page could use the access token until it ends; the content policy stops such scripts. |
| The staff API is not on the public address | Done. Nginx answers `/api`, `/staff`, `/health`, `/swagger` and `/openapi` there with 404. The only API paths that the public address passes on are `/api/v1/public/` and `/.well-known/`. The staff pages and the staff API are open only on the admin address, which can be limited to the office network. |
| Logs hold no passwords, tokens or student data | Done. Text from a QR that fails its signature check is not logged, because anyone can write it. |
| Packages with known vulnerabilities | None when last checked. The CI workflow runs `dotnet list package --vulnerable --include-transitive` and `npm audit` on every pull request. |
| Unescaped HTML in pages | None (`dangerouslySetInnerHTML` is not used in `web/`). |

---

## 2. Security headers

Set in one place, `src/CertVerify.WebDefaults`, for the API and the pages, on every answer including errors.

| Header | Value | Protects against |
|---|---|---|
| `Content-Security-Policy` | Pages: only our own files, and the inline scripts that Next.js made, allowed by their hash (`StaticSite`). API: nothing may load, except the Swagger page, which may use its own files. That page is off outside development, unless `Swagger:Enabled` is true, as on the live demo. | Injected scripts (XSS) |
| `Strict-Transport-Security` | One year. Not sent in development or on `localhost` | Downgrade to HTTP |
| `Cache-Control` | `no-store` on every API answer that does not set its own. Public verification answers and the QR image and PDF also use `no-store` | Old answers (for example a revoked certificate shown as valid) and private data kept in caches |
| `X-Frame-Options` and `frame-ancestors` | Never in a frame | Clickjacking |
| `X-Content-Type-Options` | `nosniff` | Files run as another type |
| `Referrer-Policy` | `no-referrer` | Leaking a certificate link to other sites |
| `Permissions-Policy` | The camera for our own pages only (the scan page); no microphone or location | Misuse of device features |
| `Cross-Origin-Opener-Policy` | `same-origin` | Attacks from another window |

**When you write a page:** do not use `onclick="..."`, `style="..."` or `<script>` with code inside. The browser will not run them. In `web/` use `onClick` and Tailwind classes, never `style={...}`.

**The camera** is allowed with `camera=(self)` in `SecurityHeadersMiddleware` and `web/vercel.json`, for the scan page `/scan/`. The browser still asks the visitor first.

**CORS is not turned on.** All pages have the same address as the API. Without CORS, other websites cannot read the API's answers.

---

## 3. What I fixed during this check

The check was made with the first websites, in Blazor. They are gone; the same rules hold for the Next.js pages.

| Found | Fixed |
|---|---|
| No security headers on the API or the portals; no HSTS on the API | Section 2 |
| The admin portal did not pass on the staff member's IP, so all staff shared one login limit of 10 a minute, and the audit log showed the portal's IP | The portal now passes the real IP |
| Token refresh, logout and staff endpoints had no rate limit | Total limit per IP |
| An unknown email was answered faster than a real one, which told an attacker which accounts exist | Same work for both |
| `ReturnUrl` accepted a tab character, which some browsers read as a link to another site | Control characters are refused |
| The error pages showed developer advice from the project template | Plain message with a support code |
| A busy API (429 or 5xx) during a token refresh signed the staff member out | Only a refused token ends the session |
| The portals' log held the token of each QR link | Only warnings and errors of these calls are logged |
| The menu used an inline `onclick` | Moved to `nav-menu.js` |

---

## 4. To do at deployment

The Docker Compose setup ([12](12_Deployment.md)) does the ticked ones. The others depend on the server.

- [x] Set `AllowedHosts` to the real addresses. Docker Compose sets it from the two host names; the settings file itself keeps `*`.
- [x] Set `ReverseProxy__KnownNetworks__0` to the Docker network. It makes the API believe Nginx. Without it, all visitors share one rate limit, and the API logs a warning at start.
- [x] Only Nginx may be reachable from the internet. The API port must stay inside the Docker network.
- [x] Nginx must overwrite `X-Forwarded-For` with the visitor's address (`$remote_addr`), and send `X-Forwarded-Proto $scheme`. Without the second one, an older browser cannot renew the session.
- [x] Nginx allows TLS 1.2 and 1.3 only.
- [x] Give the secrets as environment variables: `ConnectionStrings__CertVerify`, `Jwt__SigningKey`, `Signing__PrivateKeyPem`, `Verification__IpHashKey`. Use new values, not the development ones.
- [x] The apps connect to the database as `certverify_app`, not as `sa`.
- [x] `ASPNETCORE_ENVIRONMENT` is `Production` (the default in the images).
- [ ] Set up the nightly backup and keep an encrypted copy on another machine ([10](10_Backup_and_Restore.md)).
- [ ] Replace the self-signed HTTPS certificate with a real one.
- [ ] Clear `DEMO_PASSWORD` before the first start, so a real server has no demo accounts.

The CI workflow (`.github/workflows/checks.yml`) runs the package scan, the secrets scan (gitleaks) and the tests on every pull request. The workflow does not deploy anything.

---

## 5. How to check again

```powershell
dotnet list package --vulnerable --include-transitive
dotnet test
```

The Next.js pages, in `web`. The tests need the build first, and Chrome:

```powershell
npm audit
npm run build
npm test
```

Headers of the platform running in Docker ([12](12_Deployment.md)):

```powershell
curl.exe -k -I https://localhost/
```
