# 2. Architecture Constraints

What limits the design choices.

## Technical

| Constraint | Background / evidence |
|------------|-----------------------|
| .NET SDK 10.0.100 or a later feature band | `global.json` |
| All projects target `net10.0`; warnings are errors; nullable is on | `Directory.Build.props`, `src/CertVerify.Api/CertVerify.Api.csproj` |
| SQL Server 2025 through EF Core 10; raw SQL uses SQL Server features (append-only ledger tables, triggers, application locks, snapshot isolation) | `README.md`, `src/CertVerify.Infrastructure/Persistence/DatabaseScripts.cs` |
| Signatures are ECDSA P-256 (ES256) only | `src/CertVerify.Verification/CertificateJws.cs` |
| Docker must run for the database tests (they start SQL Server with Testcontainers) | `tests/Shared/TestSqlServer.cs` |
| The QR text must stay near 470 characters, or the code is hard to scan | `tests/CertVerify.Verification.Tests/CertificateJwsTests.cs` |
| QuestPDF is used under its Community licence | `src/CertVerify.Infrastructure/Documents/CertificatePdf.cs` |
| The web pages are Next.js static files, built with Node.js 24 and sent by the API | `web/next.config.ts`, `src/CertVerify.Api/Site/StaticSite.cs`, `deploy/Dockerfile` |

## Organisational

| Constraint | Background / evidence |
|------------|-----------------------|
| Advanced .NET course project | `README.md` |
| The assignment asks for a Web API with login, DTOs and a mapper, three tiers, two models for each person and a Postman collection | `docs/17_Assignment_Requirements.md` |
| No blockchain, by instruction of the course supervisor | `docs/01_SRS_and_User_Stories.md` section 2.4 |
| The client proposal v1.0 asked for Fabric, NestJS and Next.js; differences are recorded | `docs/00_Changes_From_Proposal.md` |
| No direct push to `main`; squash merge only | `docs/06_Development_Workflow.md` |

## Conventions

| Constraint | Background / evidence |
|------------|-----------------------|
| Conventional Commits; one branch per issue | `docs/06_Development_Workflow.md` |
| Layers may only reference allowed layers, checked by tests | `tests/CertVerify.Domain.Tests/LayerDependencyTests.cs` |
| The pages allow only their own inline scripts, by hash | `tests/CertVerify.Api.IntegrationTests/Site/StaticSiteTests.cs` |
| Test names are sentences that state the behaviour | `tests/` |

**Evidence:** `global.json`, `Directory.Build.props`, `docs/06_Development_Workflow.md`
