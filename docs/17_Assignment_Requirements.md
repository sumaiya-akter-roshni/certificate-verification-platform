# Assignment Requirements

**Project:** Secure Digital Certificate Verification Platform
**Document:** 17 — What the teacher asks for, and where to find it
**Checked on:** 22 December 2026, with the code of pull request #82

---

## 1. Summary

| # | The assignment says | State | Proof |
|---|---|---|---|
| A1 | Should be a Web API application | **Met** | 56 endpoints in `src/CertVerify.Api` (section 2) |
| A2 | Should have authentication and authorization | **Met** | Password, 2FA, JWT and four roles (section 3) |
| A3 | Should have proper DTO and mapper | **Met** | Request and response DTOs, 4 AutoMapper profiles (section 4) |
| A4 | 3-tier architecture is a must | **Met** | Tiers in separate projects, checked by tests (section 5) |
| R1 | Each user must have at least 2 models | **Partly** | 17 models exist. Two of three people built theirs from their own accounts. The third person's two models are built and used, but not from their account; section 6.1 lists work they can still do |
| R2 | A complete Postman collection | **Met** | 88 requests for all 56 endpoints. Run on 22 December 2026: 165 checks, 0 failed (section 7) |
| R3 | API documentation in Notion (optional) | **Ready to import** | 11 pages in [`docs/notion/`](notion/README.md), made from the Postman collection and document 05. Importing them into Notion is a step for a person (section 8) |
| R4 | A frontend with any framework that uses the API (optional) | **Met** | Public and staff pages in Next.js, `web/`, online on Vercel (section 8) |

All 654 .NET tests passed on 23 December 2026 (`dotnet test CertVerify.sln`, Docker must run), and the 169 browser tests of the pages on 24 December 2026, each in Chromium, Firefox and WebKit (one offline test runs only in Chromium). GitHub runs all of them on every pull request. What is left, and who does it, is in [plan.md](../plan.md).

---

## 2. Web API

`src/CertVerify.Api` is an ASP.NET Core 10 Web API. It answers with JSON. The pages are only clients: they call the API like Postman does.

| Group | Endpoints | What it does |
|---|---|---|
| `/api/v1/auth` and `/api/v1/me` | 8 | Login, 2FA, invitation, refresh, logout, who am I |
| `/api/v1/users` | 4 | Staff accounts: list, invite, change, invite again |
| `/api/v1/certificates` | 12 | Create, search, read, edit, delete, submit, approve, reject, revoke, history, QR, PDF |
| `/api/v1/exams`, `/api/v1/institutions` | 5 | Lists for the forms; add an exam year or an institute, close an institute |
| `/api/v1/dashboard` | 1 | Counts and the newest certificates and checks |
| `/api/v1/public`, `/.well-known` | 8 | Verify without login, the end of the ledger, the daily ledger roots, the public keys |
| `/api/v1/ledger` | 2 | Check that no record was changed |
| `/api/v1/audit-logs`, `/api/v1/audit-logs.csv` | 2 | Read and export who did what |
| `/api/v1/bulk-uploads` | 12 | The template; upload a file and check every row; list the uploads, one upload, its mistakes and its valid rows; import the rows as drafts, download the reasons, send the drafts for approval; list the files waiting for approval, approve a whole file and follow its approval |
| `/api/v1/signing-keys` | 2 | The signing keys and whether this server trusts each; rotate to the key this server holds |

Swagger explains all of them at `/swagger`: who may call it, every field, a working example, and every error. The same is in the file [openapi.json](openapi.json), which the [Swagger Editor](https://editor.swagger.io) opens (**File → Import File**). The rules behind the endpoints are in [document 05](05_API_Design.md).

---

## 3. Authentication and authorization

**Authentication: who are you?** Email and password, then a 6-digit code from an authenticator app. After that the API gives an access token (JWT, 15 minutes) and a refresh token (7 days, works once). Five wrong tries lock the account for 15 minutes. Reasons: [ADR-0013](adr/0013-jwt-refresh-tokens-and-2fa.md).

**Authorization: what may you do?** Every endpoint names the role it needs.

| Action | Issuer | Approver | Auditor | Super Admin | Public |
|---|---|---|---|---|---|
| Create a draft | Yes | No | No | Yes | No |
| Edit, delete or submit a draft | Own drafts | No | No | Own drafts | No |
| Approve or reject | No | Not their own drafts | No | Not their own drafts | No |
| Revoke | No | Yes | No | Yes | No |
| Read and export the audit log | No | No | Yes | Yes | No |
| Read certificates | Yes | Yes | Yes | Yes | No |
| Download QR and PDF | Yes | Yes | No | Yes | No |
| Manage staff accounts, exams and institutes | No | No | No | Yes | No |
| Read the last ledger check | No | No | Yes | Yes | No |
| Start a ledger check | No | No | No | Yes | No |
| Verify a certificate | Yes | Yes | Yes | Yes | Yes |

| What | Where |
|---|---|
| Role rules | `src/CertVerify.Api/Setup/ApiAuthentication.cs` |
| Login and tokens | `src/CertVerify.Infrastructure/Identity/AuthService.cs`, `src/CertVerify.Infrastructure/Identity/TokenService.cs` |
| Test: no endpoint is open by mistake | `tests/CertVerify.Api.IntegrationTests/Security/ApiSecurityTests.cs` |

---

## 4. DTO and mapper

A **model** is what we store. A **DTO** is what we send or receive. The API never sends a model, so private fields cannot leave by accident.

The mapper is **AutoMapper**. A profile says which model becomes which DTO:

| Profile | From | To |
|---|---|---|
| `src/CertVerify.Application/Mapping/CertificateProfile.cs` | `DraftFields` (request) | `Certificate` (model) |
| | `Certificate` | `CertificateDetails`, `CertificateSummary` |
| `src/CertVerify.Application/Mapping/MasterDataProfile.cs` | `Exam`, `Institution` | `ExamItem`, `InstitutionItem` |
| `src/CertVerify.Application/Mapping/AuditLogProfile.cs` | `AuditLog` | The rows of the audit log and of the history |
| `src/CertVerify.Api/Mapping/ApiProfile.cs` | `ExamItem`, `LedgerCheck`, login and verify results | `ExamResponse`, `LedgerHealthResponse`, `MeResponse`, `VerifyResponse` and others |

**Two exceptions, on purpose:** the signed data and the public certificate that is read back from it are written by hand. Every signed field must be chosen one by one.

Tests: `tests/CertVerify.Application.Tests/Mapping/MappingTests.cs`.

---

## 5. 3-tier architecture

```mermaid
flowchart TB
    client["<b>Client</b><br/>Next.js pages<br/>or Postman"]
    subgraph t1["Tier 1: Presentation"]
        api["<b>CertVerify.Api</b><br/>endpoints, login, roles, DTOs"]
    end
    subgraph t2["Tier 2: Business Logic"]
        app["<b>CertVerify.Application</b><br/>one handler for each use case,<br/>checks, DTOs, AutoMapper"]
        dom["<b>CertVerify.Domain, CertVerify.Verification</b><br/>models, rules, signature"]
    end
    subgraph t3["Tier 3: Data Access"]
        inf["<b>CertVerify.Infrastructure</b><br/>EF Core, repositories"]
    end
    db[("Database")]
    client -->|"HTTPS, JSON"| api
    api -->|"calls a handler"| app
    app -->|"uses"| dom
    app -->|"calls an interface"| inf
    inf -->|"SQL"| db
```

**Follow one request: an Issuer creates a draft.**

| Tier | File | What happens |
|---|---|---|
| 1 | `src/CertVerify.Api/Certificates/CertificateEndpoints.cs` | Receives the DTO `DraftFields`, checks the role |
| 2 | `src/CertVerify.Application/Certificates/CreateDraftHandler.cs` | Checks the fields and the roll number, maps the DTO to the model |
| 3 | `src/CertVerify.Infrastructure/Certificates/CertificateRepository.cs` | Saves the model with EF Core |

**If the teacher asks "why does Infrastructure reference Application?"** In a classic 3-tier project, Business Logic references Data Access. Here the calls go the same way, but Business Logic owns the interface and Data Access implements it. So the rules can be tested without a database, and the move from PostgreSQL to SQL Server stayed mostly in one project. More: [document 03, section 4.1](03_System_Architecture.md#41-the-same-code-as-a-3-tier-architecture).

Tests called `LayerDependencyTests` fail when a project references a tier it may not use. They cover Domain, Application, Infrastructure and Verification. `EndpointLayerTests` fails when an endpoint of the API uses Infrastructure.

---

## 6. Two models for each person

We read "each user" as **each member of the team**.

| Person (GitHub) | Models | What they build | State |
|---|---|---|---|
| `sumaiya-akter-roshni` | `Certificate`, `Exam`, `Institution`, `LedgerEntry`, `LedgerCheck` | Create, approve, sign, check the ledger | **Built** |
| `ALPHAMAN-0` | `Revocation`, `AuditLog` | Revoke a certificate; read and export the audit log | **Built**: 4 endpoints, staff pages, tests and Postman requests |
| `tithi584` | `BulkUpload`, `BulkUploadRowError` | Upload a file, preview, import | **Built, mostly not from their account.** Their template endpoint ([#59](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/59)) and test data generator ([#46](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/46)) are in the code, but their own pull requests were closed: pull request [#72](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/72) brought the code in, and its squash merge made it a commit of the `ALPHAMAN-0` account with `tithi584` as co-author. The upload and the preview ([#12](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/12)), the import ([#13](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/13)) and approving a whole batch ([#14](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/14)) use their two models and their test files, but were written from the `ALPHAMAN-0` account, also with `tithi584` as co-author. By the rule below that does not count as theirs ([plan, step 6](../plan.md#step-6-bulk-upload-11-12-13-14)). |

**This is the one required point that is not finished.** A model counts for a person when they built it: endpoint, handler, DTO, mapper, data access, tests and Postman requests, committed from their own account.

### 6.1 Work `tithi584` can still build on their two models

Every bulk upload story of the SRS is built, so both are **extras**. Each is one pull request from their own account, with the whole path: endpoint, handler, DTO, AutoMapper map, data access, tests, a Postman request and a line in [document 05](05_API_Design.md).

| Model | Feature | Endpoint | Done when |
|---|---|---|---|
| `BulkUploadRowError` | The mistakes of an upload counted by column, so the Issuer sees what to fix first (extends US-12) | `GET /api/v1/bulk-uploads/{id}/errors/summary`: `[{ "column": "Gpa", "rows": 12 }, …]`, the largest first | An integration test with an upload that has mistakes in two columns; the preview page shows the counts above the table |
| `BulkUpload` | Throw away an upload that was checked but not imported | `DELETE /api/v1/bulk-uploads/{id}`: only the uploader, only while `Previewed`; `409` after the import; written to the audit log | Tests for the uploader, another Issuer (`403`) and an imported upload (`409`); a button on the upload page |

If the teacher means each **login role** instead, every role already works with two or more models:

| Role | Models it works with |
|---|---|
| Super Admin | `ApplicationUser`, `Exam`, `Institution`, `LedgerCheck`. A Super Admin may also do what the other roles do |
| Issuer | `Certificate`, `Exam`, `Institution` |
| Approver | `Certificate`, `Revocation`, `LedgerEntry` |
| Auditor | `AuditLog`, `LedgerCheck`, `Certificate` |

<details>
<summary>All 17 models</summary>

`ApplicationUser`, `ApplicationRole`, `RefreshToken`, `Institution`, `Exam`, `Certificate`, `CertificateNumberCounter`, `SigningKey`, `Revocation`, `BulkUpload`, `BulkUploadRow`, `BulkUploadRowError`, `LedgerEntry`, `LedgerCheck`, `DailyMerkleRoot`, `AuditLog`, `VerificationLog`. Tables and relations: [document 02](02_Database_Design_ERD.md).

</details>

---

## 7. Postman collection

Files: `postman/CertVerify.postman_collection.json` and `postman/CertVerify.postman_environment.json`. How to import and run them: [document 13](13_Postman.md).

| Checked on 22 December 2026 | Result |
|---|---|
| Endpoints in the API / in the collection | 56 / 56 |
| Requests in the collection | 88, in 10 folders |
| Requests sent, with the automatic logins and the repeated looks at an import and a batch approval | 100 |
| Checks passed / failed | **165 / 0** |

The run used a new, empty database (SQL Server 2025), the API of pull request #82 and the command line runner `newman` 6.2.3. A test, `PostmanCollectionTests`, fails when an endpoint is missing in the collection. So every new feature must add its requests.

---

## 8. The optional points

**API documentation in Notion.** Ready to import, not in Notion yet. [`docs/notion/`](notion/README.md) has an overview (the general rules, status codes and error format of [document 05](05_API_Design.md), and a table of all 88 requests) and one page for each folder of the Postman collection: the request, its body, an example answer and what its test checks. `node postman/notion-pages.mjs` writes them again from the collection. Import them into Notion (steps in the README there) and share the page with the teacher. The pages hold only `{{…}}` variables: never paste a password, a token or a 2FA key.

**Frontend.** Done, in one Next.js project:

| Site | Framework | Folder | State |
|---|---|---|---|
| Public: home page, check a certificate, open a QR link, scan a QR (also offline), daily ledger roots | Next.js, TypeScript, Tailwind CSS | `web/` | Built. Calls `/api/v1/public` from the browser |
| Staff: login, drafts, approval, revoke, search, bulk upload and batch approval, audit log, accounts, exams and institutes, signing keys, ledger | Next.js, TypeScript, Tailwind CSS | `web/` | Built |

The assignment allows any frontend framework, so TypeScript is fine. The older rule in [document 01](01_SRS_and_User_Stories.md), section 2.4, ".NET 10 and C#", still holds for the API.

---

## 9. Show it to the teacher

About ten minutes, in this order:

1. **Start:** open Swagger on the live API, https://deb-certverify-api.onrender.com/swagger, a few minutes before: the free server sleeps, and its first answer can take half a minute. "This is a Web API with 56 endpoints." Open **Public verify**, `POST /api/v1/public/verify/search`: it works without a login. Press **Try it out**, then **Execute**: the answer is `Authentic`. Swagger on your own computer shows the same; add the demo certificates the day before ([README](../README.md#run-locally-for-development)), or the answer is `Invalid`.
2. **Login:** send the wrong password (`401`), then the right one and the code. "Two steps, then a token."
3. **Roles:** send a request with the wrong role (`403`).
4. **Create a draft** as Issuer, and open the three files of section 5. "One request, three tiers."
5. **DTO:** show the model `Certificate` and the public answer. The date of birth is missing in the answer.
6. **Approve** as another person. Then try to approve twice (`409`).
7. **Verify** without login, on the Next.js page: scan the QR code, Authentic. Then a number that does not exist: Invalid.
8. **Own models:** each person shows theirs, from the endpoint to the table.
9. **Run the whole collection:** all green.
