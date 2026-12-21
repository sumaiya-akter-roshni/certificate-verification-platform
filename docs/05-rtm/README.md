# Requirements Traceability Matrix

The requirements come from `docs/01_SRS_and_User_Stories.md` (the SRS), checked against the client's
project proposal v1.0 (2 June 2026), which is kept outside this repository. They were traced against
commit `e35dbdd` on 2026-12-21. **FR-01 to FR-27 have the same number as the user story and GitHub
issue** (FR-06 = US-06 = issue #6). FR-28 and later have no user story. The SRS IDs are in the Source
column. A test path means that the
test exists and covers the row. All 283 tests passed on a clean clone of that commit on 2026-12-21.

**Status legend:** `Implemented` (code exists and does what the requirement says) ·
`Partial` (some of it exists) · `Not implemented` (stated but missing in code) ·
`Unverified` (code exists, but reading it cannot tell whether it works) · `Removed`
(dropped, kept for history).

## Functional requirements

| ID | Requirement | Source | Design | Implementation | Verification | Status |
|----|-------------|--------|--------|----------------|--------------|--------|
| FR-01 | A Super Admin can create, deactivate and change the role of staff accounts | SRS US-01, FR-AUTH-06 | [§8 Auth](../02-arc42/08-crosscutting-concepts.md#authentication-and-authorisation) | `src/CertVerify.Infrastructure/Identity/ApplicationUser.cs` (data model only) | None (no automated test) | Not implemented |
| FR-02 | Staff log in with password and authenticator code; five failures lock the account for 15 minutes | SRS US-02, FR-AUTH-01 to 05 | [§6 Login](../02-arc42/06-runtime-view.md#staff-login-and-silent-refresh), [ADR-0005](../04-adr/0005-use-jwt-access-tokens-with-rotating-refresh-tokens-and-mandatory-2fa.md) | `src/CertVerify.Infrastructure/Identity/AuthService.cs`, `src/CertVerify.Api/Auth/AuthEndpoints.cs`, `src/CertVerify.AdminPortal/Auth/` | `tests/CertVerify.Api.IntegrationTests/Auth/LoginTests.cs`, `tests/CertVerify.Api.IntegrationTests/Auth/SessionTests.cs`, `tests/CertVerify.Api.IntegrationTests/Auth/TwoFactorSetupTests.cs` | Implemented |
| FR-03 | An Issuer can create a draft; wrong fields and duplicate rolls are refused with a message | SRS US-03, FR-CERT-01 to 03 | [§8 Validation](../02-arc42/08-crosscutting-concepts.md#input-validation) | `src/CertVerify.Application/Certificates/CreateDraftHandler.cs`, `src/CertVerify.AdminPortal/Components/Pages/Certificates/NewDraft.razor` | `tests/CertVerify.Api.IntegrationTests/Certificates/CreateDraftTests.cs`, `tests/CertVerify.Application.Tests/Certificates/DraftFieldsValidatorTests.cs` | Implemented |
| FR-04 | The creator can edit or delete a draft; every edit is audited | SRS US-04, FR-CERT-04 | [§8 Persistence](../02-arc42/08-crosscutting-concepts.md#persistence-and-transactions) | `src/CertVerify.Application/Certificates/UpdateDraftHandler.cs`, `src/CertVerify.Application/Certificates/DeleteDraftHandler.cs` | `tests/CertVerify.Api.IntegrationTests/Certificates/DraftLifecycleTests.cs` | Implemented |
| FR-05 | The creator can submit a draft; it is then locked and in the approval queue | SRS US-05, FR-CERT-05 | [C4 Level 4](../03-c4-model/04-code.md) | `src/CertVerify.Application/Certificates/SubmitDraftHandler.cs`, `src/CertVerify.AdminPortal/Components/Pages/Certificates/ApprovalQueue.razor` | `tests/CertVerify.Api.IntegrationTests/Certificates/DraftLifecycleTests.cs` | Implemented |
| FR-06 | An Approver who is not the creator can approve; number, signature, token and ledger entry are saved together | SRS US-06, FR-CERT-06 to 07, FR-SIGN-01 to 05 | [§6 Approve](../02-arc42/06-runtime-view.md#approve-and-sign-a-certificate), [ADR-0002](../04-adr/0002-use-digital-signatures-and-a-hash-chained-ledger-instead-of-blockchain.md) | `src/CertVerify.Application/Certificates/ApproveCertificateHandler.cs` | `tests/CertVerify.Api.IntegrationTests/Certificates/ApproveTests.cs` | Implemented |
| FR-07 | An Approver can reject with a reason that the Issuer sees | SRS US-07, FR-CERT-06 | [C4 Level 4](../03-c4-model/04-code.md) | `src/CertVerify.Application/Certificates/RejectCertificateHandler.cs`, `src/CertVerify.AdminPortal/Components/Pages/Certificates/CertificateDetail.razor` | `tests/CertVerify.Api.IntegrationTests/Certificates/RejectTests.cs` | Implemented |
| FR-08 | Staff can search by number, name, roll or registration and filter by status, exam, year and institute | SRS US-08, FR-CERT-08 | [§5](../02-arc42/05-building-block-view.md) | `src/CertVerify.Infrastructure/Certificates/CertificateReader.cs` (status filter and paging only) | `tests/CertVerify.Api.IntegrationTests/Certificates/DraftLifecycleTests.cs` | Partial |
| FR-09 | Staff can open a certificate and see its data, QR, key ID and history | SRS US-09, FR-CERT-09 | [§5](../02-arc42/05-building-block-view.md) | `src/CertVerify.AdminPortal/Components/Pages/Certificates/CertificateDetail.razor` (no history) | `tests/CertVerify.Api.IntegrationTests/Certificates/DraftLifecycleTests.cs` | Partial |
| FR-10 | Staff can download the QR as PNG and the certificate as PDF once it is issued | SRS US-10, FR-SIGN-06 | [C4 Level 3](../03-c4-model/03-component.md#web-api) | `src/CertVerify.Application/Certificates/Documents/GetCertificateDocumentHandler.cs`, `src/CertVerify.Infrastructure/Documents/` | `tests/CertVerify.Api.IntegrationTests/Certificates/DownloadTests.cs` | Implemented |
| FR-11 | An Issuer can download an upload template | SRS US-11, FR-BULK-01 | [§11](../02-arc42/11-risks-and-technical-debt.md) | None | None (no automated test) | Not implemented |
| FR-12 | An Issuer can upload a CSV or Excel file and see valid and invalid rows before importing | SRS US-12, FR-BULK-02 to 04 | [C4 Level 4](../03-c4-model/04-code.md) | `src/CertVerify.Domain/BulkUploads/` (tables only) | None (no automated test) | Not implemented |
| FR-13 | An Issuer can import the valid rows as drafts and see a summary | SRS US-13, FR-BULK-05 to 06 | [C4 Level 4](../03-c4-model/04-code.md) | `src/CertVerify.Domain/BulkUploads/` (tables only) | None (no automated test) | Not implemented |
| FR-14 | An Approver can approve a whole batch; each certificate is still signed separately | SRS US-14, FR-BULK-07 | [§6 Approve](../02-arc42/06-runtime-view.md#approve-and-sign-a-certificate) | None | None (no automated test) | Not implemented |
| FR-15 | Anyone can open the QR link and get exactly one result without logging in | SRS US-15, FR-VER-01, 03, 04, 06 | [§6 Verify](../02-arc42/06-runtime-view.md#verify-a-certificate) | `src/CertVerify.Application/PublicVerify/VerifyCertificateHandler.cs`, `src/CertVerify.PublicPortal/Components/Pages/Verify/VerifyResultPage.razor` | `tests/CertVerify.Api.IntegrationTests/PublicVerify/VerifyByTokenTests.cs` | Implemented |
| FR-16 | Anyone can verify by number, or by exam, year, roll and registration; a wrong part is never named | SRS US-16, FR-VER-02 | [§6 Verify](../02-arc42/06-runtime-view.md#verify-a-certificate) | `src/CertVerify.Api/PublicVerify/PublicVerifyEndpoints.cs`, `src/CertVerify.PublicPortal/Components/Pages/Home.razor` | `tests/CertVerify.Api.IntegrationTests/PublicVerify/VerifyManualTests.cs` | Implemented |
| FR-17 | Changed QR data or a changed stored record shows Tampered | SRS US-17, FR-VER-03 | [§8 Integrity](../02-arc42/08-crosscutting-concepts.md#integrity-and-signing) | `src/CertVerify.Application/PublicVerify/VerifyCertificateHandler.cs`, `src/CertVerify.Verification/CertificateJws.cs`; the public website does not send the signed part of the QR | `tests/CertVerify.Api.IntegrationTests/PublicVerify/VerifyQrTests.cs`, `tests/CertVerify.Verification.Tests/CertificateJwsTests.cs` | Partial |
| FR-18 | A revoked certificate shows Revoked and its date, never the reason | SRS US-18, FR-REV-04 | [§6 Verify](../02-arc42/06-runtime-view.md#verify-a-certificate) | `src/CertVerify.Application/PublicVerify/VerifyCertificateHandler.cs` (nothing can revoke yet) | `tests/CertVerify.Api.IntegrationTests/PublicVerify/VerifyByTokenTests.cs` | Partial |
| FR-19 | A Verifier can scan a QR on a phone offline; the result says that revocation was not checked | SRS US-19, FR-MOB-01 to 03, 05 | [ADR-0002](../04-adr/0002-use-digital-signatures-and-a-hash-chained-ledger-instead-of-blockchain.md) | `src/CertVerify.Verification/` (shared check only) | None (no automated test) | Not implemented |
| FR-20 | The phone app explains bad QR codes and supports manual entry | SRS US-20, FR-MOB-04, 06 | [§3 Scope](../02-arc42/03-context-and-scope.md#scope) | None | None (no automated test) | Not implemented |
| FR-21 | A Verifier can download or share a receipt of the check | SRS US-21, FR-VER-07 | [§3 Scope](../02-arc42/03-context-and-scope.md#scope) | None | None (no automated test) | Not implemented |
| FR-22 | An Approver can revoke an issued certificate with a reason; it cannot be undone | SRS US-22, FR-REV-01 to 04 | [C4 Level 4](../03-c4-model/04-code.md) | `src/CertVerify.Domain/Certificates/Revocation.cs` (table and rules only) | None (no automated test) | Not implemented |
| FR-23 | The ledger is checked every night and on demand; a broken ledger alerts Super Admins | SRS US-23, FR-LED-01 to 03 | [§6 Nightly check](../02-arc42/06-runtime-view.md#nightly-ledger-check) | `src/CertVerify.Domain/Ledger/LedgerChainVerifier.cs`, `src/CertVerify.Worker/DailyLedgerCheck.cs`, `src/CertVerify.Api/Ledger/LedgerEndpoints.cs` | `tests/CertVerify.Api.IntegrationTests/Ledger/LedgerCheckTests.cs`, `tests/CertVerify.Domain.Tests/Ledger/LedgerChainVerifierTests.cs` | Implemented |
| FR-24 | An Auditor can filter the audit log and export it | SRS US-24, FR-LED-05 to 06 | [§8 Logging](../02-arc42/08-crosscutting-concepts.md#logging-and-monitoring) | `src/CertVerify.Infrastructure/Auditing/AuditLogWriter.cs` (writing only) | `tests/CertVerify.Infrastructure.Tests/Auditing/AuditLogWriterTests.cs` | Partial |
| FR-25 | A Super Admin can rotate the signing key; old certificates still verify | SRS US-25, FR-SIGN-08 | [§11](../02-arc42/11-risks-and-technical-debt.md) | `src/CertVerify.Domain/Signing/SigningKey.cs` (data model only) | None (no automated test) | Not implemented |
| FR-26 | The public can see each day's published ledger root | SRS US-26, FR-LED-04 | [C4 Level 4](../03-c4-model/04-code.md) | `src/CertVerify.Domain/Ledger/DailyMerkleRoot.cs` (table only) | None (no automated test) | Not implemented |
| FR-27 | Staff see a dashboard with counts, recent activity and ledger health | SRS US-27, FR-DASH-01 to 04 | [C4 Level 3](../03-c4-model/03-component.md#admin-portal) | `src/CertVerify.AdminPortal/Components/Ledger/LedgerHealthPanel.razor` (ledger health only) | `tests/CertVerify.Api.IntegrationTests/Ledger/LedgerCheckTests.cs` | Partial |
| FR-28 | The home page explains the platform, offers verification, shows how it works and links to staff login | SRS FR-LAND-01 to 03 | [§5](../02-arc42/05-building-block-view.md) | `src/CertVerify.PublicPortal/Components/Pages/Home.razor` (verification only) | None (no automated test) | Partial |
| FR-29 | The Board's public keys are published by key ID at a public address | SRS FR-SIGN-07 | [ADR-0002](../04-adr/0002-use-digital-signatures-and-a-hash-chained-ledger-instead-of-blockchain.md) | None | None (no automated test) | Not implemented |
| FR-30 | Staff pick exams and institutions from lists, and can search institutions by name or EIIN | Inferred from code | [C4 Level 3](../03-c4-model/03-component.md#web-api) | `src/CertVerify.Api/MasterData/MasterDataEndpoints.cs` | `tests/CertVerify.Api.IntegrationTests/Certificates/MasterDataTests.cs` | Implemented |

## Non-functional requirements

| ID | Requirement | Source | Design | Implementation | Verification | Status |
|----|-------------|--------|--------|----------------|--------------|--------|
| NFR-01 | Issued certificates and ledger entries cannot be changed or deleted through the application | SRS FR-CERT-10, FR-LED-02 | [ADR-0004](../04-adr/0004-use-postgresql-with-ef-core-and-database-enforced-rules.md) | `src/CertVerify.Infrastructure/Persistence/DatabaseScripts.cs` | `tests/CertVerify.Infrastructure.Tests/Persistence/CertificateRulesTests.cs`, `tests/CertVerify.Infrastructure.Tests/Persistence/LedgerAndKeyRulesTests.cs` | Implemented |
| NFR-02 | All pages use HTTPS and security headers, and forms are protected against forgery | SRS NFR-SEC-01, 06 | [§8 Web security](../02-arc42/08-crosscutting-concepts.md#web-security) | `src/CertVerify.WebDefaults/` | `tests/CertVerify.Portals.Tests/PortalSecurityTests.cs`, `tests/CertVerify.Portals.Tests/AdminPortalTests.cs` | Implemented |
| NFR-03 | Secrets come from the environment, never from source code | SRS NFR-SEC-02 | [§7 Configuration](../02-arc42/07-deployment-view.md#configuration) | `src/CertVerify.Infrastructure/Identity/JwtOptions.cs`, `src/CertVerify.Infrastructure/Signing/SigningOptions.cs` | None (no automated test) | Implemented |
| NFR-04 | The server validates all input, and errors show no internal detail | SRS NFR-SEC-03, 05 | [§8 Error handling](../02-arc42/08-crosscutting-concepts.md#error-handling) | `src/CertVerify.Application/Certificates/DraftFieldsValidator.cs`, `src/CertVerify.Api/Auth/ApiProblems.cs` | `tests/CertVerify.Api.IntegrationTests/Security/ApiSecurityTests.cs`, `tests/CertVerify.Portals.Tests/PublicPortalTests.cs` | Implemented |
| NFR-05 | Public answers and the QR never hold private fields; visitor IPs are stored only as a keyed hash | SRS NFR-PRIV-01, 02 | [§8 Privacy](../02-arc42/08-crosscutting-concepts.md#privacy) | `src/CertVerify.Application/PublicVerify/VerificationAnswer.cs`, `src/CertVerify.Verification/CertificatePayload.cs` | `tests/CertVerify.Api.IntegrationTests/PublicVerify/VerifyByTokenTests.cs` | Implemented |
| NFR-06 | Public verification is limited to 30 requests a minute per IP | SRS NFR-SEC-04 | [§8 Rate limiting](../02-arc42/08-crosscutting-concepts.md#rate-limiting) | `src/CertVerify.Api/Setup/RateLimits.cs` | `tests/CertVerify.Api.IntegrationTests/PublicVerify/VerifyByTokenTests.cs` | Implemented |
| NFR-07 | Verification answers in under 500 ms (p95, 100 users); lists load in under 1 s with 1 million records | SRS NFR-PERF-01, 03 | [§10](../02-arc42/10-quality-requirements.md) | `src/CertVerify.Infrastructure/Persistence/Configurations/CertificateConfiguration.cs` | None (no automated test) | Unverified |
| NFR-08 | Clean Architecture layers, 80% coverage, and CI on every pull request | SRS NFR-MAINT-01 to 03 | [ADR-0003](../04-adr/0003-use-aspnet-core-with-a-clean-architecture-modular-monolith.md) | `CertVerify.sln` (layers; no CI and no coverage gate) | `tests/CertVerify.Domain.Tests/LayerDependencyTests.cs`, `tests/CertVerify.Infrastructure.Tests/LayerDependencyTests.cs` | Partial |
| NFR-09 | Pages work from 360 px, verifying takes at most 3 steps, and results use colour, icon and text | SRS NFR-USE-01, 02 | [§10](../02-arc42/10-quality-requirements.md) | `src/CertVerify.PublicPortal/Components/Verify/VerifyResultView.razor` | None (no automated test) | Unverified |
| NFR-10 | The interface is available in English and Bangla | SRS NFR-USE-03 | [§3 Scope](../02-arc42/03-context-and-scope.md#scope) | None | None (no automated test) | Not implemented |
| NFR-11 | 99.5% availability, daily backups with a tested restore, and health checks for API, database and key store | SRS NFR-REL-01 to 03 | [§7](../02-arc42/07-deployment-view.md) | `deploy/database/backup.sh`, `deploy/database/restore.sh`, `src/CertVerify.Api/Program.cs` (basic `/health` only; nothing schedules the backup) | `tests/CertVerify.Api.IntegrationTests/Database/BackupRestoreTests.cs`, `tests/CertVerify.Api.IntegrationTests/HealthEndpointTests.cs` | Partial |
| NFR-12 | Structured logs with a correlation ID per request | SRS NFR-OBS-01 | [§8 Logging](../02-arc42/08-crosscutting-concepts.md#logging-and-monitoring) | None | None (no automated test) | Not implemented |

## Coverage summary

| Measure | Count |
|---------|-------|
| Requirements | 42 (30 FR, 12 NFR) |
| With an automated test | 24 |
| Implemented / Partial / Not implemented / Unverified / Removed | 17 / 9 / 14 / 2 / 0 |

## Proposal coverage

What the client proposal v1.0 asks for in section 7, and where it stands. "Changed" means that the
project decided differently on purpose (`docs/00_Changes_From_Proposal.md`).

| Proposal module | Rows | State |
|-----------------|------|-------|
| 7.1 Landing page | FR-28 | Partial |
| 7.2 Admin portal | FR-01, FR-02, FR-08, FR-09, FR-27 | Partial |
| 7.3 Certificate creation | FR-03 to FR-07 | Done |
| 7.4 Bulk upload | FR-11 to FR-14 | Not started |
| 7.5 Hash and digital proof | FR-06, FR-17 | Done in the API, with a signature added; the website does not check the QR's signature |
| 7.6 QR code | FR-10, FR-15 | Done; no rule for making a QR again |
| 7.7 Hyperledger Fabric | FR-23, FR-26 | Changed: signature and hash chain |
| 7.8 Public verification | FR-15 to FR-18 | Done, except revoking; no certificate image is shown |
| 7.9 Mobile app | FR-19 to FR-21 | Not started |
| 7.10 Revocation | FR-18, FR-22 | Result page only |
| 7.11 Audit log | FR-24 | Written, not viewable; QR and PDF downloads are not logged |
| 7.12 Security | NFR-01 to NFR-06 | Done, with the risks in [arc42 §11](../02-arc42/11-risks-and-technical-debt.md) |
| 7.13 Dashboard | FR-27 | Ledger health only |
| 7.14 Deployment | NFR-11 | Partial: runs in Docker on one machine; no server yet |
| 7.15 Testing | NFR-08 | API and database tests; no browser, load or mobile tests |
| 7.16 User guides and handover | None | Not started; the SRS has no requirement for it |
| 7.17 Three months of support | None | After delivery |

## Gaps

- **Not implemented, Must in the SRS:** FR-01, FR-11, FR-12, FR-13, FR-19, FR-20, FR-22, FR-29.
- **Not implemented, Should or Could:** FR-14, FR-21, FR-25, FR-26. NFR-10 and NFR-12 have no priority
  in the SRS.
- **Partial:** FR-08 (status filter only), FR-09 (no history), FR-17 (a changed QR
  is caught by the API, but the website never sends the signed part after `#`), FR-18 (nothing can revoke), FR-24 (no
  viewer), FR-27 (no counts), FR-28 (no "how it works" and no staff link), NFR-08 (no CI), NFR-11 (backup
  is not scheduled, and `/health` does not check the database or key).
- **Unverified:** NFR-07 needs a load test; NFR-09 needs a check in real browsers.
- **Implemented without an automated test:** NFR-03.
- **Missing from the SRS but needed:** managing exams and institutions, user guides, and the proposal's rules for making a QR again and showing a certificate image.
