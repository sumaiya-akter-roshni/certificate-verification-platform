# Build plan

**Date:** 2026-12-22 · **Starts from:** commit `1daa6b2` · **Setup:** decided, see [section 3](#3-decisions)

This is the only plan of the project. It says **what to do, in which order, and who does it**. How the finished
system works is in [document 15](docs/15_Three_Tier_Architecture_Plan.md).

## 1. The short answer

- **Backend:** ASP.NET Core 10 Web API in three tiers. It exists and works; we extend it.
- **Database:** Microsoft SQL Server. Today it is PostgreSQL, so the database code moves first.
- **Hosting:** the API and the database run on MonsterASP.NET.
- **Frontend:** Next.js, built to static files that the API serves. The public pages are done; the staff pages are
  still Blazor.

**The assignment comes first.** The teacher asks for a Web API with login, DTOs, a mapper, three tiers, two models
for each person and a Postman collection. The frontend is optional, and its public part exists already. So the API
comes first: it is finished and online, together with the public pages, at step 8. The staff pages come after that.

## 2. What the teacher asks

| # | Requirement | State | What is left |
|---|-------------|-------|--------------|
| 1 | Web API application | Met | Nothing |
| 2 | Authentication and authorization | Met | Nothing |
| 3 | DTO and mapper | Met | Nothing |
| 4 | 3-tier architecture | Met | Nothing |
| 5 | At least 2 models for each person | **Partly** | Steps 4, 5 and 6 |
| 6 | Complete Postman collection | Met | Add every new endpoint |
| 7 | API documentation in Notion (optional) | Not started | Step 13 |
| 8 | Frontend that uses the API (optional) | Met | Public pages: Next.js. Staff pages move from Blazor to Next.js in step 10 |

The proof for each row, with files and test results, is in
[document 17](docs/17_Assignment_Requirements.md).

## 3. Decisions

| Question | Decision | Record |
|----------|----------|--------|
| Which database? | SQL Server 2025, with append-only ledger tables | [ADR-0009](docs/adr/0009-use-sql-server.md) |
| Where does it run? | API and database on MonsterASP.NET. Course demo with made-up students only | [ADR-0011](docs/adr/0011-host-demo-on-monsterasp.md) |
| Which frontend? | Next.js as static files, served by the API | [ADR-0010](docs/adr/0010-use-nextjs-static-files.md) |
| Is TypeScript allowed? | Yes. The assignment says "any frontend framework" | [Document 17](docs/17_Assignment_Requirements.md) |
| Blockchain? | No, by the teacher's instruction. Signature and hash chain instead | [ADR-0001](docs/adr/0001-no-blockchain.md) |

Still open:

| ID | Question | Who | Suggested answer | Needed for step |
|----|----------|-----|------------------|-----------------|
| Q1 | A certificate number alone shows name, institute and GPA, and numbers are in order. Ask for the registration number too? | Team | Yes. The QR link stays one step | 7 |
| Q2 | Phone app in .NET MAUI, or a scan page on the website? The assignment asks for neither | Team | Scan page, if a test with three phones works | 12 |
| Q3 | Should the pages also be in Bangla? | Team | Public pages only | 9 |
| Q4 | The signature covers the number of the institute (EIIN), not its name (R-12). Sign the name too? | Team | No for the demo. Show the EIIN beside the name. Signing it makes the QR code longer | 3 |

## 4. Who owns which models

Each person builds their models through **all three tiers**, with DTOs, a mapper profile, tests and Postman requests.
Then each person can explain a complete part of the system.

| Person (GitHub) | Models | Feature | State |
|-----------------|--------|---------|-------|
| `sumaiya-akter-roshni` | `Certificate`, `Exam`, `Institution`, `LedgerEntry`, `LedgerCheck` | Create, approve, sign, check the ledger | Built |
| `ALPHAMAN-0` | `Revocation`, `AuditLog` | Revoke a certificate; read and export the audit log | Tables exist, features are steps 4 and 5 |
| `tithi584` | `BulkUpload`, `BulkUploadRowError` | Upload a file, preview, import | Tables exist, feature is step 6 |

"Tables exist" means that the model class and its table are there. The endpoint, handler, DTO and mapper are not.

**One feature through the three tiers.** Files marked "new" do not exist yet.

| Tier | Revocation (step 4) | AuditLog (step 5) | BulkUpload (step 6) |
|------|---------------------|-------------------|---------------------|
| 1. Presentation, `src/CertVerify.Api/` | `RevokeRequest`, `RevokedResponse` and the endpoint in `Certificates/CertificateEndpoints.cs` | new `Auditing/AuditLogEndpoints.cs` | new `BulkUploads/BulkUploadEndpoints.cs` |
| 2. Business Logic, `src/CertVerify.Application/` | new `Certificates/RevokeCertificateHandler.cs` | new in `Auditing/`: `AuditLogFilter`, `AuditLogItem`, `IAuditLogReader` | new `BulkUploads/`: handlers, row checks, `BulkUploadDetails`, `RowErrorItem` |
| 2. Mapper, AutoMapper | `Revocation` → `RevokedResponse` in `ApiProfile` | new `Mapping/AuditLogProfile.cs` | new `Mapping/BulkUploadProfile.cs` |
| 2. Models, `src/CertVerify.Domain/` | `Certificates/Revocation.cs` | `Auditing/AuditLog.cs` | `BulkUploads/` |
| 3. Data Access, `src/CertVerify.Infrastructure/` | `Certificates/CertificateRepository.cs` | new `Auditing/AuditLogReader.cs` | new `BulkUploads/BulkUploadRepository.cs` |

The owners of the other steps are suggestions. Change them in the table of the step.

## 5. Order of the steps

```mermaid
flowchart LR
    s1["1 Automatic checks"] --> s2["2 SQL Server"]
    s2 --> s3["3 Protect ledger,<br/>audit log, keys"]
    s3 --> s4["4 Revocation"]
    s3 --> s5["5 Audit log"]
    s2 --> s6["6 Bulk upload"]
    s3 -->|"6c only"| s6
    s3 --> s7["7 API ready<br/>for the internet"]
    s4 --> s8["8 MonsterASP.NET"]
    s5 --> s8
    s6 --> s8
    s7 --> s8
    s1 --> s9["9 Next.js public,<br/>the rest"]
    s8 --> s10["10 Next.js staff"]
    s9 --> s10
    s10 --> s11["11 Search, accounts,<br/>dashboard"]
    s11 --> s12["12 Extras"]
    s12 --> s13["13 Handover"]
```

| Part | Steps | What exists at the end |
|------|-------|------------------------|
| A. Safe base | 1–3 | SQL Server, with every change tested automatically |
| B. Assignment | 4–8 | **Every required point is met. The API and the public pages are online** |
| C. Frontend | 9–10 | All pages in Next.js; Blazor is gone |
| D. Complete | 11–13 | The remaining stories, guides and handover |

**Working at the same time:** 6a and 6b can start after step 2. After step 3, steps 4, 5, 6 and 7 can run side by side.
The rules, DTOs and unit tests of steps 4 to 6 need no database, so they can start today. Steps 2 to 6 change the
database: merge one at a time, and create the later migration again instead of merging it by hand.

Step 9 is small and needs only step 1, so it can be done at any time.

**If time runs out:** stop after step 8. The assignment is then complete.

---

### Step 1: Automatic checks (#30)

**Suggested owner:** `sumaiya-akter-roshni`

- [ ] GitHub Actions: build, all tests, secret scan (gitleaks) and vulnerable packages on every pull request. Show
      the test coverage; the SRS asks for 80 %.
- [ ] A new test: no endpoint uses `CertVerify.Infrastructure`. Today that rule for tier 1 is kept, but not tested.
- [ ] The same for `web/`: `npm ci`, type check, build, browser tests and `npm audit`, with Node.js 24.
- [ ] `.gitignore`: add `.env*` with the exception `!.env.example`.
- [ ] Decide what happens with the open pull requests, see [section 7](#7-open-pull-requests). Close #29: Docker Compose
      exists, and Redis, MinIO and Seq are not needed.

**Done when:** a pull request with a broken test is red.

### Step 2: Move to SQL Server

**Suggested owner:** `ALPHAMAN-0` · **Design:** [document 15, section
6](docs/15_Three_Tier_Architecture_Plan.md#6-tier-3-from-postgresql-to-sql-server)

- [ ] **Program:** change the files listed in that section. In the trial they were 16, 11 of them in
      `src/CertVerify.Infrastructure`. Delete the old migrations and make a new first one.
- [ ] **Ledger tables:** `LedgerEntries`, `LedgerChecks` and `AuditLogs` are append-only.
- [ ] **Tests:** `ApiFactory.cs` and `PostgresFixture.cs` start a SQL Server container. Some tests change or delete
      ledger rows on purpose, and SQL Server now refuses that. Test each changed column in `CertVerify.Domain.Tests`,
      where no database is needed. For the other cases, `TamperAsync` replaces the whole table with a normal one, as a
      real attacker would have to.
- [ ] **Docker:** SQL Server in `deploy/docker-compose.yml`; change `create-app-user.sh` and `setup.sh`. `setup.sh`
      makes demo accounts only when asked (R-13).
- [ ] **Backup:** replace `backup.sh`, `restore.sh` and `BackupRestoreTests` with an export through `sqlpackage`.
- [ ] **Documents, in the same pull request:** README ("Run locally"), CONTRIBUTING, RUNBOOK, the ERD, documents 03, 10
      and 12, arc42, C4 and the [RTM](docs/05-rtm/README.md).

**Tried on 2026-12-22:** the SQL Server 2025 container also starts on a Mac with an Apple chip (with
`--platform linux/amd64`), and it refuses to change a row of an append-only table.
**Tests first:** 40 approvals at the same moment give 40 numbers in a row; two tokens that differ only in upper and
lower case stay different; changing a ledger row is refused, also for the owner.
**Done when:** all tests pass on SQL Server, and no file in `src/` mentions Npgsql.
**Depends on:** 1.

### Step 3: Protect ledger, audit log and keys

These are the safety gaps in today's code. They must be closed before anything is built on them. The ledger format can
never change after real data exists. Until step 8 there is none, so put these table changes into the first migration of
step 2 and create the development databases again.

- [ ] **3a Ledger** (`sumaiya-akter-roshni`): the hash covers **every** column: format label, number, event type,
      certificate, time and both hashes. At most one `Issued` and one `Revoked` entry for each certificate.
      Compare with the ledger in every public check, not only at night. Closes R-02 and R-17.
- [ ] **3b Audit log** (`ALPHAMAN-0`): the log keeps which private field changed, not its old and new value. A test
      proves that a row cannot be changed or deleted. Closes R-03 and R-11.
- [ ] **3c Keys** (`sumaiya-akter-roshni`): trust a key only when its fingerprint is in the setting
      `Signing:TrustedFingerprints`, outside the database. Closes R-01.
- [ ] **3d Institute name** (Q4): sign it too, or write in arc42 that the team accepts R-12.

**Tests first:** change each ledger column in turn → "broken" (unit test); add a new key and a certificate signed with
it → **Tampered**; set a revoked certificate back to Issued → the public check still finds it.
**Done when:** R-01, R-02, R-03, R-11 and R-17 are closed, and R-12 is closed or accepted, in [arc42
§11](docs/02-arc42/11-risks-and-technical-debt.md).
**Depends on:** 2.

### Step 4: Revoke a certificate (#22, #18)

**Owner:** `ALPHAMAN-0` · **Model:** `Revocation`

- [ ] `POST /api/v1/certificates/{id}/revoke` for Approvers. The request holds the reason and, as confirmation, the
      certificate number.
- [ ] One transaction: revocation row, new status, ledger entry, audit entry. It can never be undone.
- [ ] The public answer is **Revoked** with the date. It never shows the reason.
- [ ] Postman: revoke; revoke twice; wrong role; verify afterwards.

**Tests first:** a draft cannot be revoked; two people revoke at once → one succeeds; QR, number and roll search all
say Revoked.
**Done when:** FR-22 and FR-18 are Implemented in the RTM.
**Depends on:** 3a, 3b.

### Step 5: Read the audit log (#24, #9)

**Owner:** `ALPHAMAN-0` · **Model:** `AuditLog`

- [ ] `GET /api/v1/audit-logs` for Auditor and Super Admin: filter by user, action, dates and certificate; paged;
      read-only.
- [ ] `GET /api/v1/audit-logs.csv` with the same filters. Cells that start with `=`, `+`, `-` or `@` are made harmless.
- [ ] `GET /api/v1/certificates/{id}/history`: who did what and when, from audit log and ledger.
- [ ] Write downloads of QR and PDF to the log, as the proposal asks.
- [ ] Postman: list, each filter, export, wrong role.

**Tests first:** an Issuer gets `403`; no private value in any answer; the filters work together.
**Done when:** FR-24 is Implemented in the RTM.
**Depends on:** 3b.

### Step 6: Bulk upload (#11, #12, #13, #14)

**Owner:** `tithi584` · **Models:** `BulkUpload`, `BulkUploadRowError` · pull request #46 already makes test files

Three pull requests:

- [ ] **6a** Template download; upload of `.xlsx` or `.csv` up to 10 MB; check every row; preview with the reason
      for each wrong row. The file is checked by its content, not only by its name.
- [ ] **6b** Import the valid rows as drafts, submit them, error report as CSV. The API design has no endpoint for
      submitting a whole upload yet: add `POST /api/v1/bulk-uploads/{id}/submit` to
      [document 05](docs/05_API_Design.md).
- [ ] **6c** Approve a whole batch. It runs the normal approval once for each certificate, one after another. Rows
      that the Approver created are skipped and counted.
- [ ] The work runs inside the API as a background service. The status of the `BulkUpload` row is the job list, so
      work continues after a restart. Read the file in small parts: the host allows 256 MB of memory.
- [ ] Postman: template, upload, status, errors, import, submit, approve.

**Tests first:** missing column; empty file; duplicate rows; a restart in the middle → nothing twice and nothing
missing; the approval entries name the Approver, not the system.
**Done when:** FR-11 to FR-14 are Implemented in the RTM.
**Depends on:** 2. For 6c also 3a.

### Step 7: Make the API ready for the internet

**Suggested owner:** `sumaiya-akter-roshni` · **Design:** [document 15, section
4](docs/15_Three_Tier_Architecture_Plan.md#4-tiers-1-and-2-changes-in-the-api)

Today Nginx hides the staff endpoints. On MonsterASP.NET everyone can reach them, so this step is not optional.

- [ ] A removed user or role loses access at once, not after 15 minutes (R-08). A used 2FA code does not work twice
      (R-10).
- [ ] `refresh` and `logout` refuse a request that a browser sends from another website: the `Origin` header is there
      and is not our address. Requests without that header still work, because Postman and today's Blazor staff site
      send none. Both endpoints get their own request limit.
- [ ] The number search asks for a second detail, if Q1 is "yes" (R-09). Change `web/components/verify-forms.tsx`
      and the Postman requests in the same pull request.
- [ ] The nightly check runs inside the API, because the host allows one program. Then delete `CertVerify.Worker` and
      its Docker service, or the check would run twice.
- [ ] The Board's public keys are published at `/.well-known/certificate-keys` (FR-29, a "Must" in the SRS). Add this
      address to `NotPages` in `StaticSite.cs`. Otherwise the "Page not found" page answers instead. Most tests
      run without the pages and would not notice, so test it with them, as `StaticSiteTests` does.
- [ ] `/health` also asks the database. The PDF prints Bangla names (R-18, R-19).
- [ ] The end of the ledger is published at a public address ([ADR-0012](docs/adr/0012-publish-ledger-head.md)).
- [ ] The first-login gap: until 2FA is set up, the password alone is enough. Log in to every account once, before
      the address is shared.

**Tests first:** switch a user off → the next request is `401`; the same code twice → refused; stop the database →
`/health` fails.
**Done when:** the [security checklist](docs/09_Security_Checklist.md) is done again for this setup.
**Depends on:** 3.

### Step 8: Put the API on MonsterASP.NET

**Suggested owner:** `ALPHAMAN-0` · **Design:** [document 15, section
8](docs/15_Three_Tier_Architecture_Plan.md#8-hosting-on-monsteraspnet)

- [ ] Create the website and the SQL Server database. **Ask for HTTPS on the first day:** it needs a support ticket,
      and nobody may log in before it works.
- [ ] Two database users: the owner makes the tables from your computer, the website uses one that can only read and
      write.
- [ ] Build `web/` and copy the pages into the published API, with a "Demo" banner on every page.
- [ ] Settings as environment variables on the host, never in the repository. A signing key made only for the demo.
- [ ] A GitHub Action wakes the site every night and saves the end of the ledger.
- [ ] Export the database before every update and once a week. The free plan makes no backups.

**Done when:** the whole Postman collection, with the new features of steps 4 to 6, passes against the public address,
and a phone shows Authentic for a printed QR code.
**Depends on:** 4, 5, 6 and 7. Create the website and ask for HTTPS earlier, because the answer takes time.

Swagger is off on a real host, so show the staff part with Postman, or with the Blazor staff site on your own computer.

> **Checkpoint: every required point of the assignment is now met.**

### Step 9: Next.js public pages

**Suggested owner:** `sumaiya-akter-roshni` · **Design:** [document 15, section
3](docs/15_Three_Tier_Architecture_Plan.md#3-tier-1-the-nextjs-pages)

**Done in #56:** `web/` with the check by number and by exam, the page behind the QR code, and the API that sends the
pages. The page sends the whole QR link, so a changed QR code shows Tampered (closes R-16). 11 browser tests.

Still to do:

- [ ] Home page: introduction, "How it works" and a link to the staff login (FR-28). Use the texts of #53 and #54.
- [ ] Delete the old Blazor `PublicPortal` and its tests. Nothing uses it any more.
- [ ] The OpenAPI description also lists the error answers, so the pages can rely on them (R-14).
- [ ] Try the pages in Edge, Firefox and Safari. Until now they were only tried in Chrome.

**Done when:** FR-28 is Implemented in the RTM, and `PublicPortal` is gone.
**Depends on:** 1.

### Step 10: Next.js staff pages

Each person builds the pages for their own models.

- [ ] Login with 2FA. The access token stays in memory only, and only one tab renews it at a time.
- [ ] `sumaiya-akter-roshni`: list, new draft, details, approval queue, ledger panel.
- [ ] `ALPHAMAN-0`: revoke with confirmation, audit log with filters and export, history.
- [ ] `tithi584`: upload, preview, import, batch approval.
- [ ] The menu shows only pages that exist (R-15).
- [ ] Delete `AdminPortal` and `CertVerify.Portals.Tests`, also from `deploy/`, after browser tests cover the same cases.

**Done when:** no `.razor` file is left, and Playwright can log in, create, approve, verify and revoke.
**Depends on:** 8 and 9.

### Step 11: Remaining features

- [ ] Search and filters for certificates (#8).
- [ ] Staff accounts by invitation (#1). The last Super Admin cannot be removed.
- [ ] Dashboard with counts (#27).
- [ ] Pages for exams and institutions. Today a new exam year needs SQL (R-13).

**Done when:** FR-01, FR-08, FR-27 and FR-28 are Implemented in the RTM, and nobody needs SQL for daily work.
**Depends on:** 10.

### Step 12: Extras

- [ ] Change of the signing key (#25), with a rule for certificates of a stolen key (R-07). A key vault is only needed
      for a real installation (R-06).
- [ ] Page of daily ledger roots (#26) and receipt (#21).
- [ ] Phone scanning, also offline (#19, #20), as decided in Q2.

**Done when:** each story passes its acceptance criteria, or the team writes "not in this version" here.
**Depends on:** 11. The assignment does not ask for these; the SRS calls #19 and #20 "Must".

### Step 13: Handover

- [ ] Copy the API documentation to Notion (optional in the assignment). Source:
      [document 05](docs/05_API_Design.md) and the summaries in Swagger.
- [ ] Short guides for issuing, bulk upload, verifying and running the system.
- [ ] Restore an export into an empty database, once, and write down how long it took.
- [ ] Practise the demo in [document 17, section 9](docs/17_Assignment_Requirements.md#9-show-it-to-the-teacher).

**Done when:** each person can show their own models through all three tiers.

---

## 6. True after every step

- [ ] The build has no warnings, and all tests pass.
- [ ] Every new endpoint has a role or is listed as public, and is in the Postman collection. Two tests check this:
      `ApiSecurityTests` and `PostmanCollectionTests`.
- [ ] A model never leaves the API. Answers are DTOs, filled by AutoMapper.
- [ ] Endpoints call handlers, handlers call interfaces. No endpoint reads a table.
- [ ] No private field in a public answer. No secret in the change: `gitleaks git --staged --redact`.
- [ ] The RTM, the API design and the ERD are updated in the same pull request. A new big decision gets a record in
      [docs/adr](docs/adr/README.md).

Work follows [document 06](docs/06_Development_Workflow.md): issue → branch → test first → pull request → review →
squash merge. Each person commits their own models from their own account, so the history shows who built what.

## 7. Open pull requests

Checked on 2026-12-22. #55 (3-tier plan) and #56 (Next.js public site) are merged.

| Pull request | What it is | Suggestion |
|--------------|------------|------------|
| #53, #54 Blazor pages | New pages in the old public portal, which is replaced by `web/` | Do not merge. Write the pages again in `web/` in step 9, with the same texts and layout |
| #46 Test data generator | Makes CSV and Excel files | Merge. Step 6 needs it |
| #52 HTTPS for an own server | For the Docker setup | Useful for a real installation, not for MonsterASP.NET |

## 8. Main risks

| Risk | What we do |
|------|------------|
| All merged program code is from one person, but the teacher wants two models from each | Steps 4 to 6 come before hosting and frontend |
| HTTPS on the free plan comes late | Ask on the first day of step 8. Second choice: Azure's free services |
| The program needs more than 256 MB | Measure after step 6. Second choice: Azure |
| The free host is stopped or changed | Weekly export; the setup steps work on any host with IIS and SQL Server |
| A real student is entered | "Demo" banner and made-up data only. The host's terms forbid real personal data |
| Two people change the database at once | One database pull request at a time |

All known faults, R-01 to R-20: [arc42 §11](docs/02-arc42/11-risks-and-technical-debt.md).

## 9. Changing this plan

Tick the boxes in the pull request that does the work. Do not renumber steps: use 6a, 6b. A dropped step keeps its
heading and one line that says why.
