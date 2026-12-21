# API Design

**Project:** Secure Digital Certificate Verification Platform
**Document:** 05 — API design (written before the code, "API-first")
**Based on:** [01_SRS_and_User_Stories.md](01_SRS_and_User_Stories.md), [02_Database_Design_ERD.md](02_Database_Design_ERD.md), [03_System_Architecture.md](03_System_Architecture.md)

The REST API is the only way the admin portal, the public portal and the mobile app reach the data. This document fixes every endpoint, who may call it, and the shape of the most important requests and responses. In development the running API also publishes the same contract as OpenAPI, shown by Swagger at `/swagger` (off in production); if the two ever differ, this document is updated in the same pull request.

---

## 1. General rules

| Topic | Rule |
|---|---|
| Base URL | `https://api.verify.example/api/v1` (behind Nginx: `/api/v1`) |
| Versioning | Version in the path (`/v1`). A breaking change means `/v2`; `/v1` keeps working until every client has moved. |
| Format | JSON, UTF-8, `camelCase` property names. Dates in ISO 8601 UTC (`2026-12-17T04:42:00Z`); the UI shows Dhaka time. |
| Auth (staff) | `Authorization: Bearer <access token>`. Access token: JWT, 15 minutes. Refresh token: 7 days, single use, sent in an `HttpOnly`, `Secure`, `SameSite=Strict` cookie. |
| Auth (public) | None. Public endpoints live under `/public` and `/.well-known`. |
| Roles | `SuperAdmin`, `Issuer`, `Approver`, `Auditor`. Checked by policy on every staff endpoint. |
| Paging | `?page=1&pageSize=20` (max 100). Response: `{ "items": [...], "page": 1, "pageSize": 20, "totalCount": 48273 }` |
| Errors | RFC 9457 Problem Details (section 6). Never a stack trace. |
| Concurrency | `GET` of a draft returns an `ETag`. `PUT` must send `If-Match` (missing → `428 Precondition Required`); if someone saved in between → `412 Precondition Failed`. |
| Rate limits | Public: 30 requests/min per IP. Login: 10/min per IP. All requests together: 600/min per IP. Over the limit → `429` with `Retry-After`. |
| IDs | Internal IDs are UUIDs. The public never sees them; it uses the certificate number or the verification token. |

---

## 2. Staff endpoints

Legend for the role column: **SA** Super Admin · **I** Issuer · **Ap** Approver · **Au** Auditor · **All** any logged-in staff.

### 2.1 Authentication (US-01, US-02 · FR-AUTH-01–05)

| Method | Path | Role | What it does |
|---|---|---|---|
| POST | `/auth/login` | public | Email + password. On success returns a short-lived `challengeToken` for step 2 (no tokens yet). |
| POST | `/auth/2fa` | public | `challengeToken` + 6-digit code → access token, refresh cookie. |
| POST | `/auth/refresh` | cookie | New access token and a new refresh token; the old one stops working. Reusing an old one revokes the whole chain. |
| POST | `/auth/logout` | All | Revokes the refresh token. This one and `/auth/refresh` answer `403` (`cross-site`) when a page of another site calls them. |
| POST | `/auth/invite/accept` | public | First login: invite token + new password. |
| POST | `/auth/2fa/setup` | public (setup token) | `setupToken` in the body (never in the URL) → the authenticator key and its otpauth URI for the QR, for first setup. |
| POST | `/auth/2fa/enable` | public (setup token) | Confirms the first code and turns 2FA on. |
| POST | `/auth/password/forgot` · `/auth/password/reset` | public | Always answers `202`, whether the email exists or not. |
| GET | `/me` | All | Current user: name, email, roles. The portal builds its menu from this. |

```jsonc
// POST /auth/login
{ "email": "rahim@deb.gov.bd", "password": "••••••••" }
// 200
{ "requiresTwoFactor": true, "challengeToken": "c2f…", "expiresIn": 300 }
// 401 (same answer for wrong email or wrong password)
{ "type": ".../errors/invalid-credentials", "title": "Email or password is wrong.", "status": 401 }
// 423 after 5 failures (wrong passwords and wrong 2FA codes both count)
{ "type": ".../errors/account-locked", "title": "Account locked. Try again in 15 minutes.", "status": 423 }
// 200 on first login, when 2FA is not set up yet
{ "requiresTwoFactorSetup": true, "setupToken": "9ab…", "expiresIn": 300 }

// POST /auth/2fa
{ "challengeToken": "c2f…", "code": "492817" }
// 200 (+ Set-Cookie: __Host-refreshToken=…; Path=/; HttpOnly; Secure; SameSite=Strict)
{ "accessToken": "eyJ…", "expiresIn": 900 }
```

### 2.2 Users (US-01 · FR-AUTH-06)

| Method | Path | Role | What it does |
|---|---|---|---|
| GET | `/users` | SA | List staff, paged. |
| POST | `/users` | SA | `fullName`, `email`, `roles[]`. Sends the invite email. |
| PATCH | `/users/{id}` | SA | Change `roles` or `isActive`. A Super Admin cannot remove their own Super Admin role. |

### 2.3 Master data

| Method | Path | Role | What it does |
|---|---|---|---|
| GET | `/exams` | All | SSC/HSC + year list for dropdowns. |
| GET | `/institutions?search=` | All | Search by name or EIIN, paged. |

### 2.4 Certificates (US-03 – US-10, US-22 · FR-CERT, FR-SIGN, FR-REV)

| Method | Path | Role | What it does |
|---|---|---|---|
| GET | `/certificates?search=&status=&examId=&year=&institutionId=&page=` | All | Search and filter (US-08). |
| POST | `/certificates` | I | Create a draft (US-03). |
| GET | `/certificates/{id}` | All | Full record, including private fields (staff only). Returns `ETag`. |
| PUT | `/certificates/{id}` | I (creator) | Edit a draft. Needs `If-Match`. Only while `Draft`. |
| DELETE | `/certificates/{id}` | I (creator) | Delete a draft. Only while `Draft`. |
| POST | `/certificates/{id}/submit` | I (creator) | Draft → PendingApproval (US-05). |
| POST | `/certificates/{id}/approve` | Ap (not creator) | Assign number, sign, issue, ledger entry, all in one transaction (US-06). |
| POST | `/certificates/{id}/reject` | Ap (not creator) | `{ "reason": "…" }` → back to Draft (US-07). |
| POST | `/certificates/{id}/revoke` | Ap | `{ "reason": "…", "confirmCertificateNo": "DEB-2025-0001234" }` (US-22). |
| GET | `/certificates/{id}/history` | All | Timeline from the audit log and ledger (US-09). |
| GET | `/certificates/{id}/qr.png?size=600` | I, Ap | QR image, min 300 px (US-10). Issued only. |
| GET | `/certificates/{id}/certificate.pdf` | I, Ap | Digital certificate PDF with QR (US-10). Issued only. |

```jsonc
// POST /certificates
{
  "examId": "6a1f…", "rollNo": "104520", "registrationNo": "2122334455",
  "institutionId": "0b7c…", "studentGroup": "Science", "gpa": 5.00,
  "studentName": "Student A", "fatherName": "…", "motherName": "…", "dateOfBirth": "2009-01-01"
}
// 201  Location: /api/v1/certificates/3f9a…
{ "id": "3f9a…", "status": "Draft" }
// 409 when exam + roll already exists
{ "type": ".../errors/duplicate-roll", "title": "SSC 2025 roll 104520 already exists.", "status": 409 }
// 422 when a field is wrong (one entry per field, shown next to the field)
{ "type": ".../errors/validation", "title": "Some fields are not valid.", "status": 422,
  "errors": { "gpa": ["GPA must be between 0.00 and 5.00."] } }

// POST /certificates/{id}/approve
// 200
{ "id": "3f9a…", "status": "Issued", "certificateNo": "DEB-2025-0001234",
  "issuedAt": "2025-07-12T05:10:00Z", "keyId": "deb-2025-01", "ledgerSequence": 48210 }
// 403 when the approver created the draft
{ "type": ".../errors/maker-checker", "title": "You cannot approve a certificate you created.", "status": 403 }
// 409 when it is not PendingApproval any more (someone else acted first)
{ "type": ".../errors/invalid-status", "title": "Certificate is Issued, not PendingApproval.", "status": 409 }
// 503 when Key Vault does not answer — nothing was saved, the record stays Pending

// GET /certificates/{id}/qr.png?size=600   (size 300–2000, default 600; 422 outside)
// 200 image/png, Cache-Control: no-store. The QR text is {Verification:PublicBaseUrl}/v/{token}#{JWS}.
// GET /certificates/{id}/certificate.pdf
// 200 application/pdf, Cache-Control: no-store (it shows private fields)
// 409 invalid-status when it is not Issued
// 409 when the stored record no longer hashes to what was signed (changed in the database):
{ "type": ".../errors/record-mismatch", "title": "The stored record no longer matches what was signed, so no QR is made. Report this to the Super Admin.", "status": 409 }
```

### 2.5 Bulk upload (US-11 – US-14 · FR-BULK)

| Method | Path | Role | What it does |
|---|---|---|---|
| GET | `/bulk-uploads/template` | I | Download the `.xlsx` template (US-11). |
| POST | `/bulk-uploads` | I | `multipart/form-data`, field `file`, max 10 MB, `.xlsx` or `.csv`. → `202` + upload id; validation runs in the background (US-12). |
| GET | `/bulk-uploads/{id}` | I, Ap | Status and counts: `Validating` · `Previewed` · `Importing` · `Completed` · `Failed`. The portal polls this every 2 s. |
| GET | `/bulk-uploads/{id}/errors?page=` | I | Invalid rows with reasons, paged. |
| GET | `/bulk-uploads/{id}/errors.csv` | I | Error report download. |
| POST | `/bulk-uploads/{id}/import` | I (uploader) | Import valid rows as drafts (US-13). → `202`. |
| POST | `/bulk-uploads/{id}/approve` | Ap | Approve every pending draft of the batch; rows the caller created are skipped and counted (US-14). |

### 2.6 Audit, ledger, keys, dashboard

| Method | Path | Role | What it does |
|---|---|---|---|
| GET | `/audit-logs?userId=&action=&from=&to=&certificateNo=&page=` | Au, SA | Filter the audit log (US-24). |
| GET | `/audit-logs.csv?…` | Au, SA | Same filters, CSV export. |
| GET | `/ledger/health` | Au, SA | The last check: `{ status, checkedAt, entriesChecked, brokenSequence, problem }`. `status` is `NotChecked`, `Healthy` or `Broken` (US-23). |
| POST | `/ledger/check` | SA | Run the integrity check now (normally nightly). → `200` with the same body as `/ledger/health`. |
| GET | `/signing-keys` | SA | Key IDs, status, dates, certificates signed. Never the private key. |
| POST | `/signing-keys/rotate` | SA | New key in Key Vault becomes Active; the old one becomes Retired (US-25). |
| GET | `/dashboard/summary` | All | Counts per status, verifications in the last 7 days by result, ledger health (US-27). |

---

## 3. Public endpoints (no login)

| Method | Path | What it does | Story |
|---|---|---|---|
| GET | `/public/verify/{token}` | Verify by the token in the QR link. | US-15 |
| GET | `/public/verify?certificateNo=DEB-2025-0001234` | Verify by certificate number. | US-16 |
| POST | `/public/verify/search` | `{ examType, year, rollNo, registrationNo }`. POST so the registration number is not written into URLs and server logs. | US-16 |
| POST | `/public/verify/qr` | `{ "payload": "<the QR text: the JWS, or the whole link with the JWS after #>", "channel": "web" \| "mobile" }`. Any change inside the QR, or to the stored record, gives Tampered. Used by the website's QR image upload and by the mobile app when online. | US-17, US-19 |
| GET | `/public/certificates/{certificateNo}/status` | Tiny answer for the mobile app: `Issued` or `Revoked` (+ date). | US-19 |
| GET | `/public/verify/{token}/receipt.pdf` | Verification receipt. | US-21 |
| GET | `/public/ledger/roots?page=` | Published daily Merkle roots. | US-26 |
| GET | `/.well-known/certificate-keys` | All Active and Retired public keys as a JWK Set, by `kid`. Cached 1 hour. | FR-SIGN-07 |

Every verify endpoint returns the same shape, with exactly one `result`:

```jsonc
// 200 — Authentic
{
  "result": "Authentic",
  "checkedAt": "2026-12-17T04:42:00Z",
  "certificate": {
    "certificateNo": "DEB-2025-0001234", "studentName": "Student A",
    "exam": "SSC", "year": 2025, "group": "Science",
    "institute": "Example High School", "gpa": 5.00, "issuedAt": "2025-07-12"
  },
  "keyId": "deb-2025-01"
}
// 200 — Revoked (date only, never the internal reason)
{ "result": "Revoked", "checkedAt": "…", "revokedAt": "2026-02-03", "certificate": { /* same public fields */ } }
// 200 — Tampered or Invalid (no student data)
{ "result": "Tampered", "checkedAt": "…" }
{ "result": "Invalid",  "checkedAt": "…" }
```

A verification answer is always `200`, even for Invalid: "not found" is a normal answer here, not an error. Errors (`400`, `429`, `500`) are kept for requests that could not be checked at all.

Private fields (father's name, mother's name, date of birth) are never in any `/public` response. `gpa` is removed too if the Board decides GPA is not public (SRS open question 1).

---

## 4. The signed certificate format (QR payload)

This is the contract that the API, the mobile app and any future third-party verifier must follow exactly. It lives in the shared `CertVerify.Verification` library.

### 4.1 Canonical payload

When a certificate is approved, the API builds this JSON:

```json
{
  "v": 1,
  "no": "DEB-2025-0001234",
  "name": "Student A",
  "exam": "SSC",
  "year": 2025,
  "grp": "Science",
  "inst": "108xxx",
  "gpa": "5.00",
  "iss": "2025-07-12",
  "pd": "q3Vb…"
}
```

| Field | Meaning |
|---|---|
| `v` | Format version. |
| `no` … `iss` | The public fields. `inst` is the EIIN; `gpa` is a string with 2 decimals so no rounding can ever change it. |
| `pd` | **Private digest**: base64url of SHA-256 over the canonical JSON of the private fields (`fatherName`, `motherName`, `dateOfBirth`, `registrationNo`) plus a 16-byte random salt stored with the certificate. Exactly: `{"dob":"yyyy-MM-dd","father":…,"mother":…,"reg":…,"salt":"<base64url of the salt>"}` in canonical form. |

The `pd` field is how one signature protects both kinds of data. The phone can check the signature without seeing any private data. But if someone changes a private field in the database, the API recomputes `pd`, it no longer matches, and the result is Tampered.

**Canonical** means the JSON is written exactly one way: RFC 8785 (JSON Canonicalization Scheme) — keys sorted, no spaces, UTF-8. The same data always gives the same bytes, so the same hash.

### 4.2 Signature

- The payload is signed as a compact **JWS** with `ES256` (ECDSA P-256 + SHA-256).
- Header: `{ "alg": "ES256", "kid": "deb-2025-01", "typ": "deb-cert+jws" }`.
- Key Vault receives only the SHA-256 digest of the JWS signing input and returns the 64-byte signature. The private key never leaves Key Vault.
- Stored in the database (ERD `CERTIFICATE`): `CanonicalHash` = SHA-256 of the canonical payload (also used in the ledger), `Signature` = the 64 bytes, `SigningKeyId` = the key.

### 4.3 What the QR contains

One QR serves both phone cameras and the app:

```text
https://verify.example/v/7Kx9qP2mZ4#eyJhbGciOiJFUzI1NiIs…<the JWS>
```

- A normal phone camera opens the link. The part before `#` (the token) goes to the server: **online check**.
- The mobile app reads the part after `#` (the JWS) and checks it with the cached public key: **offline check**. Browsers never send the part after `#` to the server.
- Expected length about 450 characters → QR version 15–17 with error correction level M, easy to scan at 3 cm.

### 4.4 Verification order

```text
1. Token / number / JWS not found or not parseable   → Invalid
2. Unknown kid, bad signature, or recomputed hash
   (from the database row, pd included) ≠ signed one,
   or number, hash or status not as in the ledger    → Tampered
3. Certificate status is Revoked                     → Revoked
4. Otherwise                                         → Authentic
```

The mobile app offline can run steps 1–2 only, and says "revocation not checked".

---

## 5. Status codes

| Code | When |
|---|---|
| 200 / 201 / 204 | Success (201 with `Location` after a create). |
| 202 | Accepted for background work (bulk upload, import). |
| 400 | Request cannot be read (bad JSON, unknown enum value). |
| 401 | Not logged in, or token expired. |
| 403 | Logged in but not allowed (wrong role, maker–checker rule). |
| 404 | Staff resource not found. (Public verify never uses 404.) |
| 409 | Conflict with the current state: duplicate roll, wrong status for the action. |
| 412 | `If-Match` does not match: someone else saved first. |
| 413 | Upload larger than 10 MB. |
| 415 | Upload is not `.xlsx` / `.csv` (checked by file signature, not only the name). |
| 422 | Validation failed, with per-field `errors`. |
| 423 | Account locked. |
| 429 | Too many requests, with `Retry-After`. |
| 500 | Unexpected error. Logged with a `traceId`; the response shows only the `traceId`. |
| 503 | A dependency (Key Vault, database) is down; safe to retry. |

## 6. Error format

```json
{
  "type": "https://verify.example/errors/duplicate-roll",
  "title": "SSC 2025 roll 104520 already exists.",
  "status": 409,
  "traceId": "00-4bf92f…-01"
}
```

`type` is a stable code the portal can switch on; `title` is a message that can be shown to the user as is.
