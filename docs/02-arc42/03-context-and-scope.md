# 3. Context and Scope

Who and what the platform exchanges data with.

**Diagram:** [C4 Level 1: System Context](../03-c4-model/01-system-context.md)

## Business context

| Actor / partner | What it sends to the system | What it gets back |
|-----------------|-----------------------------|-------------------|
| Issuer | Student and exam data, edits, submissions | Field errors, status, QR and PDF |
| Approver | Approval, or rejection with a reason | Certificate number, or the reason it is refused |
| Auditor | Requests for records | Certificates and ledger health |
| Super Admin | "Check now" for the ledger | Check result; an email when the ledger is broken |
| Verifier | QR token, certificate number, or exam details | One result, public fields and the check time |
| Email Service | Nothing | Ledger alerts to deliver |

## Technical context

| Interface | Protocol / format | Channel |
|-----------|-------------------|---------|
| Admin Portal pages | HTML forms, encrypted session cookie | HTTPS |
| Public Site pages | Static files; the QR link is `/v/{token}#{signed data}` | HTTPS, from the Web API |
| Web API staff endpoints | JSON, JWT bearer, `ETag` and `If-Match` for drafts | HTTPS, `/api/v1` |
| Web API public endpoints | JSON, no login, 30 requests a minute per IP | HTTPS, `/api/v1/public` |
| Database | SQL | TCP, `ConnectionStrings:CertVerify` |
| Email Service | SMTP, TLS required by default | TCP, `Email:Host` |

## Scope

- **Inside:** drafts, approval, signing, QR and PDF, ledger, public verification, staff login.
- **Planned, not in the code:** revocation, bulk upload, account management, audit viewer, key
  rotation, mobile app ([RTM](../05-rtm/README.md#gaps)).
- **Outside:** blockchain, student accounts, payments, links to other boards' systems, the design of
  the paper certificate.

**Evidence:** `src/CertVerify.Api/Program.cs`, `src/CertVerify.Api/Setup/RateLimits.cs`, `src/CertVerify.Infrastructure/Email/EmailOptions.cs`, `docs/01_SRS_and_User_Stories.md`
