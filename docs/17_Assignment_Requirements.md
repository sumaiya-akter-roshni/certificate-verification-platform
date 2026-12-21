# Assignment Requirements

**Project:** Secure Digital Certificate Verification Platform
**Document:** 17 — What the teacher asks for, and where to find it
**Checked on:** 22 December 2026, code at commit `1daa6b2`

---

## 1. Summary

| # | The assignment says | State | Proof |
|---|---|---|---|
| A1 | Should be a Web API application | **Met** | 25 endpoints in `src/CertVerify.Api` (section 2) |
| A2 | Should have authentication and authorization | **Met** | Password, 2FA, JWT and four roles (section 3) |
| A3 | Should have proper DTO and mapper | **Met** | Request and response DTOs, 3 AutoMapper profiles (section 4) |
| A4 | 3-tier architecture is a must | **Met** | Tiers in separate projects, checked by tests (section 5) |
| R1 | Each user must have at least 2 models | **Partly** | 16 models exist. Two of three people still have to build the features of theirs (section 6) |
| R2 | A complete Postman collection | **Met** | 36 requests for all 25 endpoints. Run on 22 December 2026: 64 checks, 0 failed (section 7) |
| R3 | API documentation in Notion (optional) | **Not started** | The text is ready in [document 05](05_API_Design.md) (section 8) |
| R4 | A frontend with any framework that uses the API (optional) | **Met** | Public pages in Next.js (`web/`), staff pages in Blazor (section 8) |

All 296 .NET tests passed on the same commit (`dotnet test CertVerify.sln`, Docker must run), and all 11 browser tests of the public pages, in Chromium. What is left, and who does it, is in [plan.md](../plan.md).

---

## 2. Web API

`src/CertVerify.Api` is an ASP.NET Core 10 Web API. It answers with JSON. It also sends the files of the public website, which then calls the API like any other client.

| Group | Endpoints | What it does |
|---|---|---|
| `/api/v1/auth` and `/api/v1/me` | 7 | Login, 2FA, refresh, logout, who am I |
| `/api/v1/certificates` | 10 | Create, read, edit, delete, submit, approve, reject, QR, PDF |
| `/api/v1/exams`, `/api/v1/institutions` | 2 | Lists for the forms |
| `/api/v1/public` | 4 | Verify without login |
| `/api/v1/ledger` | 2 | Check that no record was changed |

In development, Swagger shows all of them at `/swagger`. Every endpoint is explained in [document 05](05_API_Design.md).

---

## 3. Authentication and authorization

**Authentication: who are you?** Email and password, then a 6-digit code from an authenticator app. After that the API gives an access token (JWT, 15 minutes) and a refresh token (7 days, works once). Five wrong tries lock the account for 15 minutes. Reasons: [ADR-0013](adr/0013-jwt-refresh-tokens-and-2fa.md).

**Authorization: what may you do?** Every endpoint names the role it needs.

| Action | Issuer | Approver | Auditor | Super Admin | Public |
|---|---|---|---|---|---|
| Create a draft | Yes | No | No | Yes | No |
| Edit, delete or submit a draft | Own drafts | No | No | Own drafts | No |
| Approve or reject | No | Not their own drafts | No | Not their own drafts | No |
| Read certificates | Yes | Yes | Yes | Yes | No |
| Download QR and PDF | Yes | Yes | No | Yes | No |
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
| `src/CertVerify.Api/Mapping/ApiProfile.cs` | `ExamItem`, `LedgerCheck`, login and verify results | `ExamResponse`, `LedgerHealthResponse`, `MeResponse`, `VerifyResponse` and others |

**Two exceptions, on purpose:** the signed data and the public certificate that is read back from it are written by hand. Every signed field must be chosen one by one.

Tests: `tests/CertVerify.Application.Tests/Mapping/MappingTests.cs`.

---

## 5. 3-tier architecture

```mermaid
flowchart TB
    client["<b>Client</b><br/>Next.js pages, staff site<br/>or Postman"]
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

**If the teacher asks "why does Infrastructure reference Application?"** In a classic 3-tier project, Business Logic references Data Access. Here the calls go the same way, but Business Logic owns the interface and Data Access implements it. So the rules can be tested without a database, and the move from PostgreSQL to SQL Server stays mostly in one project. More: [document 03, section 4.1](03_System_Architecture.md#41-the-same-code-as-a-3-tier-architecture).

Tests called `LayerDependencyTests` fail when a project references a tier it may not use. They cover Domain, Application, Infrastructure, Verification and the websites. For the API, no endpoint uses Infrastructure today; step 1 of the [plan](../plan.md) adds a test for that.

---

## 6. Two models for each person

We read "each user" as **each member of the team**.

| Person (GitHub) | Models | What they build | State |
|---|---|---|---|
| `sumaiya-akter-roshni` | `Certificate`, `Exam`, `Institution`, `LedgerEntry`, `LedgerCheck` | Create, approve, sign, check the ledger | **Built** |
| `ALPHAMAN-0` | `Revocation`, `AuditLog` | Revoke a certificate; read and export the audit log | **Open.** The tables exist and the audit log is written. No endpoint yet: [plan, steps 4 and 5](../plan.md#step-4-revoke-a-certificate-22-18) |
| `tithi584` | `BulkUpload`, `BulkUploadRowError` | Upload a file, preview, import | **Open.** The tables exist. No endpoint yet: [plan, step 6](../plan.md#step-6-bulk-upload-11-12-13-14) |

**This is the one required point that is not finished.** All program code merged until 22 December 2026 comes from one account. A model counts for a person when they built it: endpoint, handler, DTO, mapper, data access, tests and Postman requests, committed from their own account.

If the teacher means each **login role** instead, three of the four roles already work with two or more models. The Super Admin gets the second one, the staff accounts, in step 11 of the plan:

| Role | Models it works with |
|---|---|
| Super Admin | `LedgerCheck`; `ApplicationUser` planned. A Super Admin may also do what the other roles do |
| Issuer | `Certificate`, `Exam`, `Institution` |
| Approver | `Certificate`, `LedgerEntry` |
| Auditor | `LedgerCheck`, `Certificate` |

<details>
<summary>All 16 models</summary>

`ApplicationUser`, `ApplicationRole`, `RefreshToken`, `Institution`, `Exam`, `Certificate`, `CertificateNumberCounter`, `SigningKey`, `Revocation`, `BulkUpload`, `BulkUploadRowError`, `LedgerEntry`, `LedgerCheck`, `DailyMerkleRoot`, `AuditLog`, `VerificationLog`. Tables and relations: [document 02](02_Database_Design_ERD.md).

</details>

---

## 7. Postman collection

Files: `postman/CertVerify.postman_collection.json` and `postman/CertVerify.postman_environment.json`. How to import and run them: [document 13](13_Postman.md).

| Checked on 22 December 2026 | Result |
|---|---|
| Endpoints in the API / in the collection | 25 / 25 |
| Requests in the collection | 36, in 7 folders |
| Requests sent, with the automatic logins | 48 |
| Checks passed / failed | **64 / 0** |

The run used a new, empty database and the command line runner `newman`. A test, `PostmanCollectionTests`, fails when an endpoint is missing in the collection. So every new feature must add its requests.

---

## 8. The optional points

**API documentation in Notion.** Not started. Make one page for each group of section 2. Copy the tables from [document 05](05_API_Design.md), add one example request and answer from Postman, and share the page with the teacher. Never copy a password, a token or a 2FA key.

**Frontend.** Done, in two parts:

| Site | Framework | Folder | State |
|---|---|---|---|
| Public: check a certificate, open a QR link | Next.js, TypeScript, Tailwind CSS | `web/` | Built. Calls `/api/v1/public` from the browser |
| Staff: login, drafts, approval, ledger | Blazor | `src/CertVerify.AdminPortal` | Built. Moves to Next.js in [step 10](../plan.md#step-10-nextjs-staff-pages) |

The assignment allows any frontend framework, so TypeScript is fine. The older rule in [document 01](01_SRS_and_User_Stories.md), section 2.4, ".NET 10 and C#", still holds for the API.

---

## 9. Show it to the teacher

About ten minutes, in this order:

1. **Start:** open Postman, or Swagger on your own computer (it is off on the public host). "This is a Web API with 25 endpoints."
2. **Login:** send the wrong password (`401`), then the right one and the code. "Two steps, then a token."
3. **Roles:** send a request with the wrong role (`403`).
4. **Create a draft** as Issuer, and open the three files of section 5. "One request, three tiers."
5. **DTO:** show the model `Certificate` and the public answer. The date of birth is missing in the answer.
6. **Approve** as another person. Then try to approve twice (`409`).
7. **Verify** without login, on the Next.js page: scan the QR code, Authentic. Then a number that does not exist: Invalid.
8. **Own models:** each person shows theirs, from the endpoint to the table.
9. **Run the whole collection:** all green.
