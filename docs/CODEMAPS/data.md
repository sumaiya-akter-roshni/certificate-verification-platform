<!-- Last updated: 2026-12-22, commit 4eca3d9 -->

# Data codemap

SQL Server 2025 through EF Core 10. Context: `src/CertVerify.Infrastructure/Persistence/CertVerifyDbContext.cs`. 22 tables: 15 for the application and 7 for ASP.NET Core Identity.

## Tables

```
AspNetUsers --< AspNetUserRoles >-- AspNetRoles     (plus claims, logins, tokens of ASP.NET Core Identity)
AspNetUsers --< RefreshTokens (ReplacedByTokenId -> RefreshTokens), AuditLogs, LedgerChecks (CheckedById)

Certificates >-- Exams, Institutions, SigningKeys, BulkUploads
             >-- AspNetUsers (CreatedById, ApprovedById)
             --o Revocations        (at most one)
             --< LedgerEntries      (hash chain; Sequence is the key)
             --< VerificationLogs   (no certificate when the answer is Invalid)

BulkUploads --< BulkUploadRows (>-- Exams, Institutions), BulkUploadRowErrors, BatchApprovals (>-- AspNetUsers ApproverId)
Alone: CertificateNumberCounters (last number per year), MerkleRoots
```

`MerkleRoots` is append-only and written after a healthy ledger check (S14). `Certificates.BulkUploadId` names the upload a draft was imported from. `BulkUploadRows`, `BulkUploadRowErrors` and the imported drafts in `Certificates` are written by SQL bulk copy, and the audit entries of an import batch by one `INSERT … SELECT FROM OPENJSON`, not by EF Core: their column names in `BulkUploadRepository` and `AuditLogWriter` must follow the model.

## Rules inside the database

| Rule | How | Name |
|---|---|---|
| R1 one certificate per exam and roll | unique index | `IX_Certificates_ExamId_RollNo` |
| R2 approver is not the creator | check | `CK_Certificates_ApproverIsNotCreator` |
| R3 GPA from 0 to 5 | check | `CK_Certificates_GpaRange` |
| R4 issued means signed | check | `CK_Certificates_IssuedHasSignature` |
| R5 issued rows cannot change, except the move to Revoked | trigger | `Certificates_GuardIssued` |
| R6 ledger entries, ledger checks and the audit log are append-only | SQL Server ledger tables, `LEDGER = ON (APPEND_ONLY = ON)` | `LedgerEntries`, `LedgerChecks`, `AuditLogs` |
| R7 one active signing key | filtered unique index | `IX_SigningKeys_OneActive` |
| R8 one revocation per certificate | unique index | `IX_Revocations_CertificateId` |

In the Docker set-up the application logs in as a member of the role `certverify_app`. The role can read and write
the rows of all tables in the schema, but it cannot change the tables or the triggers, and the three append-only
tables refuse every change, also from the owner of the database. Because the role can write the staff tables, a
stolen write access can add a staff account (risk R-21 in [arc42 §11](../02-arc42/11-risks-and-technical-debt.md)).

## SQL Server-only parts

- Trigger, append-only tables and role: `Persistence/DatabaseScripts.cs`
- `sp_getapplock` for the ledger appends: `Ledger/LedgerWriter.cs`
- `MERGE ... WITH (HOLDLOCK) ... OUTPUT` for the yearly number: `Certificates/CertificateNumbers.cs`
- Error numbers 2601 and 2627 for duplicate keys: `Persistence/SaveChangesExtensions.cs`
- Snapshot isolation for the ledger check (`ALLOW_SNAPSHOT_ISOLATION`): `Ledger/LedgerChecks.cs`
- Column type `rowversion`, and a binary collation (`Latin1_General_100_BIN2`) for the QR token: `Persistence/Configurations/CertificateConfiguration.cs`

## Migrations (`src/CertVerify.Infrastructure/Persistence/Migrations/`)

1. `20261221192949_InitialSchema`: all tables, the trigger, the append-only tables, the role
2. `20261221192952_AllowSnapshots`: switches snapshot isolation on
3. `20261221194306_UseTwoFactorCodesOnce`: adds `LastTwoFactorStep`, so an authenticator code works only once
4. `20261221235345_KeepCheckedUploadRows`: adds `BulkUploadRows`, drops `BulkUploads.StoragePath` (US-12)
5. `20261222004703_CountSkippedUploadRows`: adds `BulkUploads.SkippedRows` (US-13)
6. `20261222015358_PublishDailyMerkleRoots`: makes `MerkleRoots` append-only, one root per finished day (S14)
7. `20261222022015_ApproveWholeBatches`: adds `BatchApprovals`, with a filtered unique index that allows one running approval per upload (US-14)

Start data (`Persistence/SeedData.cs`): 4 roles, 6 exams (SSC and HSC, 2024 to 2026), 4 sample institutes. A Super Admin
can add exams and institutes in the staff pages, and close or reopen an institute.

Columns, sizes and reasons: [document 02](../02_Database_Design_ERD.md). This codemap was checked against the code; document 02 was not.
