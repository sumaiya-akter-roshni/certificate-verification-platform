# Database Design (ERD)

**Project:** Secure Digital Certificate Verification Platform
**Document:** 02 — Database design
**Database:** SQL Server 2025, accessed through EF Core 10. The first version was built on PostgreSQL ([ADR 0009](adr/0009-use-sql-server.md)).
**Based on:** [01_SRS_and_User_Stories.md](01_SRS_and_User_Stories.md)
**Source of truth:** the EF Core configuration in `src/CertVerify.Infrastructure/Persistence/Configurations/`, the raw SQL in `Persistence/DatabaseScripts.cs`, and the model snapshot in `Persistence/Migrations/CertVerifyDbContextModelSnapshot.cs`. If this page and the snapshot differ, the snapshot is right.

---

## 1. What this document is

An ERD (Entity–Relationship Diagram) shows which tables the system stores, what columns each table has, and how the tables are linked. Every table below comes from a requirement in the SRS. The requirement IDs are listed in section 7.

The diagram uses short names such as `USER` and `CERTIFICATE`. The real SQL Server table name is in the table of section 3, next to each short name. For example, `USER` is stored in `AspNetUsers`.

How to read the diagram:

| Symbol | Meaning |
|---|---|
| `PK` | Primary key: the unique ID of a row |
| `FK` | Foreign key: points to a row in another table |
| `UK` | Unique: no two rows can have the same value |
| `\|\|--o{` | One to many (one exam has many certificates) |
| `\|\|--o\|` | One to zero-or-one (a certificate has at most one revocation) |

---

## 2. Diagram

```mermaid
erDiagram
    USER ||--o{ USER_ROLE : has
    ROLE ||--o{ USER_ROLE : "given to"
    USER ||--o{ REFRESH_TOKEN : owns
    REFRESH_TOKEN |o--o| REFRESH_TOKEN : "replaced by"

    INSTITUTION ||--o{ CERTIFICATE : "students of"
    EXAM ||--o{ CERTIFICATE : "result of"
    USER ||--o{ CERTIFICATE : "creates (maker)"
    USER |o--o{ CERTIFICATE : "approves (checker)"
    SIGNING_KEY |o--o{ CERTIFICATE : signs
    BULK_UPLOAD |o--o{ CERTIFICATE : imports

    CERTIFICATE ||--o| REVOCATION : "revoked by"
    USER ||--o{ REVOCATION : performs

    USER ||--o{ BULK_UPLOAD : uploads
    BULK_UPLOAD ||--o{ BULK_UPLOAD_ROW_ERROR : reports
    BULK_UPLOAD ||--o{ BULK_UPLOAD_ROW : "keeps the valid rows"
    BULK_UPLOAD ||--o{ BATCH_APPROVAL : "approved all at once"
    USER ||--o{ BATCH_APPROVAL : "approves a whole file"
    EXAM ||--o{ BULK_UPLOAD_ROW : "result of"
    INSTITUTION ||--o{ BULK_UPLOAD_ROW : "students of"

    CERTIFICATE ||--o{ LEDGER_ENTRY : "events of"
    CERTIFICATE |o--o{ VERIFICATION_LOG : "checked in"
    USER |o--o{ AUDIT_LOG : "acts in"
    USER |o--o{ LEDGER_CHECK : "asks for"

    USER {
        uniqueidentifier Id PK
        string Email UK "one account per email"
        string PasswordHash "null until the invitation is used"
        string FullName
        bit TwoFactorEnabled
        bigint LastTwoFactorStep "last used code step"
        int AccessFailedCount
        datetimeoffset LockoutEnd
        bit IsActive
        datetimeoffset CreatedAt
        datetimeoffset LastLoginAt
    }

    ROLE {
        uniqueidentifier Id PK
        string Name UK "SuperAdmin, Issuer, Approver, Auditor"
    }

    USER_ROLE {
        uniqueidentifier UserId PK, FK
        uniqueidentifier RoleId PK, FK
    }

    REFRESH_TOKEN {
        uniqueidentifier Id PK
        uniqueidentifier UserId FK
        varbinary TokenHash UK "SHA-256 of token"
        datetimeoffset ExpiresAt
        datetimeoffset CreatedAt
        nvarchar CreatedByIp
        datetimeoffset RevokedAt
        uniqueidentifier ReplacedByTokenId FK
    }

    INSTITUTION {
        uniqueidentifier Id PK
        string Eiin UK "Board's institute code"
        string Name
        string District
        bit IsActive
    }

    EXAM {
        uniqueidentifier Id PK
        smallint Type "SSC or HSC"
        smallint Year
        string DisplayName "SSC 2026"
    }

    CERTIFICATE {
        uniqueidentifier Id PK
        string CertificateNo UK "DEB-YYYY-NNNNNNN, set on approval"
        string VerificationToken UK "random, for short link"
        uniqueidentifier ExamId FK
        uniqueidentifier InstitutionId FK
        string RollNo "UK with ExamId"
        string RegistrationNo
        string StudentName
        string FatherName "private"
        string MotherName "private"
        date DateOfBirth "private"
        smallint StudentGroup "Science, Humanities, BusinessStudies"
        decimal Gpa "0.00 to 5.00"
        smallint Status "Draft, PendingApproval, Issued, Revoked"
        string RejectionReason "last rejection"
        uniqueidentifier BulkUploadId FK "null if typed by hand"
        uniqueidentifier CreatedById FK
        datetimeoffset CreatedAt
        datetimeoffset UpdatedAt
        datetimeoffset SubmittedAt
        uniqueidentifier ApprovedById FK "never equals CreatedById"
        datetimeoffset IssuedAt
        varbinary PrivateSalt "16 random bytes, for private digest"
        varbinary CanonicalHash "SHA-256, 32 bytes"
        varbinary Signature "ECDSA P-256, 64 bytes"
        uniqueidentifier SigningKeyId FK
        rowversion RowVersion "concurrency"
    }

    CERTIFICATE_NUMBER_COUNTER {
        smallint Year PK
        int LastValue
    }

    SIGNING_KEY {
        uniqueidentifier Id PK
        string Kid UK "key ID in the QR, for example deb-2026-12"
        string Algorithm "ES256"
        nvarchar PublicKeyPem
        string KeyVaultKeyRef "local today"
        smallint Status "Active, Retired, Compromised"
        datetimeoffset CreatedAt
        datetimeoffset RetiredAt
    }

    REVOCATION {
        uniqueidentifier Id PK
        uniqueidentifier CertificateId FK, UK
        string Reason
        uniqueidentifier RevokedById FK
        datetimeoffset RevokedAt
    }

    BULK_UPLOAD {
        uniqueidentifier Id PK
        string FileName
        varbinary FileHash
        uniqueidentifier UploadedById FK
        smallint Status "Validating, Previewed, Importing, Completed, Failed"
        int TotalRows
        int ValidRows
        int InvalidRows
        int ImportedRows
        int SkippedRows "valid at the preview, skipped by the import"
        datetimeoffset UploadedAt
        datetimeoffset CompletedAt
    }

    BULK_UPLOAD_ROW {
        uniqueidentifier BulkUploadId PK, FK
        int RowNumber PK "as in Excel: headings are row 1"
        uniqueidentifier ExamId FK
        uniqueidentifier InstitutionId FK
        string RollNo
        string RegistrationNo
        smallint StudentGroup
        decimal Gpa
        string StudentName
        string FatherName
        string MotherName
        date DateOfBirth
    }

    BULK_UPLOAD_ROW_ERROR {
        bigint Id PK
        uniqueidentifier BulkUploadId FK
        int RowNumber
        string ColumnName
        string Message
    }

    BATCH_APPROVAL {
        uniqueidentifier Id PK
        uniqueidentifier BulkUploadId FK
        uniqueidentifier ApproverId FK
        smallint Status "Approving, Completed, Failed"
        int TotalRows "waiting at the start, not the Approver's own"
        int ApprovedRows
        int SkippedRows "the Approver's own, left for another Approver"
        datetimeoffset StartedAt
        datetimeoffset CompletedAt
    }

    LEDGER_ENTRY {
        bigint Sequence PK "1, 2, 3 ... no gaps"
        smallint EventType "Issued, Revoked"
        uniqueidentifier CertificateId FK
        string CertificateNo
        varbinary PayloadHash "certificate or revocation"
        varbinary PreviousHash "EntryHash of Sequence-1"
        varbinary EntryHash UK "SHA-256 of all other columns"
        datetimeoffset CreatedAt
    }

    LEDGER_CHECK {
        bigint Id PK
        datetimeoffset CheckedAt
        bigint EntriesChecked "good entries, from the first"
        varbinary LastEntryHash "of the last good entry"
        bigint BrokenSequence "null when healthy"
        smallint Problem "null when healthy"
        uniqueidentifier CheckedById FK "null for the nightly check"
    }

    MERKLE_ROOT {
        date Day PK
        varbinary RootHash
        bigint FirstSequence
        bigint LastSequence
        int EntryCount
        datetimeoffset CreatedAt
    }

    AUDIT_LOG {
        bigint Id PK
        uniqueidentifier UserId FK "null for a failed login with an unknown email"
        string Action "Login, Create, Submit, Approve ..."
        string EntityType
        string EntityId
        nvarchar Details "JSON"
        nvarchar IpAddress
        datetimeoffset OccurredAt
    }

    VERIFICATION_LOG {
        bigint Id PK
        uniqueidentifier CertificateId FK "null if no certificate matched"
        smallint Channel "Web, QrLink, Mobile"
        smallint Method "Qr, CertificateNo, RollSearch"
        smallint Result "Authentic, Revoked, Invalid, Tampered"
        varbinary IpHash "keyed HMAC, null without the key"
        datetimeoffset VerifiedAt
    }
```

`CERTIFICATE_NUMBER_COUNTER` and `MERKLE_ROOT` have no lines because they are not linked to other tables by a foreign key. They are helper tables.

Every table is written by the code.

---

## 3. Tables, one by one

The SQL Server name is in the table name column. Each column list is in the diagram in section 2; the notes here say what matters.

### 3.1 Login and users

| Table (short name → SQL Server) | What it stores | Notes |
|---|---|---|
| `USER` → `AspNetUsers` | Staff accounts. The public never logs in. | Created by ASP.NET Core Identity. We add `FullName` (required, up to 150 characters), `IsActive`, `CreatedAt`, `LastLoginAt` and `LastTwoFactorStep`. `PasswordHash` stays empty until the invitation is used. A unique index on `NormalizedEmail` (`EmailIndex`) means one account per email. Lockout after 5 failed logins uses `AccessFailedCount` and `LockoutEnd` (15 minutes). |
| `LastTwoFactorStep` (a column of `AspNetUsers`) | The time step of the last 2FA code that was used. | A code works once. The code updates this column in one `UPDATE` that only succeeds if the new step is later than the stored one. Ordinary saves never change it. A new invitation clears it. |
| `ROLE` → `AspNetRoles` | The 4 roles: SuperAdmin, Issuer, Approver, Auditor. | Seeded by the first migration. |
| `USER_ROLE` → `AspNetUserRoles` | Which user has which role. | Primary key `(UserId, RoleId)`. A user can have more than one role, but the maker–checker rule still applies to each certificate. |
| `REFRESH_TOKEN` → `RefreshTokens` | Refresh tokens of the login session. | Only the **SHA-256 hash** of the token is stored; the token itself is in a cookie. `TokenHash` is unique. `ReplacedByTokenId` points to the token that took over, so reuse of an old token is noticed. Deleting a user deletes its tokens. |

Identity also creates four helper tables for claims, external logins and tokens (`AspNetRoleClaims`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`). The application does not use them for its own data.

### 3.2 Master data

| Table (short name → SQL Server) | What it stores | Notes |
|---|---|---|
| `INSTITUTION` → `Institutions` | Schools and colleges under the Board. | `Eiin` (up to 10 characters) is unique. `Name` (up to 200) and `District` (up to 50) are required. Institutes are closed with `IsActive`, not deleted, so old certificates keep their institute. The name and EIIN never change, because they are part of the signed data. |
| `EXAM` → `Exams` | One row per exam and year (SSC 2026, HSC 2026, ...). | `Type` is `smallint`; the pair (`Type`, `Year`) is unique. `DisplayName` is up to 50 characters. |

### 3.3 Certificates (the main table)

`CERTIFICATE` → `Certificates` holds one result for one student in one exam.

- **Student data is stored inside the certificate.** There is no separate Student table. A certificate is a snapshot of what the Board issued on that day. If it pointed to a Student row, editing that row later would change an issued certificate and break its signature.
- **Lifecycle:** `Status` moves Draft → PendingApproval → Issued → Revoked. A rejection sets it back to Draft and fills `RejectionReason`.
- **Maker–checker:** `CreatedById` is the Issuer and `ApprovedById` is the Approver. A database check makes sure they are never the same person.
- **Signature columns** (`PrivateSalt`, `CanonicalHash`, `Signature`, `SigningKeyId`) and `CertificateNo` and `VerificationToken` stay empty until the certificate is approved. How they are computed is in [05_API_Design.md](05_API_Design.md), section 4. After approval the database itself refuses changes (rule R5).
- **Private fields:** `FatherName`, `MotherName` and `DateOfBirth` are never returned by a public verification answer.
- **`RowVersion`:** if two staff edit the same draft at the same time, the second save fails instead of silently overwriting the first. The API turns this into `412`.
- **Collation:** `VerificationToken` uses the collation `Latin1_General_100_BIN2`, so the token is compared exactly, letter case included.

`CERTIFICATE_NUMBER_COUNTER` → `CertificateNumberCounters` gives the next number for `DEB-YYYY-NNNNNNN`. There is one row per year (`Year` is the key, `LastValue` the last number used). The row is locked while the number is taken, so two approvals can never get the same number, and the count starts from 1 every year.

### 3.4 Signing and revocation

| Table (short name → SQL Server) | What it stores | Notes |
|---|---|---|
| `SIGNING_KEY` → `SigningKeys` | The Board's public keys and their key IDs (`Kid`). | **The private key is never stored in the database.** `KeyVaultKeyRef` says where it is: the text `local` today, because the API reads the key from the setting `Signing:PrivateKeyPem`. A key vault is *(planned)*. `Kid` is unique. A filtered unique index allows only one row with `Status` = Active (`IX_SigningKeys_OneActive`). Retired keys stay, so old certificates still verify. |
| `REVOCATION` → `Revocations` | Who revoked a certificate, when and why. | Written by the revoke endpoint in the same transaction as the ledger entry. `CertificateId` is unique, so a certificate is revoked at most once. Revocation cannot be undone. |

### 3.5 Bulk upload (upload and preview built; import planned)

| Table (short name → SQL Server) | What it stores | Notes |
|---|---|---|
| `BULK_UPLOAD` → `BulkUploads` | One row per uploaded Excel or CSV file, with its counts and status. | Written by `POST /api/v1/bulk-uploads` (US-12); the import (US-13) moves the status to `Importing`, then `Completed` or `Failed`, and adds to `ImportedRows` and `SkippedRows` batch by batch ([ADR-0016](adr/0016-import-in-a-background-service-inside-the-api.md)). The file itself is not kept ([ADR-0015](adr/0015-check-uploads-without-keeping-the-file.md)): `FileHash` (SHA-256) proves which file it was. |
| `BULK_UPLOAD_ROW` → `BulkUploadRows` | Each row of an upload that passed every check, ready to become a draft. | Written with the upload, by one SQL bulk copy in the same transaction. Key (`BulkUploadId`, `RowNumber`). The same fields and limits as a certificate draft. Deleted batch by batch as the import makes their drafts, or with their upload. |
| `BULK_UPLOAD_ROW_ERROR` → `BulkUploadRowErrors` | The reason for each wrong cell, by row and column. | Written with the upload, by bulk copy; the import adds the reason of each row it skips (`EIIN` or `RollNo`). At most 10,000 for one upload. Index (`BulkUploadId`, `RowNumber`) for the preview. Deleted with their upload. |
| `BATCH_APPROVAL` → `BatchApprovals` | One "approve all" of an upload by an Approver (US-14): how many certificates it set out to approve, how many it approved, and how many it left because the Approver created them. | Written by `POST /api/v1/bulk-uploads/{id}/approve`; the approval worker raises `ApprovedRows` in the transaction of each certificate and ends it as `Completed` or `Failed` ([ADR-0017](adr/0017-approve-a-batch-one-certificate-at-a-time.md)). A filtered unique index (`IX_BatchApprovals_OneRunning`, `Status = 0`) allows one running approval per upload. Deleted with their upload. |

`Certificates.BulkUploadId` names the upload that an imported draft came from (US-13); it is empty for a draft typed by hand.

### 3.6 Integrity and logs

| Table (short name → SQL Server) | What it stores | Notes |
|---|---|---|
| `LEDGER_ENTRY` → `LedgerEntries` | One row for every **Issued** and **Revoked** event. | This is the tamper-evident chain. The table is created with `WITH (LEDGER = ON (APPEND_ONLY = ON))`, so SQL Server refuses every `UPDATE` and `DELETE`, also for the owner of the database. `PreviousHash` of the first row is 32 zero bytes. See the hash rule below the table. |
| `LEDGER_CHECK` → `LedgerChecks` | One row per integrity check: time, good entries, hash of the last good entry, and the first broken entry with its problem. | Append-only, like the ledger. A check constraint says that `Problem` and `BrokenSequence` are both empty (healthy) or both filled. `CheckedById` is empty for the nightly job. The next check must still find the same hash at the same place, so a chain rewritten from the start is noticed too. |
| `MERKLE_ROOT` → `MerkleRoots` | One Merkle root per finished day (Bangladesh time) of ledger entries. | Append-only, like the ledger. Written after a healthy check, for every finished day that has entries and no root yet, so a day has at most one root and it never changes. `RootHash` is 32 bytes; a check constraint says that `EntryCount` = `LastSequence` − `FirstSequence` + 1. Anyone can read it at `GET /api/v1/public/ledger/roots` (FR-LED-04). |
| `AUDIT_LOG` → `AuditLogs` | Every staff action and every failed login: login, create, update, submit, approve, reject, revoke, download, CSV export, ledger check. Key rotation will be added when it is built. | Append-only, like the ledger. `UserId` is empty when the email was unknown. `Details` holds a JSON text. The certificate history page reads from here. |
| `VERIFICATION_LOG` → `VerificationLogs` | Every public verification attempt. | **Not** append-only: it is an ordinary table. `IpHash` is a keyed HMAC-SHA256 of the visitor's IP, not the IP itself. It is calculated with the secret `Verification:IpHashKey`. Without that key `IpHash` stays empty, but the row is still written. `CertificateId` is empty when no certificate matched. The mobile app (planned) does not write here while offline. |

**The ledger hash rule.** `EntryHash` is the SHA-256 of a label (`DEB-LEDGER-1`) followed by every other column of the row, in a fixed order, with numbers in big-endian form and text with its length in front:

1. `Sequence` (8 bytes), `EventType` (2 bytes), `CertificateId` (16 bytes), `CertificateNo` (length and UTF-8 text), `CreatedAt` as UTC ticks (8 bytes), `PayloadHash` (32 bytes), `PreviousHash` (32 bytes).

`PayloadHash` is the `CanonicalHash` of the certificate for an **Issued** entry. For a **Revoked** entry it is the SHA-256 of the label `DEB-REVOCATION-1` with the certificate ID, the ID of who revoked it, the revocation time (UTC ticks) and the reason. No personal data is in the ledger: only hashes and the certificate number. Changing any old row breaks every hash after it. The formats must never change once real certificates exist.

The API adds ledger rows one at a time, with an application lock (`CertVerify.Ledger`). A writer that waits more than 10 seconds gets `ledger-busy`.

**The daily root rule.** The leaves are the `EntryHash` values of one day, in order of `Sequence`. Two neighbours are joined as SHA-256(left ‖ right); a last hash without a neighbour is joined with itself; this repeats until one hash is left. A day with one entry has that entry's hash as its root. The count is published with the root, because a day with the hashes a, b, c and one with a, b, c, c would have the same root. A day is taken only when the healthy check began at least 10 minutes after the day ended and saw its last entry.

**Ledger vs audit log:** the audit log answers "who did what". The ledger answers "has any issued or revoked record been changed". They do different jobs, so they are separate tables.

---

## 4. Enum values

Enums are stored as `smallint` and mapped to C# enums in EF Core. The API shows them as text.

| Enum | Values |
|---|---|
| `CertificateStatus` | 0 Draft, 1 PendingApproval, 2 Issued, 3 Revoked |
| `ExamType` | 1 SSC, 2 HSC |
| `StudentGroup` | 1 Science, 2 Humanities, 3 BusinessStudies |
| `SigningKeyStatus` | 0 Active, 1 Retired, 2 Compromised |
| `BulkUploadStatus` | 0 Validating, 1 Previewed (written today), 2 Importing, 3 Completed, 4 Failed (*planned* with the import) |
| `LedgerEventType` | 1 Issued, 2 Revoked |
| `LedgerProblem` | 1 MissingEntry, 2 BrokenLink, 3 ChangedEntry, 4 CertificateMismatch, 5 HistoryRewritten |
| `VerificationChannel` | 1 Web, 2 QrLink, 3 Mobile |
| `VerificationMethod` | 1 Qr, 2 CertificateNo, 3 RollSearch |
| `VerificationResult` | 1 Authentic, 2 Revoked, 3 Invalid, 4 Tampered |

---

## 5. Rules the database itself enforces

The C# code checks these too, but the database is the last line of defence.

| # | Rule | How it is enforced |
|---|---|---|
| R1 | Same exam + roll cannot be entered twice (FR-CERT-03) | Unique index `IX_Certificates_ExamId_RollNo` on `(ExamId, RollNo)` |
| R2 | The approver is not the creator (FR-CERT-07) | Check `CK_Certificates_ApproverIsNotCreator`: `ApprovedById IS NULL OR ApprovedById <> CreatedById` |
| R3 | GPA is between 0.00 and 5.00 | Check `CK_Certificates_GpaRange`, column type `decimal(3,2)` |
| R4 | An issued certificate has a number and a signature | Check `CK_Certificates_IssuedHasSignature`: `Status < 2 OR (CertificateNo, Signature and SigningKeyId are all set)` |
| R5 | Issued data cannot be changed or deleted (FR-CERT-10) | Trigger `Certificates_GuardIssued`. It refuses any `UPDATE` or `DELETE` of an issued or revoked row, except the move from Issued to Revoked and the `UpdatedAt` column. Text is compared byte by byte. |
| R6 | Ledger and audit rows cannot be changed or deleted (FR-LED-02) | `LedgerEntries`, `LedgerChecks` and `AuditLogs` are created with `LEDGER = ON (APPEND_ONLY = ON)`. SQL Server refuses `UPDATE` and `DELETE`, also for the owner of the database. |
| R7 | Only one active signing key | Filtered unique index `IX_SigningKeys_OneActive`: unique on `Status` where `Status = 0` |
| R8 | A certificate is revoked at most once | Unique index on `Revocations (CertificateId)` |

Also: `LedgerChecks` has the check `CK_LedgerChecks_Problem` (the problem and the broken sequence are both set or both empty).

**The application's database user.** The API does not log in as the database owner. The setup scripts create the role `certverify_app`. It can read and write rows and cannot change tables, triggers or the migration history. The role is made by the migration, and `deploy/database/app-user.sh` adds the login to it. Note that R6 covers only the three append-only tables; the role can still change ordinary tables, such as `VerificationLogs` and `SigningKeys`.

---

## 6. Indexes for speed

Public verification must answer in under 500 ms (NFR-PERF), so the lookup columns are indexed.

| Table | Index | Used by |
|---|---|---|
| `Certificates` | `CertificateNo` (unique, where not empty) | Verify by number |
| `Certificates` | `VerificationToken` (unique, where not empty) | QR link |
| `Certificates` | `(ExamId, RollNo)` (unique) | Verify by exam + roll, duplicate check (R1) |
| `Certificates` | `(Status, CreatedAt)` | Staff list and filters |
| `Certificates` | `CreatedById`, `ApprovedById`, `InstitutionId`, `SigningKeyId`, `BulkUploadId` | Joins and foreign-key checks |
| `AspNetUsers` | `NormalizedEmail` (unique, `EmailIndex`), `NormalizedUserName` (unique) | Login |
| `RefreshTokens` | `TokenHash` (unique), `UserId`, `ReplacedByTokenId` | Refresh and logout |
| `AuditLogs` | `(UserId, OccurredAt)`, `(EntityType, EntityId)` | Audit filters, certificate history |
| `VerificationLogs` | `CertificateId`, `VerifiedAt` | Dashboard counts and recent checks |
| `LedgerEntries` | `EntryHash` (unique), `(CertificateId, EventType)` (unique: issued once, revoked once) | Ledger checks, certificate history |
| `LedgerChecks` | `CheckedById` | Who ran a check |
| `Revocations` | `CertificateId` (unique), `RevokedById` | R8 and revoke history |
| `Institutions`, `Exams` | `Eiin` (unique); `(Type, Year)` (unique) | Lists and duplicate checks |

---

## 7. Where each requirement is stored

| Requirement | Tables |
|---|---|
| FR-AUTH-01 to 06 | `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `RefreshTokens` |
| FR-CERT-01 to 10 | `Certificates`, `Exams`, `Institutions` |
| FR-SIGN-01 to 08 | `Certificates`, `CertificateNumberCounters`, `SigningKeys` |
| FR-BULK-01 to 07 | `BulkUploads`, `BulkUploadRows`, `BulkUploadRowErrors`, `Certificates.BulkUploadId` (the drafts of an import), `BatchApprovals` (approve a whole batch) |
| FR-VER-01 to 07 | `Certificates` (read), `Revocations` (read), `VerificationLogs` |
| FR-REV-01 to 04 | `Revocations`, `Certificates.Status`, `LedgerEntries` |
| FR-LED-01 to 03 | `LedgerEntries`, `LedgerChecks` |
| FR-LED-04 | `MerkleRoots` |
| FR-LED-05 to 06 | `AuditLogs` |

---

## 8. Open points

These depend on the open questions in the SRS (section 8) and may change the design.

1. **Is GPA public?** If not, `Gpa` joins the private fields and is removed from the public API response. No table change.
2. **Subject-wise grades:** the SRS stores only the final GPA. If sir wants each subject's grade, add a `CERTIFICATE_SUBJECT` table (CertificateId, SubjectCode, SubjectName, Grade, GradePoint).
3. **Revocation by two people:** today one Approver revokes. If maker–checker is also wanted for revocation, add `RequestedById` and `Status` to `REVOCATION`.
