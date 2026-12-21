# 6. Runtime View

The flows that matter most, as the code runs them today.

## Approve and sign a certificate

An Approver issues a pending certificate. Everything happens in one database transaction.

```mermaid
sequenceDiagram
    autonumber
    actor A as Approver
    participant P as Admin Portal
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
        API->>DB: Append ledger entry (advisory lock)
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

## Verify a certificate

A Verifier opens a QR link or types details. The order of the checks is fixed.

```mermaid
sequenceDiagram
    autonumber
    actor V as Verifier
    participant P as Public Site (browser)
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
        alt Hash or signature does not match, or key not trusted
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

- A link without the signed part is checked by its token, and typed details by their own endpoints.
- A failed log write does not hide the answer.
- Answers carry `Cache-Control: no-store`, so a revocation shows at once.
- The ledger is not read here; only the nightly check compares it.

Source: `src/CertVerify.Application/PublicVerify/VerifyCertificateHandler.cs`.

## Staff login and silent refresh

Staff log in in two steps; later the portal renews the tokens without the user noticing.

```mermaid
sequenceDiagram
    autonumber
    actor U as Board staff
    participant P as Admin Portal
    participant API as Web API
    U->>P: Email and password
    P->>API: POST /api/v1/auth/login
    API-->>P: Challenge token (5 minutes)
    U->>P: 6-digit code
    P->>API: POST /api/v1/auth/2fa
    API-->>P: Access token (15 minutes) and refresh cookie (7 days)
    P-->>U: Encrypted session cookie
    Note over U,API: Later, with under one minute left
    U->>P: Any page
    P->>API: POST /api/v1/auth/refresh (once per token)
    API-->>P: New access and refresh tokens
    P-->>U: Page and renewed cookie
```

- Five failed passwords or codes lock the account for 15 minutes.
- A refresh token works once. If a replaced token comes back, every session of that user ends.
- The portal uses a lock and a 30-second cache so parallel requests do not reuse a token.
- `429` or `5xx` during a refresh keeps the session; only a refusal ends it.

Source: `src/CertVerify.Infrastructure/Identity/AuthService.cs`,
`src/CertVerify.AdminPortal/Auth/TokenRefresher.cs`.

## Nightly ledger check

The Worker walks the chain from the first entry and compares it with the certificates.

```mermaid
sequenceDiagram
    autonumber
    participant W as Worker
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
- A failed email does not hide the result; it is saved first.

Source: `src/CertVerify.Worker/DailyLedgerCheck.cs`,
`src/CertVerify.Domain/Ledger/LedgerChainVerifier.cs`.

**Evidence:** `tests/CertVerify.Api.IntegrationTests/Certificates/ApproveTests.cs`, `tests/CertVerify.Api.IntegrationTests/PublicVerify/VerifyByTokenTests.cs`, `tests/CertVerify.Api.IntegrationTests/Auth/SessionTests.cs`
