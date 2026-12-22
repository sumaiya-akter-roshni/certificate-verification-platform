# C4 Level 4: Code, domain model

The main entities and how they relate. For developers. Private fields are never returned by a
public endpoint. Column details are in `docs/02_Database_Design_ERD.md`.

```mermaid
classDiagram
    class Certificate {
        +Guid Id
        +string CertificateNo
        +string VerificationToken
        +string RollNo
        +string RegistrationNo
        +string StudentName
        +StudentGroup StudentGroup
        +decimal Gpa
        +CertificateStatus Status
        +Guid CreatedById
        +Guid ApprovedById
        +byte[] CanonicalHash
        +byte[] Signature
    }
    class Exam {
        +Guid Id
        +ExamType Type
        +short Year
    }
    class Institution {
        +Guid Id
        +string Eiin
        +string Name
        +bool IsActive
    }
    class SigningKey {
        +string Kid
        +string PublicKeyPem
        +SigningKeyStatus Status
    }
    class LedgerEntry {
        +long Sequence
        +LedgerEventType EventType
        +byte[] PayloadHash
        +byte[] PreviousHash
        +byte[] EntryHash
    }
    class Revocation {
        +string Reason
        +DateTimeOffset RevokedAt
    }
    class BulkUpload {
        +string FileName
        +BulkUploadStatus Status
        +int TotalRows
    }
    class BulkUploadRowError {
        +int RowNumber
        +string Message
    }
    class VerificationLog {
        +VerificationResult Result
        +byte[] IpHash
    }
    Exam "1" --> "*" Certificate : result of
    Institution "1" --> "*" Certificate : students of
    SigningKey "0..1" --> "*" Certificate : signs
    BulkUpload "0..1" --> "*" Certificate : imports
    BulkUpload "1" *-- "*" BulkUploadRowError : reports
    Certificate "1" --> "*" LedgerEntry : events of
    Certificate "1" --> "0..1" Revocation : revoked by
    Certificate "0..1" --> "*" VerificationLog : checked in
```

## Elements

| Element | Type | Technology | Responsibility |
|---------|------|------------|----------------|
| Certificate | Entity | C# class, table `Certificates` | One student's result in one exam, with its signature |
| Exam, Institution | Entity | C# class | Master data |
| SigningKey | Entity | C# class | A public key and its state; never the private key |
| LedgerEntry | Entity | C# class, SQL Server ledger table (append-only) | One link of the hash chain |
| Revocation | Entity | C# class | Who revoked, when and why. Written by the revoke use case; at most one for each certificate |
| BulkUpload, BulkUploadRow, BulkUploadRowError | Entity | C# class | One uploaded file with its counts, each row that passed every check, and the reason for each wrong cell. Written by the upload (US-12); the import will make drafts of the rows ([ADR-0015](../adr/0015-check-uploads-without-keeping-the-file.md)) |
| VerificationLog | Entity | C# class | One public check, with a keyed hash of the IP |

`LedgerCheck`, `DailyMerkleRoot`, `AuditLog` and `CertificateNumberCounter` have no foreign key to a
certificate and are left out.

## Relationships

| From | To | Description | Protocol / technology |
|------|----|-------------|-----------------------|
| Certificate | Exam, Institution | Required foreign keys | EF Core, restrict on delete |
| LedgerEntry | Certificate | Every Issued event points to its certificate | EF Core, restrict on delete |
| Certificate | SigningKey | Set at approval | EF Core |

**Evidence:** `src/CertVerify.Domain/`, `src/CertVerify.Infrastructure/Persistence/Configurations/`
