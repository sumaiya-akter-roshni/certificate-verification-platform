# CertVerify API

The REST API of the Secure Digital Certificate Verification Platform of the Dhaka Education Board: staff log in to issue, approve and revoke certificates; anyone can verify one without login.

- **Live:** the API runs on MonsterASP.NET (`deb-certverify.runasp.net`), and the website on Vercel (`certificate-verification-iota.vercel.app`) passes its calls on.
- **Swagger:** `/swagger` when the API runs on your own computer (Development). It is off on the public host.
- **Postman:** `postman/CertVerify.postman_collection.json` in the repository. Each page below is one folder of it, with the request, an example answer and what its test checks.

Values in `{{…}}` are Postman variables. `{{baseUrl}}` is the address of the API.

## General rules

| Topic | Rule |
|---|---|
| Base path | `/api/v1`. Staff endpoints are on the **admin address** only. Public endpoints (`/api/v1/public/...`, `/.well-known/...`) are also on the **public address**. On the public address every other `/api` path gives 404. |
| Versioning | The version is in the path (`/v1`). A breaking change means a new version. |
| Format | JSON, UTF-8, property names in `camelCase`. Enum values are text, for example `Issued`, `SSC` or `Science`. Dates are `yyyy-MM-dd` (a `DateOnly`) or ISO 8601 UTC (`2026-12-17T04:42:00Z`). |
| Body size | A JSON body may be up to 1 MB. A larger one gets `413`. An upload may be up to 10 MB (section 2.8). |
| Staff login | `Authorization: Bearer <access token>`. The access token is a JWT that lasts **15 minutes** (`expiresIn` = 900). |
| Session | The refresh token lasts **7 days**. It is kept only in the cookie `__Host-refreshToken` (`HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/`). Each refresh gives a new refresh token, and the old one stops working. If an old one is used again, **every session of that person ends**. One exception: within 30 seconds of being replaced, the old token gets the newest token of its session (or nothing, if the session was signed out). That is a reload while the first answer was on its way. |
| Login steps | The step after the password (the 2FA code, or the first set-up) must be finished within **5 minutes**. The invitation link lasts **3 days**. |
| Lockout | 5 wrong passwords or codes in a row lock the account for **15 minutes** (`423`). |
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

## Status codes

| Code | When |
|---|---|
| 200 / 201 / 204 | Success. `201` comes with a `Location` header after a create. `204` has no body. |
| 400 | The body cannot be read (bad JSON, for example). |
| 401 | Not signed in, token expired, or a wrong code or step token. |
| 403 | Signed in, but not allowed: wrong role, the maker–checker rule, another site. |
| 404 | The item does not exist. Public verify never uses 404. |
| 409 | Conflict: duplicate roll, wrong status for the action, email or EIIN already used. |
| 412 | `If-Match` does not match, or a draft was changed by someone else. |
| 413 | JSON body over 1 MB, or an upload over 10 MB. |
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
  "status": 409
}
```

`type` is a stable code. The `.../errors/` part is the base address set in the code (an example address for now). `title` is a message that can be shown to the user as it is. For `422`, `errors` has one list per field.

**All problem codes** (from `ApiProblems.cs` and the endpoint files):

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
| `signing-unavailable` | 503 | The server cannot sign now. Nothing was saved. |
| `ledger-busy` | 503 | The ledger is busy. Nothing was saved. |
| `email-taken` | 409 | The email already has an account. |
| `own-account` | 409 | You may not change your own account. |
| `not-allowed` | 403 | You are no Super Admin any more. |
| `already-exists` | 409 | The exam year or the EIIN already exists. |

## Error format

```json
{
  "type": ".../errors/duplicate-roll",
  "title": "SSC 2025 roll 104520 already exists.",
  "status": 409
}
```

`type` is a stable code. The `.../errors/` part is the base address set in the code (an example address for now). `title` is a message that can be shown to the user as it is. For `422`, `errors` has one list per field.

**All problem codes** (from `ApiProblems.cs` and the endpoint files):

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
| `signing-unavailable` | 503 | The server cannot sign now. Nothing was saved. |
| `ledger-busy` | 503 | The ledger is busy. Nothing was saved. |
| `email-taken` | 409 | The email already has an account. |
| `own-account` | 409 | You may not change your own account. |
| `not-allowed` | 403 | You are no Super Admin any more. |
| `already-exists` | 409 | The exam year or the EIIN already exists. |

## Every request

| Page | Method | Path | What it does |
|---|---|---|---|
| 1. Login (Auth) | POST | `/api/v1/auth/login` | Login with email and password |
| 1. Login (Auth) | POST | `/api/v1/auth/2fa/setup` | First login: get the authenticator key |
| 1. Login (Auth) | POST | `/api/v1/auth/2fa/enable` | First login: turn on 2FA |
| 1. Login (Auth) | POST | `/api/v1/auth/2fa` | Login with the 6-digit code |
| 1. Login (Auth) | GET | `/api/v1/me` | Who is logged in |
| 1. Login (Auth) | POST | `/api/v1/auth/refresh` | Refresh the access token |
| 1. Login (Auth) | POST | `/api/v1/auth/logout` | Logout |
| 2. Master data | GET | `/api/v1/exams` | List exams |
| 2. Master data | GET | `/api/v1/institutions` | Search institutions |
| 3. Issue a certificate | POST | `/api/v1/certificates` | Create a draft |
| 3. Issue a certificate | GET | `/api/v1/certificates/{{certificateId}}` | Get one certificate |
| 3. Issue a certificate | PUT | `/api/v1/certificates/{{certificateId}}` | Edit the draft |
| 3. Issue a certificate | POST | `/api/v1/certificates/{{certificateId}}/submit` | Submit for approval |
| 3. Issue a certificate | GET | `/api/v1/certificates` | List certificates waiting for approval |
| 3. Issue a certificate | POST | `/api/v1/certificates/{{certificateId}}/approve` | Approve and sign |
| 3. Issue a certificate | GET | `/api/v1/certificates` | Search and filter |
| 3. Issue a certificate | GET | `/api/v1/certificates/{{certificateId}}/qr.png` | Download the QR image |
| 3. Issue a certificate | GET | `/api/v1/certificates/{{certificateId}}/certificate.pdf` | Download the certificate PDF |
| 3. Issue a certificate | GET | `/api/v1/bulk-uploads/template` | Download the bulk upload template |
| 3. Issue a certificate | POST | `/api/v1/bulk-uploads` | Upload a CSV file |
| 3. Issue a certificate | GET | `/api/v1/bulk-uploads/{{bulkUploadId}}` | See the upload |
| 3. Issue a certificate | GET | `/api/v1/bulk-uploads/{{bulkUploadId}}/errors` | List the wrong rows of the upload |
| 3. Issue a certificate | GET | `/api/v1/bulk-uploads/{{bulkUploadId}}/rows` | Preview the rows that can become drafts |
| 3. Issue a certificate | GET | `/api/v1/bulk-uploads` | List the uploads |
| 3. Issue a certificate | POST | `/api/v1/bulk-uploads/{{bulkUploadId}}/import` | Import the valid rows |
| 3. Issue a certificate | GET | `/api/v1/bulk-uploads/{{bulkUploadId}}` | Follow the import |
| 3. Issue a certificate | GET | `/api/v1/bulk-uploads/{{bulkUploadId}}/errors.csv` | Download the error report |
| 3. Issue a certificate | POST | `/api/v1/bulk-uploads/{{bulkUploadId}}/submit` | Send the drafts for approval |
| 3. Issue a certificate | GET | `/api/v1/bulk-uploads/batches` | List the batches waiting for approval |
| 3. Issue a certificate | POST | `/api/v1/bulk-uploads/{{bulkUploadId}}/approve` | Approve the whole batch |
| 3. Issue a certificate | GET | `/api/v1/bulk-uploads/{{bulkUploadId}}/approval` | Follow the batch approval |
| 3. Issue a certificate | GET | `/api/v1/certificates` | View the rows of the batch |
| 4. Reject and delete | POST | `/api/v1/certificates` | Create another draft |
| 4. Reject and delete | POST | `/api/v1/certificates/{{secondCertificateId}}/submit` | Submit it |
| 4. Reject and delete | POST | `/api/v1/certificates/{{secondCertificateId}}/reject` | Reject with a reason |
| 4. Reject and delete | DELETE | `/api/v1/certificates/{{secondCertificateId}}` | Delete the draft |
| 5. Public verify (no login) | POST | `/api/v1/public/verify/number` | Verify by certificate and registration number |
| 5. Public verify (no login) | POST | `/api/v1/public/verify/search` | Verify by exam, roll and registration number |
| 5. Public verify (no login) | GET | `/api/v1/public/verify/{{qrToken}}` | Verify by the token in the QR link |
| 5. Public verify (no login) | POST | `/api/v1/public/verify/qr` | Verify by the text inside the QR |
| 5. Public verify (no login) | POST | `/api/v1/public/verify/number` | A number that does not exist |
| 5. Public verify (no login) | POST | `/api/v1/public/verify/number` | A right number with a wrong registration number |
| 5. Public verify (no login) | GET | `/.well-known/certificate-keys` | The Board's public keys |
| 6. Revoke (cannot be undone) | POST | `/api/v1/certificates/{{certificateId}}/revoke` | Wrong certificate number |
| 6. Revoke (cannot be undone) | POST | `/api/v1/certificates/{{certificateId}}/revoke` | Revoke |
| 6. Revoke (cannot be undone) | POST | `/api/v1/public/verify/number` | Verify a revoked certificate |
| 6. Revoke (cannot be undone) | POST | `/api/v1/certificates/{{certificateId}}/revoke` | Revoke twice |
| 6. Revoke (cannot be undone) | GET | `/api/v1/certificates/{{certificateId}}/history` | History of the certificate |
| 7. Ledger | POST | `/api/v1/ledger/check` | Check the ledger now |
| 7. Ledger | GET | `/api/v1/ledger/health` | Result of the last check |
| 7. Ledger | GET | `/api/v1/public/ledger/head` | The end of the ledger |
| 7. Ledger | GET | `/api/v1/public/ledger/roots` | Daily ledger roots |
| 7. Ledger | GET | `/api/v1/public/ledger/entries/{{ledgerSequence}}` | One ledger entry |
| 8. Audit log | GET | `/api/v1/audit-logs` | Newest entries |
| 8. Audit log | GET | `/api/v1/audit-logs` | Filter by certificate |
| 8. Audit log | GET | `/api/v1/audit-logs` | Filter by person, action and days |
| 8. Audit log | GET | `/api/v1/audit-logs.csv` | Export as CSV |
| 8. Audit log | GET | `/api/v1/audit-logs` | An action that does not exist |
| 9. Administration (Super Admin) | GET | `/api/v1/dashboard/summary` | Dashboard numbers |
| 9. Administration (Super Admin) | POST | `/api/v1/exams` | Add an exam year |
| 9. Administration (Super Admin) | POST | `/api/v1/institutions` | Add an institute |
| 9. Administration (Super Admin) | PATCH | `/api/v1/institutions/{{institutionId}}` | Close an institute or open it again |
| 9. Administration (Super Admin) | POST | `/api/v1/users` | Invite a person |
| 9. Administration (Super Admin) | GET | `/api/v1/users` | List staff |
| 9. Administration (Super Admin) | PATCH | `/api/v1/users/{{staffId}}` | Change the roles and switch the account on |
| 9. Administration (Super Admin) | POST | `/api/v1/users/{{staffId}}/invite` | Invite again |
| 9. Administration (Super Admin) | POST | `/api/v1/auth/invite/accept` | Accept the invitation |
| 9. Administration (Super Admin) | POST | `/api/v1/auth/invite/accept` | Accept it twice |
| 9. Administration (Super Admin) | PATCH | `/api/v1/users/{{staffId}}` | Switch the account off |
| 9. Administration (Super Admin) | GET | `/api/v1/signing-keys` | List the signing keys |
| 9. Administration (Super Admin) | POST | `/api/v1/signing-keys/rotate` | Rotate in the key that is active already |
| 10. Refused requests | POST | `/api/v1/auth/login` | Wrong password |
| 10. Refused requests | GET | `/api/v1/certificates` | No access token |
| 10. Refused requests | POST | `/api/v1/ledger/check` | Wrong role |
| 10. Refused requests | GET | `/api/v1/audit-logs` | Wrong role reads the audit log |
| 10. Refused requests | POST | `/api/v1/certificates/{{certificateId}}/revoke` | Wrong role revokes |
| 10. Refused requests | GET | `/api/v1/users` | Wrong role lists staff |
| 10. Refused requests | POST | `/api/v1/certificates` | Wrong fields |
| 10. Refused requests | POST | `/api/v1/certificates` | The same roll number twice |
| 10. Refused requests | PUT | `/api/v1/certificates/{{certificateId}}` | Edit without If-Match |
| 10. Refused requests | POST | `/api/v1/certificates/{{certificateId}}/approve` | Approve twice |
| 10. Refused requests | DELETE | `/api/v1/certificates/{{certificateId}}` | Delete an issued certificate |
| 10. Refused requests | POST | `/api/v1/bulk-uploads` | Wrong role uploads a file |
| 10. Refused requests | POST | `/api/v1/bulk-uploads` | A file without the GPA column |
| 10. Refused requests | POST | `/api/v1/bulk-uploads/{{bulkUploadId}}/import` | Import a file twice |
| 10. Refused requests | POST | `/api/v1/bulk-uploads/{{bulkUploadId}}/approve` | Wrong role approves a batch |
| 10. Refused requests | POST | `/api/v1/bulk-uploads/{{bulkUploadId}}/approve` | Approve a batch with nothing waiting |
| 10. Refused requests | GET | `/api/v1/signing-keys` | Wrong role lists the signing keys |
