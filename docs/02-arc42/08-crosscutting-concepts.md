# 8. Crosscutting Concepts

Rules and patterns that apply in more than one building block.

## Domain model

Entities and their relations are in [C4 Level 4](../03-c4-model/04-code.md). A certificate moves
Draft → PendingApproval → Issued → Revoked; a rejection returns it to Draft. Student data is stored
inside the certificate as a snapshot, so changing other tables does not change it.
Source: `src/CertVerify.Domain/Certificates/`.

## Integrity and signing

The public fields and a salted digest of the private fields form a canonical JSON payload
(RFC 8785). Its SHA-256 hash is stored and put in the ledger, and an ES256 JWS signs it. Every
verification rebuilds the payload from the stored row, so an edited row shows as Tampered. Each
ledger entry hashes its payload hash together with the previous entry's hash.
Source: `src/CertVerify.Verification/`, `src/CertVerify.Domain/Ledger/LedgerChain.cs`.

## Persistence and transactions

EF Core maps one `CertVerifyDbContext`. A use case that must save several things opens a
transaction through `IUnitOfWork`. Certificate numbers use a row lock, ledger appends an advisory
lock, and drafts the PostgreSQL `xmin` value for optimistic concurrency (`ETag` and `If-Match` in the
API). Triggers refuse changes to issued certificates, ledger entries and ledger checks.
Source: `src/CertVerify.Infrastructure/Persistence/`.

## Authentication and authorisation

Staff use a password and an authenticator code. The Web API returns a 15-minute JWT with the roles
and a 7-day single-use refresh token. Each endpoint names a role policy; Super Admin passes every
policy. A test fails when a new endpoint is open by mistake. The maker–checker rule applies to
everyone, including Super Admins. Source: `src/CertVerify.Api/Setup/ApiAuthentication.cs`,
`src/CertVerify.Infrastructure/Identity/`.

## Input validation

FluentValidation checks draft fields, then `DraftChecks` checks what needs the database. Failures
return `422` with one entry per field, and the Admin Portal shows them next to the field. Public
verification treats badly formed input as Invalid. JSON bodies are limited to 1 MB.
Source: `src/CertVerify.Application/Certificates/DraftFieldsValidator.cs`,
`src/CertVerify.Application/Certificates/DraftChecks.cs`.

## Mapping to DTOs

The API never returns an entity. AutoMapper builds the response types from profiles, and list queries use
it to read only the columns they need.
Source: `src/CertVerify.Application/Mapping/`, `src/CertVerify.Api/Mapping/ApiProfile.cs`.

## Error handling

Handlers return result objects instead of throwing for expected cases. The API turns them into
Problem Details with a stable `type`. Unexpected errors return no internal detail.
Source: `src/CertVerify.Api/Auth/ApiProblems.cs`.

## Privacy

Public answers contain only the signed public fields and the institution's name. Verification logs
keep a keyed hash of the IP. Certificate edits, however, copy old and new private values into the
audit log (see [§11](11-risks-and-technical-debt.md)).
Source: `src/CertVerify.Application/PublicVerify/VerificationAnswer.cs`.

## Web security

The Web API and the Admin Portal send the same security headers, including on errors: a Content Security
Policy, HSTS, no framing and no referrer. Blazor pages allow their scripts by a nonce; the stored Next.js
pages allow them by hash. Forwarded headers are believed only from known networks. Forms of the Admin
Portal carry antiforgery tokens. The API has no CORS, because the public pages have the same address.
Source: `src/CertVerify.WebDefaults/`, `src/CertVerify.Api/Site/StaticSite.cs`.

## Rate limiting

Per visitor IP and minute: 10 login attempts, 30 public verifications, 600 requests in total. The
counters are in memory, so they count per API process.
Source: `src/CertVerify.Api/Setup/RateLimits.cs`.

## Logging and monitoring

The default .NET console logger is used. The audit log records staff actions; the verification log
records public checks. `/health` answers without checking the database or the signing key. A broken
ledger writes a critical log and sends an email.
Source: `src/CertVerify.Infrastructure/Auditing/AuditLogWriter.cs`, `src/CertVerify.Api/Program.cs`.

## Configuration and secrets

Secrets come from user-secrets or environment variables; the API does not start without a JWT key,
or, outside development, without a signing key. Names are listed in
[§7](07-deployment-view.md#configuration).

## Dates and time

Times are stored in UTC. Issue dates and the yearly number use Bangladesh time (UTC+6).
Source: `src/CertVerify.Application/Common/BoardCalendar.cs`.

## Testing approach

Unit tests cover the Domain, Application and Verification projects. Database and API tests run
against a real PostgreSQL in Docker. Portal tests start each Blazor portal in production mode with a fake
API. Playwright tests the public pages in Chrome with made-up answers. There are no load tests or
coverage reports yet.
Source: `tests/`, `web/tests/`.

**Evidence:** `src/`, `tests/`, `docs/09_Security_Checklist.md`
