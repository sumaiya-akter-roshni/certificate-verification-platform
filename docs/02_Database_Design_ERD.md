# Database Design (ERD)

**Project:** Secure Digital Certificate Verification Platform
**Document:** 02 — Database design
**Database:** SQL Server 2025, accessed through EF Core 10. It was built on PostgreSQL first ([ADR 0009](adr/0009-use-sql-server.md)).
**Based on:** [01_SRS_and_User_Stories.md](01_SRS_and_User_Stories.md)

---

## 1. What this document is

An ERD (Entity–Relationship Diagram) shows which tables the system stores, what columns each table has, and how the tables are linked. Every table below comes from a requirement in the SRS. The requirement IDs are listed in section 6.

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

    CERTIFICATE ||--o{ LEDGER_ENTRY : "events of"
    CERTIFICATE |o--o{ VERIFICATION_LOG : "checked in"
    USER |o--o{ AUDIT_LOG : "acts in"
    USER |o--o{ LEDGER_CHECK : "asks for"

    USER {
        uniqueidentifier Id PK
        string Email UK
        string PasswordHash "Identity, hashed"
        string FullName
        bool TwoFactorEnabled
        int AccessFailedCount
        datetimeoffset LockoutEnd
        bool IsActive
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
        bool IsActive
    }

    EXAM {
        uniqueidentifier Id PK
        smallint Type "SSC or HSC"
        smallint Year
        string DisplayName "SSC 2025"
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
        smallint StudentGroup "Science, Humanities, Business"
        numeric Gpa "0.00 to 5.00"
        smallint Status "Draft, Pending, Issued, Revoked"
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
        string Kid UK "key ID in QR, e.g. deb-2026-01"
        string Algorithm "ES256"
        nvarchar PublicKeyPem
        string KeyVaultKeyRef "where private key lives"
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
        string StoragePath "where the file is kept"
        varbinary FileHash
        uniqueidentifier UploadedById FK
        smallint Status "Validating, Previewed, Importing, Completed, Failed"
        int TotalRows
        int ValidRows
        int InvalidRows
        int ImportedRows
        datetimeoffset UploadedAt
        datetimeoffset CompletedAt
    }

    BULK_UPLOAD_ROW_ERROR {
        bigint Id PK
        uniqueidentifier BulkUploadId FK
        int RowNumber
        string ColumnName
        string Message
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
        uniqueidentifier UserId FK "null for failed login"
        string Action "Login, Create, Submit, Approve ..."
        string EntityType
        string EntityId
        nvarchar Details
        nvarchar IpAddress
        datetimeoffset OccurredAt
    }

    VERIFICATION_LOG {
        bigint Id PK
        uniqueidentifier CertificateId FK "null if not found"
        smallint Channel "Web, QrLink, Mobile"
        smallint Method "Qr, CertificateNo, RollSearch"
        smallint Result "Authentic, Revoked, Invalid, Tampered"
        varbinary IpHash "keyed SHA-256, not raw IP"
        datetimeoffset VerifiedAt
    }
```

`CERTIFICATE_NUMBER_COUNTER` and `MERKLE_ROOT` have no lines because they are not linked to other tables by a foreign key. They are helper tables.

**Still empty:** `REVOCATION`, `BULK_UPLOAD`, `BULK_UPLOAD_ROW_ERROR` and `MERKLE_ROOT` exist in the database, but no code writes to them yet. They are for [issue #22](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/22), issues 11 to 14 and [issue #26](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/26).

---

## 3. Tables, one by one

### 3.1 Login and users

| Table | What it stores | Notes |
|---|---|---|
| `USER` | Staff accounts. The public never logs in. | Created by ASP.NET Core Identity (`AspNetUsers`). We add `FullName`, `IsActive`, `CreatedAt`, `LastLoginAt`. Lockout after 5 failed logins uses `AccessFailedCount` and `LockoutEnd`. |
| `ROLE` | The 4 roles: SuperAdmin, Issuer, Approver, Auditor. | Seeded once by a migration. |
| `USER_ROLE` | Which user has which role. | A user can have more than one role, but the maker–checker rule still applies to each certificate. |
| `REFRESH_TOKEN` | Refresh tokens for the JWT login. | Only the **hash** of the token is stored. If the database leaks, the tokens cannot be used. `ReplacedByTokenId` lets us detect reuse of an old token. |

### 3.2 Master data

| Table | What it stores | Notes |
|---|---|---|
| `INSTITUTION` | Schools and colleges under the Board. | `Eiin` is the Board's own institute code. Deactivate instead of delete, so old certificates keep their institute. |
| `EXAM` | One row per exam and year (SSC 2025, HSC 2025, ...). | Unique on (`Type`, `Year`). |

### 3.3 Certificates (the main table)

`CERTIFICATE` holds one result for one student in one exam.

- **Student data is stored inside the certificate.** There is no separate Student table. A certificate is a snapshot of what the Board issued on that day. If it pointed to a Student row, editing that row later would change an issued certificate and break its signature.
- **Lifecycle:** `Status` moves Draft → PendingApproval → Issued → Revoked. A rejection sets it back to Draft and fills `RejectionReason`.
- **Maker–checker:** `CreatedById` is the Issuer and `ApprovedById` is the Approver. A database check makes sure they are never the same person.
- **Signature columns** (`PrivateSalt`, `CanonicalHash`, `Signature`, `SigningKeyId`) stay empty until the certificate is approved. How they are computed is in [05_API_Design.md](05_API_Design.md) section 4. After that, the row cannot be changed (FR-CERT-10).
- **Private fields:** `FatherName`, `MotherName` and `DateOfBirth` are never returned by the public verification API.
- **`RowVersion`:** if two staff edit the same draft at the same time, the second save fails instead of silently overwriting the first.

`CERTIFICATE_NUMBER_COUNTER` gives the next number for `DEB-YYYY-NNNNNNN`. There is one row per year. The row is locked while the number is taken, so two approvals can never get the same number, and the count starts from 1 every year.

### 3.4 Signing and revocation

| Table | What it stores | Notes |
|---|---|---|
| `SIGNING_KEY` | The Board's public keys and their key IDs (`Kid`). | **The private key is never stored in the database.** `KeyVaultKeyRef` only says where it is: `local` today, because the API reads the key from a secret setting. A key vault is planned. Only one key can be `Active` at a time. Retired keys stay, so old certificates still verify (FR-SIGN-08). |
| `REVOCATION` | Who revoked a certificate, when and why. | One certificate can be revoked only once (`CertificateId` is unique). Revocation cannot be undone. |

### 3.5 Bulk upload

| Table | What it stores | Notes |
|---|---|---|
| `BULK_UPLOAD` | One row per uploaded Excel/CSV file, with its progress. | Planned: the file itself is kept outside the database. `FileHash` proves which file was imported. |
| `BULK_UPLOAD_ROW_ERROR` | Why each bad row was rejected. | Used for the preview screen and the downloadable error report. |

Certificates imported from a file keep their `BulkUploadId`. This is how an Approver approves a whole batch at once (FR-BULK-07).

### 3.6 Integrity and logs

| Table | What it stores | Notes |
|---|---|---|
| `LEDGER_ENTRY` | One row for every **Issued** and **Revoked** event. | This is the tamper-evident chain. `EntryHash` is the SHA-256 of every other column and the hash of the entry before. The first row uses 32 zero bytes as `PreviousHash`. Changing any old row breaks every hash after it. No personal data is stored here, only hashes and the certificate number. |
| `LEDGER_CHECK` | One row per integrity check: time, good entries, hash of the last good entry, and the first broken entry with the reason. | Kept forever. The next check must still find the same hash at the same place, so a chain rewritten from the start is noticed too. `CheckedById` is empty for the nightly job. |
| `MERKLE_ROOT` | One summary hash per day of ledger entries. | Published on a public page (FR-LED-04, a "Could" item). |
| `AUDIT_LOG` | Every staff action: login, create, edit, submit, approve, reject, revoke, bulk upload, key rotation. | The certificate history page reads from here. |
| `VERIFICATION_LOG` | Every public verification attempt. | Stores a **keyed hash** of the IP, not the IP itself (privacy). Without the key (`Verification:IpHashKey`) nothing is stored. Offline checks in the mobile app are not logged because the phone is not connected. |

**Ledger vs audit log:** the audit log answers "who did what". The ledger answers "has any issued or revoked record been changed". They do different jobs, so they are separate tables.

---

## 4. Enum values

Enums are stored as `smallint` and mapped to C# enums in EF Core.

| Enum | Values |
|---|---|
| `CertificateStatus` | 0 Draft, 1 PendingApproval, 2 Issued, 3 Revoked |
| `ExamType` | 1 SSC, 2 HSC |
| `StudentGroup` | 1 Science, 2 Humanities, 3 BusinessStudies |
| `SigningKeyStatus` | 0 Active, 1 Retired, 2 Compromised |
| `BulkUploadStatus` | 0 Validating, 1 Previewed, 2 Importing, 3 Completed, 4 Failed |
| `LedgerEventType` | 1 Issued, 2 Revoked |
| `LedgerProblem` | 1 MissingEntry, 2 BrokenLink, 3 ChangedEntry, 4 CertificateMismatch, 5 HistoryRewritten |
| `VerificationChannel` | 1 Web, 2 QrLink, 3 Mobile |
| `VerificationMethod` | 1 Qr, 2 CertificateNo, 3 RollSearch |
| `VerificationResult` | 1 Authentic, 2 Revoked, 3 Invalid, 4 Tampered |

---

## 5. Rules the database itself enforces

The C# code checks these too, but the database is the last line of defence.

| # | Rule | How |
|---|---|---|
| R1 | Same exam + roll cannot be entered twice (FR-CERT-03) | Unique index on `CERTIFICATE (ExamId, RollNo)` |
| R2 | The approver is not the creator (FR-CERT-07) | `CHECK (ApprovedById IS NULL OR ApprovedById <> CreatedById)` |
| R3 | GPA is between 0.00 and 5.00 | `CHECK (Gpa BETWEEN 0 AND 5)`, type `decimal(3,2)` |
| R4 | An issued certificate has a number and a signature | `CHECK (Status < 2 OR (CertificateNo IS NOT NULL AND Signature IS NOT NULL AND SigningKeyId IS NOT NULL))` |
| R5 | Issued data cannot be changed (FR-CERT-10) | Trigger: blocks `UPDATE` of data columns when `Status >= 2`. Only `Status` may change from Issued to Revoked. |
| R6 | Ledger and audit rows cannot be changed or deleted (FR-LED-02) | `LEDGER_ENTRY`, `LEDGER_CHECK` and `AUDIT_LOG` are append-only ledger tables. SQL Server refuses `UPDATE` and `DELETE`, also for the owner of the database. |
| R7 | Only one active signing key | Filtered unique index: `UNIQUE (Status) WHERE Status = 0` |
| R8 | A certificate is revoked at most once | Unique index on `REVOCATION (CertificateId)` |

---

## 6. Indexes for speed

Public verification must answer in under 500 ms (NFR-PERF), so the lookup columns are indexed.

| Table | Index | Used by |
|---|---|---|
| `CERTIFICATE` | `CertificateNo` (unique) | Verify by number |
| `CERTIFICATE` | `VerificationToken` (unique) | QR / short link |
| `CERTIFICATE` | `(ExamId, RollNo)` (unique) | Verify by exam + roll, duplicate check |
| `CERTIFICATE` | `(Status, CreatedAt)` | Admin list and filters |
| `CERTIFICATE` | `BulkUploadId` | Batch approval |
| `AUDIT_LOG` | `(UserId, OccurredAt)`, `(EntityType, EntityId)` | Audit filters, certificate history |
| `VERIFICATION_LOG` | `VerifiedAt` | Dashboard charts |
| `LEDGER_ENTRY` | `CertificateId` | Certificate history |

---

## 7. Where each requirement is stored

| Requirement | Tables |
|---|---|
| FR-AUTH-01 to 06 | `USER`, `ROLE`, `USER_ROLE`, `REFRESH_TOKEN` |
| FR-CERT-01 to 10 | `CERTIFICATE`, `EXAM`, `INSTITUTION` |
| FR-SIGN-01 to 08 | `CERTIFICATE`, `CERTIFICATE_NUMBER_COUNTER`, `SIGNING_KEY` |
| FR-BULK-01 to 07 | `BULK_UPLOAD`, `BULK_UPLOAD_ROW_ERROR`, `CERTIFICATE.BulkUploadId` |
| FR-VER-01 to 07 | `CERTIFICATE` (read), `REVOCATION` (read), `VERIFICATION_LOG` |
| FR-REV-01 to 04 | `REVOCATION`, `CERTIFICATE.Status`, `LEDGER_ENTRY` |
| FR-LED-01 to 03 | `LEDGER_ENTRY`, `LEDGER_CHECK` |
| FR-LED-04 | `MERKLE_ROOT` |
| FR-LED-05 to 06 | `AUDIT_LOG` |

---

## 8. Open points

These depend on the open questions in the SRS (section 8) and may change the design.

1. **Is GPA public?** If not, `Gpa` joins the private fields and is removed from the public API response. No table change.
2. **Subject-wise grades:** the SRS stores only the final GPA. If sir wants each subject's grade, add a `CERTIFICATE_SUBJECT` table (CertificateId, SubjectCode, SubjectName, Grade, GradePoint).
3. **Revocation by two people:** today one Approver revokes. If maker–checker is also wanted for revocation, add `RequestedById` and `Status` to `REVOCATION`.
