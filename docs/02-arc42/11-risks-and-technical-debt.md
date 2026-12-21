# 11. Risks and Technical Debt

Known weak points, highest priority first. All were found by reading the code; none was attacked in a
running system, except R-01 and R-19, which were tried on a copy. The step numbers refer to [plan.md](../../plan.md).

| ID | Risk or debt | Evidence | Impact | Suggested mitigation |
|----|--------------|----------|--------|----------------------|
| R-01 | Trusted public keys are read only from the database, and the application role may insert into `SigningKeys` | **Closed.** Only the keys named in `Signing:TrustedFingerprints`, outside the database, are trusted (`src/CertVerify.Infrastructure/Signing/TrustedKeys.cs`) | – | Done |
| R-02 | The ledger hash covers only the payload hash and the previous hash, not the event type, certificate or time | **Closed.** The hash covers every column (`src/CertVerify.Domain/Ledger/LedgerChain.cs`) | – | Done |
| R-03 | The audit log can be updated and deleted by the application role; it has no trigger | **Closed.** `AuditLogs` is an append-only ledger table | – | Done |
| R-04 | No CI workflow, although the workflow document requires green checks | **Closed.** `.github/workflows/checks.yml` runs on every pull request | – | Done |
| R-05 | The platform runs in Docker and has tested backup scripts, but there is no server, no scheduled backup, no copy on another machine and no real HTTPS certificate | `docs/12_Deployment.md` section 5, `deploy/docker-compose.yml` | Nobody can use it yet; on a real server, data would be lost with the disk | Host the demo, export the database every week (step 8) |
| R-06 | The private signing key is held in the API process; no Key Vault signer exists | `src/CertVerify.Infrastructure/Signing/LocalSigningKey.cs` | An API break-in can leak the Board's key | Sign-only key service behind `ISigningService` (step 12) |
| R-07 | A key marked Compromised makes all its certificates Tampered, and keys have no validity period | `src/CertVerify.Infrastructure/Signing/PublicKeys.cs` | One leaked key invalidates every certificate it signed | Decide the rule before key rotation is built (step 12) |
| R-08 | A deactivated user or removed role keeps API access until the token ends | `src/CertVerify.Infrastructure/Identity/AccessTokenValidation.cs` | Up to about 15 minutes of access after removal | Check active state and security stamp per request (step 7) |
| R-09 | Certificate numbers are sequential, and a lookup by number returns name, institute and GPA | `src/CertVerify.Application/PublicVerify/VerifyCertificateHandler.cs` | Student data can be collected number by number | Ask for a second detail on number lookups; Board decision (step 7) |
| R-10 | An authenticator code is not marked as used | `src/CertVerify.Infrastructure/Identity/AuthService.cs` | A seen code works again during its short window | Store the last used time step (step 7) |
| R-11 | Certificate edits write old and new private values to the audit log | **Closed.** For private fields the log keeps only that they changed (`src/CertVerify.Application/Certificates/UpdateDraftHandler.cs`) | – | Done |
| R-12 | The institution name on the result page is not signed, only its code is | `src/CertVerify.Application/PublicVerify/VerifyCertificateHandler.cs` | A changed name still shows as Authentic | Sign the name in payload version 2, or accept and document it (step 3) |
| R-13 | Exams and institutions can only be added with SQL. (Demo accounts: closed, setup makes them only when asked) | `src/CertVerify.Infrastructure/Persistence/SeedData.cs`, `src/CertVerify.Api/Setup/StaffSeeder.cs`, `deploy/setup.sh` | A new exam year needs a developer; forgotten demo accounts could issue real certificates | Demo accounts only on request (step 2); pages for exams and institutions (step 11) |
| R-14 | OpenAPI describes the success answers, but not the error answers or stable operation names, and no file of it is kept in the repository | `src/CertVerify.Api/Certificates/CertificateEndpoints.cs`, `src/CertVerify.Api/Setup/ApiDocumentation.cs` | A generated client would not know the errors, and a changed API is not noticed | Describe the errors before the pages use the API (step 9) |
| R-15 | The menu links to four pages that do not exist | **Closed.** The Next.js menu shows only pages that exist | – | Done |
| R-16 | **Closed** in pull request #56. The old public website ignored the signed part of the QR link (after `#`) | `web/lib/api.ts`, `web/tests/public-site.spec.ts` | A QR with changed data but a valid link showed Authentic | Done: the page sends the whole link, and a changed QR shows Tampered |
| R-17 | The public check does not compare a certificate with its ledger entry; only the nightly check does | **Closed.** Every public check compares the certificate with the ledger | – | Done |
| R-18 | `/health` says Healthy without asking the database | `src/CertVerify.Api/Program.cs` | A dead system looks alive | Check the database (step 7) |
| R-19 | The PDF font has no Bangla letters (tried on a copy, see `docs/15_Three_Tier_Architecture_Plan.md` section 12) | **Closed.** Noto Sans Bengali is part of the program | – | Done |
| R-20 | On MonsterASP.NET the staff endpoints can be reached from the internet; today Nginx hides them. Until 2FA is set up, a password alone opens an account | `deploy/nginx/default.conf.template`, `docs/12_Deployment.md` section 3 | Login, roles and request limits must hold alone | Finish step 7 before step 8, and log in to every account once |

**Evidence:** `src/CertVerify.Infrastructure/`, `src/CertVerify.Application/`, `docs/09_Security_Checklist.md`
