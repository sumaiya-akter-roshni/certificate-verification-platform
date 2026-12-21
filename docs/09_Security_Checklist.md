# Security Checklist

**Project:** Secure Digital Certificate Verification Platform
**Document:** 09 — Security checklist
**Checked on:** 20 December 2026
**Based on:** [01_SRS_and_User_Stories.md](01_SRS_and_User_Stories.md) (NFR-SEC-01 to 06), [03_System_Architecture.md](03_System_Architecture.md) section 8

Each item was checked in the code and, where it can be seen from outside, in the running apps in Production mode. "Test" names the automated test that fails if the rule is broken later.

---

## 1. Results

| Requirement | Result | How it works | Test |
|---|---|---|---|
| **NFR-SEC-01** HTTPS only | Done | HTTP is redirected to HTTPS. HSTS tells browsers to use HTTPS only for one year (not sent in development or for `localhost`). | `PortalSecurityTests`, `ApiSecurityTests` |
| **NFR-SEC-02** No secrets in code | Done | Secrets come from user-secrets or environment variables. The API does not start without a JWT key. The git history was searched for keys, passwords and tokens: nothing found. | — |
| **NFR-SEC-03** Server-side validation, no SQL injection | Done | FluentValidation on every draft; the public search checks its fields. All queries go through EF Core; the two raw SQL commands take only parameters. JSON bodies are limited to 1 MB. | `CreateDraftTests`, `VerifyManualTests`, `ApiSecurityTests` |
| **NFR-SEC-04** Rate limits | Done | Per visitor IP and minute (an IPv6 /64 block counts as one visitor): public verify 30, login and 2FA 10, everything together 600. Over the limit: `429` with `Retry-After`. | `ApiSecurityTests`, `LoginTests`, `VerifyByTokenTests` |
| **NFR-SEC-05** Errors hide details | Done | The API answers with Problem Details and no exception text. The portals show one plain page with a support code; the details are only in the server log. | `A_crash_shows_no_internal_detail`, `An_error_page_shows_no_internal_detail` |
| **NFR-SEC-06** Security headers and anti-forgery | Done | Section 2. Every portal form needs an anti-forgery token; its cookie is `Secure`, `HttpOnly` and `SameSite=Strict`. | `PortalSecurityTests`, `AdminPortalTests` |

Other points that were checked:

| Point | Result |
|---|---|
| Every API endpoint needs a login, except a fixed list | Done. `Every_endpoint_needs_a_login_except_the_listed_ones` fails if a new endpoint is left open by mistake. |
| Login does not tell which emails exist | Mostly. An unknown email gives the same answer and costs the same password check as a wrong password. **Known limit:** after 5 wrong passwords a real account answers "Account locked" (FR-AUTH-05, API design 2.1), and an unknown email does not. We keep it so that staff know why they cannot sign in; the limit of 10 tries a minute slows down guessing. |
| Login cannot send the user to another site | Done. Only paths of the portal itself are accepted as `ReturnUrl`. |
| Logs hold no passwords, tokens or student data | Done. Text from a QR that fails its signature check is not logged, because anyone can write it. |
| Packages with known vulnerabilities | None (`dotnet list package --vulnerable --include-transitive`). |
| Unescaped HTML in pages | None (`MarkupString` is not used). |

---

## 2. Security headers

Set in `src/CertVerify.WebDefaults` for the API and the admin portal, and in `frontend/public-site/proxy.ts` for the public site, on every answer including errors. Keep the two the same.

| Header | Value | Protects against |
|---|---|---|
| `Content-Security-Policy` | Portals: only our own files; inline scripts need a random nonce that changes with every answer. API: nothing may load, except the Swagger page, which exists only in development. | Injected scripts (XSS) |
| `Strict-Transport-Security` | One year | Downgrade to HTTP |
| `X-Frame-Options` and `frame-ancestors` | Never in a frame | Clickjacking |
| `X-Content-Type-Options` | `nosniff` | Files run as another type |
| `Referrer-Policy` | `no-referrer` | Leaking a certificate link to other sites |
| `Permissions-Policy` | No camera, microphone or location | Misuse of device features |
| `Cross-Origin-Opener-Policy` | `same-origin` | Attacks from another window |

**When you write a page:** do not use `onclick="..."`, `style="..."` or `<script>` with code inside. The browser will not run them. Use a `.js` or `.css` file, Blazor's own `@onclick`, or `onClick` in a React client component. In React do not use `style={...}` either; use Tailwind classes.

**A page that needs the camera** (QR scan in the browser) must first get `camera=(self)` in `SecurityHeadersMiddleware` (admin) or `proxy.ts` (public site).

**CORS is not turned on.** Browsers never call the API directly: the portals call it from their own server. Without CORS, other websites cannot read the API's answers.

---

## 3. What I fixed during this check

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

- [x] Set `AllowedHosts` to the real address in each app (now `*`).
- [x] Set `ReverseProxy__KnownNetworks__0` to the Docker network. In the portals it makes them believe Nginx; in the API it makes it believe Nginx and the portals. Without it, all visitors share one rate limit, and each app logs a warning at start.
- [x] Only Nginx may be reachable from the internet. The portal and API ports must stay inside the Docker network. The Next.js site believes `X-Forwarded-For` from anyone who can reach it, so this matters most there.
- [x] Nginx must overwrite `X-Forwarded-For` with the visitor's address (`$remote_addr`), and send `X-Forwarded-Proto $scheme`. Without the second one the portals give no cookies, so no form works.
- [x] Nginx allows TLS 1.2 and 1.3 only.
- [x] Give the secrets as environment variables: `ConnectionStrings__CertVerify`, `Jwt__SigningKey`, `Signing__PrivateKeyPem`, `Verification__IpHashKey`. Use new values, not the development ones.
- [x] The apps connect to the database as `certverify_app`, not as `postgres`.
- [x] `ASPNETCORE_ENVIRONMENT` is `Production` (the default in the images).
- [ ] Set up the nightly backup and keep an encrypted copy on another machine ([10](10_Backup_and_Restore.md)).
- [ ] Replace the self-signed HTTPS certificate with a real one.
- [ ] Clear `DEMO_PASSWORD` before the first start, so a real server has no demo accounts.
- [x] Save the portals' Data Protection keys in a volume, so a restart does not sign everyone out.

Not built yet: an automatic secrets scan and package scan on every pull request. They belong to the CI pipeline (issue 30).

---

## 5. How to check again

```powershell
dotnet list package --vulnerable --include-transitive
dotnet test
```

The public site, in `frontend/public-site`. Its tests need the build first:

```powershell
npm audit
npm run build
npm test
```

Headers of a running app:

```powershell
curl.exe -I http://localhost:7171/verify
```
