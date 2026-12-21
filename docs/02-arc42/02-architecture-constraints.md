# 2. Architecture Constraints

What limits the design choices.

## Technical

| Constraint | Background / evidence |
|------------|-----------------------|
| .NET SDK 10.0.100 or a later feature band | `global.json` |
| All projects target `net10.0`; warnings are errors; nullable is on | `Directory.Build.props`, `src/CertVerify.Api/CertVerify.Api.csproj` |
| PostgreSQL 16; raw SQL uses PostgreSQL features (triggers, `xmin`, advisory locks) | `README.md`, `src/CertVerify.Infrastructure/Persistence/DatabaseScripts.cs` |
| Signatures are ECDSA P-256 (ES256) only | `src/CertVerify.Verification/CertificateJws.cs` |
| Docker must run for the database and API tests | `tests/CertVerify.Infrastructure.Tests/Support/PostgresFixture.cs` |
| The QR text must stay near 470 characters, or the code is hard to scan | `tests/CertVerify.Verification.Tests/CertificateJwsTests.cs` |
| QuestPDF is used under its Community licence | `src/CertVerify.Infrastructure/Documents/CertificatePdf.cs` |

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
| Pages have no inline scripts, styles or event handlers | `tests/CertVerify.Portals.Tests/PageSourceTests.cs` |
| Test names are sentences that state the behaviour | `tests/` |

**Evidence:** `global.json`, `Directory.Build.props`, `docs/06_Development_Workflow.md`
