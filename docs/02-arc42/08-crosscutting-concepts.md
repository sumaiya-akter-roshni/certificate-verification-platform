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
ledger entry hashes every one of its columns together with the previous entry's hash, so a change to
the event type, the certificate number or the time is found too.
Source: `src/CertVerify.Verification/`, `src/CertVerify.Domain/Ledger/LedgerChain.cs`.

## Persistence and transactions

EF Core maps one `CertVerifyDbContext` to SQL Server. A use case that must save several things opens a
transaction through `IUnitOfWork`. Certificate numbers use a row lock (`MERGE ... WITH (HOLDLOCK)`), ledger
appends take an application lock (`sp_getapplock`), and drafts use the SQL Server `rowversion` for optimistic
concurrency (`ETag` and `If-Match` in the API). A trigger refuses changes to issued certificates except
the move to Revoked. The ledger entries, the ledger checks and the audit log are SQL Server ledger tables
created with `LEDGER = ON (APPEND_ONLY = ON)`: SQL Server refuses to update or delete their rows.
Source: `src/CertVerify.Infrastructure/Persistence/`, `src/CertVerify.Infrastructure/Certificates/CertificateNumbers.cs`,
`src/CertVerify.Infrastructure/Ledger/LedgerWriter.cs`.

## Authentication and authorisation

Staff use a password and an authenticator code. The Web API returns a 15-minute JWT with the roles
and a 7-day single-use refresh token. Each endpoint names a role policy; Super Admin passes every
policy. The roles and the active state are read from the database on every request, so a change
takes effect at once. A test fails when a new endpoint is open by mistake. The maker–checker rule
applies to everyone, including Super Admins.
Source: `src/CertVerify.Api/Setup/ApiAuthentication.cs`, `src/CertVerify.Infrastructure/Identity/`.

Staff accounts are made by invitation. A Super Admin creates the account, and the invitation link is valid
for 3 days. No email is sent: the link is handed over by hand. A new invitation ends the old password, the old
authenticator code and every session of that person.
Source: `src/CertVerify.Infrastructure/Identity/StaffAccounts.cs`, `src/CertVerify.Api/Users/UserEndpoints.cs`.

## Input validation

FluentValidation checks draft fields, then `DraftChecks` checks what needs the database. Failures
return `422` with one entry per field, and the staff pages show them next to the field. Public
verification treats badly formed input as Invalid. Request bodies are limited to 1 MB.
Source: `src/CertVerify.Application/Certificates/DraftFieldsValidator.cs`,
`src/CertVerify.Application/Certificates/DraftChecks.cs`, `src/CertVerify.Api/Program.cs`.

## Mapping to DTOs

The API never returns an entity. AutoMapper builds the response types from profiles, and list queries use
it to read only the columns they need.
Source: `src/CertVerify.Application/Mapping/`, `src/CertVerify.Api/Mapping/ApiProfile.cs`.

## Error handling

Handlers return result objects instead of throwing for expected cases. The API turns them into
Problem Details with a stable `type`. Every error is one `ProblemType`: the answer is made from it, and the
description of the endpoint names the same one. Unexpected errors return no internal detail.
Source: `src/CertVerify.Api/Auth/ProblemType.cs`, `src/CertVerify.Api/Auth/ApiProblems.cs`.

## API description

The code describes the API itself ([ADR-0021](../adr/0021-describe-the-api-in-the-code.md)). .NET copies the
comments of the endpoints and of their types into an OpenAPI description, and the program adds the roles, the
limits, the examples and the errors. Swagger shows it at `/swagger`. The tests compare every answer that they get
with this description. The same description is kept in `docs/openapi.json`.
Source: `src/CertVerify.Api/Documentation/`, `tests/CertVerify.Api.IntegrationTests/Support/DescribedAnswers.cs`.

## Privacy

Public answers contain only the signed public fields and the institution's name. Verification logs
keep a keyed hash of the IP. Certificate edits write only that a private field changed, never its old or
new value, to the audit log. A failed login writes the email text only when it looks like an email address.
Source: `src/CertVerify.Application/PublicVerify/VerificationAnswer.cs`,
`src/CertVerify.Application/Certificates/UpdateDraftHandler.cs`.

## Web security

The API sends the same security headers on every answer, including errors: a Content Security Policy,
no framing, no referrer and `nosniff`. HSTS (one year) is sent on HTTPS outside development. The
pages allow their inline scripts by hash, one list for each page. The visitor's address that a proxy sends is
believed only from a known network, or from a proxy that sends the secret header. The refresh and logout calls refuse requests that
come from another site. The API has no CORS, because the pages have the same address.
Source: `src/CertVerify.WebDefaults/`, `src/CertVerify.Api/Site/StaticSite.cs`,
`src/CertVerify.Api/Auth/SameOriginFilter.cs`.

## Rate limiting

Per visitor IP and minute: 10 login attempts, 30 public verifications, 60 refresh or logout calls, and
600 requests in total. The counters are in memory, so they count per API process. Over the limit the API
answers `429` with `Retry-After`.
Source: `src/CertVerify.Api/Setup/RateLimits.cs`.

## Logging and monitoring

The default .NET console logger is used. The audit log records staff actions and failed logins; the
verification log records public checks. `/health` answers with a database check, but it does not check the
signing key. A broken ledger writes a critical log and sends an email to the active Super Admins. No
correlation ID is written yet (NFR-12 in the [RTM](../05-rtm/README.md)).
Source: `src/CertVerify.Infrastructure/Auditing/AuditLogWriter.cs`, `src/CertVerify.Infrastructure/DependencyInjection.cs`,
`src/CertVerify.Api/Program.cs`.

## Configuration and secrets

Secrets come from user-secrets or environment variables; the API does not start without a JWT key,
or, outside development, without a signing key. Names are listed in
[§7](07-deployment-view.md#configuration).

## Dates and time

Times are stored in UTC. Issue dates and the yearly number use Bangladesh time (UTC+6). The audit log
filters days in Bangladesh time too.
Source: `src/CertVerify.Application/Common/BoardCalendar.cs`.

## Testing approach

Unit tests cover the Domain, Application and Verification projects. Database and API tests run against
a real SQL Server in Docker (Testcontainers). Browser tests (Playwright, in Chromium, Firefox and WebKit on GitHub) run the staff and
public pages with made-up API answers. CI fails when less than 80 % of the lines are tested. There are
no load tests yet.
Results on 22 December 2026, with US-25: 625 .NET tests passed (Domain 28, Verification 17, Application 103,
Infrastructure 86, Api 378, test data tool 13), 122 browser tests passed in each of Chromium, Firefox and WebKit,
and the Postman collection (100 requests sent, 165 assertions) had 0 failures. Before US-25, 92.3 % of the lines were tested.
Source: `tests/`, `web/tests/`, `.github/workflows/checks.yml`.

**Evidence:** `src/`, `tests/`, `web/tests/`, `docs/09_Security_Checklist.md`
