# Build plan

**Date:** 2026-12-22 · **Built:** steps 1 to 7 and 9 to 12 · **Online:** step 8, with a few points left · **Open:** 13 · **Setup:** decided, see [section 3](#3-decisions)

This is the only plan of the project. It says **what to do, in which order, and who does it**. How the finished
system works is in [document 15](docs/15_Three_Tier_Architecture_Plan.md).

## 1. The short answer

- **Backend:** ASP.NET Core 10 Web API in three tiers. It exists and works; we extend it.
- **Database:** Microsoft SQL Server 2025. Done.
- **Hosting:** online since 22 December 2026. The pages are on Vercel, the API on Render, and the database on MonsterASP.NET ([ADR-0020](docs/adr/0020-api-on-render.md)).
- **Frontend:** Next.js, built to static files. The public and the staff pages are done; Blazor is deleted.

**The assignment comes first.** The teacher asks for a Web API with login, DTOs, a mapper, three tiers, two models
for each person and a Postman collection. The frontend is optional, and its public part exists already. So the API
came first. What is still missing for the assignment is step 6, the two models of `tithi584`.

## 2. What the teacher asks

| # | Requirement | State | What is left |
|---|-------------|-------|--------------|
| 1 | Web API application | Met | Nothing |
| 2 | Authentication and authorization | Met | Nothing |
| 3 | DTO and mapper | Met | Nothing |
| 4 | 3-tier architecture | Met | Nothing |
| 5 | At least 2 models for each person | **Partly** | Step 6 |
| 6 | Complete Postman collection | Met | Step 6 adds its endpoints |
| 7 | API documentation in Notion (optional) | Not started | Step 13 |
| 8 | Frontend that uses the API (optional) | Met | Public pages: Next.js. Staff pages: Next.js too |

The proof for each row, with files and test results, is in
[document 17](docs/17_Assignment_Requirements.md).

## 3. Decisions

| Question | Decision | Record |
|----------|----------|--------|
| Which database? | SQL Server 2025, with append-only ledger tables | [ADR-0009](docs/adr/0009-use-sql-server.md) |
| Where does it run? | API on Render, database on MonsterASP.NET. Course demo with made-up students only | [ADR-0011](docs/adr/0011-host-demo-on-monsterasp.md), [ADR-0020](docs/adr/0020-api-on-render.md) |
| Which frontend? | Next.js as static files | [ADR-0010](docs/adr/0010-use-nextjs-static-files.md) |
| Where do the pages run? | On Vercel, which passes `/api` on to the API on Render. With Docker the API still sends them | [ADR-0014](docs/adr/0014-pages-on-vercel.md) |
| Is TypeScript allowed? | Yes. The assignment says "any frontend framework" | [Document 17](docs/17_Assignment_Requirements.md) |
| Blockchain? | No, by the teacher's instruction. Signature and hash chain instead | [ADR-0001](docs/adr/0001-no-blockchain.md) |

Two former questions are answered: the number search also asks for the registration number (Q1), and the name of the
institute is not signed, only its number, the EIIN (Q4, risk R-12 is accepted). A name can therefore not be changed
through the API either.

Still open:

| ID | Question | Who | Suggested answer | Needed for step |
|----|----------|-----|------------------|-----------------|
| Q2 | Phone app in .NET MAUI, or a scan page on the website? The assignment asks for neither | Team | Scan page, if a test with three phones works | 12 |
| Q3 | Should the pages also be in Bangla? | Team | Public pages only | 9 |

## 4. Who owns which models

Each person builds their models through **all three tiers**, with DTOs, a mapper profile, tests and Postman requests.
Then each person can explain a complete part of the system.

| Person (GitHub) | Models | Feature | State |
|-----------------|--------|---------|-------|
| `sumaiya-akter-roshni` | `Certificate`, `Exam`, `Institution`, `LedgerEntry`, `LedgerCheck` | Create, approve, sign, check the ledger | Built |
| `ALPHAMAN-0` | `Revocation`, `AuditLog` | Revoke a certificate; read and export the audit log | **Built** |
| `tithi584` | `BulkUpload`, `BulkUploadRowError` | Upload a file, preview, import | Template, test files, upload, preview (6a), import (6b) and batch approval (6c) built. The upload, preview, import and batch approval were written from the `ALPHAMAN-0` account, with `tithi584` as co-author |

"Tables exist" means that the model class and its table are there. The endpoint, handler, DTO and mapper are not.

**One feature through the three tiers.** Files marked "new" do not exist yet.

| Tier | Revocation (step 4) | AuditLog (step 5) | BulkUpload (step 6) |
|------|---------------------|-------------------|---------------------|
| 1. Presentation, `src/CertVerify.Api/` | `RevokeRequest`, `RevokedResponse` and the endpoint in `Certificates/CertificateEndpoints.cs` | new `Auditing/AuditLogEndpoints.cs` | `BulkUploads/BulkUploadEndpoints.cs`, `BulkUploads/UploadGate.cs` |
| 2. Business Logic, `src/CertVerify.Application/` | new `Certificates/RevokeCertificateHandler.cs` | new in `Auditing/`: `AuditLogFilter`, `AuditLogItem`, `IAuditLogReader` | `BulkUploads/`: `UploadFileHandler`, `BulkRowChecks`, `BulkUploadSummary`, `RowError`, `PreviewRow` |
| 2. Mapper, AutoMapper | `Revocation` → `RevokedResponse` in `ApiProfile` | new `Mapping/AuditLogProfile.cs` | `Mapping/BulkUploadProfile.cs` |
| 2. Models, `src/CertVerify.Domain/` | `Certificates/Revocation.cs` | `Auditing/AuditLog.cs` | `BulkUploads/` |
| 3. Data Access, `src/CertVerify.Infrastructure/` | `Certificates/CertificateRepository.cs` | new `Auditing/AuditLogReader.cs` | `BulkUploads/`: `BulkUploadRepository`, `BulkUploadReader`, `UploadFileReader` |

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
    s4 --> s8["8 Online:<br/>Render, MonsterASP.NET, Vercel"]
    s5 --> s8
    s7 --> s8
    s1 --> s9["9 Next.js public,<br/>the rest"]
    s9 --> s10["10 Next.js staff"]
    s10 --> s11["11 Search, accounts,<br/>dashboard"]
    s11 --> s12["12 Extras"]
    s12 --> s13["13 Handover"]
    s6 --> s13
    s8 --> s13
```

| Part | Steps | What exists at the end |
|------|-------|------------------------|
| A. Safe base | 1–3 | SQL Server, with every change tested automatically |
| B. Assignment | 4–8 | **Every required point is met, and the platform is online** |
| C. Frontend | 9–10 | All pages in Next.js; Blazor is gone |
| D. Complete | 11–13 | The remaining stories, guides and handover |

**Working at the same time:** 6a and 6b can start after step 2. After step 3, steps 4, 5, 6 and 7 can run side by side.
The rules, DTOs and unit tests of steps 4 to 6 need no database, so they can start today. Steps 2 to 6 change the
database: merge one at a time, and create the later migration again instead of merging it by hand.

**If time runs out:** finish steps 6 and 8. The assignment is then complete.

---

### Step 1: Automatic checks (#30)

**Suggested owner:** `sumaiya-akter-roshni`

- [x] GitHub Actions: build, all tests, secret scan (gitleaks) and vulnerable packages on every pull request. Show
      the test coverage; the SRS asks for 80 %.
- [x] A new test: no endpoint uses `CertVerify.Infrastructure`. Today that rule for tier 1 is kept, but not tested.
- [x] The same for `web/`: `npm ci`, type check, build, browser tests and `npm audit`, with Node.js 24.
- [x] `.gitignore`: add `.env*` with the exception `!.env.example`.
- [x] Decide what happens with the open pull requests, see [section 7](#7-open-pull-requests).
- [x] Close #29: Docker Compose exists, and Redis, MinIO and Seq are not needed.

**Done when:** a pull request with a broken test is red.

### Step 2: Move to SQL Server

**Suggested owner:** `ALPHAMAN-0` · **Design:** [document 15, section
6](docs/15_Three_Tier_Architecture_Plan.md#6-tier-3-from-postgresql-to-sql-server)

- [x] **Program:** change the files listed in that section. In the trial they were 16, 11 of them in
      `src/CertVerify.Infrastructure`. Delete the old migrations and make a new first one.
- [x] **Ledger tables:** `LedgerEntries`, `LedgerChecks` and `AuditLogs` are append-only.
- [x] **Tests:** `ApiFactory.cs` and `DatabaseFixture.cs` start a SQL Server container. Some tests change or delete
      ledger rows on purpose, and SQL Server now refuses that. Test each changed column in `CertVerify.Domain.Tests`,
      where no database is needed. For the other cases, `TamperAsync` replaces the whole table with a normal one, as a
      real attacker would have to.
- [x] **Docker:** SQL Server in `deploy/docker-compose.yml`; change `create-app-user.sh` and `setup.sh`. `setup.sh`
      makes demo accounts only when asked (R-13).
- [x] **Backup:** `backup.sh`, `restore.sh` and `BackupRestoreTests` work with SQL Server. An export through `sqlpackage` is only for MonsterASP.NET (step 8).
- [x] **Documents:** README ("Run locally"), CONTRIBUTING, RUNBOOK, the ERD, documents 03, 10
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

- [x] **3a Ledger** (`sumaiya-akter-roshni`): the hash covers **every** column: format label, number, event type,
      certificate, time and both hashes. At most one `Issued` and one `Revoked` entry for each certificate.
      Compare with the ledger in every public check, not only at night. Closes R-02 and R-17.
- [x] **3b Audit log** (`ALPHAMAN-0`): the log keeps which private field changed, not its old and new value. A test
      proves that a row cannot be changed or deleted. Closes R-03 and R-11.
- [x] **3c Keys** (`sumaiya-akter-roshni`): trust a key only when its fingerprint is in the setting
      `Signing:TrustedFingerprints`, outside the database. Closes R-01.
- [x] **3d Institute name** (Q4): not signed. R-12 is accepted in arc42.

**Tests first:** change each ledger column in turn → "broken" (unit test); add a new key and a certificate signed with
it → **Tampered**; set a revoked certificate back to Issued → the public check still finds it.
**Done when:** R-01, R-02, R-03, R-11 and R-17 are closed, and R-12 is closed or accepted, in [arc42
§11](docs/02-arc42/11-risks-and-technical-debt.md).
**Depends on:** 2.

### Step 4: Revoke a certificate (#22, #18)

**Owner:** `ALPHAMAN-0` · **Model:** `Revocation`

- [x] `POST /api/v1/certificates/{id}/revoke` for Approvers. The request holds the reason and, as confirmation, the
      certificate number.
- [x] One transaction: revocation row, new status, ledger entry, audit entry. It can never be undone.
- [x] The public answer is **Revoked** with the date. It never shows the reason.
- [x] Postman: revoke; revoke twice; wrong role; verify afterwards.

**Tests first:** a draft cannot be revoked; two people revoke at once → one succeeds; QR, number and roll search all
say Revoked.
**Done when:** FR-22 and FR-18 are Implemented in the RTM.
**Depends on:** 3a, 3b.

### Step 5: Read the audit log (#24, #9)

**Owner:** `ALPHAMAN-0` · **Model:** `AuditLog`

- [x] `GET /api/v1/audit-logs` for Auditor and Super Admin: filter by user, action, dates and certificate; paged;
      read-only.
- [x] `GET /api/v1/audit-logs.csv` with the same filters. Cells that start with `=`, `+`, `-` or `@` are made harmless.
- [x] `GET /api/v1/certificates/{id}/history`: who did what and when, from audit log and ledger.
- [x] Write downloads of QR and PDF to the log, as the proposal asks.
- [x] Postman: list, each filter, export, wrong role.

**Tests first:** an Issuer gets `403`; no private value in any answer; the filters work together.
**Done when:** FR-24 is Implemented in the RTM.
**Depends on:** 3b.

### Step 6: Bulk upload (#11, #12, #13, #14)

**Owner:** `tithi584` · **Models:** `BulkUpload`, `BulkUploadRowError` · pull request #46 already makes test files

Three pull requests:

- [x] **6a.1** Template download, and the test data generator with its files in `testdata/`, on one list of
      columns (`UploadColumns`). Pull requests #59 and #46 by `tithi584`, merged with #11.
- [x] **6a.2** Upload of `.xlsx` or `.csv` up to 10 MB; check every row; preview with the reason
      for each wrong row (#12). Built without file storage or a background job: the file is checked in the request
      and its valid rows are kept ([ADR-0015](docs/adr/0015-check-uploads-without-keeping-the-file.md)). The file is checked by its content, not only by its name. Read only the first sheet
      (the template's Example sheet must never be imported; the test files name their sheet "Students"), find the
      columns by the headings in `UploadColumns`, and take a number or a text in every cell: a pasted roll number
      is a number even in a text column.
- [x] **6b** Import the valid rows as drafts, submit them, error report as CSV (#13):
      `POST /api/v1/bulk-uploads/{id}/import`, `/submit` and `GET …/errors.csv` in
      [document 05](docs/05_API_Design.md). A background service in the API makes the drafts, 500 rows a transaction, and
      goes on after a restart ([ADR-0016](docs/adr/0016-import-in-a-background-service-inside-the-api.md)).
- [x] **6c** Approve a whole batch (#14): `POST /api/v1/bulk-uploads/{id}/approve`, `GET …/approval` and
      `GET /api/v1/bulk-uploads/batches` in [document 05](docs/05_API_Design.md). A second background service runs the
      normal approval once for each certificate, one transaction each, and goes on after a restart. Rows that the
      Approver created are skipped and counted ([ADR-0017](docs/adr/0017-approve-a-batch-one-certificate-at-a-time.md)).
- [x] The import runs inside the API. A file is checked in the request (6a.2, under a second for 10,000 rows), and
      only the import has a background service; the status of the `BulkUpload` row is its job list (10,000 drafts in
      2.5 s on a laptop).
- [x] Postman: template, upload, status, errors, import, submit, approve.

**Tests first:** missing column; empty file; duplicate rows; a restart in the middle → nothing twice and nothing
missing; the approval entries name the Approver, not the system.
**Done when:** FR-11 to FR-14 are Implemented in the RTM.
**Depends on:** 2. For 6c also 3a.

### Step 7: Make the API ready for the internet

**Suggested owner:** `sumaiya-akter-roshni` · **Design:** [document 15, section
4](docs/15_Three_Tier_Architecture_Plan.md#4-tiers-1-and-2-changes-in-the-api)

With Docker, Nginx hides the staff endpoints. On Render and MonsterASP.NET everyone can reach them, so this step is not optional.

- [x] A removed user or role loses access at once, not after 15 minutes (R-08). A used 2FA code does not work twice
      (R-10). Wrong passwords that arrive at the same moment are all counted.
- [x] `refresh` and `logout` refuse a request that a browser sends from another website. Requests without an `Origin`
      header still work, because Postman sends none. Both endpoints have their own request limit.
- [x] The number search asks for the registration number too (Q1, R-09).
- [x] The nightly check runs inside the API. `CertVerify.Worker` is deleted.
- [x] The Board's public keys are published at `/.well-known/certificate-keys` (FR-29).
- [x] `/health` also asks the database. The PDF prints Bangla names (R-18, R-19).
- [x] The end of the ledger is published at a public address ([ADR-0012](docs/adr/0012-publish-ledger-head.md)).
- [ ] The first-login gap: until 2FA is set up, the password alone is enough. Log in to every account once, before
      the address is shared. This belongs to step 8.

**Tests first:** switch a user off → the next request is `401`; the same code twice → refused; stop the database →
`/health` fails.
**Done when:** the [security checklist](docs/09_Security_Checklist.md) is done again for this setup.
**Depends on:** 3.

### Step 8: Put it online: Render, MonsterASP.NET and Vercel

**Suggested owner:** `ALPHAMAN-0` · **Design:** [document 15, section
8](docs/15_Three_Tier_Architecture_Plan.md#8-hosting-on-render-monsteraspnet-and-vercel)

Prepared and tried on a local computer:

- [x] `web/vercel.json`: Vercel sends the pages, with a "Demo" banner, and passes `/api` on to the API.
- [x] The API trusts the visitor's address from Vercel only together with a shared secret.
- [x] `web.config` for the Windows server.
- [x] A GitHub Action wakes the site every night and saves the end of the ledger. It starts when the repository
      variable `API_URL` is set.

Online since 22 December 2026 ([document 18](docs/18_Live_Site_Summary.md)):

- [x] The pages on Vercel, the API on Render with HTTPS ([ADR-0020](docs/adr/0020-api-on-render.md)), and the database on MonsterASP.NET.
- [x] Settings as environment variables on every host, never in the repository.

Still to do, with the accounts of the owner:

- [ ] Two database users: the owner makes the tables from your computer, the website uses one that can only read and
      write.
- [ ] `API_URL` on GitHub: the address of the API on Render. The nightly copy of the ledger's end needs it.
- [ ] Log in to every account once, so that 2FA is set up before the address is shared.
- [ ] Export the database before every update and once a week. The free plan makes no backups.

**Done when:** the whole Postman collection passes against the public address, a person can log in on the Vercel
address and stays logged in after a reload, and a phone shows Authentic for a printed QR code.
**Depends on:** 7. The rest can be online before step 6 is finished.

Swagger is off on a server unless `Swagger__Enabled` is `true`. On the live API it is on: https://deb-certverify-api.onrender.com/swagger.

> **Checkpoint: with step 6, every required point of the assignment is met.**

### Step 9: Next.js public pages

**Suggested owner:** `sumaiya-akter-roshni` · **Design:** [document 15, section
3](docs/15_Three_Tier_Architecture_Plan.md#3-tier-1-the-nextjs-pages)

**Done in #56:** `web/` with the check by number and by exam, the page behind the QR code, and the API that sends the
pages. The page sends the whole QR link, so a changed QR code shows Tampered (closes R-16). 11 browser tests.

- [x] Home page: introduction, "How it works" and a link to the staff login (FR-28).
- [x] Delete the old Blazor `PublicPortal` and its tests.
- [x] Swagger explains every endpoint, field, example and error, and the same is kept in [openapi.json](docs/openapi.json) (R-14, [ADR-0021](docs/adr/0021-describe-the-api-in-the-code.md)).
- [x] The pages are tested in Chromium, Firefox and WebKit, the engine of Safari, on every pull request.
- [ ] Try them by hand on a real iPhone and a real Android phone.

**Done when:** FR-28 is Implemented in the RTM, and `PublicPortal` is gone.
**Depends on:** 1.

### Step 10: Next.js staff pages

Each person builds the pages for their own models.

- [x] Login with 2FA. The access token stays in memory only, and only one tab renews it at a time.
- [x] `sumaiya-akter-roshni`: list, new draft, details, approval queue, ledger panel.
- [x] `ALPHAMAN-0`: revoke with confirmation, audit log with filters and export, history.
- [x] `tithi584`: upload, preview, import, batch approval (written from the `ALPHAMAN-0` account, with `tithi584` as co-author).
- [x] The menu shows only pages that exist (R-15).
- [x] Delete `AdminPortal` and `CertVerify.Portals.Tests`, also from `deploy/`, after browser tests cover the same cases.

**Done when:** no `.razor` file is left, and Playwright can log in, create, approve, verify and revoke.
**Depends on:** 9.

### Step 11: Remaining features

- [x] Search and filters for certificates (#8).
- [x] Staff accounts by invitation (#1). The last Super Admin cannot be removed.
- [x] Dashboard with counts (#27).
- [x] Pages for exams and institutions. Nobody needs SQL for a new exam year (R-13).

**Done when:** FR-01, FR-08, FR-27 and FR-28 are Implemented in the RTM, and nobody needs SQL for daily work.
**Depends on:** 10.

### Step 12: Extras

- [x] Change of the signing key (#25, ADR-0018). The rule for certificates of a stolen key stays a risk (R-07). A key
      vault is only needed for a real installation (R-06).
- [x] Page of daily ledger roots (#26) and receipt (#21). The roots are built (S14): every healthy check publishes them at
      `GET /api/v1/public/ledger/roots`, and `/ledger/` shows them (T7, built from the `ALPHAMAN-0` account).
- [x] Phone scanning, also offline (#19, #20), as proposed in Q2: the scan page `/scan/` ([ADR-0019](docs/adr/0019-scan-page-instead-of-a-phone-app.md)).
      Still open: the test on three real phones.

**Done when:** each story passes its acceptance criteria, or the team writes "not in this version" here.
**Depends on:** 11. The assignment does not ask for these; the SRS calls #19 and #20 "Must".

### Step 13: Handover

- [ ] Copy the API documentation to Notion (optional in the assignment). Source:
      the pages in [docs/notion](docs/notion/README.md).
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

None on 2026-12-22. What happened to the ones that were closed without a merge:

| Pull request | What it is | Result |
|--------------|------------|--------|
| #63 SQL Server, revocation, audit log; #64 forms before the page is ready | Both are part of #65 | In `main` through #65 |
| #59 bulk upload template, #46 test data generator | Parts of step 6 | In `main` through #72, with the commits of `tithi584` |
| #61 Merkle root calculator | Part of #26 in step 12 | In `main` through #75, with the commit of `tithi584` |
| #53, #54 Blazor pages | New pages in the old public portal, which is deleted | Not merged. The same content is in `web/` |
| #52 HTTPS for an own server | For the Docker setup | Not merged. Useful for a real installation, not for this demo |

## 8. Main risks

| Risk | What we do |
|------|------------|
| The teacher wants two models from each person, and those of `tithi584` have no feature yet | Step 6 is the most important open step |
| HTTPS on the free plan comes late | Met for the API: Render gives HTTPS at once ([ADR-0020](docs/adr/0020-api-on-render.md)). If the API goes back to MonsterASP.NET, ask for HTTPS on the first day. Second choice: Azure's free services |
| The program needs more than 256 MB | Measure after step 6. Second choice: Azure |
| The free host is stopped or changed | Weekly export; the setup steps work on any host with IIS and SQL Server |
| A real student is entered | "Demo" banner and made-up data only. The host's terms forbid real personal data |
| Two people change the database at once | One database pull request at a time |

All known faults, R-01 to R-20: [arc42 §11](docs/02-arc42/11-risks-and-technical-debt.md).

## 9. Changing this plan

Tick the boxes in the pull request that does the work. Do not renumber steps: use 6a, 6b. A dropped step keeps its
heading and one line that says why.
