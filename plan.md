# Build plan: ASP.NET Core API + Next.js frontend

**Date:** 2026-12-21 · **Starts from:** commit `e35dbdd` · **Status:** draft, waiting for the [decisions in
section 9](#9-decisions-needed)

## 1. The short answer

The backend is already half built and good, so **keep the ASP.NET Core API and extend it. Replace the two
Blazor portals with two Next.js apps**, and build every remaining screen only in Next.js.

The best order is:

1. **Safety net:** CI and a one-command local setup.
2. **Close the security gaps** in the ledger, audit log, keys and staff sessions. They are cheap to fix now,
   and expensive after revocation and key rotation are built on top of them.
3. **Describe the API** precisely, so that the TypeScript client is generated and never typed by hand.
4. **Move the frontend:** first the public site, then the admin site. Delete each Blazor portal in the pull
   request in which its replacement is complete.
5. **Deploy a demo early**, then add the missing features one by one.

There are 20 steps, 0 to 19. Each step after step 0 is one pull request, or a short series where the step says
so.

Two things to settle before writing frontend code:

- The SRS lists ".NET 10 and C#" as a **course requirement**. A TypeScript frontend needs the course
  supervisor's written OK ([D1](#9-decisions-needed)).
- Some Blazor work is thrown away. It is about ten screens, and most of the admin site does not exist yet, so
  the cost is lowest now.

## 2. Where the project stands

| Area | State |
|------|-------|
| API: login with 2FA, drafts, approval, signing, QR and PDF, public verification, ledger check | Built and tested |
| Blazor portals: login, list, draft, approvals, detail, public verify | Built; will be replaced |
| Staff accounts, search, history, revocation, audit viewer, dashboard counts, bulk upload, key rotation, ledger roots, receipt, phone scanning | Not built, or partly |
| Docker Compose for the whole platform, backup and restore scripts, first accounts, Swagger, Postman | Built and tested; made for the Blazor portals |
| CI, a real server, scheduled backups | Not built |
| Tests | Clean clone on 2026-12-21: build without warnings, 283 of 283 tests pass. 40 of them test the Blazor portals and must be ported |

Requirement by requirement: [RTM](docs/05-rtm/README.md). Known weak points, R-01 to R-16: [arc42
§11](docs/02-arc42/11-risks-and-technical-debt.md). The client proposal v1.0 asked for Next.js, NestJS and
Hyperledger Fabric. This plan returns to **Next.js**, keeps **.NET instead of NestJS**, and keeps the
**signature and hash chain instead of Fabric**, because blockchain was ruled out for the course.

## 3. Target architecture

```mermaid
flowchart TB
    v["Verifier<br/>(phone or computer)"]
    s["Board staff"]
    subgraph vm["One server, Docker Compose"]
        proxy["Reverse proxy<br/>HTTPS"]
        pub["web-public<br/>Next.js"]
        adm["web-admin<br/>Next.js"]
        api["Web API<br/>ASP.NET Core 10"]
        wrk["Worker<br/>.NET background service"]
        db[("PostgreSQL 16")]
    end
    mail["Email Service"]
    v -->|"verify host"| proxy
    s -->|"admin host, restricted"| proxy
    proxy --> pub
    proxy --> adm
    pub -->|"JSON, server to server"| api
    adm -->|"JSON + staff token, server to server"| api
    api --> db
    wrk --> db
    wrk --> mail
```

The browser talks only to Next.js. Next.js talks to the API from its server. The API is **not** reachable from
the internet, except for the public key list. This is the same pattern as the Blazor portals use, so no
protection is lost. Today Nginx also opens `/api/v1/public/` for a mobile app; step 9 closes it if D5 is "yes".

### Main choices

| Question | Choice | Why | Rejected |
|----------|--------|-----|----------|
| Backend | Keep the ASP.NET Core 10 modular monolith | Approval needs one transaction over number, signature, ledger and audit | Rewrite, microservices |
| Frontend | Next.js 16 (App Router), React 19, TypeScript, Tailwind CSS 4 | Owner's decision, and it matches the client proposal | Blazor (works today, but not what is asked) |
| One app or two | **Two apps** in one pnpm workspace: public and admin | Staff sessions stay out of the public server; the admin host can be restricted on the network | One app with route groups |
| How the browser gets data | **Backend for frontend (BFF):** Server Components, Server Actions and Route Handlers call the API | Tokens never reach browser scripts; the API needs no CORS | Browser calls the API directly |
| API types | OpenAPI document in the repository, `openapi-typescript` + `openapi-fetch` | A changed API breaks the build, not the user | Hand-written types |
| Background work | Existing Worker + a `Jobs` table in PostgreSQL | A job is saved in the same transaction as the upload; nothing new to run | Hangfire, message broker, in-memory queue |
| Phone scanning | Installable web page `/scan` (PWA) in the public app | One codebase; the signature check runs in the browser offline | .NET MAUI, Expo: only if [D5](#9-decisions-needed) or the scan test in step 0 says so |
| Uploaded files | A Docker volume behind an `IFileStore` interface | One server is enough | MinIO now |
| Cache | None in version 1 | Verification answers must never be cached; limits are per process | Redis, until a second API or admin instance exists |
| Hosting | One Linux server with Docker Compose | Same setup for demo and production; the API stays private | Vercel + a public API |

### Versions checked on 2026-12-21

Next.js 16.5 (needs Node 20.9 or later), React 19.3, Tailwind CSS 4.3, `openapi-typescript` 7.13,
`openapi-fetch` 0.17, `jose` 6.3, Playwright 1.66, Vitest 5.1. Pin exact versions in the lockfile.

## 4. Folder structure

```text
certificate-verification-platform/
├── src/                          .NET, unchanged layers
│   ├── CertVerify.Domain/  Application/  Infrastructure/  Verification/
│   ├── CertVerify.Api/  Worker/  WebDefaults/
│   ├── CertVerify.PublicPortal/  deleted in step 6
│   └── CertVerify.AdminPortal/   deleted in step 8
├── tests/                        .NET tests
├── web/                          new, pnpm workspace
│   ├── apps/
│   │   ├── public/               proxy.ts, app/page.tsx, app/v/[token], app/scan, app/ledger
│   │   └── admin/                proxy.ts, app/(auth)/login, app/(staff)/…, app/session-ended
│   ├── packages/
│   │   ├── api-client/           openapi.json, generated types, client, problem details
│   │   ├── web-security/         headers, CSP nonce, visitor IP, same-origin check
│   │   └── cert-verify/          offline signature check + shared test vectors (step 16)
│   └── e2e/                      Playwright
├── deploy/                       exists: Compose, Nginx, backup; web apps added in steps 6, 8 and 9
├── .github/workflows/            CI (step 1)
└── docs/                         five pillars + the course documents
```

Keep frontend code by feature (`app/(staff)/certificates/…` with its own components and actions). Add a shared
UI package only when the two apps really share components.

## 5. Designs to follow

### 5.1 Staff session in the admin app

The hardest part of the move. The API's refresh token works **once**; if a replaced token comes back, the API
ends **all** sessions of that user. Two parallel refreshes would log staff out at random.

- Both tokens live in one encrypted cookie: `__Host-` name, `HttpOnly`, `Secure`, `SameSite=Strict`, no expiry
  date. Encrypt with `jose` (`dir` + `A256GCM`); the key comes from the environment.
- The API sends the refresh token **only in a `Set-Cookie` header** (`refreshToken`, path `/api/v1/auth`), not
  in the JSON. The admin server reads it there after login, 2FA and refresh, keeps it in its own cookie, and
  sends it as a `Cookie` header to `/auth/refresh` and `/auth/logout`. It never passes that header on to the
  browser.
- Refresh happens in **one place only: `proxy.ts`**, because Server Components cannot write cookies. In
  Next.js 16 `proxy.ts` always runs on Node.js, so a map in memory works.

```mermaid
sequenceDiagram
    autonumber
    participant B as Browser
    participant P as proxy.ts (admin)
    participant R as Page or action
    participant API as Web API
    B->>P: Request with session cookie
    alt More than 60 seconds left
        P->>R: Continue
    else Token ends soon
        P->>P: Same refresh already running, or done in the last 30 s? Reuse it
        P->>API: POST /api/v1/auth/refresh
        alt New tokens
            P->>R: Continue with the new cookie on the request
            P-->>B: New cookie on the response
        else 401
            P-->>B: Delete cookie, go to login
        else 429 or connection refused
            P->>R: Continue, try again on the next request
        else Timeout, broken connection or 5xx
            P->>R: Continue until the access token ends
            P-->>B: New cookie without the refresh token
        end
    end
    R->>API: Call with bearer token
```

- **After a timeout or a 5xx, never send the same refresh token again.** The API may already have replaced it
  (it still reads the roles after saving), and a second use ends every session of the user. Remove it from the
  cookie, and remember it in memory for requests that are already on the way. When the access token ends, show
  the login page. The Blazor portal retries here; do not copy that.
- `proxy.ts` is not the only guard. Every page and action also calls `requireStaff()`, and the API checks the
  role again. The API is the authority; the web app only hides what is not allowed.
- If the API answers `401` in the middle of a page, go to `/session-ended`, which deletes the cookie.
- Run **one** admin instance. Before adding a second one, move sessions to a shared store.
- Send **one** `X-Forwarded-For` value, the visitor's address as the trusted proxy saw it. Otherwise all staff
  share one login limit. Never pass on a value that came from the browser.
- Server Actions compare `Origin` with the host, but Next.js lets a request **without** `Origin` through.
  Refuse those, and check `Origin` in every Route Handler that changes something.

### 5.2 Pages, caching and headers

| Page | Rendering | Cache |
|------|-----------|-------|
| `/v/[token]`, number and roll search | Server, per request | `no-store`. The roll search stays a POST, so no registration number is in a URL |
| Home, "how it works" | Server, per request | None: a page built in advance cannot carry a nonce |
| Ledger roots, public keys | Server, per request | Data for one hour |
| Admin lists | Server; filters and page number in the URL | `no-store` |
| Forms | Server Actions; field errors from the API's `422` beside each field; `ETag` in a hidden field | None |
| Bulk progress | Small client component that polls a Route Handler | None |
| QR, PDF, uploads | Route Handlers that stream | `no-store` |

- Send the same headers as `src/CertVerify.WebDefaults/` on every answer, including errors: CSP with a fresh
  nonce, HSTS, no framing, no sniffing, no referrer. Only the public app allows the camera, for itself.
- Never prefetch `/v/…` links: every check writes a log row and uses the visitor's limit of 30 a minute.
- Error pages show a support code, never a message from the server. Never log the QR token.

### 5.3 API contract

1. Endpoints return typed results, so OpenAPI knows every response.
2. A test compares the running API's document with `web/packages/api-client/openapi.json` and fails on a
   difference. (Not at build time: the API's start-up needs the database.)
3. `pnpm generate` writes the types; CI fails when they are out of date.

### 5.4 Integrity

What the ledger must prove before revocation is built on it (step 2):

- `EntryHash` covers **every** column: a format label, sequence, event type, certificate ID and number, time,
  payload hash and previous hash, each with its length. Cut the time to what PostgreSQL stores (microseconds)
  when the entry is **created**, and hash the UTC value, or healthy entries will look broken.
- One `Issued` and at most one `Revoked` entry per certificate, enforced by a unique index.
- A revocation has its own payload hash: number, certificate hash, time, reason and actor.
- Trusted public keys are pinned by fingerprint in the API's configuration, outside the database. A key row
  added by someone with database access is then worthless.
- Later, daily roots are published outside the database (step 17), so that even its owner cannot rewrite
  history unnoticed. If a Fabric network is ever wanted, it receives these roots; it does not replace the
  ledger.

### 5.5 Bulk work

- The API stores the file and adds a `Jobs` row in one transaction. The Worker takes jobs with `FOR UPDATE
  SKIP LOCKED` and keeps a time-limited claim, so a crashed job starts again.
- Import in groups of 500 rows; save progress in the same transaction. If a group hits a duplicate, repeat
  that group row by row. Reuse the validator and `DraftChecks`.
- Batch approval runs the **existing** approval handler once per certificate, one after another, each in its
  own transaction. Parallel approval gains nothing, because number and ledger locks already make it serial.
- The Worker acts as the Approver who started the job. Today its `SystemUser` has no user ID, and the approval
  handler refuses that. Replace it with a user set per job from the `Jobs` row, including the IP address for
  the audit log. Before each group, check that this person is still active and still an Approver. The rule
  "not your own draft" applies to each row.

## 6. Rules for every step

Follow [the development workflow](docs/06_Development_Workflow.md): issue → branch → test first → pull request
→ green checks → squash merge. No direct push to `main`, one card in progress per person.

**True after every step:**

- [ ] `dotnet build CertVerify.sln` has no warnings; `dotnet test CertVerify.sln` passes.
- [ ] From step 5: `pnpm -C web lint`, `typecheck`, `test`, `generate:check` and `build` pass.
- [ ] The tamper tests pass: one changed character in a QR, one changed database field and one changed ledger
      row are each caught.
- [ ] No private field in a public answer; no token in anything a browser script can read.
- [ ] No secret in the diff: `gitleaks git --staged --redact` before each commit.
- [ ] Every new endpoint has a role policy or is listed as public in `ApiSecurityTests`.
- [ ] RTM, API design and ERD are updated in the same pull request; a new decision gets an ADR.

**Undo,** when a step does not say otherwise: revert its pull request. Migrations only add tables and columns,
so the older code keeps running. Ledger entries and revocations are never undone.

**Before each pull request,** run the matching ECC reviewers: `ecc:csharp-reviewer` or `ecc:react-reviewer`
plus `ecc:typescript-reviewer` for code, `ecc:database-reviewer` for migrations, `ecc:security-reviewer` for
anything with login, keys, uploads or public data. Start features with the `ecc:tdd-workflow` skill.

## 7. The steps

```mermaid
flowchart LR
    s0["0 Decisions"] --> s1["1 CI + local setup"]
    s1 --> s2["2 Integrity"]
    s1 --> s3["3 Staff access"]
    s1 --> s4["4 API contract"]
    s4 --> s5["5 Web workspace"]
    s5 --> s6["6 Public site"]
    s5 --> s7["7 Admin login"]
    s3 --> s7
    s6 --> s8["8 Admin screens"]
    s7 --> s8
    s8 --> s9["9 Demo deployment"]
    s8 --> s10["10 Staff accounts"]
    s8 --> s11["11 Search + history"]
    s2 --> s12["12 Revocation"]
    s8 --> s12
    s2 --> s11
    s2 --> s13["13 Audit + dashboard"]
    s8 --> s13
    s9 --> s14["14 Bulk upload"]
    s14 --> s15["15 Import + batch"]
    s6 --> s16["16 Phone scanning"]
    s12 --> s16
    s12 --> s17["17 Roots + receipt"]
    s17 --> s18["18 Key rotation"]
    s15 --> s18
    s10 --> s19["19 Handover"]
    s11 --> s19
    s13 --> s19
    s16 --> s19
    s18 --> s19
```

| Phase | Steps | What exists at the end |
|-------|-------|------------------------|
| A. Foundation | 0–4 | Safe, described API with CI |
| B. Next.js | 5–9 | Blazor is gone; a demo runs on a server |
| C. Must features | 10–16 | Every "Must" story, and batch approval |
| D. Extras and handover | 17–19 | Roots, receipt, key rotation, guides, load test |

**With two people or agents:** 2, 3 and 4 can run side by side; then 6 and 7; then 9, 10, 11, 12 and 13. Steps
2, 3, 10–15, 17 and 18 add database migrations. Merge one at a time and **re-create** the later migration
instead of merging the EF model snapshot by hand.

---

### Step 0: Decide and measure

**Why:** D1 can change the whole plan. The baseline was measured on one machine; repeat it on yours.

- [ ] Get answers to D1–D7 ([section 9](#9-decisions-needed)); write each into the SRS or an ADR.
- [ ] Update the SRS (section 2.4 and the MAUI line), `docs/00_Changes_From_Proposal.md` and
      `docs/03_System_Architecture.md` for Next.js and the PWA.
- [ ] Run `dotnet tool restore`, `dotnet build CertVerify.sln`, `dotnet test CertVerify.sln` on a clean clone.
- [ ] **Test scanning now, because two decisions depend on it** (D5, D7). Print two QR codes at 3 cm: today's
      (about 470 characters) and one with the institute's name in the signed data. Scan each 10 times with a
      plain web test page on three inexpensive Android phones, in weak light and in airplane mode. Passed
      means 9 of 10 within 5 seconds. If today's code fails in the browser, use the Expo app in step 16; if
      only the longer one fails, D7 is "no".
- [ ] Create GitHub issues for the steps that have none: 2–9, 18 (key service part) and 19.

**Done when:** D1 has a written answer and ADR-0007 is accepted or rejected.
**Depends on:** nothing.
**If D1 is "no":** do steps 1–4, keep Blazor, and build steps 10–19 in Blazor. The API work is the same.

### Step 1: CI and local setup (issues #29, #30)

**Why:** the workflow requires green checks, but no CI exists. **Branch:** `chore/30-ci-pipeline`, then
`chore/29-docker-compose`.

- [ ] `.github/workflows/ci.yml`: restore, build, test (Docker is available on GitHub's Linux runners),
      coverage report, vulnerable packages, gitleaks. Pin actions to a commit; give the token read-only
      rights.
- [ ] `deploy/docker-compose.dev.yml`: only PostgreSQL 16 and a local mail catcher, for work with
      `dotnet run`. The existing `deploy/docker-compose.yml` runs the finished platform and opens no database
      port. Passwords come from an ignored `.env`; commit only `.env.example` with placeholders.
- [ ] `.gitignore`: it covers `.env` and `/deploy/.env*`, but not the `.env.local` that Next.js uses. Add
      `.env*` and `!.env.example`, plus `.next/`, `out/` and `playwright-report/`.
- [ ] CI also builds the images of `deploy/Dockerfile`, so that a broken image is noticed in the pull request.
- [ ] `.editorconfig` with one separate formatting commit, then `dotnet format --verify-no-changes` in CI.

**Check:** a pull request with a broken test is red;
`docker compose -f deploy/docker-compose.dev.yml up -d` gives a database the API can use.
**Done when:** `main` is green and the README describes the setup.
**Depends on:** 0.
**Undo:** revert; nothing at runtime changes.

### Step 2: Integrity of ledger, audit log and keys

**Why:** risks R-01, R-02, R-03, R-11 and R-12. Revocation, the audit viewer and the public roots all rely on
these tables. No real server exists, so the formats can still change freely. **Series of three pull requests**
(a fourth if D7 is "yes").

- [ ] **2a Ledger:** new `EntryHash` as in [5.4](#54-integrity); unique index on certificate and event type; a
      written format in `docs/05_API_Design.md`. Main files: `src/CertVerify.Domain/Ledger/LedgerChain.cs`,
      `LedgerChainVerifier.cs`, `src/CertVerify.Infrastructure/Ledger/LedgerWriter.cs`. Rewrite first:
      `LedgerChainTests`, `LedgerChainVerifierTests`, `LedgerCheckTests`. Keep the comparison with the
      certificate. **Change `deploy/database/restore.sh` in the same pull request:** it calculates the hash again
      in SQL and would call every healthy backup broken; `BackupRestoreTests` shows it. Development and demo
      databases must be created again: old entries cannot be updated, and saved check results would report
      "history rewritten". Say so in the README; update the ERD.
- [ ] **2b Audit and database roles:** append-only trigger and revoked rights for `AuditLogs`, like
      `LedgerChecks`. On `SigningKeys` the application may add rows and update only status and its dates
      (`RetiredAt`, `CompromisedAt` in step 18), nothing else. In Docker the migrations already
      run as the owner and the apps as a member of `certverify_app`; do the same on developer machines, or a
      missing right is found only after deployment. For private fields, log which field changed, not its values.
- [ ] **2c Keys:** new setting `Signing:TrustedFingerprints` (SHA-256 of the public key). `PublicKeys` returns
      a key only when its fingerprint is listed. In development the local key is trusted without it. Elsewhere
      the API does not start when its **own** key is missing there; this check runs before
      `RegisterSigningKeyAsync`, whose "another key is active" case stays as it is. `ApiFactory` pins its test
      key, and `deploy/setup.sh` writes the fingerprint of the key it makes.
- [ ] **2c, public key list (FR-29):** `GET /.well-known/certificate-keys`, a JWK Set of the pinned Active and
      Retired keys, cached for one hour, with its own limit per IP. It uses the same `IPublicKeys` rules.
- [ ] R-12: if D7 is "yes", sign the institute's name as payload version 2, in its own pull request.

**Tests first:** change each ledger column in turn → "broken"; a second `Revoked` entry → refused; update or
delete an audit row as the application role → refused; insert a new key row and a certificate signed with it →
**Tampered**; a key from the list verifies a certificate with its `kid`.
**Done when:** these pass and R-01, R-02, R-03 and R-11 are closed in arc42 §11, and R-12 is closed or
accepted there.
**Depends on:** 1.
**Undo:** revert each pull request; re-create development databases.
**Reviewers:** `ecc:security-reviewer`, `ecc:database-reviewer`.

### Step 3: Staff access takes effect at once

**Why:** R-08 and R-10. A removed user keeps access for up to about 15 minutes, and a code can be used twice.

- [ ] Put the security stamp into the **access token**; today only the short login tokens carry it. On every
      staff request, check that the user is active and the stamp is current (one lookup by primary key).
- [ ] One method for "access changed": it updates the stamp and revokes the user's refresh tokens. Changing a
      role does not update the stamp by itself. Step 10 uses this method.
- [ ] Refuse an authenticator code that was already used. Identity's own check does not say which time step
      matched, so write a small check that does, and store `LastUsedStep` per user (new column).
- [ ] Give refresh and logout their own rate limit.

**Tests first:** deactivate a user → the next request is `401`; change a role → the old token is refused; same
code twice → the second is refused; the existing `SessionTests` still pass.
**Main files:** `src/CertVerify.Api/Setup/ApiAuthentication.cs`,
`src/CertVerify.Infrastructure/Identity/AuthService.cs`.
**Done when:** R-08 and R-10 are closed.
**Depends on:** 1.
**Undo:** revert.

### Step 4: Typed API contract

**Why:** R-14. The OpenAPI document (shown by Swagger in development) already has the success answers. It
lacks the error answers and stable operation names, and nothing notices when it changes.

- [ ] Give every endpoint a stable name (`.WithName`) and its errors (`.ProducesProblem`,
      `.ProducesValidationProblem`); describe the known `type` values.
- [ ] Check that numbers appear as numbers, not "integer or string", and enums as string unions.
- [ ] Add the contract test of [5.3](#53-api-contract) and one command that updates the file.

**Check:** the contract test fails when a property is renamed.
**Done when:** every endpoint has a success type and its error types.
**Depends on:** 1.
**Undo:** revert; response bodies do not change.

### Step 5: Web workspace and public shell

**Why:** the shared base for both apps, small enough to review well.

- [ ] `web/` as a pnpm workspace with fixed versions, strict TypeScript, ESLint, Tailwind, Vitest, Playwright.
- [ ] `packages/api-client`: generated types, a server-only client with a timeout, Problem Details parsing.
- [ ] `packages/web-security`: headers, nonce, visitor IP and origin check, ported from
      `src/CertVerify.WebDefaults/`.
- [ ] `apps/public`: layout, home page with "how it works" and staff login link (FR-28), error and 404 pages.
- [ ] CI job for `web/`; `output: 'standalone'`; environment variables checked at start-up.
- [ ] English texts in one message file per app, so that Bangla (D6) can be added without touching pages.

**Check:** Playwright confirms all headers on `/`, on a 404 and on an error, a new nonce per request, and no
inline script without it.
**Done when:** the home page runs against the real API beside Blazor.
**Depends on:** 4, and D1 = yes.
**Undo:** delete `web/`.
**Skills:** `ecc:nextjs-turbopack`, `ecc:frontend-a11y`.

### Step 6: Public verification, then delete the Blazor public portal

**Why:** the smallest complete replacement (US-15, 16, 17, 18). It proves the approach before the admin site.

- [ ] `/v/[token]`: exactly one result with colour, icon and text; public fields; time of the check.
- [ ] **Check the signed part of the QR.** The link carries the signature after `#`, which browsers never
      send. The Blazor page ignores it, so a changed QR opened as a link still shows Authentic. **One scan
      must stay one API call**, or it costs two of the visitor's 30 checks and writes two log rows that can
      disagree. So the server renders only "Checking…" and calls nothing. A small client component sends the
      whole link once to a Route Handler, which calls `/public/verify/qr`.
- [ ] Links without `#`, and browsers without JavaScript (a link inside `<noscript>`), use a server-rendered
      page that checks by token and says that the QR's signature was not checked.
- [ ] Number search and roll search; if D3 says so, the number search asks for a second detail (R-09). This
      changes the API too.
- [ ] Friendly pages for "too many checks" and "service not available". Never show Invalid for a failure.
- [ ] Port the public cases of `tests/CertVerify.Portals.Tests`, then delete `src/CertVerify.PublicPortal/`
      and those tests.
- [ ] In the same pull request, point the `public` service of `deploy/docker-compose.yml` to the Next.js image
      and take `PublicPortal` out of the loop in `deploy/Dockerfile`; otherwise no image builds any more.

**Check:** Playwright: authentic, revoked (set by SQL, because nothing can revoke before step 12), changed QR
→ Tampered, unknown → Invalid, limit reached, API down; 360 px wide; axe finds nothing serious. The visitor's
IP reaches the API's limiter; one scan writes one log row.
**Done when:** the old tests' behaviour is covered and FR-17 is Implemented.
**Depends on:** 5.
**Undo:** revert the pull request; Blazor comes back with it.

### Step 7: Admin login and session

**Why:** the riskiest frontend part, so it gets its own pull request without other screens.

- [ ] `/login` in two stages (password, then code) and first-time authenticator setup with a QR.
- [ ] Session, refresh, gating and logout exactly as in [5.1](#51-staff-session-in-the-admin-app).
- [ ] After login, return only to a local path; port the table of allowed and refused addresses.
- [ ] Logout ends the session in the API too, and still clears the cookie when the API is down.

**Tests first (Vitest):** ten parallel requests → one refresh; `401` ends the session; `429` tries again
later; after a timeout or `5xx` the same token is **never** sent again; a damaged cookie means "logged out",
not an error.
**Playwright:** a session survives an access-token expiry; cookie flags; a form post from another origin is
refused.
**Done when:** a staff user can log in and out, and no token appears in HTML, scripts or browser storage.
**Depends on:** 3, 5.
**Undo:** revert; Blazor admin still runs.
**Reviewer:** `ecc:security-reviewer`.

### Step 8: Admin screens, then delete the Blazor admin portal

**Why:** finish the move before adding features, so nothing is built twice. **Series of three pull requests.**

- [ ] **8a** Certificate list with status filter and pages, detail, QR and PDF download, ledger health panel.
- [ ] **8b** New draft, edit, delete with confirmation, submit; institution search instead of the first 100.
- [ ] **8c** Approval queue, approve, reject with reason; then remove Blazor.
- [ ] Buttons follow role and state as today; "someone else saved first" (`412`) keeps the typed text.
- [ ] The menu shows only pages that exist (R-15).
- [ ] In 8c: port the rest of `tests/CertVerify.Portals.Tests`; delete that project,
      `src/CertVerify.AdminPortal/` and the portal-only parts of `WebDefaults`. Change the `admin` service and
      `deploy/Dockerfile` as in step 6.

**Check:** Playwright: an Issuer creates and submits, a different Approver approves, the public site shows
Authentic; an Issuer cannot approve their own draft.
**Done when:** no `.razor` file is left and ADR-0006 is superseded.
**Depends on:** 6, 7.
**Undo:** revert 8c; Blazor works until then.

### Step 9: Demo deployment

**Why:** deployment problems should appear now, not in the last week. Much of this step exists already in
`deploy/`: app images that do not run as root, one Compose file, Nginx with HTTPS and two hosts, `X-Forwarded-For`
replaced by the proxy, a one-time `database-setup` that runs as the owner and creates the first Super Admin
with a random password, and tested backup and restore scripts. What is left:

- [ ] A server and two names, with a real HTTPS certificate that renews itself.
- [ ] Limit the admin host to an allow-list or VPN.
- [ ] Nginx passes on `/.well-known/certificate-keys` from the API. If D5 is "yes", remove `/api/v1/public/`
      there: no mobile app needs it, and all checks then come through the web app. **This changes
      `docs/03_System_Architecture.md` section 7.**
- [ ] Health checks for the two web apps in Compose. `/health` of the API checks the database and the signer.
      JSON logs with a correlation ID from web to API.
- [ ] `deploy/setup.sh` makes demo accounts only when asked (R-13); today they are made unless somebody clears
      `DEMO_PASSWORD`.
- [ ] Run `backup.sh` every night, encrypt the file and copy it to another machine; keep a separate, offline
      copy of `deploy/.env` with the signing key. Alert when no new backup arrives.

**Check:** a clean server reaches "verify a certificate" with the written steps only; a restore into an empty
database passes the ledger check; a port scan shows only 80 and 443.
**Done when:** the demo address works and R-05 is closed.
**Depends on:** 8.
**Undo:** deploy the previous image tags; migrations only add, never remove, until 19.
**Skills:** `ecc:docker-patterns`, `ecc:deployment-patterns`.

### Step 10: Staff accounts and master data (US-01, #1)

- [ ] API and screens (wireframe A9): list, create, change role, deactivate; Super Admin only; every action
      audited.
- [ ] Invitation by a one-time link that expires: the person sets password **and** authenticator with it.
      Until then the account cannot log in. This also closes the gap that a password alone can set up the
      first 2FA.
- [ ] A change of role or state ends that user's sessions, with the method from step 3.
- [ ] The last active Super Admin cannot be deactivated or lose the role.
- [ ] Screens to add and edit exams and institutions; add this requirement to the SRS first.

**Tests first:** expired or used invitation; last Super Admin; an Issuer gets `403`.
**Done when:** US-01's acceptance criteria pass.
**Depends on:** 8 (and so 3).
**Undo:** revert; the migration only adds.

### Step 11: Search and history (US-08, #8 · US-09, #9)

- [ ] Search by number, name, roll or registration; filter by status, exam, year, institute; 20 per page.
- [ ] Name search needs an index that supports "contains" (`pg_trgm`); check with `EXPLAIN` on 1 million rows.
- [ ] `GET /certificates/{id}/history` from audit log and ledger: who, what, when. Hide values of private
      fields.

**Check:** a script fills 1 million rows in a throwaway database; each filter answers in under 1 second.
**Done when:** FR-08 and FR-09 are Implemented.
**Depends on:** 2b, 8.
**Reviewer:** `ecc:database-reviewer`.

### Step 12: Revocation (US-22, #22 · US-18, #18)

- [ ] `POST /certificates/{id}/revoke` for Approvers, reason required. In one transaction: revocation row,
      status, ledger entry with its own payload hash, audit entry.
- [ ] Confirmation dialog that asks for the certificate number; no way back (R8 in the ERD).
- [ ] Public verification shows Revoked when **either** the status **or** a `Revoked` ledger entry says so. A
      status that was set back in the database is then caught at once, not only at night.
- [ ] The result shows the date and never the reason. If status, revocation row and ledger disagree, the date
      comes from the ledger entry.

**Tests first:** revoke twice; two people at once; revoke a draft; set the status back and delete the
revocation row (`ApiFactory.TamperAsync`, because triggers refuse it otherwise) → still Revoked; QR, number
and roll search all agree.
**Done when:** issue → approve → verify → revoke → verify works in Playwright, and FR-18 and FR-22 are
Implemented.
**Depends on:** 2a, 8.
**Reviewer:** `ecc:security-reviewer`.

### Step 13: Audit viewer and dashboard (US-24, #24 · US-27, #27)

- [ ] Audit list for Auditor and Super Admin: filter by user, action, dates, certificate; read-only.
- [ ] CSV export, streamed; cells that start with `=`, `+`, `-` or `@` are made harmless. The export is
      audited.
- [ ] Also audit QR and PDF downloads, as the proposal asks.
- [ ] Dashboard: counts per status, recent certificates, verifications of the last 7 days by result, ledger
      health with the time of the last check.

**Done when:** FR-24 and FR-27 are Implemented; an Issuer cannot open the audit log.
**Depends on:** 2b, 8.

### Step 14: Bulk upload and preview (US-11, #11 · US-12, #12)

**Series of two pull requests:** 14a jobs, file store and template; 14b upload, check and preview.

- [ ] `Jobs` table and Worker loop as in [5.5](#55-bulk-work); `IFileStore` on a volume shared by API and
      Worker.
- [ ] Template download (`.xlsx` with one example row). ClosedXML (MIT) can write and read it.
- [ ] Upload `.xlsx` or `.csv`, at most 10 MB, with its own size limit: the API's general limit is 1 MB. Check
      the content, not only the file name; limit rows and unpacked size; store under a random name. Audit each
      upload.
- [ ] **Next.js cuts bodies off at 10 MB without an error** when `proxy.ts` runs, and a 10 MB file plus form
      data is larger. Leave the upload route out of the `proxy.ts` matcher and check session and origin inside
      the route, or raise `experimental.proxyClientMaxBodySize`. Do not use a Server Action (1 MB limit).
      Raise the reverse proxy's limit too.
- [ ] Background check of all rows: missing column rejects the file and names it; duplicates inside the file
      and against the database; preview with valid and invalid rows and reasons.

**Tests first:** a file of exactly 10 MB arrives complete (same hash) through the whole chain; wrong type,
empty file, missing column, 10,000 rows, a file that unpacks to a huge size, a Worker stopped in the middle.
**Done when:** US-11's and US-12's criteria pass.
**Depends on:** 9 (shared volume), 8.
**Reviewer:** `ecc:security-reviewer`.

### Step 15: Import, submit and batch approval (US-13, #13 · US-14, #14)

**Series of two pull requests:** 15a import and submit; 15b batch approval.

- [ ] Import valid rows as drafts, with progress, a summary and a downloadable error report.
- [ ] `POST /bulk-uploads/{id}/submit`. **The API design has no such endpoint**, but only submitted drafts can
      be approved. Add it to `docs/05_API_Design.md`.
- [ ] Batch approval in the Worker as in [5.5](#55-bulk-work). The Worker now needs the signing key; it has no
      open port.
- [ ] Rows that the Approver created are skipped and counted.

**Tests first:** stop the Worker during import and during approval → no duplicate, no gap in numbers, no
missing ledger entry; audit rows name the Approver, not the system; the Approver loses the role half-way → the
rest stops; a single approval still works meanwhile.
**Check:** 10,000 rows import in under 5 minutes (SRS target).
**Done when:** US-13's and US-14's criteria pass.
**Depends on:** 14.

### Step 16: Phone scanning, also offline (US-19, #19 · US-20, #20)

**Why:** the last "Must" stories. The scan test in step 0 already decided between this web page and an Expo
app, which would reuse the TypeScript check.

- [ ] `packages/cert-verify`: `jose` checks ES256 with the cached key list, using the **same test vectors** as
      `tests/CertVerify.Verification.Tests`.
- [ ] `/scan`: installable, works offline after one online visit. Camera reading uses the browser's
      `BarcodeDetector` where it exists and a JavaScript reader otherwise. A photo of a QR can be chosen
      instead (FR-VER-05). The home page links to it (FR-LAND-02).
- [ ] Offline result: "Signature valid, **revocation not checked**". It must not look like the green
      Authentic. When online, it uses the normal check with channel `mobile`.
- [ ] A key ID that is not in the stored list gives "go online to check", never Tampered and never a green
      result.
- [ ] Separate messages for unreadable, foreign and damaged codes; manual entry works.
- [ ] The service worker never stores `/v/…` or any API answer. Stored keys expire after 7 days without a
      connection, because a phone cannot learn offline that a key was compromised.

**Done when:** US-19's and US-20's criteria pass on a real phone in airplane mode.
**Depends on:** 6, 12.
**Undo:** remove the route and ship a service worker that removes itself.

### Step 17: Published ledger roots and receipt (US-26, #26 · US-21, #21)

- [ ] The Worker writes one Merkle root a day over the full `EntryHash` values, by sequence range, and signs
      it.
- [ ] Public page `/ledger` with date, range and root. Also publish the roots **outside** the server, for
      example in a dated file in a public Git repository; otherwise the database owner could change both.
- [ ] Nightly check: recompute old roots and compare them with the published ones.
- [ ] Receipt: PDF with result, number and time of the check, no private data, and "valid at this moment".

**Done when:** a changed old entry is reported even after all later hashes were recomputed; FR-21 and FR-26
are Implemented.
**Depends on:** 2a, 12.

### Step 18: Key service and rotation (US-25, #25)

**Why:** R-06 and R-07. The private key is a PEM in the memory of an internet-connected system.

- [ ] A second `ISigningService` that only sends digests to a key service (Azure Key Vault in the SRS; D4).
      Keep the local signer for development.
- [ ] Rotation: add the new fingerprint to the configuration, deploy, then activate the key in the app
      (wireframe A11). New certificates use it; Retired keys still verify.
- [ ] Rule for a **compromised** key (D4), with a new `CompromisedAt` column. Proposal: a certificate stays
      valid when a root published **before** that time covers its ledger entry; every other one is Tampered.
      The online check decides this. Compromised keys leave the public list, so phones say "go online".
- [ ] Rotation and "compromised" need a second Super Admin to confirm. Audit both.

**Tests first:** old and new certificates verify after rotation; the key list has both; key service down →
approval answers `503` and nothing is half-issued.
**Done when:** FR-25 is Implemented and R-06 and R-07 are closed.
**Depends on:** 2c, 15, 17.
**Reviewer:** `ecc:security-reviewer`.

### Step 19: Prove the targets and hand over

- [ ] Load test: 100 people verifying, 95 % under 500 ms (NFR-07). The limit is per IP, so raise it in the
      test environment only.
- [ ] Accessibility check of both sites, keyboard included; 360 px; Bangla if D6 says yes.
- [ ] Restore drill from last night's backup, with the time written down. Run `docs/09_Security_Checklist.md`
      again.
- [ ] Guides for administration, issuing, bulk upload, verification and phone scanning, plus an operations
      page (deploy, restore, rotate, "ledger is broken", "key is exposed"). The proposal asks for these.
- [ ] Update arc42, C4, RTM and ADRs to the final state; tag the release.

**Done when:** no "Must" row in the RTM is open, and a person who did not build it can deploy and verify a
certificate using only the documents.
**Depends on:** all earlier steps.

## 8. Testing and risks

| Level | Tool | Covers |
|-------|------|--------|
| Unit, .NET | xUnit | Rules, validators, canonical JSON, ledger, layers |
| Integration | xUnit + Testcontainers | Endpoints, roles, transactions, triggers, contract |
| Unit, web | Vitest | Session refresh, return address, error mapping, offline check |
| End to end | Playwright | The journeys in steps 6, 8, 12, 15, against real API and database |
| By hand | Real phones | Camera and offline mode |

Coverage: 80 % of changed code, 100 % for `CertVerify.Verification`, the ledger rules and the session code.

| Risk of this plan | What limits it |
|-------------------|----------------|
| The course requires .NET for the frontend too | D1 before step 5; steps 1–4 are useful either way |
| Random logouts from parallel refreshes | One refresh place, one instance, test with ten parallel requests |
| Two frontends at once for too long | Only steps 5–8; no new feature in Blazor |
| A protection is lost in the move | The portal tests are the checklist; delete Blazor only after they are ported |
| Scanning in a browser is too weak | Test on real phones in step 0; Expo as second choice |
| Too much scope for the deadline | Stop after step 16: every "Must" story is done. Steps 17 and 18 are extras, but **never drop step 9, or the restore drill and guides of step 19** |
| Next.js moves quickly | Exact versions, small dependency list, one planned update per sprint |

## 9. Decisions needed

| ID | Question | Who | Suggested answer | Blocks |
|----|----------|-----|------------------|--------|
| D1 | Is a Next.js/TypeScript frontend allowed, although the SRS says ".NET 10 and C#"? | Course supervisor | Yes, in writing; the backend stays .NET | 5 and later |
| D2 | Which fields are public? Is GPA one of them? | Education board | Name, exam, year, institute, result; GPA is shown today; keep it only if the Board agrees | 6 |
| D3 | Numbers are sequential, so anyone can collect names and results one number at a time. Ask for a second detail? | Education board | Yes: number **and** registration number. The QR link stays a single step | 6 |
| D4 | Which key service, who may rotate, and what happens to certificates of a compromised key? | Education board, maintainers | Azure Key Vault; two Super Admins; valid if a published root proves it was issued before | 18 |
| D5 | May the phone app be an installable web page instead of .NET MAUI? | Course supervisor | Yes, if the scan test in step 0 passes | 16 |
| D6 | Is Bangla part of version 1? | Education board | Public site yes, admin site later | 6, 19 |
| D7 | The institute's name is not signed, only its code. Sign it too? | Maintainers | Yes, as payload version 2, if the longer QR passes the scan test in step 0 | 2 |

## 10. Changing this plan

Tick the boxes in the pull request that does the work. Split a step when its pull request gets too large to
review. Never renumber: use 12a, 12b. A dropped step keeps its heading with one line that says why. A new
technical decision becomes an ADR, not a paragraph here.
