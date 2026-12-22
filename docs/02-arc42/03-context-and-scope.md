# 3. Context and Scope

Who and what the platform exchanges data with.

**Diagram:** [C4 Level 1: System Context](../03-c4-model/01-system-context.md)

## Business context

| Actor / partner | What it sends to the system | What it gets back |
|-----------------|-----------------------------|-------------------|
| Issuer | Student and exam data, edits, submissions | Field errors, status, QR and PDF |
| Approver | Approval, rejection with a reason, or revocation with a reason | Certificate number, or the reason it is refused |
| Auditor | Requests for the audit log and ledger health | Log entries as a list or CSV; ledger state |
| Super Admin | Staff accounts, exams and institutes, "Check now" for the ledger | Results; an email when the ledger is broken |
| Verifier | QR token, certificate number, or exam details | One result, public fields and the check time |
| Email Service | Nothing | Ledger alerts to deliver |

## Technical context

| Interface | Protocol / format | Channel |
|-----------|-------------------|---------|
| Staff and public pages | Static files from the API; calls from the browser with JSON | HTTPS |
| Web API staff endpoints | JSON, JWT bearer, `ETag` and `If-Match` for drafts | HTTPS, `/api/v1` |
| Web API public endpoints | JSON, no login, 30 requests a minute per IP | HTTPS, `/api/v1/public` and `/.well-known/certificate-keys` |
| Public QR link | `/v/{token}#{signed data}`. The browser does not send the part after `#` to the server; the page reads it and sends the whole link to the API | HTTPS |
| Database | SQL | TCP, `ConnectionStrings:CertVerify` |
| Email Service | SMTP, TLS required by default | TCP, `Email:Host` |

## Scope

- **Inside:** drafts, approval, signing, revocation, QR and PDF, ledger and nightly check, audit log,
  public verification, staff login and staff accounts by invitation, exams and institutes, search and dashboard.
- **Not a separate app:** phones scan on the website, at `/scan/` ([ADR-0019](../adr/0019-scan-page-instead-of-a-phone-app.md)). What is still open is in the
  [RTM](../05-rtm/README.md#gaps).
- **Online:** the API on Render ([ADR-0020](../adr/0020-api-on-render.md)), the database on MonsterASP.NET ([ADR-0011](../adr/0011-host-demo-on-monsterasp.md)) and the pages on Vercel ([ADR-0014](../adr/0014-pages-on-vercel.md)). The present state is in [document 18](../18_Live_Site_Summary.md).
- **Outside:** blockchain, student accounts, payments, links to other boards' systems, the design of
  the paper certificate.

**Evidence:** `src/CertVerify.Api/Program.cs`, `src/CertVerify.Api/Setup/RateLimits.cs`, `src/CertVerify.Infrastructure/Email/EmailOptions.cs`, `docs/01_SRS_and_User_Stories.md`
