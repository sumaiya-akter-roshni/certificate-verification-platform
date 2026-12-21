<!-- Generated: 2026-12-21 | Files scanned: 42 | Token estimate: ~650 -->

# Data codemap

SQL Server 2025 through EF Core 10. Context: `src/CertVerify.Infrastructure/Persistence/CertVerifyDbContext.cs`. 21 tables.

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

No code writes these tables yet: `BulkUploads`, `BulkUploadRowErrors`, `MerkleRoots`.

## Rules inside the database

| Rule | How | Name |
|---|---|---|
| R1 one certificate per exam and roll | unique index | `IX_Certificates_ExamId_RollNo` |
| R2 approver is not the creator | check | `CK_Certificates_ApproverIsNotCreator` |
| R3 GPA from 0 to 5 | check | `CK_Certificates_GpaRange` |
| R4 issued means signed | check | `CK_Certificates_IssuedHasSignature` |
| R5 issued rows cannot change | trigger | `Certificates_GuardIssued` |
| R6 ledger and audit log are append-only | SQL Server ledger tables | `LedgerEntries`, `LedgerChecks`, `AuditLogs` |
| R7 one active signing key | filtered unique index | `IX_SigningKeys_OneActive` |
| R8 one revocation per certificate | unique index | `IX_Revocations_CertificateId` |

In the Docker set-up the application logs in as a member of the role `certverify_app`. It cannot change tables or triggers. Rows of the three append-only tables can be changed by nobody, not even the owner of the database.

## SQL Server-only parts

- Trigger, append-only tables and role: `Persistence/DatabaseScripts.cs`
- `sp_getapplock`: `Ledger/LedgerWriter.cs`
- `MERGE ... WITH (HOLDLOCK) ... OUTPUT`: `Certificates/CertificateNumbers.cs`
- Error numbers 2601 and 2627: `Persistence/SaveChangesExtensions.cs`
- Snapshot isolation for the ledger check: `Ledger/LedgerChecks.cs`
- Column type `rowversion`, and a binary collation for the QR token: `Persistence/Configurations/CertificateConfiguration.cs`

## Migrations (`src/CertVerify.Infrastructure/Persistence/Migrations/`)

1. `20261221192949_InitialSchema`: all tables, the trigger, the append-only tables, the role
2. `20261221192952_AllowSnapshots`: switches snapshot isolation on

Start data (`Persistence/SeedData.cs`): 4 roles, 6 exams (SSC and HSC, 2024 to 2026), 4 sample institutions.

Columns, sizes and reasons: [document 02](../02_Database_Design_ERD.md)
