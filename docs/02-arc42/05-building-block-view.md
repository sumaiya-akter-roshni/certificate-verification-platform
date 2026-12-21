# 5. Building Block View

How the code is divided and what each part owns.

## Level 1: the whole system

Two sites call one API, and the API also sends the files of the public one. The API and the Worker share the same inner layers and the same
database. Diagram: [C4 Level 2](../03-c4-model/02-container.md).

| Building block | Responsibility | Source path |
|----------------|----------------|-------------|
| Web API | HTTP endpoints, roles, rate limits, error answers | `src/CertVerify.Api/` |
| Admin Portal | Staff screens and session | `src/CertVerify.AdminPortal/` |
| Public Site | Verification pages, Next.js static files | `web/`, sent by `src/CertVerify.Api/Site/StaticSite.cs` |
| Worker | Nightly ledger check | `src/CertVerify.Worker/` |
| Application layer | One handler per use case, validators, interfaces | `src/CertVerify.Application/` |
| Domain layer | Entities, status values, hash-chain rules | `src/CertVerify.Domain/` |
| Infrastructure layer | EF Core, Identity, signing, PDF, QR, email | `src/CertVerify.Infrastructure/` |
| Verification Library | Canonical JSON, JWS and private digest | `src/CertVerify.Verification/` |
| Web defaults | Security headers, proxy trust, visitor IP forwarding | `src/CertVerify.WebDefaults/` |

The old Blazor `src/CertVerify.PublicPortal/` is still in the solution, but nothing uses it.

Dependencies point inwards: Api and Worker → Infrastructure → Application → Domain and
Verification.

## Level 2: inside the Web API

Diagram and component table: [C4 Level 3, Web API](../03-c4-model/03-component.md#web-api).

| Building block | Responsibility | Source path |
|----------------|----------------|-------------|
| Certificate use cases | Create, edit, delete, submit, approve, reject, documents | `src/CertVerify.Application/Certificates/` |
| Verify use case | Decides the one result and logs the attempt | `src/CertVerify.Application/PublicVerify/` |
| Ledger | Append with an advisory lock; check in one snapshot | `src/CertVerify.Infrastructure/Ledger/` |
| Identity | Login, 2FA, token rotation | `src/CertVerify.Infrastructure/Identity/` |
| Signing | Process-held private key and its registration | `src/CertVerify.Infrastructure/Signing/` |
| Persistence | Mappings, migrations, triggers, seed data | `src/CertVerify.Infrastructure/Persistence/` |

## Level 2: inside the Admin Portal

Diagram: [C4 Level 3, Admin Portal](../03-c4-model/03-component.md#admin-portal).

| Building block | Responsibility | Source path |
|----------------|----------------|-------------|
| Pages | Login, list, new draft, approvals, detail | `src/CertVerify.AdminPortal/Components/` |
| Session and refresh | Encrypted cookie, one refresh per token | `src/CertVerify.AdminPortal/Auth/` |
| API client | Bearer token and typed calls | `src/CertVerify.AdminPortal/Api/` |

## Important interfaces

| Interface | Between | Contract |
|-----------|---------|----------|
| REST API `/api/v1` | Web apps and Web API | `docs/05_API_Design.md` |
| `ISigningService` | Application and signing | Signs a digest; the key holder can be replaced |
| Certificate payload v1 | API, QR code and any offline verifier | `docs/05_API_Design.md` section 4 |

**Evidence:** `CertVerify.sln`, `tests/CertVerify.Infrastructure.Tests/LayerDependencyTests.cs`
