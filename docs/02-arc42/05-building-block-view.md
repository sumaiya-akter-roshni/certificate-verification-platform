# 5. Building Block View

How the code is divided and what each part owns.

## Level 1: the whole system

The API is the only server part. It holds all rules, sends the staff and public pages, and runs the
nightly ledger check in a background service. The pages are Next.js static files in `web/`. Diagram:
[C4 Level 2](../03-c4-model/02-container.md).

| Building block | Responsibility | Source path |
|----------------|----------------|-------------|
| Web API | HTTP endpoints, roles, rate limits, error answers, nightly ledger check | `src/CertVerify.Api/` |
| Staff and public pages | Staff screens and the verification pages, Next.js static files | `web/`, sent by `src/CertVerify.Api/Site/StaticSite.cs` |
| Application layer | One handler per use case, validators, interfaces | `src/CertVerify.Application/` |
| Domain layer | Entities, status values, hash-chain rules | `src/CertVerify.Domain/` |
| Infrastructure layer | EF Core, Identity, signing, PDF, QR, email | `src/CertVerify.Infrastructure/` |
| Verification Library | Canonical JSON, JWS and private digest | `src/CertVerify.Verification/` |
| Web defaults | Security headers, proxy trust, visitor IP forwarding | `src/CertVerify.WebDefaults/` |

Dependencies point inwards: Api → Infrastructure → Application → Domain and
Verification. Api also uses Verification and WebDefaults directly.

## Level 2: inside the Web API

Diagram and component table: [C4 Level 3, Web API](../03-c4-model/03-component.md#web-api).

| Building block | Responsibility | Source path |
|----------------|----------------|-------------|
| Endpoints | Routes for each area, with the role each one needs | `src/CertVerify.Api/` (one folder for each area) |
| API description | The Swagger page: introduction, examples, roles, limits and errors of each endpoint | `src/CertVerify.Api/Documentation/` |
| Certificate use cases | Create, edit, delete, submit, approve, reject, revoke, documents | `src/CertVerify.Application/Certificates/` |
| Verify use case | Decides the one result and logs the attempt | `src/CertVerify.Application/PublicVerify/` |
| Staff accounts | Invitation, roles, switching accounts on and off | `src/CertVerify.Application/Users/`, `src/CertVerify.Infrastructure/Identity/StaffAccounts.cs` |
| Exams and institutes | Lists for the forms, Super Admin changes | `src/CertVerify.Application/MasterData/`, `src/CertVerify.Infrastructure/MasterData/` |
| Audit log and dashboard | Who did what, CSV, dashboard counts | `src/CertVerify.Application/Auditing/`, `src/CertVerify.Application/Dashboard/` |
| Ledger | Append with an application lock; check in one snapshot; the nightly check | `src/CertVerify.Infrastructure/Ledger/`, `src/CertVerify.Api/Ledger/DailyLedgerCheck.cs` |
| Identity | Login, 2FA, token rotation | `src/CertVerify.Infrastructure/Identity/` |
| Signing | Process-held private key and its registration | `src/CertVerify.Infrastructure/Signing/` |
| Persistence | Mappings, migrations, triggers, append-only tables, seed data | `src/CertVerify.Infrastructure/Persistence/` |

## Level 2: inside the staff and public pages

Diagram: [C4 Level 3, Staff and public site](../03-c4-model/03-component.md#staff-and-public-site).

| Building block | Responsibility | Source path |
|----------------|----------------|-------------|
| Staff pages | Login, dashboard, certificates, new draft, approvals, revoke, audit log, accounts, exams and institutes, invitation | `web/app/staff/`, `web/components/staff/` |
| Staff session | Access token in memory, one renewal at a time | `web/lib/session.ts` |
| API clients | One function per endpoint | `web/lib/staff-api.ts`, `web/lib/api.ts` |
| Public pages | Home page with the search forms, the QR link page | `web/app/(public)/`, `web/components/verify-forms.tsx` |

## Important interfaces

| Interface | Between | Contract |
|-----------|---------|----------|
| REST API `/api/v1` | Pages and Web API | `docs/openapi.json`, which is also the Swagger page. The rules behind it are in `docs/05_API_Design.md`. Tests check both this file and the Postman collection in `postman/` |
| `/.well-known/certificate-keys` | Anyone and Web API | A JWK Set with the trusted public keys |
| `ISigningService` | Application and signing | Signs a digest; the key holder can be replaced |
| Certificate payload v1 | API, QR code and any offline verifier | `docs/05_API_Design.md` section 4 |

**Evidence:** `CertVerify.sln`, `tests/CertVerify.Infrastructure.Tests/LayerDependencyTests.cs`, `src/CertVerify.Api/Program.cs`
