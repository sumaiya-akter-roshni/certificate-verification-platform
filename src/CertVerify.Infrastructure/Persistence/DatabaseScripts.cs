namespace CertVerify.Infrastructure.Persistence;

/// <summary>
/// SQL that EF Core cannot express: the trigger for rule R5 of the ERD, the append-only ledger tables for rule R6 and the daily roots
/// and the limited database role the application runs as.
/// </summary>
internal static class DatabaseScripts
{
    /// <summary>The role of the application's database user.</summary>
    public const string AppRole = "certverify_app";

    public const string CertificateGuard = "Certificates_GuardIssued";

    // R5: an issued certificate cannot be changed or deleted. Only Status Issued -> Revoked and UpdatedAt may change.
    // Text is compared as bytes: for SQL Server, "Rahim", "RAHIM" and "Rahim " are equal.
    public const string CreateCertificateGuard = $"""
        CREATE TRIGGER {CertificateGuard} ON Certificates AFTER UPDATE, DELETE AS
        BEGIN
            SET NOCOUNT ON;
            IF NOT EXISTS (SELECT 1 FROM deleted WHERE Status >= 2) RETURN;

            IF EXISTS (SELECT 1 FROM deleted AS old WHERE old.Status >= 2 AND NOT EXISTS (SELECT 1 FROM inserted AS new WHERE new.Id = old.Id))
                THROW 50001, 'An issued certificate cannot be deleted.', 1;

            IF EXISTS (SELECT 1 FROM deleted AS old JOIN inserted AS new ON new.Id = old.Id
                       WHERE old.Status >= 2 AND new.Status <> old.Status AND NOT (old.Status = 2 AND new.Status = 3))
                THROW 50002, 'An issued certificate can only move to Revoked.', 1;

            IF EXISTS (SELECT 1 FROM deleted AS old JOIN inserted AS new ON new.Id = old.Id
                       WHERE old.Status >= 2 AND EXISTS (
                           SELECT new.ExamId, new.InstitutionId, new.DateOfBirth, new.StudentGroup, new.Gpa, new.BulkUploadId,
                                  new.CreatedById, new.CreatedAt, new.SubmittedAt, new.ApprovedById, new.IssuedAt,
                                  new.PrivateSalt, new.CanonicalHash, new.Signature, new.SigningKeyId,
                                  CONVERT(varbinary(1000), new.CertificateNo), CONVERT(varbinary(1000), new.VerificationToken),
                                  CONVERT(varbinary(1000), new.RollNo), CONVERT(varbinary(1000), new.RegistrationNo),
                                  CONVERT(varbinary(1000), new.StudentName), CONVERT(varbinary(1000), new.FatherName),
                                  CONVERT(varbinary(1000), new.MotherName), CONVERT(varbinary(1000), new.RejectionReason)
                           EXCEPT
                           SELECT old.ExamId, old.InstitutionId, old.DateOfBirth, old.StudentGroup, old.Gpa, old.BulkUploadId,
                                  old.CreatedById, old.CreatedAt, old.SubmittedAt, old.ApprovedById, old.IssuedAt,
                                  old.PrivateSalt, old.CanonicalHash, old.Signature, old.SigningKeyId,
                                  CONVERT(varbinary(1000), old.CertificateNo), CONVERT(varbinary(1000), old.VerificationToken),
                                  CONVERT(varbinary(1000), old.RollNo), CONVERT(varbinary(1000), old.RegistrationNo),
                                  CONVERT(varbinary(1000), old.StudentName), CONVERT(varbinary(1000), old.FatherName),
                                  CONVERT(varbinary(1000), old.MotherName), CONVERT(varbinary(1000), old.RejectionReason)))
                THROW 50003, 'An issued certificate cannot be changed.', 1;
        END
        """;

    // R6: SQL Server itself refuses to change or delete a row of these tables, also for the owner of the database.
    // A table is append-only from its first moment or never, so these three are not made by EF Core.
    // MigrationTests compares them with the EF Core model.
    public const string CreateLedgerEntries = """
        CREATE TABLE LedgerEntries (
            Sequence bigint NOT NULL CONSTRAINT PK_LedgerEntries PRIMARY KEY,
            EventType smallint NOT NULL,
            CertificateId uniqueidentifier NOT NULL
                CONSTRAINT FK_LedgerEntries_Certificates_CertificateId REFERENCES Certificates (Id),
            CertificateNo nvarchar(20) NOT NULL,
            PayloadHash varbinary(32) NOT NULL,
            PreviousHash varbinary(32) NOT NULL,
            EntryHash varbinary(32) NOT NULL,
            CreatedAt datetimeoffset NOT NULL
        ) WITH (LEDGER = ON (APPEND_ONLY = ON));
        """;

    public const string CreateLedgerChecks = """
        CREATE TABLE LedgerChecks (
            Id bigint NOT NULL IDENTITY CONSTRAINT PK_LedgerChecks PRIMARY KEY,
            CheckedAt datetimeoffset NOT NULL,
            EntriesChecked bigint NOT NULL,
            LastEntryHash varbinary(32) NULL,
            BrokenSequence bigint NULL,
            Problem smallint NULL,
            CheckedById uniqueidentifier NULL
                CONSTRAINT FK_LedgerChecks_AspNetUsers_CheckedById REFERENCES AspNetUsers (Id),
            CONSTRAINT CK_LedgerChecks_Problem CHECK (
                ([Problem] IS NULL AND [BrokenSequence] IS NULL) OR ([Problem] IS NOT NULL AND [BrokenSequence] IS NOT NULL))
        ) WITH (LEDGER = ON (APPEND_ONLY = ON));
        """;

    public const string CreateAuditLogs = """
        CREATE TABLE AuditLogs (
            Id bigint NOT NULL IDENTITY CONSTRAINT PK_AuditLogs PRIMARY KEY,
            UserId uniqueidentifier NULL
                CONSTRAINT FK_AuditLogs_AspNetUsers_UserId REFERENCES AspNetUsers (Id),
            Action nvarchar(50) NOT NULL,
            EntityType nvarchar(100) NOT NULL,
            EntityId nvarchar(100) NULL,
            Details nvarchar(max) NULL,
            IpAddress nvarchar(45) NULL,
            OccurredAt datetimeoffset NOT NULL
        ) WITH (LEDGER = ON (APPEND_ONLY = ON));
        """;

    // S14: a published root never changes. Before it was written by the program, the table was an ordinary one.
    public const string CreateMerkleRoots = """
        CREATE TABLE MerkleRoots (
            Day date NOT NULL CONSTRAINT PK_MerkleRoots PRIMARY KEY,
            RootHash varbinary(32) NOT NULL,
            FirstSequence bigint NOT NULL,
            LastSequence bigint NOT NULL,
            EntryCount int NOT NULL,
            CreatedAt datetimeoffset NOT NULL,
            CONSTRAINT CK_MerkleRoots_Entries CHECK ([EntryCount] > 0 AND [LastSequence] - [FirstSequence] + 1 = [EntryCount]),
            CONSTRAINT CK_MerkleRoots_RootHash CHECK (DATALENGTH([RootHash]) = 32)
        ) WITH (LEDGER = ON (APPEND_ONLY = ON));
        """;

    // The application reads and writes rows; it cannot change tables, triggers or the migration history.
    // The role has no members here. The deployment adds the application's user to it.
    public const string CreateAppRole = $"""
        IF DATABASE_PRINCIPAL_ID('{AppRole}') IS NULL CREATE ROLE {AppRole};
        GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::dbo TO {AppRole};
        DENY INSERT, UPDATE, DELETE ON __EFMigrationsHistory TO {AppRole};
        """;

    // For the ledger check, which must see one moment while others approve. Cannot run inside a transaction.
    public const string AllowSnapshots = "ALTER DATABASE CURRENT SET ALLOW_SNAPSHOT_ISOLATION ON;";
}
