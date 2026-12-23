# API Design

**Project:** Secure Digital Certificate Verification Platform
**Document:** 05 — API design. It was written before the code; it now describes the API that is built.
**Based on:** [01_SRS_and_User_Stories.md](01_SRS_and_User_Stories.md), [02_Database_Design_ERD.md](02_Database_Design_ERD.md), [03_System_Architecture.md](03_System_Architecture.md)

The REST API is the only way the staff pages, the public pages and the scan page reach the data. This document lists every endpoint the API has today, who may call it, what it takes and what it answers. Parts that are **not built** are marked *(planned)* and are kept at the end (section 7), so nobody mistakes them for working features.

**Every field, example and error is on the Swagger page.** The page is made from the code, and the tests compare it with the real answers, so look there for the details:

| Where | How to read it |
|---|---|
| On the live demo | Open https://deb-certverify-api.onrender.com/swagger. The free server sleeps, so the first answer can take half a minute. |
| On your own computer | Start the API and add the demo certificates once ([README](../README.md#run-locally-for-development)), then open `/swagger`. **Try it out** sends real requests, and the top of the page says how to sign in. |
| Without starting anything | [openapi.json](openapi.json) is the same description as a file. Open the [Swagger Editor](https://editor.swagger.io) and choose **File → Import File**. |
| On another server | It is off, until someone sets `Swagger__Enabled` to `true`. |

This document says what the page does not: the rules behind the endpoints, and what happens after a request. If the two ever differ, fix this document in the same pull request. How the page is made: [ADR-0021](adr/0021-describe-the-api-in-the-code.md).

---

## 1. General rules

| Topic | Rule |
|---|---|
| Base path | `/api/v1`. Staff endpoints are on the **admin address** only. Public endpoints (`/api/v1/public/...`, `/.well-known/...`) are also on the **public address**. On the public address every other `/api` path gives 404. |
| Versioning | The version is in the path (`/v1`). A breaking change means a new version. |
| Format | JSON, UTF-8, property names in `camelCase`. Enum values are text, for example `Issued`, `SSC` or `Science`. Dates are `yyyy-MM-dd` (a `DateOnly`) or ISO 8601 UTC (`2026-12-17T04:42:00Z`). |
| Body size | A JSON body may be up to 1 MB. A larger one gets `413`. An upload may be up to 10 MB (section 2.8). |
| Staff login | `Authorization: Bearer <access token>`. The access token is a JWT that lasts **15 minutes** (`expiresIn` = 900). |
| Session | The refresh token lasts **7 days**. It is kept only in the cookie `__Host-refreshToken` (`HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/`). Each refresh gives a new refresh token, and the old one stops working. If an old one is used again, **every session of that person ends**. One exception: within 30 seconds of being replaced, the old token gets the newest token of its session (or nothing, if the session was signed out). That is a reload while the first answer was on its way. |
| Login steps | The step after the password (the 2FA code, or the first set-up) must be finished within **5 minutes**. The invitation link lasts **3 days**. |
| Lockout | 5 wrong passwords or codes lock the account for **15 minutes** (`423`). A complete sign-in starts the count again. |
| Roles | `SuperAdmin`, `Issuer`, `Approver`, `Auditor`. The Super Admin also passes every other role check. **All** means any signed-in staff member. Public endpoints need no login. |
| Roles are checked live | Each request reads the roles from the database. A switched-off account or a removed role stops working at once. |
| Paging | `?page=1&pageSize=20`. Default page 1 and size 20; the largest size is 100. Answer: `{ "items": [...], "page": 1, "pageSize": 20, "totalCount": 48 }`. |
| Errors | Problem Details (section 6). Errors never show a stack trace or internal text. |
| Concurrency | A `GET` of one certificate returns an `ETag`. A `PUT` of a draft must send the same value in `If-Match`. See section 2.4. |
| Caching | Staff answers under `/api` get `Cache-Control: no-store`. Public verification answers and the public ledger answers are `no-store` too. The public key list is `public, max-age=3600`. |
| Rate limits | Per visitor IP address, per minute, in a fixed window. See the table below. Over the limit: `429` with `Retry-After`. |
| IDs | Internal IDs are UUIDs. The public never sees them. Public answers use the certificate number or the verification token. |
| Same site | `/auth/refresh` and `/auth/logout` answer `403` (`cross-site`) when the browser says the request came from another site. |

**Rate limits** (numbers from `src/CertVerify.Api/Setup/RateLimits.cs`; each one can be changed in the settings under `RateLimits:`):

| Limit | Per minute, per IP | Used by |
|---|---|---|
| Login | 10 | `POST /auth/invite/accept`, `/auth/login`, `/auth/2fa`, `/auth/2fa/setup`, `/auth/2fa/enable` |
| Public | 30 | Every `/api/v1/public/...` endpoint and `/.well-known/certificate-keys` |
| Session | 60 | `POST /auth/refresh`, `POST /auth/logout` |
| Total | 600 | Every request together |

A visitor's IPv6 address counts as its `/64` block, so one home is one visitor.

---

## 2. Staff endpoints

Role column: **SA** Super Admin · **I** Issuer · **Ap** Approver · **Au** Auditor · **All** any signed-in staff · **public** no login.

### 2.1 Login and session (`/api/v1/auth`, `/api/v1/me`)

| Method | Path | Role | What it does |
|---|---|---|---|
| POST | `/auth/login` | public | Step 1: email and password. Returns a `challengeToken` for the code, or a `setupToken` for the first login. No tokens yet. |
| POST | `/auth/2fa` | public | Step 2: `challengeToken` and the 6-digit code. Returns the access token, and sets the refresh cookie. |
| POST | `/auth/2fa/setup` | public | First login: `setupToken`. Returns the key for the authenticator app (`sharedKey`) and the `authenticatorUri`. |
| POST | `/auth/2fa/enable` | public | First login: `setupToken` and the first code. Turns 2FA on, returns the access token and sets the cookie. |
| POST | `/auth/invite/accept` | public | Invited person: `token` (from the invitation link) and a new `password`. Returns `204`. Then log in as usual. |
| POST | `/auth/refresh` | cookie | New access token and new refresh cookie. Uses the cookie only. |
| POST | `/auth/logout` | cookie | Ends this session. Returns `204` and clears the cookie. |
| GET | `/me` | All | The signed-in person: `id`, `fullName`, `email`, `roles`. |

Examples:

```jsonc
// POST /auth/login
{ "email": "name@example.com", "password": "••••••••" }
// 200, 2FA is on
{ "requiresTwoFactor": true, "challengeToken": "eyJ…", "requiresTwoFactorSetup": false, "setupToken": null, "expiresIn": 300 }
// 200, first login: 2FA must be set up
{ "requiresTwoFactor": false, "challengeToken": null, "requiresTwoFactorSetup": true, "setupToken": "eyJ…", "expiresIn": 300 }
// 401 for a wrong email or a wrong password (the same answer for both)
{ "type": ".../errors/invalid-credentials", "title": "Email or password is wrong.", "status": 401 }

// POST /auth/2fa
{ "challengeToken": "eyJ…", "code": "492817" }
// 200, and Set-Cookie: __Host-refreshToken=…; Path=/; HttpOnly; Secure; SameSite=Strict
{ "accessToken": "eyJ…", "expiresIn": 900 }
```

Errors for the login steps: `423 account-locked` (after 5 failures), `401 invalid-code` (wrong code), `401 used-code` (this code was already used; wait for the next one), `401 session-expired` (the step token is wrong, too old, or the password changed after it was made). For `POST /auth/invite/accept` also: `401 invite-invalid` (invitation used or too old), and `422 validation` for a password that is too short or too simple (`errors.password`). The password must have at least 10 characters and follow the ASP.NET Identity default rules.

Rules that the code enforces:

- **One code, one use.** A 2FA code works once. The last used time step is stored, and a second try with the same code gets `used-code`.
- **A step token ends with the password.** A login or invitation token stops working as soon as the password is set, changed or removed.
- **Every failure counts.** Wrong passwords and wrong codes that arrive at the same moment are all counted.
- **An unknown email and a wrong password get the same answer.** One exception: after 5 failures the answer `423` shows that the account exists. This is accepted for the demo (risk R-22 in [arc42 §11](02-arc42/11-risks-and-technical-debt.md)).

### 2.2 Staff accounts (`/api/v1/users`) — SA only

| Method | Path | What it does |
|---|---|---|
| GET | `/users?page=&pageSize=` | List all staff, sorted by name. |
| POST | `/users` | New account. Body: `fullName`, `email`, `roles` (a list). Returns `201` with `Location`, and the **invite token** (section 2.2.1). |
| PATCH | `/users/{id}` | Change `roles` and/or `isActive`. Body: `{ "roles": [...], "isActive": false }`. Both are optional. |
| POST | `/users/{id}/invite` | New invitation for someone who lost the password or the phone. It **ends every session** of that person and clears 2FA, so they set it up again. |

Each staff member is returned as `{ id, fullName, email, roles, state, createdAt, lastLoginAt }`. `state` is `Invited` (no password yet), `Active` or `Off` (switched off).

| Error | When |
|---|---|
| `422 validation` | Name or email missing or wrong, no role, or a role that does not exist (`errors` has one entry per field). |
| `404 not-found` | No such account. |
| `409 email-taken` | The email already has an account. |
| `409 own-account` | You try to change your own account. Another Super Admin must do it. |
| `409 invalid-status` | Invitation again for an account that is switched off. |
| `403 not-allowed` | You are no Super Admin any more. |

#### 2.2.1 How an invitation works

No email is sent to staff. The Super Admin copies the invitation link from the account page and gives it to the person by hand. The link is `/staff/invite/#<token>`: the token is after the `#`, so it is not sent with the page request. The token is shown **once**. It lasts **3 days** and is used up when the password is set. `POST /users` and `POST /users/{id}/invite` answer with `Cache-Control: no-store`.

### 2.3 Exams and institutes (`/api/v1/exams`, `/api/v1/institutions`)

| Method | Path | Role | What it does |
|---|---|---|---|
| GET | `/exams` | All | All exam years, newest first. Answer: a list of `{ id, type, year, displayName }`. `type` is `SSC` or `HSC`. |
| POST | `/exams` | SA | Add an exam year. Body: `type` (`SSC` or `HSC`) and `year` (1990 to next year). Returns `201`. |
| GET | `/institutions?search=&includeInactive=&page=&pageSize=` | All | Institutes by name or EIIN. Only active ones unless `includeInactive=true`. Answer: a paged list. |
| POST | `/institutions` | SA | Add an institute. Body: `eiin` (6 digits), `name` (up to 200 characters), `district` (up to 50). Returns `201`. |
| PATCH | `/institutions/{id}` | SA | Only `{ "isActive": true or false }`. Closes an institute or opens it again. |

Name and EIIN of an institute **never change**, because they are part of the signed data of every certificate from it. A change would make those certificates show as Tampered. An institute is closed, not deleted.

| Error | When |
|---|---|
| `409 already-exists` | The exam year or the EIIN is already there. |
| `422 validation` | A field is wrong, or `isActive` is missing. |
| `404 not-found` | No such institute. |

### 2.4 Certificates (`/api/v1/certificates`)

| Method | Path | Role | What it does |
|---|---|---|---|
| GET | `/certificates?status=&search=&examId=&year=&institutionId=&bulkUploadId=&page=&pageSize=` | All | Search and filter, newest first. `status` is `Draft`, `PendingApproval`, `Issued` or `Revoked`. `search` is part of the number or name, or the start of a roll or registration number (up to 150 characters). `bulkUploadId` keeps to the certificates made from one upload (US-14: the rows of a batch). |
| POST | `/certificates` | I | Create a draft. `201`, `Location`, `ETag`. |
| GET | `/certificates/{id}` | All | One full record, with the private fields. Sends an `ETag`. |
| PUT | `/certificates/{id}` | I (creator) | Change a draft. Send the `ETag` in `If-Match`. |
| DELETE | `/certificates/{id}` | I (creator) | Delete a draft. `204`. |
| POST | `/certificates/{id}/submit` | I (creator) | Draft → `PendingApproval`. |
| POST | `/certificates/{id}/approve` | Ap (not the creator) | Give the number, sign, issue, add the ledger entry and the audit entry. All in one transaction. |
| POST | `/certificates/{id}/reject` | Ap (not the creator) | `{ "reason": "…" }` (5 to 500 characters). Back to `Draft`. |
| POST | `/certificates/{id}/revoke` | Ap | `{ "reason": "…", "confirmCertificateNo": "DEB-…" }`. Revokes an issued certificate for good. |
| GET | `/certificates/{id}/history` | All | Who did what to this certificate, oldest first: `occurredAt`, `userName`, `action`, `details`. |
| GET | `/certificates/{id}/qr.png?size=600` | I, Ap, SA | QR image of an issued certificate. `size` is 300 to 2000 pixels. |
| GET | `/certificates/{id}/certificate.pdf` | I, Ap, SA | PDF of an issued certificate, with the QR code. |

The answers of the status changes are small: `{ "id", "status" }` for submit, reject and draft changes. Approve answers `{ id, status: "Issued", certificateNo, issuedAt, keyId, ledgerSequence }`. Revoke answers `{ id, status: "Revoked", certificateNo, revokedAt, ledgerSequence }`.

**Draft fields** (for `POST` and `PUT`): `examId`, `institutionId`, `rollNo` (digits, up to 20), `registrationNo` (digits, up to 20), `studentGroup` (`Science`, `Humanities` or `BusinessStudies`), `gpa` (0.00 to 5.00, at most 2 decimals), `studentName`, `fatherName`, `motherName` (1 to 150 characters each), `dateOfBirth` (at least 10 years ago).

```jsonc
// POST /certificates
{
  "examId": "6a1f…", "institutionId": "0b7c…", "rollNo": "104520", "registrationNo": "2122334455",
  "studentGroup": "Science", "gpa": 5.00, "studentName": "Student A",
  "fatherName": "…", "motherName": "…", "dateOfBirth": "2009-01-01"
}
// 201  Location: /api/v1/certificates/3f9a…   ETag: "1"
{ "id": "3f9a…", "status": "Draft" }

// 409 duplicate-roll: the same exam and roll number already exist
{ "type": ".../errors/duplicate-roll", "title": "SSC 2025 roll 104520 already exists.", "status": 409 }
// 422 validation: one entry per field
{ "type": ".../errors/validation", "title": "Some fields are not valid.", "status": 422,
  "errors": { "gpa": ["GPA must be between 0.00 and 5.00."] } }
```

**Editing a draft (`PUT`).** Send the `ETag` from the last `GET` or `POST` in `If-Match`:

| Answer | Meaning |
|---|---|
| `428 if-match-required` | No `If-Match` header. |
| `412 version-mismatch` | Someone saved the draft after you opened it. Reload it. (A bad `ETag` gives the same answer.) |
| `403 not-creator` | Only the person who made the draft may change, submit or delete it. |
| `409 invalid-status` | Only drafts can be changed, submitted or deleted. |

**Approving.** Only a certificate in `PendingApproval` can be approved, and never by the person who made the draft:

| Answer | Meaning |
|---|---|
| `403 maker-checker` | You created this draft. |
| `409 invalid-status` | It is not `PendingApproval` any more, or someone else acted first. |
| `503 signing-unavailable` | The server could not sign now. Nothing was saved; the record stays `PendingApproval`. |
| `503 ledger-busy` | Too many writes to the ledger at once (the ledger waits up to 10 seconds). Nothing was saved. |

**Revoking.** An Approver can revoke an issued certificate, including one they made. It cannot be undone. `reason` is 5 to 500 characters and is kept inside the Board. `confirmCertificateNo` must be the number of the certificate, typed again: otherwise `422` with `errors.confirmCertificateNo`.

**QR image and PDF.** Both are only for issued certificates. Both send `Cache-Control: no-store`, because the PDF holds private data.

| Answer | Meaning |
|---|---|
| `409 invalid-status` | The certificate is not `Issued`. |
| `409 record-mismatch` | The stored data no longer matches what was signed, so nothing is made. Tell the Super Admin. |
| `422 validation` | `size` is outside 300 to 2000 (QR image). |

The QR text is `{PublicBaseUrl}/v/{token}#{JWS}`. Section 4 explains the parts.

**Who can read a full record.** `GET /certificates/{id}` and the history answer to any signed-in staff member, including an Auditor. They show the private fields too: father's name, mother's name and date of birth.

### 2.5 Ledger (`/api/v1/ledger`)

| Method | Path | Role | What it does |
|---|---|---|---|
| GET | `/ledger/health` | Au, SA | The last check: `{ status, checkedAt, entriesChecked, brokenSequence, problem }`. `status` is `NotChecked`, `Healthy` or `Broken`. `problem` is one of `MissingEntry`, `BrokenLink`, `ChangedEntry`, `CertificateMismatch`, `HistoryRewritten`, or `null`. |
| POST | `/ledger/check` | SA | Check the whole ledger now. Answers with the same body as `/ledger/health`. A problem also sends an email to every active Super Admin, if mail is set up. |

The check also runs by itself every night at **02:00 Bangladesh time** ([03](03_System_Architecture.md), section 6.5). The check is written to the ledger check table, and the answer is kept.

### 2.6 Audit log (`/api/v1/audit-logs`) — Au and SA

| Method | Path | What it does |
|---|---|---|
| GET | `/audit-logs?user=&action=&from=&to=&certificateNo=&page=&pageSize=` | Who did what, newest first. `user` is part of a name or an email. `action` is one of the names listed below. `from` and `to` are days in Bangladesh time. `certificateNo` is at most 30 characters. |
| GET | `/audit-logs.csv?…` | The same filters, as a CSV file for Excel. |

Each entry is `{ id, occurredAt, userId, userName, userEmail, action, entityType, entityId, certificateNo, details, ipAddress }`. Export first writes its own audit entry (`Export`).

The CSV file starts with a UTF-8 mark, so Bangla names show correctly in Excel. Its name is `audit-log-<date>.csv`. Its columns are: Time (Bangladesh), Name, Email, Action, About, Record, Certificate, Details, IP address.

Action names that the filter accepts: `Login`, `LoginFailed`, `Logout`, `Create`, `Update`, `Delete`, `Submit`, `Approve`, `Reject`, `Revoke`, `BulkUpload`, `Import`, `ImportCompleted`, `ApproveBatch`, `ApproveBatchCompleted`, `ApproveBatchFailed`, `KeyRotation`, `LedgerCheck`, `TwoFactorEnabled`, `RefreshTokenReused`, `Download`, `Export`.

Errors: `422 validation` for a wrong filter, for example a first day before 2000, or a last day before the first day.

### 2.7 Dashboard (`/api/v1/dashboard/summary`) — All

One answer with the state of the system:

```jsonc
{
  "certificates":  { "draft": 4, "pendingApproval": 2, "issued": 150, "revoked": 1 },
  "verifications": { "authentic": 60, "revoked": 2, "tampered": 0, "invalid": 9 },   // last 7 days
  "recentVerifications": [                                                             // the newest 5
    { "verifiedAt": "2026-12-22T04:10:00Z", "result": "Authentic", "method": "Qr", "certificateNo": "DEB-2026-0000012" }
  ],
  "ledger": { "status": "Healthy", "checkedAt": "2026-12-22T02:00:03Z" }
}
```

### 2.8 Bulk upload (`/api/v1/bulk-uploads`)

| Method | Path | Role | What it does |
|---|---|---|---|
| GET | `/bulk-uploads/template` | I, SA | The Excel template, `certificate-upload-template.xlsx`. |
| POST | `/bulk-uploads?fileName=results.csv` | I, SA | Upload a filled-in file and check every row (US-12). The body is the file itself (`text/csv` or the .xlsx type), up to 10 MB. `201` with the upload and `Location`. |
| GET | `/bulk-uploads?page=&pageSize=` | I, SA | The uploads, newest first, with their counts. |
| GET | `/bulk-uploads/{id}` | I, SA | One upload: `fileName`, `status`, `totalRows`, `validRows`, `invalidRows`, `importedRows`, `skippedRows`, `uploadedAt`, `completedAt`, `uploadedById`, `uploadedBy`. |
| GET | `/bulk-uploads/{id}/errors?page=&pageSize=` | I, SA | The reason for each wrong cell: `{ rowNumber, column, message }`, by row and then by the column order of the template. |
| GET | `/bulk-uploads/{id}/rows?page=&pageSize=` | I, SA | The rows that can become drafts, with the names of their exam and institute. A row leaves this list when the import makes its draft. |
| GET | `/bulk-uploads/{id}/errors.csv` | I, SA | Every reason of the preview and of the import as a CSV file for Excel (UTF-8 with a BOM): `Row,Column,Reason`. Named after the upload, as `results-errors.csv`; `Cache-Control: no-store`. |
| POST | `/bulk-uploads/{id}/import` | I, SA (the uploader) | Make a draft of each valid row (US-13). `202 Accepted` with the upload (`status: Importing`) and `Location`; the drafts are made in the background. |
| POST | `/bulk-uploads/{id}/submit` | I, SA (the uploader) | Send every draft of a finished import for approval: `{ "submitted": 2 }`. A draft sent already, by hand or before, is left as it is, so a second call gives `0`. |
| GET | `/bulk-uploads/batches?page=&pageSize=` | Ap, SA | The uploads with certificates waiting for approval, or with an approval running, newest first: `{ id, fileName, uploadedBy, uploadedAt, pendingRows, ownRows, approval }`. `ownRows` are the waiting certificates the reader created; `approval` is the newest approval of the whole batch, or `null`. |
| POST | `/bulk-uploads/{id}/approve` | Ap, SA | Approve every waiting certificate of the upload that the caller did not create (US-14). `202 Accepted` with the approval (`status: Approving`) and `Location: /bulk-uploads/{id}/approval`; the certificates are approved in the background. |
| GET | `/bulk-uploads/{id}/approval` | Ap, SA | The newest approval of the whole batch: `{ id, bulkUploadId, status, totalRows, approvedRows, skippedRows, startedAt, completedAt, approverId, approver }`. `status` is `Approving`, `Completed` or `Failed`. |

The template has three sheets. **Certificates** has only the headings: it is the sheet to fill in, and an upload reads only the first sheet. **Example** has the headings and one filled-in row. **Help** says what to enter in each column. The columns, in this order:

`ExamType`, `ExamYear`, `EIIN`, `RollNo`, `RegistrationNo`, `StudentGroup`, `GPA`, `StudentName`, `FatherName`, `MotherName`, `DateOfBirth`

The names are kept in one place, `UploadColumns` in the Application layer, so the template, the test files in `testdata/` and the upload all use the same list. `EIIN`, `RollNo`, `RegistrationNo` and `DateOfBirth` are text cells, so Excel keeps leading zeros and long numbers as typed.

On the staff pages, an Issuer finds **Bulk upload** in the menu (`/staff/bulk-uploads/`), and the template button and an **Upload a file** link on the certificate list.

**The upload.** The file is the whole request body, not a form, so Postman and the website send it as it is. Its name goes in `fileName`; a path such as `C:\fakepath\` and control or direction characters are taken out. The extension chooses how it is read (`.xlsx` or `.csv`), and the first bytes must agree: a renamed `.xls` or a workbook named `.csv` is refused. Only the first sheet of a workbook is read. Headings are found in any order and case; other columns are left alone. A blank row is skipped, and every row keeps the number Excel shows (the headings are row 1).

Every row is checked with the rules of a draft typed by hand (the same validator), plus: the exam must be listed under **Exams and institutes**, the institute must exist and be active, and a roll may appear once in the file and must not belong to a saved certificate. The first row with a roll keeps it; a later one is a mistake that names the first. Nothing becomes a draft until the import.

The file itself is not kept ([ADR-0015](adr/0015-check-uploads-without-keeping-the-file.md)). The valid rows go to `BulkUploadRows` and the reasons to `BulkUploadRowErrors`, by bulk copy, in the transaction of the upload and its audit entry (`BulkUpload`). Any Issuer or Super Admin may see every upload, as with the certificate list; only the person who uploaded the file may import it and send its drafts.

Errors of the upload, all with `errors.file` for `422`:

| Answer | When |
|---|---|
| `422 validation` | No name or another extension ("Choose an .xlsx or .csv file."), content that does not match the extension, a file that cannot be read, an empty file or one with only the headings, a missing or doubled column (named), more than 10,000 rows, more than 50 columns, a cell of more than 1,000 characters (with its row, or "A cell or note in the file…" when the check before reading found it), more than 100,000 rows counting blank ones. Nothing is saved. |
| `413 file-too-large` | Over 10 MB, by `Content-Length` before reading, or counted as a chunked body arrives. |
| `408 upload-timeout` | The body took more than a minute to arrive. |
| `429 files-being-checked` | Two files are being checked at that moment (`Retry-After: 60`). The host has 256 MB of memory. |
| `429 too-many-uploads` | The person uploaded 30 files in the last hour (`RateLimits:UploadsPerHour`), with `Retry-After`. Files that were refused count too. |

Limits that protect the host, checked before ExcelDataReader reads the file, because it builds a whole cell, tag or list of rows first (a quoted CSV cell of 10 MB cost it 363 MB):

- **Workbook:** it may unpack to 24 MB in all, 16 MB a part and 8 MB of shared strings, in at most 200 parts. No XML part may hold more than 64 KB from one `<` to the next (a tag and its text, or a comment), and every part must be UTF-8, as Excel, Google Sheets and LibreOffice write it.
- **CSV:** no cell over 8,192 characters as written, no row over 16,384 cells (the most Excel has), and the 100,000 rows above. The check follows ExcelDataReader's quote rules and gives it the separator it found (`,` `;` tab `|` `#`: the one that splits the headings into the most cells).
- The check keeps the first 10,000 reasons of an upload; the counts stay exact.

A real file of 10,000 rows is far below all of them: 5 to 10 MB of sheet unpacked, read in under a second.

**The import (US-13).** `POST /{id}/import` changes the upload from `Previewed` (or `Failed`) to `Importing` and writes an `Import` audit entry, in one transaction, then wakes the import worker and answers `202` at once. The worker is a background service inside the API ([ADR-0016](adr/0016-import-in-a-background-service-inside-the-api.md)). It takes 500 rows at a time (`BulkUploads:ImportBatchSize`, 1 to 10,000; the API does not start with another value), and each batch is one transaction:

1. lock the upload (`UPDLOCK`), so two workers never take the same rows;
2. check each row again: an institute switched off since the preview, or a roll saved since then, is **skipped** with its reason (`EIIN` or `RollNo`);
3. make a `Draft` of every other row, in the name of the uploader, with a `Create` audit entry that names the upload and its row;
4. write the drafts and the reasons by bulk copy, delete those rows from `BulkUploadRows`, and add to `importedRows` and `skippedRows`.

After the last batch the upload is `Completed`, with `completedAt` and an `ImportCompleted` audit entry `{ imported, skipped, invalid }`. A page follows the import by reading `GET /{id}` every 1.5 seconds: `importedRows + skippedRows` grows to `validRows`.

When the API restarts during an import, the worker finds every upload still `Importing` and goes on from the next row: a batch is saved whole or not at all, so no row is made twice or lost. A batch that fails is tried again after 10 seconds (`BulkUploads:ImportRetrySeconds`); after 3 failures in a row the upload becomes `Failed`, with nothing of the failed batch kept. Its drafts made so far are kept, and the uploader can start the import again. `BulkUploads:ImportInBackground: false` turns the worker off (a test uses it to stop an import half-way).

The drafts are ordinary drafts: they can be opened, edited or deleted one by one. `POST /{id}/submit` sends the ones still `Draft` for approval in one statement, with one `Submit` audit entry each (`bulkUploadId`, `resubmitted`); an Approver approves them one by one, or all of them at once.

Errors of the import and of sending:

| Answer | When |
|---|---|
| `404 not-found` | No upload with that id ("This upload does not exist."), also for `errors.csv`. |
| `403 not-creator` | Another person uploaded the file: "Only the person who uploaded this file can import it." or "…can send its drafts." An Approver gets a `403` without a code: the role is wrong. |
| `409 invalid-status` | Import: "This file is being imported already.", "This file was imported already.", "No row of this file can become a draft." Send: "The import of this file has not finished." |

**Approving a whole batch (US-14).** `POST /{id}/approve` locks the upload, counts its certificates that wait for approval, and adds a `BatchApprovals` row with status `Approving`: `totalRows` are the ones the caller may approve, `skippedRows` the ones the caller created, which another Approver must approve (FR-BULK-07). It writes an `ApproveBatch` audit entry `{ fileName, rows, skipped }`, wakes the approval worker and answers `202` at once. The worker is a background service inside the API, on the same loop as the import ([ADR-0017](adr/0017-approve-a-batch-one-certificate-at-a-time.md)). Each certificate is one transaction:

1. lock the run (`UPDLOCK`), so two workers never take the same certificate;
2. take the next certificate of the upload, by roll, that waits for approval, was sent before the run started and was not created by the Approver;
3. approve it exactly as `POST /certificates/{id}/approve` does: the next number, a new salt, the hash, an ES256 signature, a ledger entry, and an `Approve` audit entry in the Approver's name with `bulkUploadId`;
4. add one to `approvedRows`, in the same transaction.

A certificate that someone else approved or rejected meanwhile is left as it is; one changed during its own step is read again at once. One sent again after the start waits for the next approval, because the Approver did not see it. Before each certificate the worker asks whether the Approver's account is still active and still an Approver or Super Admin; if not, the run stops. When none is left, the run is `Completed`, with `completedAt` and an `ApproveBatchCompleted` audit entry `{ approved, total, skipped }`. A page follows it by reading `GET /{id}/approval` every 1.5 seconds.

When the API restarts during an approval, the worker goes on with the next certificate: each one is saved whole or not at all, so none is approved twice. A certificate that fails (signing down, the ledger busy for 10 seconds) is tried again after 10 seconds (`BulkUploads:ApprovalRetrySeconds`); after 3 failures in a row the run becomes `Failed`, with an `ApproveBatchFailed` audit entry `{ approved, total, skipped, reason }`. The certificates approved so far stay issued, and an Approver can approve the rest with a new run. `BulkUploads:ApproveInBackground: false` turns the worker off (a test uses it to stop an approval half-way).

Errors of approving a whole batch:

| Answer | When |
|---|---|
| `404 not-found` | No upload with that id ("This upload does not exist."), also for `GET /{id}/approval`, which says "This batch has not been approved yet." for an upload without a run. |
| `403` | The role is not Approver or Super Admin. This answer has no code of its own. |
| `409 invalid-status` | "This batch is being approved already.", "No certificate of this batch is waiting for approval.", "You created every certificate of this batch that waits for approval, so another Approver must approve them." |

### 2.9 Signing keys (`/api/v1/signing-keys`, Super Admin)

| Method | Path | What it does |
|---|---|---|
| GET | `/api/v1/signing-keys` | Every key, newest first: `{ keys: [ { kid, algorithm, status, createdAt, retiredAt, certificatesSigned, isTrusted } ], serverKey: { kid, fingerprint, status } }`. `isTrusted: false` means its certificates show Tampered here. `serverKey.status` is `null` while the key this server holds is not in the list yet. The private key is never sent. |
| POST | `/api/v1/signing-keys/rotate` | `{ kid }`, the key ID of this server's key typed again. In one transaction, under a lock: the active key becomes `Retired` with `retiredAt`, this server's key becomes `Active`, and a `KeyRotation` audit entry `{ from, to }` is written. Answers `200` with the new list. |

The private key comes from the host's settings, never from the database, so a rotation can only make the key this server already holds the active one. The steps are in the [runbook, section 6](RUNBOOK.md#6-the-signing-key-may-be-in-the-wrong-hands): give the server the new key, name the old key's fingerprint in `Signing:TrustedFingerprints`, start it again, then rotate. Until then approvals answer `503 signing-unavailable`.

| Answer | When |
|---|---|
| `422 validation` | No key ID was typed. |
| `409 kid-mismatch` | The typed key ID is not the key this server holds. |
| `409 already-active` | This server's key is the active key already. |
| `409 key-used-before` | This server's key was used before and is `Retired` or `Compromised`: a key is never made active again. |
| `409 old-key-not-trusted` | This server does not trust the active key, so all its certificates would show Tampered. Nothing changes until its fingerprint is in `Signing:TrustedFingerprints`. |
| `403` | The role is not Super Admin. This answer has no code of its own. |

---

## 3. Public endpoints (no login)

These are on the public address and under `/api/v1/public`. They use the public rate limit (30 a minute per IP).

| Method | Path | What it does |
|---|---|---|
| GET | `/api/v1/public/verify/{token}` | Check by the token in the QR link. The token is 12 letters or digits (base64url). Any other text gives `Invalid`. |
| POST | `/api/v1/public/verify/number` | `{ "certificateNo": "DEB-YYYY-NNNNNNN", "registrationNo": "…" }`. Both must match. |
| POST | `/api/v1/public/verify/search` | `{ "examType": "SSC" or "HSC", "year": 2025, "rollNo": "…", "registrationNo": "…" }`. Every part is required. A wrong part gives the same `Invalid`, so the answer never says which part was wrong. |
| POST | `/api/v1/public/verify/qr` | `{ "payload": "…", "channel": "web" or "mobile" }`. `payload` is the QR text: the whole link, or only the JWS after `#`. Up to 2048 characters. |
| GET | `/api/v1/public/ledger/head` | The last entry of the last healthy check: `{ checkedAt, sequence, entryHash }`. Keep a copy: if it ever changes, the ledger was rewritten. `404` before the first check. |
| GET | `/api/v1/public/ledger/roots` | The Merkle root of each finished day, newest first, 20 a page (`?page=`, `?pageSize=` up to 100): `{ items: [ { day, rootHash, firstSequence, lastSequence, entryCount } ], page, pageSize, totalCount }`. Today's entries get their root after the next night's check. The rule is in [document 02](02_Database_Design_ERD.md), section 3.6. |
| GET | `/api/v1/public/ledger/entries/{sequence}` | The hash of one ledger entry: `{ sequence, entryHash }`. `404` if there is no such entry. |
| GET | `/.well-known/certificate-keys` | The public keys of the Board as a JWK Set (`{ keys: [ { kid, kty, crv, use, alg, x, y } ] }`), so a QR can be checked without this API. Cached for one hour. |

**The verify answer.** Every verify endpoint answers with the same shape and exactly one `result`. It is always `200` for a checked request, even for `Invalid`: "not found" is a normal answer here. Errors (`400` for a bad body, `429` for too many requests) are only for requests that could not be read.

```jsonc
// 200, Authentic
{
  "result": "Authentic",
  "checkedAt": "2026-12-22T04:42:00Z",
  "certificate": {
    "certificateNo": "DEB-2026-0000012", "studentName": "Student A",
    "exam": "SSC", "year": 2026, "group": "Science",
    "institute": "Example High School", "eiin": "123456", "gpa": 5.00, "issuedAt": "2026-07-12"
  },
  "keyId": "deb-2026-07"
}
// 200, Revoked: the date only, never the reason
{ "result": "Revoked", "checkedAt": "…", "revokedAt": "2026-08-03", "certificate": { "…": "same fields" }, "keyId": "…" }
// 200, Tampered or Invalid: no certificate data
{ "result": "Tampered", "checkedAt": "…" }
{ "result": "Invalid", "checkedAt": "…" }
```

The check order is fixed (section 4.4). Each attempt is written to the verification log. The log keeps a keyed hash of the visitor's IP address (not the address) when `Verification:IpHashKey` is set; without the key the row is still written, with no IP hash.

Father's name, mother's name, date of birth and registration number never appear in a public answer.

---

## 4. The signed certificate (QR payload)

This is the contract that the API and any verifier must follow exactly. It lives in the shared `CertVerify.Verification` library, so the API and the mobile app build the same bytes.

### 4.1 Canonical payload

At approval the API builds this JSON. Its keys are short:

```json
{
  "v": 1,
  "no": "DEB-2026-0000012",
  "name": "Student A",
  "exam": "SSC",
  "year": 2026,
  "grp": "Science",
  "inst": "123456",
  "gpa": "5.00",
  "iss": "2026-07-12",
  "pd": "q3Vb…"
}
```

| Key | Meaning |
|---|---|
| `v` | Format version (1). |
| `no` … `iss` | The public fields. `inst` is the EIIN. `gpa` is text with 2 decimals, so rounding can never change it. |
| `pd` | **Private digest.** Base64url of the SHA-256 of this canonical JSON: `{"dob":…,"father":…,"mother":…,"reg":…,"salt":"<base64url of the salt>"}`. The salt is 16 random bytes, stored with the certificate. |

`pd` is how one signature protects both kinds of data. A verifier checks the signature without seeing private data. If someone changes a private field in the database, the API recomputes `pd`; it no longer matches, and the result is Tampered.

**Canonical** means one fixed way to write the JSON (RFC 8785): keys sorted, no spaces, UTF-8. The same data always gives the same bytes and the same hash.

### 4.2 Signature

- The payload is signed as a compact **JWS** with `ES256` (ECDSA P-256 with SHA-256). The signature is 64 bytes.
- Header: `{ "alg": "ES256", "kid": "deb-2026-07", "typ": "deb-cert+jws" }`.
- The key is the Board's **local** key today: the API reads it from the setting `Signing:PrivateKeyPem`. Moving the key into Azure Key Vault is *(planned)*.
- Stored in `Certificates`: `CanonicalHash` (SHA-256 of the canonical payload, also the ledger payload), `Signature` (the 64 bytes) and `SigningKeyId`. The `kid` is the setting `Signing:Kid`. If that is empty, the API makes `deb-local-` and 8 hex characters from the public key.

### 4.3 What the QR contains

One QR serves phone cameras and the app:

```text
https://<public address>/v/<12-character token>#<the JWS>
```

- A normal phone camera opens the link. The part before `#` goes to the server: **online check**.
- The part after `#` is never sent to the server by a browser. It is the JWS, which the scan page (`/scan/`) checks offline with the public keys it saved (`web/lib/qr-check.ts`).

### 4.4 Verification order

```text
1. Token, number or JWS not found, or not readable           → Invalid
2. Unknown key, bad signature, or the rebuilt payload or hash
   does not equal the stored one, or the ledger disagrees   → Tampered
3. Certificate status is Revoked                             → Revoked
4. Otherwise                                                 → Authentic
```

For a QR payload, a bad signature is Tampered and an unreadable payload is Invalid.

---

## 5. Status codes

| Code | When |
|---|---|
| 200 / 201 / 202 / 204 | Success. `201` comes with a `Location` header after a create. `202` means that the work goes on in the background. `204` has no body. |
| 400 | The body cannot be read (bad JSON, for example), or a value in the address has the wrong type. |
| 401 | Not signed in, token expired, or a wrong code or step token. |
| 403 | Signed in, but not allowed: wrong role, the maker–checker rule, another site. |
| 404 | The item does not exist. Public verify never uses 404. |
| 405 | The address exists, but not with this method. |
| 408 | An upload took more than a minute to arrive. |
| 409 | Conflict: duplicate roll, wrong status for the action, email or EIIN already used. |
| 412 | `If-Match` does not match, or a draft was changed by someone else. |
| 413 | JSON body over 1 MB, or an upload over 10 MB. |
| 415 | The body came without `Content-Type: application/json`, or an upload is neither CSV nor Excel. |
| 422 | Validation failed. Each field is in `errors`. |
| 423 | Account locked. |
| 428 | `PUT` without `If-Match`. |
| 429 | Too many requests. The answer has `Retry-After`. |
| 500 | Unexpected error. The answer shows no details; the cause is in the server log. |
| 503 | A dependency is not ready: the signing key or the ledger lock. Safe to retry later. |

## 6. Error format

```json
{
  "type": ".../errors/duplicate-roll",
  "title": "SSC 2025 roll 104520 already exists.",
  "status": 409,
  "traceId": "00-4b06e2219098ba2b9405b9594b5d83c2-6f726340218858bc-00"
}
```

`type` is a stable code. The `.../errors/` part is the base address set in the code (an example address for now). `title` is a message that can be shown to the user as it is. For `422`, `errors` has one list per field. `traceId` finds the request in the log of the server. An error that the framework answers itself, such as a wrong role, has the general `type` of its status and no code.

**All problem codes** (from `src/CertVerify.Api/Auth/ProblemType.cs`; Swagger shows which endpoint can answer which):

| Code | Status | Meaning |
|---|---|---|
| `invalid-credentials` | 401 | Wrong email or password. |
| `account-locked` | 423 | 5 failures; 15 minutes. |
| `invalid-code` | 401 | The 2FA code is wrong. |
| `used-code` | 401 | The 2FA code was used already. |
| `session-expired` | 401 | The step or refresh token is not valid any more; sign in again. |
| `invite-invalid` | 401 | The invitation was used or is too old. |
| `cross-site` | 403 | The request came from another site. |
| `validation` | 422 | Some fields are not valid (`errors`). |
| `not-found` | 404 | The item does not exist. |
| `not-creator` | 403 | Only the creator may change this draft. |
| `maker-checker` | 403 | You may not approve or reject your own draft. |
| `invalid-status` | 409 | The item is in the wrong state for this action. |
| `duplicate-roll` | 409 | Same exam and roll number already exist. |
| `record-mismatch` | 409 | The stored data does not match what was signed. |
| `version-mismatch` | 412 | The draft was changed since it was opened. |
| `if-match-required` | 428 | `PUT` without `If-Match`. |
| `file-too-large` | 413 | The uploaded file is over 10 MB. |
| `upload-timeout` | 408 | The file took more than a minute to arrive. |
| `files-being-checked` | 429 | Two other files are being checked at this moment. |
| `too-many-uploads` | 429 | This person uploaded 30 files in the last hour. |
| `signing-unavailable` | 503 | The server cannot sign now. Nothing was saved. |
| `ledger-busy` | 503 | The ledger is busy. Nothing was saved. |
| `email-taken` | 409 | The email already has an account. |
| `own-account` | 409 | You may not change your own account. |
| `not-allowed` | 403 | You are no Super Admin any more. |
| `already-exists` | 409 | The exam year or the EIIN already exists. |
| `kid-mismatch` | 409 | The typed key ID is not the one of the key this server holds. |
| `already-active` | 409 | The key of this server is the active key already. |
| `key-used-before` | 409 | The key of this server was retired or compromised before. |
| `old-key-not-trusted` | 409 | This server does not trust the key that is active now. |

---

## 7. Not built yet (planned)

These were in the first design. They are **not in the code**: no route exists, so calling them gives `404`. They are listed so that nobody builds the pages against them by mistake.

| Planned | Was in the first design as | Status |
|---|---|---|
| Forgot password and reset | `POST /auth/password/forgot`, `/auth/password/reset` | *(planned)*. Not built. A lost phone needs a new invitation. |
| Verify by number in the URL | `GET /public/verify?certificateNo=…` | Not built. Use `POST /public/verify/number`. |
| Short status for a phone app | `GET /public/certificates/{no}/status` | Not built: the scan page uses `POST /public/verify/qr` (ADR-0019). |
| Verification receipt | `GET /public/verify/{token}/receipt.pdf` | *(planned)*. Not built. |
| Audit log filter by user id | `?userId=` | Not built. The filter is `user`, a name or email. |

The admin address of Nginx allows request bodies of up to 11 MB (`client_max_body_size 11m`), for the bulk upload. The API allows 1 MB for every other request and raises the limit to 10 MB for the upload only.
