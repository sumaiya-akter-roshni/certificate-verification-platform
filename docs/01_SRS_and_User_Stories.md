# Certificate Verification Platform — SRS & User Stories

> Markdown copy of [01_SRS_and_User_Stories.docx](01_SRS_and_User_Stories.docx) for reading on GitHub. The Word file is the formal version.

Version 1.0 · 16 December 2026 · Sumaiya Akter Roshni

## 1. Introduction

### 1.1 Purpose

This Software Requirements Specification (SRS) defines what the Certificate Verification Platform must do. It is the agreed reference for design, development, testing and the course evaluation.

### 1.2 Problem

Paper certificates can be forged or edited, and employers verify them by writing to the Board and waiting days for an answer. There is no quick, trusted way to confirm that a certificate is genuine.

### 1.3 Product scope

The platform lets an education board issue academic certificates that carry a digital signature and a QR code. Anyone can verify a certificate in seconds through a public website or a mobile app.

- Certificates are signed with the Board’s private key (ECDSA P-256), so forging or editing one is detectable.
- Every issue and revoke event is written to an append-only, hash-chained ledger, so past records cannot be changed silently.
- The mobile app can verify a signed QR code offline; revocation is checked online.
- The platform does not use a blockchain, by instruction of the course supervisor.

### 1.4 Definitions

| Term | Meaning |
|---|---|
| Hash | A fixed-length fingerprint of data (SHA-256). Any change to the data changes the hash. |
| Digital signature | A value made with the Board’s private key that anyone can check with the public key. |
| Private key / Public key | Secret signing key kept on the server / shareable key used to verify. |
| Canonical form | The certificate fields serialised in a fixed order, so the same data always gives the same hash. |
| Hash chain | A ledger where each entry stores the hash of the previous entry. |
| Revocation | The Board cancelling a certificate that was issued earlier. |
| Maker-checker | One user prepares a record; a different user approves it. |
| RBAC | Role-based access control. |

### 1.5 References

- Secure Digital Certificate Verification Platform proposal, version 1.0 (02/06/2026)
- IEEE 830 style SRS structure

## 2. Overall description

### 2.1 Users and roles

| Role | Who | Can do | Login |
|---|---|---|---|
| Super Admin | Board IT officer | Manage users and roles, view all logs, rotate signing keys | Yes, with 2FA |
| Issuer (Maker) | Board data-entry staff | Create and edit drafts, bulk upload, submit for approval | Yes, with 2FA |
| Approver (Checker) | Board officer | Approve or reject drafts, issue, revoke | Yes, with 2FA |
| Auditor | Board or external reviewer | Read-only view of certificates, ledger and audit logs | Yes |
| Verifier | Employer, university, agency, anyone | Verify a certificate by QR or manual entry | No |
| Certificate holder | Student | Receive and share the digital certificate and QR | No |

An Issuer can never approve their own draft.

### 2.2 Product components

- **Backend API:** ASP.NET Core Web API holding all business rules, signing and ledger logic.
- **Admin portal:** web app for staff roles (Blazor now, moving to Next.js).
- **Public verification portal:** Next.js web pages, no login.
- **Mobile verification app:** .NET MAUI app for Android (iOS optional).
- **Database:** PostgreSQL through EF Core.
- **Key store:** Azure Key Vault in production; a protected key file in development.

### 2.3 Operating environment

- Server: Linux containers (Docker) behind an Nginx reverse proxy with HTTPS.
- Web: current Chrome, Edge, Firefox and Safari, desktop and mobile.
- Mobile: Android 8.0 or later.

### 2.4 Constraints

- Built on .NET 10 (LTS) and C# (course requirement).
- No blockchain (supervisor instruction).
- The private signing key never leaves the key store and is never written to the database or logs.
- Certificate images and PDFs are stored in file storage, not in the database rows.

### 2.5 Assumptions

- The Board supplies student result data in a fixed Excel/CSV template.
- The physical certificate does not change; the QR code is printed on the digital copy, and on the paper copy if the Board chooses.
- Each certificate has one unique certificate number assigned by the platform.

## 3. Functional requirements

Each requirement has an ID so tests and user stories can point to it. Priority uses MoSCoW: Must, Should, Could.

### 3.1 Authentication and access (AUTH)

| ID | Requirement | Priority |
|---|---|---|
| FR-AUTH-01 | Staff log in with email and password; passwords are hashed by ASP.NET Core Identity. | Must |
| FR-AUTH-02 | Staff accounts require two-factor authentication (authenticator app). | Should |
| FR-AUTH-03 | The API issues a short-lived JWT access token (15 min) and a refresh token. | Must |
| FR-AUTH-04 | Every admin endpoint checks the caller’s role (Super Admin, Issuer, Approver, Auditor). | Must |
| FR-AUTH-05 | An account is locked for 15 minutes after 5 failed logins. | Must |
| FR-AUTH-06 | Super Admin can create, deactivate and change the role of staff users. | Must |

### 3.2 Certificate management (CERT)

| ID | Requirement | Priority |
|---|---|---|
| FR-CERT-01 | Issuer creates a certificate draft with: student name, father’s name, mother’s name, roll, registration number, exam (SSC/HSC), passing year, institute, group, GPA, date of birth. | Must |
| FR-CERT-02 | The system validates required fields, formats and ranges (GPA 0.00–5.00, year not in the future). | Must |
| FR-CERT-03 | The system rejects a draft whose exam + year + roll already exists. | Must |
| FR-CERT-04 | Issuer can edit or delete a draft until it is submitted. | Must |
| FR-CERT-05 | Issuer submits a draft for approval; it becomes Pending Approval. | Must |
| FR-CERT-06 | Approver approves or rejects a pending draft; rejection needs a reason and returns it to Draft. | Must |
| FR-CERT-07 | The approver cannot be the user who created the draft. | Must |
| FR-CERT-08 | Staff can list, search (number, name, roll, registration) and filter (status, exam, year, institute) certificates, with paging. | Must |
| FR-CERT-09 | Staff can open a certificate detail page showing data, status, QR, signature key ID and history. | Must |
| FR-CERT-10 | Once issued, certificate data cannot be edited by anyone. | Must |

### 3.3 Issuance, signing and QR (SIGN)

| ID | Requirement | Priority |
|---|---|---|
| FR-SIGN-01 | On approval, the system assigns a unique certificate number (format DEB-YYYY-NNNNNNN). | Must |
| FR-SIGN-02 | The system builds the canonical form of the certificate and computes its SHA-256 hash. | Must |
| FR-SIGN-03 | The system signs the hash with the Board’s ECDSA P-256 private key and stores the signature and key ID. | Must |
| FR-SIGN-04 | The system generates a QR code holding the certificate number, the public fields and the signature (compact signed payload). | Must |
| FR-SIGN-05 | The system also gives each certificate a random verification token for a short verification link. | Must |
| FR-SIGN-06 | Staff can download the QR as PNG and the digital certificate as PDF. | Must |
| FR-SIGN-07 | The public keys of all active and retired signing keys are published at a public endpoint, by key ID. | Must |
| FR-SIGN-08 | Super Admin can rotate the signing key; old certificates stay verifiable with their old key ID. | Should |

### 3.4 Bulk upload (BULK)

| ID | Requirement | Priority |
|---|---|---|
| FR-BULK-01 | Issuer downloads an Excel/CSV template. | Must |
| FR-BULK-02 | Issuer uploads a .xlsx or .csv file up to 10 MB. | Must |
| FR-BULK-03 | The system checks file type, required columns and every row, including duplicates inside the file and against the database. | Must |
| FR-BULK-04 | The system shows a preview with valid and invalid rows and a reason for each invalid row. | Must |
| FR-BULK-05 | Issuer imports the valid rows as drafts in one batch; the import runs as a background job. | Must |
| FR-BULK-06 | The system shows an import summary (imported, skipped, failed) and allows the error report to be downloaded. | Should |
| FR-BULK-07 | Approver can approve a whole batch at once. | Should |

### 3.5 Verification (VERIFY)

| ID | Requirement | Priority |
|---|---|---|
| FR-VER-01 | Anyone can verify by opening the QR link, without logging in. | Must |
| FR-VER-02 | Anyone can verify by entering certificate number, or exam + year + roll + registration number. | Must |
| FR-VER-03 | The system returns exactly one result: Authentic, Revoked, Invalid or Tampered (rules in section 5). | Must |
| FR-VER-04 | The result page shows only public fields: name, exam, year, institute, GPA, issue date, status, and the verification time. | Must |
| FR-VER-05 | A verifier can upload or scan a QR image on the website. | Should |
| FR-VER-06 | Each verification attempt is logged (time, channel, result, IP hash). | Must |
| FR-VER-07 | A verifier can download or share a verification receipt with the result and time. | Could |

### 3.6 Mobile app (MOB)

| ID | Requirement | Priority |
|---|---|---|
| FR-MOB-01 | The app scans a QR with the camera. | Must |
| FR-MOB-02 | The app verifies the QR signature offline with the bundled public keys. | Must |
| FR-MOB-03 | When online, the app also asks the server for revocation status. | Must |
| FR-MOB-04 | The app supports manual entry the same way as the website. | Must |
| FR-MOB-05 | Offline results are labelled “Signature valid, revocation not checked”. | Must |
| FR-MOB-06 | The app shows clear errors for unreadable, non-platform or damaged QR codes. | Must |
| FR-MOB-07 | The app refreshes the public key list when online. | Should |

### 3.7 Revocation (REV)

| ID | Requirement | Priority |
|---|---|---|
| FR-REV-01 | Approver revokes an issued certificate with a mandatory reason. | Must |
| FR-REV-02 | The system asks for confirmation before revoking. | Must |
| FR-REV-03 | The system records who revoked, when and why, and writes a revoke event to the ledger. | Must |
| FR-REV-04 | A revoked certificate shows Revoked on web, mobile and admin. Revocation cannot be undone; a corrected certificate is issued as a new one. | Must |

### 3.8 Ledger and audit (LEDGER)

| ID | Requirement | Priority |
|---|---|---|
| FR-LED-01 | Every issue and revoke writes an event to an append-only ledger table: sequence number, event type, certificate number, payload hash, previous entry hash, entry hash, time. | Must |
| FR-LED-02 | The database user of the application cannot update or delete ledger rows (enforced by DB permissions and a trigger). | Must |
| FR-LED-03 | A daily background job re-computes the whole chain and alerts Super Admin if any entry breaks. | Must |
| FR-LED-04 | Once a day the system computes a Merkle root of that day’s ledger entries and publishes it on a public page. | Could |
| FR-LED-05 | The system logs staff actions (login, create, edit, submit, approve, reject, revoke, bulk upload, key rotation) with user, time and IP. | Must |
| FR-LED-06 | Auditor and Super Admin can filter audit logs by user, action, date and certificate. | Must |

### 3.9 Dashboard (DASH)

| ID | Requirement | Priority |
|---|---|---|
| FR-DASH-01 | The dashboard shows counts of draft, pending, issued and revoked certificates. | Must |
| FR-DASH-02 | The dashboard shows recent certificates and recent verifications. | Should |
| FR-DASH-03 | The dashboard shows ledger health (last chain check time and result). | Should |
| FR-DASH-04 | The dashboard has quick links: new certificate, bulk upload, pending approvals. | Could |

### 3.10 Public landing page (LAND)

| ID | Requirement | Priority |
|---|---|---|
| FR-LAND-01 | The home page explains the platform and offers “Verify a certificate” as the main action. | Must |
| FR-LAND-02 | The home page has a short “How it works” section and a link to the mobile app. | Should |
| FR-LAND-03 | The home page links to staff login. | Must |

## 4. Non-functional requirements

| ID | Area | Requirement |
|---|---|---|
| NFR-SEC-01 | Security | All traffic uses HTTPS (TLS 1.2+); HTTP redirects to HTTPS. |
| NFR-SEC-02 | Security | Secrets (DB password, JWT key, signing key) come from environment variables or Key Vault, never from source code. |
| NFR-SEC-03 | Security | All input is validated on the server (FluentValidation); EF Core parameterised queries only. |
| NFR-SEC-04 | Security | Public verify endpoints are rate-limited to 30 requests per minute per IP. |
| NFR-SEC-05 | Security | Error responses never expose stack traces or internal data. |
| NFR-SEC-06 | Security | Security headers (CSP, HSTS, X-Frame-Options) and anti-forgery tokens on web forms. |
| NFR-PRIV-01 | Privacy | Public results show only the fields in FR-VER-04; date of birth and parents’ names are never public. |
| NFR-PRIV-02 | Privacy | The QR holds no data beyond the public fields; the IP in verification logs is stored as a hash. |
| NFR-PERF-01 | Performance | A verification answers in under 500 ms at the 95th percentile with 100 concurrent users. |
| NFR-PERF-02 | Performance | A bulk import of 10,000 rows finishes in under 5 minutes. |
| NFR-PERF-03 | Performance | Certificate list pages load in under 1 second with 1 million records. |
| NFR-REL-01 | Reliability | Target availability 99.5% per month. |
| NFR-REL-02 | Reliability | Automated daily database backup, kept 30 days, with a tested restore. |
| NFR-REL-03 | Reliability | Health-check endpoints for API, database and key store. |
| NFR-USE-01 | Usability | Web pages work on screens from 360 px wide; the verify flow takes at most 3 steps. |
| NFR-USE-02 | Usability | Verification results use colour plus icon plus text, readable by people with colour blindness. |
| NFR-USE-03 | Usability | Interface available in English and Bangla. |
| NFR-MAINT-01 | Maintainability | Clean Architecture layers (Domain, Application, Infrastructure, API); signing behind an interface so the method can change later. |
| NFR-MAINT-02 | Maintainability | Automated test coverage of at least 80% for Domain and Application layers. |
| NFR-MAINT-03 | Maintainability | CI pipeline builds and tests every pull request. |
| NFR-OBS-01 | Observability | Structured logs (Serilog) with a correlation ID per request. |

## 5. Certificate lifecycle and verification rules

### 5.1 Lifecycle

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Draft: Issuer creates
    Draft --> PendingApproval: Issuer submits
    PendingApproval --> Draft: Approver rejects (with reason)
    PendingApproval --> Issued: Approver approves (signed, QR, ledger entry)
    Issued --> Revoked: Approver revokes (cannot be undone)
    Revoked --> [*]
```

Only Draft can be edited or deleted. Signing, the QR code and the ledger entry are all created at the moment of approval.

### 5.2 Verification decision

The system checks in this order and returns the first rule that matches.

| Order | Check | Result |
|---|---|---|
| 1 | QR cannot be read, is not from this platform, or no Issued/Revoked certificate matches the input | Invalid |
| 2 | Signature does not verify with the public key of its key ID, or the QR fields differ from the stored record, or the record hash differs from its ledger entry | Tampered |
| 3 | Certificate status is Revoked | Revoked |
| 4 | All checks pass | Authentic |

Draft and Pending certificates are never visible to the public and return Invalid. An offline mobile check can only run rules 1 and 2.

## 6. User stories

27 stories in 6 epics: 22 Must, 3 Should, 2 Could. Each story follows “As a [role], I want [goal], so that [reason]”. A story is done only when every acceptance criterion passes. The Ref column links to section 3.

### Epic A: Access and accounts

| ID | User story | Acceptance criteria | Priority | Ref |
|---|---|---|---|---|
| US-01 | As a Super Admin, I want to create staff accounts with a role, so that only authorised people use the admin portal. | (1) Name, email and role are required. (2) A new user must set a password and 2FA at first login. (3) A deactivated user cannot log in. | Must | FR-AUTH-06 |
| US-02 | As a staff user, I want to log in with password and 2FA, so that a stolen password alone cannot open my account. | (1) 5 wrong passwords lock the account for 15 minutes. (2) The access token lasts 15 minutes and refreshes silently. (3) Logout invalidates the refresh token. | Must | FR-AUTH-01–05 |

### Epic B: Certificate creation and approval

| ID | User story | Acceptance criteria | Priority | Ref |
|---|---|---|---|---|
| US-03 | As an Issuer, I want to create a certificate draft, so that a student’s result is entered into the system. | (1) Missing or wrong fields show a message next to the field. (2) GPA outside 0.00–5.00 is rejected. (3) An existing exam + year + roll is rejected. (4) The record saves as Draft. | Must | FR-CERT-01–03 |
| US-04 | As an Issuer, I want to edit or delete a draft, so that I can fix mistakes before approval. | (1) Only Draft records can be changed. (2) Every edit is written to the audit log. | Must | FR-CERT-04 |
| US-05 | As an Issuer, I want to submit a draft for approval, so that a second person checks it. | (1) Status becomes Pending Approval. (2) It appears in the Approver queue. (3) It cannot be edited while pending. | Must | FR-CERT-05 |
| US-06 | As an Approver, I want to approve a pending certificate, so that it is issued and becomes verifiable. | (1) The creator cannot approve their own draft. (2) Approval assigns the number, hash, signature, QR and ledger entry in one transaction. (3) If any step fails, nothing is saved and the record stays Pending. | Must | FR-CERT-06–07, FR-SIGN-01–05 |
| US-07 | As an Approver, I want to reject a pending certificate with a reason, so that the Issuer knows what to fix. | (1) The reason is required. (2) The record returns to Draft. (3) The Issuer sees the reason on the record. | Must | FR-CERT-06 |
| US-08 | As a staff user, I want to search and filter certificates, so that I find a record quickly. | (1) Search by number, name, roll or registration. (2) Filter by status, exam, year, institute. (3) 20 rows per page. (4) Results load in under 1 second. | Must | FR-CERT-08 |
| US-09 | As a staff user, I want to open a certificate’s detail page, so that I see its full data and history. | (1) Shows data, status, QR, key ID. (2) Shows a timeline of every action with user and time. | Must | FR-CERT-09 |
| US-10 | As an Issuer, I want to download the QR and the digital certificate PDF, so that the student receives them. | (1) Only for Issued certificates. (2) QR PNG is at least 300 × 300 px. (3) The PDF shows the QR and the certificate number. | Must | FR-SIGN-06 |

### Epic C: Bulk upload

| ID | User story | Acceptance criteria | Priority | Ref |
|---|---|---|---|---|
| US-11 | As an Issuer, I want to download the upload template, so that my file has the right columns. | (1) Template is .xlsx with headers and one example row. | Must | FR-BULK-01 |
| US-12 | As an Issuer, I want to upload a file and preview it, so that I see errors before importing. | (1) Only .xlsx or .csv up to 10 MB. (2) A missing column rejects the file and names the column. (3) Each invalid row shows its row number and reason. (4) Duplicates inside the file and against the database are flagged. | Must | FR-BULK-02–04 |
| US-13 | As an Issuer, I want to import the valid rows, so that hundreds of drafts are created at once. | (1) Import runs in the background with a progress bar. (2) A summary shows imported, skipped and failed counts. (3) The error report can be downloaded. | Must | FR-BULK-05–06 |
| US-14 | As an Approver, I want to approve a whole batch, so that a large exam result is issued quickly. | (1) One action approves all pending records of the batch. (2) Each certificate is still signed separately. (3) The creator rule still applies. | Should | FR-BULK-07 |

### Epic D: Verification

| ID | User story | Acceptance criteria | Priority | Ref |
|---|---|---|---|---|
| US-15 | As a Verifier, I want to open the QR link, so that I learn in seconds whether a certificate is genuine. | (1) No login needed. (2) Answer in under 1 second. (3) Exactly one of Authentic, Revoked, Invalid, Tampered, shown with colour, icon and text. (4) Only public fields and the verification time are shown. | Must | FR-VER-01, 03, 04 |
| US-16 | As a Verifier, I want to enter certificate details manually, so that I can verify without a QR. | (1) By certificate number, or by exam + year + roll + registration. (2) A wrong combination returns Invalid without saying which field was wrong. | Must | FR-VER-02 |
| US-17 | As a Verifier, I want an edited certificate to show Tampered, so that I am never fooled by changed data. | (1) Changing any field inside the QR gives Tampered. (2) Changing a stored record directly in the database gives Tampered. | Must | FR-VER-03 |
| US-18 | As a Verifier, I want a revoked certificate to show Revoked with its date, so that I do not accept a cancelled certificate. | (1) Shows Revoked and the revocation date. (2) The internal reason is not shown publicly. | Must | FR-REV-04 |
| US-19 | As a Verifier, I want to scan a QR in the mobile app without internet, so that I can verify anywhere. | (1) Signature check works offline. (2) Offline result says “revocation not checked”. (3) When online, revocation is checked too. | Must | FR-MOB-01–03, 05 |
| US-20 | As a Verifier, I want clear messages in the app for bad QR codes and manual entry, so that I know what went wrong. | (1) Separate messages for unreadable, non-platform and damaged QR. (2) Manual entry works like the website. | Must | FR-MOB-04, 06 |
| US-21 | As a Verifier, I want to download or share a verification receipt, so that I can keep proof of the check. | (1) Receipt shows result, certificate number and verification time. | Could | FR-VER-07 |

### Epic E: Revocation, ledger and audit

| ID | User story | Acceptance criteria | Priority | Ref |
|---|---|---|---|---|
| US-22 | As an Approver, I want to revoke an issued certificate, so that a wrongly issued or fraudulent certificate stops being valid. | (1) Reason is required. (2) A confirmation dialog appears. (3) A revoke event is written to the ledger. (4) Web, mobile and admin show Revoked at once. (5) It cannot be undone. | Must | FR-REV-01–04 |
| US-23 | As a Super Admin, I want to be alerted if the ledger is changed, so that tampering inside the Board is caught. | (1) A daily job checks the whole chain. (2) A broken entry triggers an alert and a red status on the dashboard. (3) A “Check now” button runs the same check. | Must | FR-LED-01–03 |
| US-24 | As an Auditor, I want to filter the audit log, so that I can review who did what. | (1) Filter by user, action, date range and certificate. (2) Read-only. (3) Export to CSV. | Must | FR-LED-05–06 |
| US-25 | As a Super Admin, I want to rotate the signing key, so that the platform stays safe if a key is old or exposed. | (1) New certificates use the new key. (2) Old certificates still verify. (3) The public key list includes both. | Should | FR-SIGN-07–08 |
| US-26 | As the public, I want to see each day’s published ledger root, so that the Board cannot quietly rewrite history. | (1) A public page lists date and Merkle root for each day. | Could | FR-LED-04 |

### Epic F: Dashboard

| ID | User story | Acceptance criteria | Priority | Ref |
|---|---|---|---|---|
| US-27 | As a staff user, I want a dashboard, so that I see the state of the system at a glance. | (1) Counts of Draft, Pending, Issued, Revoked. (2) Recent certificates and verifications. (3) Ledger health with last check time. | Should | FR-DASH-01–04 |

## 7. Out of scope

These are not part of version 1.

- Blockchain or any distributed ledger network.
- Student accounts, student login or a certificate wallet.
- Online payment for verification.
- Integration with other boards or universities’ systems.
- Changing the design of the physical paper certificate.
- iOS app store release (the MAUI app may build for iOS, but only Android is delivered).

## 8. Open questions

- Which fields does the Board allow on the public result page: is GPA public?
- Will the QR be printed on the paper certificate, or only on the digital copy?
- Who holds the Super Admin role, and how many Approvers are there?
- Is Bangla required in version 1 or later?
