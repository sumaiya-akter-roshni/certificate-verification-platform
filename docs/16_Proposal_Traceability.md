# Proposal Traceability

**Project:** Secure Digital Certificate Verification Platform
**Document:** 16 — Every module of the original proposal: what became of it, and where it is in the code
**Based on:** original project proposal (version 1.0, 02/06/2026), sections 7.1 to 7.17; [01_SRS_and_User_Stories.md](01_SRS_and_User_Stories.md); the code on `main` on 22 December 2026 (commit `1daa6b2`)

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
- "Done" describes today's pages: Next.js for the public, Blazor for the staff. In the [plan](../plan.md), step 10 builds the staff pages again in Next.js; steps 4 to 6, 9, 11 and 12 build what is **Open** or has no story.
- The proposal itself is kept outside the repository.

---

## 2. Overview

| Module | Status | Biggest gap |
|---|---|---|
| 7.1 Landing page | **Partly** | Introduction, "How it works", link to the staff login |
| 7.2 Admin portal | **Partly** | Search, revoke, history |
| 7.3 Certificate creation | **Done** | |
| 7.4 Bulk upload | **Open** | All of it |
| 7.5 Hash and proof | **Partly** | Trusted keys are only in the database, and the public check does not compare with the ledger |
| 7.6 QR code | **Done** | |
| 7.7 Blockchain | **Replaced** | A copy of the end of the ledger outside the database |
| 7.8 Public verification | **Partly** | The Revoked result cannot happen before revoking is built |
| 7.9 Mobile app | **Open** | All of it |
| 7.10 Revocation | **Open** | All of it |
| 7.11 Audit log | **Partly** | No page to read it |
| 7.12 Security | **Done** | |
| 7.13 Dashboard | **Partly** | Counts, recent certificates and checks |
| 7.14 Deployment | **Partly** | Public hosting and address |
| 7.15 Testing | **Partly** | Automatic build, browser tests |
| 7.16 Documents and handover | **Partly** | Guides for staff and verifiers |
| 7.17 Support | **No story** | The team decides |

---

## 3. Module by module

### 7.1 Landing page

| The proposal asks for | Status | Where it is, or what is missing | Requirement, issue |
|---|---|---|---|
| Check by certificate number or by exam details | **Done** | `web/components/verify-forms.tsx` | FR-VER-02, [#16] |
| Call to scan the QR code | **Partly** | One sentence points to the phone camera. The page has no upload and no scanner | FR-VER-05, no story |
| Introduction, "How it works", trust, mobile app | **No story** | Step 9 of the [plan](../plan.md). Pull request [#54] has the texts | FR-LAND-01, FR-LAND-02 |
| Link to the staff login | **No story** | Step 9 of the [plan](../plan.md). Pull request [#53] has the layout | FR-LAND-03 |

### 7.2 Admin / Issuer portal

| The proposal asks for | Status | Where it is, or what is missing | Requirement, issue |
|---|---|---|---|
| Login | **Done** | `AdminPortal/Components/Account/Login.razor`, `Infrastructure/Identity/AuthService.cs` | FR-AUTH-01 to 05, [#2] |
| Roles | **Done** | Four roles. The API checks the role on every call | FR-AUTH-04, [#2] |
| Staff accounts | **Open** | Today the set-up makes the first accounts | FR-AUTH-06, [#1] |
| List of certificates | **Done** | `AdminPortal/Components/Pages/Certificates/CertificateList.razor` | FR-CERT-08, [#8] |
| Search | **Open** | By number, name, roll or registration number | FR-CERT-08, [#8] |
| Filter | **Partly** | By status. Open: exam, year, institute. By issue date: no story | FR-CERT-08, [#8] |
| Details page | **Partly** | Shows data, status, QR code and key name. The history is missing | FR-CERT-09, [#9] |
| Create, edit, issue, view, download QR | **Done** | See 7.3 and 7.6 | [#3], [#4], [#6], [#10] |
| Revoke | **Open** | See 7.10 | [#22] |
| See what staff did | **Open** | It is written to the audit log, but no page shows it | FR-LED-06, [#24] |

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

The tables `BulkUploads` and `BulkUploadRowErrors` exist but are empty. The menu already links to the page, which does not exist yet.

| The proposal asks for | Status | Requirement, issue |
|---|---|---|
| Template | **Open** | FR-BULK-01, [#11] |
| Excel or CSV file; checks of format, columns, rows and duplicates; preview | **Open** | FR-BULK-02 to 04, [#12] |
| Import in one batch, summary, error report | **Open** | FR-BULK-05, 06, [#13] |

### 7.5 Hash and proof

| The proposal asks for | Status | Where it is, or what is missing | Requirement, issue |
|---|---|---|---|
| Data in one fixed format | **Done** | `Verification/CanonicalJson.cs` | FR-SIGN-02, [#6] |
| SHA-256 hash, stored | **Done** | Column `CanonicalHash` of `Certificates` | FR-SIGN-02, [#6] |
| A proof for each certificate | **Done** | Signature: `Verification/CertificateJws.cs`. Ledger row: `Infrastructure/Ledger/LedgerWriter.cs` | FR-SIGN-03, FR-LED-01, [#6] |
| Compare during a check | **Partly** | Signature and hash are compared every time, the ledger row only at night. The requirements (section 5.2) ask for it in every check. A key that somebody adds to the database is trusted ([document 15](15_Three_Tier_Architecture_Plan.md), section 12) | FR-VER-03, [#17] |
| Find changed data | **Done** | `Application/PublicVerify/VerifyCertificateHandler.cs`, `Domain/Ledger/LedgerChainVerifier.cs` | [#17], [#23] |
| History of proofs | **Partly** | One ledger row for each event, but no page shows them | [#9] |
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
| Record a revocation | **Open** | The event type is ready. [#22] |
| Proof reference | **Replaced** | Certificate number, key name and ledger number |
| Repeat failed transactions | **Not needed** | Everything is saved together, or nothing |
| Check of the network | **Replaced** | `Worker/`, every night, and **Check now** on the dashboard. [#23] |
| Independent copies of the record | **Open** | [ADR-0012](adr/0012-publish-ledger-head.md) and [#26] |

### 7.8 Public verification

| The proposal asks for | Status | Where it is, or what is missing | Requirement, issue |
|---|---|---|---|
| Page behind the QR link | **Done** | `web/app/v/page.tsx` | FR-VER-01, [#15] |
| Form for details | **Done** | Number, or exam, year, roll and registration number | FR-VER-02, [#16] |
| "Board" as a field | **Not needed** | Only one Board uses the platform | |
| Check of token, record and proof | **Done** | `Application/PublicVerify/VerifyCertificateHandler.cs` | FR-VER-03, [#15], [#17] |
| Summary of the certificate | **Done** | Public fields only | FR-VER-04, [#15] |
| Picture of the certificate | **No story** | | |
| Four results | **Partly** | All four pages work. Revoked cannot happen before 7.10 is built | FR-VER-03, [#18] |
| Time of the check | **Done** | | FR-VER-04, [#15] |

### 7.9 Mobile app

| The proposal asks for | Status | Requirement, issue |
|---|---|---|
| Scanner, result, proof status | **Open** | FR-MOB-01 to 03, 05, [#19] |
| Entry by hand; messages for unreadable and fake codes | **Open** | FR-MOB-04, 06, [#20] |
| Share the result | **Open** | FR-VER-07, [#21] |
| Message for an expired code | **Not needed**: a code does not expire | |
| Picture of the certificate | **No story** | |

### 7.10 Revocation

| The proposal asks for | Status | What is ready | Requirement, issue |
|---|---|---|---|
| Action, reason, confirmation, record of who, when and why | **Open** | The table `Revocations` | FR-REV-01 to 03, [#22] |
| Revoked on the website, in the app and in the admin portal | **Open** | The public page can show it | FR-REV-04, [#18], [#22] |
| Audit log and proof | **Open** | The ledger event type. The nightly check already expects it | FR-REV-03, [#22] |

### 7.11 Audit log

| The proposal asks for | Status | Where it is, or what is missing | Requirement, issue |
|---|---|---|---|
| Login, create, update, issue | **Done** | `Infrastructure/Auditing/AuditLogWriter.cs`. Also submit, reject and delete | FR-LED-05, [#2] to [#7] |
| Proof and QR code made | **Done** | Part of the approval entry, with ledger number and key name | [#6] |
| Download of a QR code or PDF | **No story** | Not logged | |
| Bulk upload, revoke | **Open** | Built with their own stories | [#13], [#22] |
| Checks on the website | **Done** | Table `VerificationLogs`: time, way, result, hashed address | FR-VER-06, [#15] |
| Checks in the app | **Open** | Only online checks can be logged | [#19] |
| Filter by user, date, action, certificate | **Open** | | FR-LED-06, [#24] |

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
| Counts, status breakdown | **Open** | | FR-DASH-01, [#27] |
| Recent certificates and checks | **Open** | | FR-DASH-02, [#27] |
| Quick actions | **Partly** | One button: new draft | FR-DASH-04, [#27] |

### 7.14 Deployment

| The proposal asks for | Status | Where it is, or what is missing |
|---|---|---|
| Build and start of websites, API and database | **Done** | Docker Compose, [document 12](12_Deployment.md) |
| Settings for each environment | **Done** | [Contributing, section 4](CONTRIBUTING.md#4-settings) |
| Blockchain network | **Replaced** | See 7.7 |
| Public hosting, domain, SSL certificate | **Open** | Step 8 of the [plan](../plan.md). Open pull request [#52] prepares an own server |
| Build of the mobile app | **Open** | With [#19] |
| Readiness check | **Partly** | `/health` answers, but does not test the database |

### 7.15 Testing

| The proposal asks for | Status | Where it is, or what is missing |
|---|---|---|
| Rules, API, database, security, the four results | **Done** | 296 test cases in six .NET projects and 11 browser tests, [Contributing, section 5](CONTRIBUTING.md#5-tests) |
| Run on every change | **Open** | By hand today. [#30] |
| Browsers, phones, screen sizes | **Open** | By hand today. No story |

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
| Landing page: introduction and staff login link | 7.1 | FR-LAND-01 and FR-LAND-03, both **Must** |
| Landing page: "How it works" and link to the app | 7.1 | FR-LAND-02, Should |
| Check a QR picture on the website. The API can already do it (`POST /api/v1/public/verify/qr`) | 7.1 | FR-VER-05, Should |
| The app gets new public keys by itself | 7.9 | FR-MOB-07, Should |
| Guides for staff, verifiers and app users | 7.16 | no |
| Picture of the certificate on the result page | 7.8, 7.9 | no |
| Preview of the finished PDF before issue | 7.3 | no |
| Filter by issue date | 7.2 | no |
| Log of QR and PDF downloads | 7.11 | no |
| Tests in browsers and on phones | 7.15 | no |
| Handover, walkthrough and support | 7.16, 7.17 | no |

**Suggestion:** make one issue for the landing page now, because two of its parts are "Must", and link the pull requests [#53] and [#54] to it. Make one for the guides (step 13 of the [plan](../plan.md)). Decide for each other row: build it, or write "not in this version".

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
[#53]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/53
[#54]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/54
