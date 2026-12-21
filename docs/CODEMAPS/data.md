<!-- Generated: 2026-12-21 | Files scanned: 42 | Token estimate: ~650 -->

# Data codemap

PostgreSQL 16 through EF Core 10. Context: `src/CertVerify.Infrastructure/Persistence/CertVerifyDbContext.cs`. 21 tables. Names are PascalCase, so put them in double quotes in SQL.

## Tables

```
AspNetUsers --< AspNetUserRoles >-- AspNetRoles     (plus claims, logins, tokens of ASP.NET Core Identity)
AspNetUsers --< RefreshTokens (ReplacedByTokenId -> RefreshTokens), AuditLogs

Certificates >-- Exams, Institutions, SigningKeys, BulkUploads
             >-- AspNetUsers (CreatedById, ApprovedById)
             --o Revocations        (at most one)
             --< LedgerEntries      (hash chain; Sequence is the key)
             --< VerificationLogs   (no certificate when the answer is Invalid)

BulkUploads --< BulkUploadRowErrors
Alone: CertificateNumberCounters (last number per year), LedgerChecks, MerkleRoots
```

No code writes these tables yet: `BulkUploads`, `BulkUploadRowErrors`, `MerkleRoots`, `Revocations`.

## Rules inside the database

| Rule | How | Name |
|---|---|---|
| R1 one certificate per exam and roll | unique index | `IX_Certificates_ExamId_RollNo` |
| R2 approver is not the creator | check | `CK_Certificates_ApproverIsNotCreator` |
| R3 GPA from 0 to 5 | check | `CK_Certificates_GpaRange` |
| R4 issued means signed | check | `CK_Certificates_IssuedHasSignature` |
| R5 issued rows cannot change | trigger | `certificates_guard_issued` |
| R6 ledger is append-only | triggers | `ledger_entries_append_only`, `ledger_checks_append_only`, and `..._no_truncate` |
| R7 one active signing key | filtered unique index | `IX_SigningKeys_OneActive` |
| R8 one revocation per certificate | unique index | `IX_Revocations_CertificateId` |

In the Docker set-up the application logs in as a member of the role `certverify_app`. It cannot update or delete rows of `LedgerEntries` or `LedgerChecks`.

## PostgreSQL-only parts

- Trigger and role scripts: `Persistence/DatabaseScripts.cs`
- `pg_advisory_xact_lock`: `Ledger/LedgerWriter.cs`
- `INSERT ... ON CONFLICT ... RETURNING`: `Certificates/CertificateNumbers.cs`
- Error code 23505: `Persistence/SaveChangesExtensions.cs`
- `ILike`: `MasterData/MasterDataReader.cs`
- Column types `xmin` (row version), `jsonb`, `inet`

## Migrations (`src/CertVerify.Infrastructure/Persistence/Migrations/`)

1. `20261217160645_InitialSchema`: all tables, triggers, role
2. `20261218091608_LedgerChecks`: results of the nightly check

Start data (`Persistence/SeedData.cs`): 4 roles, 6 exams (SSC and HSC, 2024 to 2026), 4 sample institutions.

Columns, sizes and reasons: [document 02](../02_Database_Design_ERD.md)
