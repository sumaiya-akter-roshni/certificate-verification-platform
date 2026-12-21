# 6. Runtime View

The flows that matter most, as the code runs them today.

## Approve and sign a certificate

An Approver issues a pending certificate. Everything happens in one database transaction.

```mermaid
sequenceDiagram
    autonumber
    actor A as Approver
    participant P as Staff pages
    participant API as Web API
    participant S as Signing Service
    participant DB as Database
    A->>P: Approve
    P->>API: POST /api/v1/certificates/{id}/approve
    API->>DB: Begin, lock the certificate row
    alt Not pending, or the Approver created it
        API-->>P: 409 or 403, nothing saved
    else Allowed
        API->>DB: Next number for the year (row lock)
        API->>API: Canonical payload, SHA-256, private digest
        API->>S: Sign the digest
        S-->>API: 64-byte signature
        API->>DB: Save number, hash, signature, token
        API->>DB: Append ledger entry (application lock)
        API->>DB: Audit entry, commit
        API-->>P: Number, key ID, ledger sequence
    end
```

- If signing fails the API answers `503`, the transaction rolls back and no number is used up.
- Two Approvers at once issue the certificate only once.
- Number and ledger locks are held until the commit, so approvals run one after another.

Source: `src/CertVerify.Application/Certificates/ApproveCertificateHandler.cs`,
`src/CertVerify.Infrastructure/Certificates/CertificateNumbers.cs`,
`src/CertVerify.Infrastructure/Ledger/LedgerWriter.cs`.

## Revoke a certificate

An Approver revokes an issued certificate. The reason is required, and the certificate number must be
typed again. A revocation cannot be undone.

```mermaid
sequenceDiagram
    autonumber
    actor A as Approver
    participant P as Staff pages
    participant API as Web API
    participant DB as Database
    A->>P: Revoke, reason, number typed again
    P->>API: POST /api/v1/certificates/{id}/revoke
    API->>DB: Begin, lock the certificate row
    alt Not issued, or the typed number is wrong
        API-->>P: 409 or 422, nothing saved
    else Allowed
        API->>DB: Status Revoked, revocation row
        API->>DB: Append Revoked ledger entry (application lock)
        API->>DB: Audit entry, commit
        API-->>P: Revoked date and ledger sequence
    end
```

- A public check after this shows Revoked with the date only, never the reason.
- The triggers allow an issued certificate to change only from Issued to Revoked.

Source: `src/CertVerify.Application/Certificates/RevokeCertificateHandler.cs`.

## Verify a certificate

A Verifier opens a QR link or types details. The order of the checks is fixed.

```mermaid
sequenceDiagram
    autonumber
    actor V as Verifier
    participant P as Public pages (browser)
    participant API as Web API
    participant DB as Database
    V->>P: Open the QR link
    P->>API: POST /api/v1/public/verify/qr with the whole link
    API->>API: Rate limit per visitor IP, check the signature of the link
    API->>DB: Find the certificate, exam and institution
    alt No issued or revoked certificate
        API-->>P: Invalid
    else Found
        API->>API: Rebuild the payload from the stored row
        API->>DB: Load the public key for the key ID
        alt Hash or signature does not match, key not trusted, or the row differs from its ledger entry
            API-->>P: Tampered, no data
        else Status is Revoked
            API-->>P: Revoked with the date
        else
            API-->>P: Authentic with public fields
        end
    end
    API->>DB: Verification log with a keyed hash of the IP
    P-->>V: Result page
```

- A link without the signed part is checked by its token. Typed details use the number or the
  exam search endpoints; a number needs its registration number too.
- A failed log write does not hide the answer.
- Answers carry `Cache-Control: no-store`, so a revocation shows at once.
- Every check compares the certificate with its ledger entries, so a changed row shows Tampered before the nightly check runs.

Source: `src/CertVerify.Application/PublicVerify/VerifyCertificateHandler.cs`,
`src/CertVerify.Api/PublicVerify/PublicVerifyEndpoints.cs`.

## Staff login and silent refresh

Staff log in in two steps; later the browser renews the access token without the user noticing.

```mermaid
sequenceDiagram
    autonumber
    actor U as Board staff
    participant P as Staff pages
    participant API as Web API
    U->>P: Email and password
    P->>API: POST /api/v1/auth/login
    API-->>P: Challenge token (5 minutes)
    U->>P: 6-digit code
    P->>API: POST /api/v1/auth/2fa
    API-->>P: Access token (15 minutes) in the answer, refresh cookie (7 days)
    P-->>U: Signed-in page
    Note over U,API: Later, with under one minute left
    U->>P: Any page
    P->>API: POST /api/v1/auth/refresh (one tab at a time)
    API-->>P: New access token and a new refresh cookie
    P-->>U: Page keeps working
```

- The first sign-in with no authenticator yet uses `/api/v1/auth/2fa/setup` and `/2fa/enable` instead.
- Five failed passwords or codes lock the account for 15 minutes. The lock also applies to the right password.
- A code works only once. The last used time step is saved on the account.
- A refresh token works once. If a replaced token comes back, every session of that user ends. Within 30 seconds
  of its own replacement it is a reload and gets the newest token of its session (`AuthService.ReuseGrace`).
- Browser tabs renew under one lock, so parallel requests do not reuse a token.
- A refresh that gets no answer keeps the session; only a refusal ends it.
- Every request checks that the account is still active and still has the same security stamp,
  so a switched-off account or a removed role is out at once.

Source: `src/CertVerify.Infrastructure/Identity/AuthService.cs`,
`web/lib/session.ts`.

## Nightly ledger check

The API walks the chain from the first entry and compares it with the certificates. It runs at
02:00 Dhaka time, in a background service inside the Web API.

```mermaid
sequenceDiagram
    autonumber
    participant W as Web API background service
    participant DB as Database
    participant M as Email Service
    W->>DB: Last check result
    W->>W: Wait until 02:00 Dhaka time
    W->>DB: Read all entries in one snapshot
    W->>W: Check sequence, links, hashes, certificates
    W->>DB: Save the check result
    alt Ledger is broken
        W->>M: Email to every active Super Admin
    end
```

- A missed night runs at the next start.
- If a run fails, it is tried again after 5 minutes.
- A failed email does not hide the result; it is saved first.

Source: `src/CertVerify.Api/Ledger/DailyLedgerCheck.cs`,
`src/CertVerify.Application/Ledger/LedgerCheckSchedule.cs`,
`src/CertVerify.Domain/Ledger/LedgerChainVerifier.cs`.

**Evidence:** `tests/CertVerify.Api.IntegrationTests/Certificates/ApproveTests.cs`, `tests/CertVerify.Api.IntegrationTests/Certificates/RevokeTests.cs`, `tests/CertVerify.Api.IntegrationTests/PublicVerify/VerifyByTokenTests.cs`, `tests/CertVerify.Api.IntegrationTests/Auth/SessionTests.cs`, `tests/CertVerify.Api.IntegrationTests/Ledger/LedgerCheckTests.cs`
