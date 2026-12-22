# Proposal Traceability

**Project:** Secure Digital Certificate Verification Platform
**Document:** 16 — Every module of the original proposal: what became of it, and where it is in the code
**Based on:** original project proposal (version 1.0, 02/06/2026), sections 7.1 to 7.17; [01_SRS_and_User_Stories.md](01_SRS_and_User_Stories.md); the code of pull request [#65] on 22 December 2026

---

## 1. How to read this

| Status | Meaning |
|---|---|
| **Done** | Works in the code |
| **Partly** | Works in part. The row says what is missing |
| **Open** | Not built yet. The issue is the place where it is planned |
| **Replaced** | There is no blockchain, so the same need is met in another way |
| **Not needed** | The design makes it unnecessary. The row says why |
| **No story** | The proposal asks for it, but no user story covers it. Section 5 lists these |

- Paths are short: `Application/…` means `src/CertVerify.Application/…`.
- "Done" describes today's Next.js pages in `web/` and the API. What is left is in step 13 of the [plan](../plan.md) and in [section 5](#5-gaps-that-no-story-covers).
- The proposal itself is kept outside the repository.

---

## 2. Overview

| Module | Status | Biggest gap |
|---|---|---|
| 7.1 Landing page | **Done** | |
| 7.2 Admin portal | **Done** | Only a filter by issue date is missing; no story asks for it |
| 7.3 Certificate creation | **Done** | |
| 7.4 Bulk upload | **Done** | |
| 7.5 Hash and proof | **Done** | |
| 7.6 QR code | **Done** | |
| 7.7 Blockchain | **Replaced** | The outside copy of the ledger's end needs `API_URL` on GitHub |
| 7.8 Public verification | **Done** | – |
| 7.9 Mobile app | **Done** another way | The scan page of the website; not tried on real phones |
| 7.10 Revocation | **Done** | |
| 7.11 Audit log | **Done** | A scan without internet cannot be logged |
| 7.12 Security | **Done** | |
| 7.13 Dashboard | **Done** | |
| 7.14 Deployment | **Partly** | Online for the demo; no own server and no own domain |
| 7.15 Testing | **Partly** | By hand on real phones; load test |
| 7.16 Documents and handover | **Partly** | Guides for staff and verifiers |
| 7.17 Support | **No story** | The team decides |

---

## 3. Module by module

### 7.1 Landing page

| The proposal asks for | Status | Where it is, or what is missing | Requirement, issue |
|---|---|---|---|
| Check by certificate number or by exam details | **Done** | `web/components/verify-forms.tsx` | FR-VER-02, [#16] |
| Call to scan the QR code | **Done** | The menu leads to the scan page, which reads the camera or a picture | FR-VER-05, [#19] |
| Introduction, "How it works", trust | **Done** | `web/app/(public)/page.tsx` | FR-LAND-01, FR-LAND-02 |
| Link to the mobile app | **Done** another way | The menu links to the scan page "Scan a QR" ([ADR-0019](adr/0019-scan-page-instead-of-a-phone-app.md)) | FR-LAND-02 |
| Link to the staff login | **Done** | `web/components/public-frame.tsx` | FR-LAND-03 |

### 7.2 Admin / Issuer portal

| The proposal asks for | Status | Where it is, or what is missing | Requirement, issue |
|---|---|---|---|
| Login | **Done** | `web/components/staff/login-form.tsx`, `Infrastructure/Identity/AuthService.cs` | FR-AUTH-01 to 05, [#2] |
| Roles | **Done** | Four roles. The API checks the role on every call | FR-AUTH-04, [#2] |
| Staff accounts | **Done** | `web/components/staff/staff-accounts.tsx`. The Super Admin invites with a link; no email is sent | FR-AUTH-06, [#1] |
| List of certificates | **Done** | `web/components/staff/certificate-list.tsx` | FR-CERT-08, [#8] |
| Search | **Done** | By number, name, roll or registration number | FR-CERT-08, [#8] |
| Filter | **Done** | By status, exam, year and institute. By issue date: no story | FR-CERT-08, [#8] |
| Details page | **Done** | Data, status, QR code, key name and history | FR-CERT-09, [#9] |
| Create, edit, issue, view, download QR | **Done** | See 7.3 and 7.6 | [#3], [#4], [#6], [#10] |
| Revoke | **Done** | `web/components/staff/revoke-panel.tsx`, see 7.10 | [#22] |
| See what staff did | **Done** | `web/components/staff/audit-log.tsx`, with filters and export | FR-LED-06, [#24] |
| Exams and institutes | **Done** | `web/components/staff/master-data.tsx`. Added by the project | no story |

### 7.3 Certificate creation and management

| The proposal asks for | Status | Where it is, or what is missing | Requirement, issue |
|---|---|---|---|
| Enter by hand, with checks | **Done** | `Application/Certificates/CreateDraftHandler.cs`, `Application/Certificates/DraftFieldsValidator.cs` | FR-CERT-01, 02, [#3] |
| Save, edit and delete a draft | **Done** | `Application/Certificates/UpdateDraftHandler.cs`, `Application/Certificates/DeleteDraftHandler.cs` | FR-CERT-04, [#4] |
| Find duplicates | **Done** | Same exam and roll is refused, also by a unique index | FR-CERT-03, [#3] |
| Preview before issue | **Partly** | The Approver sees every field, but not the finished PDF | No story |
| Final issue | **Done** | `Application/Certificates/ApproveCertificateHandler.cs`: number, signature, ledger and audit in one transaction | FR-CERT-06, [#6] |
| Locked after issue | **Done** | Rule R5 in `Infrastructure/Persistence/DatabaseScripts.cs` | FR-CERT-10, [#6] |
| Status tracking | **Done** | Draft, Pending approval, Issued, Revoked | FR-CERT-05, [#5] |
| Status "failed" | **Not needed** | If one step fails, nothing is saved and the draft stays pending | [#6] |
| Status "verified" | **Not needed** | A check does not change the certificate. Every check is logged instead | [#15] |

### 7.4 Bulk upload

The template download (`GET /api/v1/bulk-uploads/template`), a generator of test files (`tools/CertVerify.Tools.TestData`), the upload with its preview and page (`/staff/bulk-uploads/`), and the import are built. Every row is checked like a draft typed by hand; the valid rows and the reason for each wrong cell are kept in `BulkUploadRows` and `BulkUploadRowErrors` ([ADR-0015](adr/0015-check-uploads-without-keeping-the-file.md)). The import makes a draft of each valid row in the background, with a progress bar and the counts of drafts made and rows skipped; the reasons download as a CSV file, and one action sends the drafts for approval ([ADR-0016](adr/0016-import-in-a-background-service-inside-the-api.md)). An Approver can then approve every waiting certificate of a file with one action; each certificate is still numbered, signed and added to the ledger on its own, and the Approver's own certificates are left for another Approver ([ADR-0017](adr/0017-approve-a-batch-one-certificate-at-a-time.md)).

| The proposal asks for | Status | Requirement, issue |
|---|---|---|
| Template | **Done** | FR-BULK-01, [#11] |
| Excel or CSV file; checks of format, columns, rows and duplicates; preview | **Done** | FR-BULK-02 to 04, [#12] |
| Import in one batch, summary, error report | **Done** | FR-BULK-05, 06, [#13] |
| Approve a whole batch, each certificate signed on its own | **Done** | FR-BULK-07, [#14] |

### 7.5 Hash and proof

| The proposal asks for | Status | Where it is, or what is missing | Requirement, issue |
|---|---|---|---|
| Data in one fixed format | **Done** | `Verification/CanonicalJson.cs` | FR-SIGN-02, [#6] |
| SHA-256 hash, stored | **Done** | Column `CanonicalHash` of `Certificates` | FR-SIGN-02, [#6] |
| A proof for each certificate | **Done** | Signature: `Verification/CertificateJws.cs`. Ledger row: `Infrastructure/Ledger/LedgerWriter.cs` | FR-SIGN-03, FR-LED-01, [#6] |
| Compare during a check | **Done** | Signature, hash and ledger row, in every check. Only keys that are named outside the database are trusted | FR-VER-03, [#17] |
| Find changed data | **Done** | `Application/PublicVerify/VerifyCertificateHandler.cs`, `Domain/Ledger/LedgerChainVerifier.cs` | [#17], [#23] |
| History of proofs | **Done** | One ledger row for each event. `web/components/staff/certificate-history.tsx` shows who did what | [#9] |
| Protected after issue | **Done** | Rules R5 and R6 in the database | FR-LED-02, [#23] |

### 7.6 QR code

| The proposal asks for | Status | Where it is, or what is missing | Requirement, issue |
|---|---|---|---|
| Make the code, with a secure link and a safe token | **Done** | `Infrastructure/Documents/`. The token has 12 random characters | FR-SIGN-04, 05, [#6] |
| Show and download it | **Done** | As PNG, on the details page | FR-SIGN-06, [#10] |
| Place it on the certificate | **Done** | `Infrastructure/Documents/CertificatePdf.cs` | FR-SIGN-06, [#10] |
| Scan it and see the result | **Done** | Any phone camera opens `/v/{token}` | FR-VER-01, [#15] |
| Control over making it again | **Not needed** | The code is made from stored data and always comes out the same | |

### 7.7 Blockchain (Hyperledger Fabric)

The teacher asked for a system without a blockchain ([ADR-0001](adr/0001-no-blockchain.md)).

| The proposal asks for | Status | What does the job now |
|---|---|---|
| Network, nodes, channel | **Replaced** | One table, `LedgerEntries`. Each row holds the hash of the row before it |
| Identity (MSP, Fabric CA) | **Replaced** | The Board's signing key, and staff accounts with roles |
| Chaincode | **Replaced** | The handlers in `Application/`, and the rules in the database |
| Send a certificate to the chain | **Replaced** | The ledger row is saved together with the certificate |
| Check a certificate | **Replaced** | The signature on every check, the whole chain every night |
| Record a revocation | **Replaced** | An own ledger row, saved together with the revocation. [#22] |
| Proof reference | **Replaced** | Certificate number, key name and ledger number |
| Repeat failed transactions | **Not needed** | Everything is saved together, or nothing |
| Check of the network | **Replaced** | `Api/Ledger/DailyLedgerCheck.cs`, every night, and **Check now** on the dashboard. [#23] |
| Independent copies of the record | **Partly** | A nightly GitHub Action saves the end of the ledger, once `API_URL` on GitHub holds the address of the API ([ADR-0012](adr/0012-publish-ledger-head.md)). The public page `/ledger/` shows one value for each day: [#26] |

### 7.8 Public verification

| The proposal asks for | Status | Where it is, or what is missing | Requirement, issue |
|---|---|---|---|
| Page behind the QR link | **Done** | `web/app/(public)/v/page.tsx` | FR-VER-01, [#15] |
| Form for details | **Done** | Number, or exam, year, roll and registration number | FR-VER-02, [#16] |
| "Board" as a field | **Not needed** | Only one Board uses the platform | |
| Check of token, record and proof | **Done** | `Application/PublicVerify/VerifyCertificateHandler.cs` | FR-VER-03, [#15], [#17] |
| Summary of the certificate | **Done** | Public fields only | FR-VER-04, [#15] |
| Picture of the certificate | **No story** | | |
| Four results | **Done** | All four pages work | FR-VER-03, [#18] |
| Time of the check | **Done** | | FR-VER-04, [#15] |

### 7.9 Mobile app

| The proposal asks for | Status | Requirement, issue |
|---|---|---|
| Scanner, result, proof status | **Done** on the website: `/scan/`, also without internet ([ADR-0019](adr/0019-scan-page-instead-of-a-phone-app.md)) | FR-MOB-01 to 03, 05, [#19] |
| Entry by hand; messages for unreadable and fake codes | **Done** on the website | FR-MOB-04, 06, [#20] |
| Share the result | **Done** on the website (print, save as PDF, share sheet or copy), also after a scan | FR-VER-07, [#21] |
| Message for an expired code | **Not needed**: a code does not expire | |
| Picture of the certificate | **No story** | |

### 7.10 Revocation

| The proposal asks for | Status | What is ready | Requirement, issue |
|---|---|---|---|
| Action, reason, confirmation, record of who, when and why | **Done** | `Application/Certificates/RevokeCertificateHandler.cs` | FR-REV-01 to 03, [#22] |
| Revoked on the website, in the app and in the admin portal | **Done** | Website, scan page and admin portal. Without internet the scan page says that revocation was not checked | FR-REV-04, [#18], [#22] |
| Audit log and proof | **Done** | Ledger entry and audit entry in the same transaction | FR-REV-03, [#22] |

### 7.11 Audit log

| The proposal asks for | Status | Where it is, or what is missing | Requirement, issue |
|---|---|---|---|
| Login, create, update, issue | **Done** | `Infrastructure/Auditing/AuditLogWriter.cs`. Also submit, reject and delete | FR-LED-05, [#2] to [#7] |
| Proof and QR code made | **Done** | Part of the approval entry, with ledger number and key name | [#6] |
| Download of a QR code or PDF | **No story** | Not logged | |
| Revoke | **Done** | | [#22] |
| Bulk upload | **Done** | Upload, import and batch approval each have their entries | [#13], [#14] |
| Checks on the website | **Done** | Table `VerificationLogs`: time, way, result, hashed address | FR-VER-06, [#15] |
| Checks in the app | **Partly** | The scan page: a check with internet is logged like any other; one without internet cannot be | [#19] |
| Filter by user, date, action, certificate | **Done** | `web/components/staff/audit-log.tsx` | FR-LED-06, [#24] |

### 7.12 Security

| The proposal asks for | Status | Where it is |
|---|---|---|
| Login, roles, protected pages and API | **Done** | 7.2 |
| Checks of all input | **Done** | `Application/Certificates/DraftFieldsValidator.cs` and the database rules |
| Only public data is shown; no student data in the ledger | **Done** | The ledger holds hashes and the certificate number |
| HTTPS | **Done** | Nginx in the Docker set-up, [document 12](12_Deployment.md) |
| Protected public addresses | **Done** | 30 checks a minute for each visitor, NFR-SEC-04 |
| Basic security review | **Done** | [Document 09](09_Security_Checklist.md) |

### 7.13 Dashboard

| The proposal asks for | Status | What is there | Requirement, issue |
|---|---|---|---|
| Counts, status breakdown | **Done** | `Application/Dashboard/GetDashboardHandler.cs` | FR-DASH-01, [#27] |
| Recent certificates and checks | **Done** | `web/components/staff/dashboard.tsx` | FR-DASH-02, [#27] |
| Quick actions | **Partly** | One button: new draft | FR-DASH-04, [#27] |

### 7.14 Deployment

| The proposal asks for | Status | Where it is, or what is missing |
|---|---|---|
| Build and start of websites, API and database | **Done** | Docker Compose, [document 12](12_Deployment.md) |
| Settings for each environment | **Done** | [Contributing, section 4](CONTRIBUTING.md#4-settings) |
| Blockchain network | **Replaced** | See 7.7 |
| Public hosting, domain, SSL certificate | **Partly** | Online for the demo: pages on Vercel, the API on Render with HTTPS ([ADR-0020](adr/0020-api-on-render.md)), the database on MonsterASP.NET. Step 8 of the [plan](../plan.md). Pull request [#52] prepares an own server |
| Build of the mobile app | **Done** another way | The scan page is part of the website build ([#19], [ADR-0019](adr/0019-scan-page-instead-of-a-phone-app.md)) |
| Readiness check | **Done** | `/health` also asks the database |

### 7.15 Testing

| The proposal asks for | Status | Where it is, or what is missing |
|---|---|---|
| Rules, API, database, security, the four results | **Done** | 616 .NET tests in six projects and 119 browser tests, [Contributing, section 5](CONTRIBUTING.md#5-tests) |
| Run on every change | **Done** | `.github/workflows/checks.yml`, on every pull request. [#30] |
| Browsers, phones, screen sizes | **Partly** | The browser tests run in Chromium, Firefox and WebKit (the engine of Safari), some at the width of a phone. Not tried on real phones |

### 7.16 Documents and handover

| The proposal asks for | Status | Where it is, or what is missing |
|---|---|---|
| Deployment summary | **Done** | [Document 12](12_Deployment.md), [Runbook](RUNBOOK.md) |
| Blockchain reference | **Replaced** | [Document 03](03_System_Architecture.md), [decision records](adr/README.md) |
| Guides for staff, bulk upload, verifiers and the app | **No story** | Step 13 of the [plan](../plan.md), because the pages change before |
| Handover of access, walkthrough | **No story** | Names are still open: [Runbook, section 9](RUNBOOK.md#9-who-decides-what) |

### 7.17 Support

Three months of support after delivery. **No story.** The team and the teacher decide if it is part of the course.

---

## 4. Added by the project

These are not in the proposal:

- **Two people for every certificate:** one creates, another approves ([#5], [#6], [#7]).
- **Two-factor login** for all staff ([#2]).
- **A QR code that proves itself:** it carries the Board's signature, so an app can check it without internet ([#6]).
- **A nightly check** of the whole ledger, with an alarm by email ([#23]).
- **Daily backup** with a tested restore ([document 10](10_Backup_and_Restore.md)).

---

## 5. Gaps that no story covers

| Gap | Module | In the requirements? |
|---|---|---|
| Guides for staff, verifiers and app users | 7.16 | no |
| Picture of the certificate on the result page | 7.8, 7.9 | no |
| Preview of the finished PDF before issue | 7.3 | no |
| Filter by issue date | 7.2 | no |
| Log of QR and PDF downloads | 7.11 | no |
| Tests on real phones | 7.15 | no |
| Handover, walkthrough and support | 7.16, 7.17 | no |

**Suggestion:** make one issue for the guides (step 13 of the [plan](../plan.md)). Decide for each other row: build it, or write "not in this version".

[#1]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/1
[#2]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/2
[#3]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/3
[#4]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/4
[#5]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/5
[#6]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/6
[#7]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/7
[#8]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/8
[#9]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/9
[#10]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/10
[#11]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/11
[#12]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/12
[#13]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/13
[#14]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/14
[#15]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/15
[#16]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/16
[#17]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/17
[#18]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/18
[#19]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/19
[#20]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/20
[#21]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/21
[#22]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/22
[#23]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/23
[#24]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/24
[#26]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/26
[#27]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/27
[#30]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/30
[#52]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/52
[#65]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/65
