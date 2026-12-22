using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.Signing;
using CertVerify.Infrastructure.Identity;
using CertVerify.Infrastructure.Persistence;

namespace CertVerify.Infrastructure.Tests.Support;

/// <summary>Builds rows with unique values, so tests can share one database.</summary>
internal static class TestData
{
    private static int _counter;

    public static Guid ExamId => SeedData.Exams[2].Id;
    public static Guid InstitutionId => SeedData.Institutions[0].Id;

    public static int Next() => Interlocked.Increment(ref _counter);

    /// <summary>A day no other test uses, for the key of MerkleRoots.</summary>
    public static DateOnly UniqueDay() => new DateOnly(2000, 1, 1).AddDays(Next());

    public static async Task<ApplicationUser> AddUserAsync(CertVerifyDbContext db)
    {
        var n = Next();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = $"user{n}@test.local",
            NormalizedUserName = $"USER{n}@TEST.LOCAL",
            Email = $"user{n}@test.local",
            NormalizedEmail = $"USER{n}@TEST.LOCAL",
            FullName = $"Test User {n}",
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public static Certificate Draft(Guid createdById) => new()
    {
        Id = Guid.NewGuid(),
        ExamId = ExamId,
        InstitutionId = InstitutionId,
        RollNo = $"R{Next()}",
        RegistrationNo = "REG-1",
        StudentName = "Test Student",
        FatherName = "Test Father",
        MotherName = "Test Mother",
        DateOfBirth = new DateOnly(2008, 1, 15),
        StudentGroup = StudentGroup.Science,
        Gpa = 4.50m,
        Status = CertificateStatus.Draft,
        CreatedById = createdById,
        CreatedAt = DateTimeOffset.UtcNow,
    };

    public static async Task<SigningKey> AddRetiredKeyAsync(CertVerifyDbContext db)
    {
        var key = RetiredKey();
        db.SigningKeys.Add(key);
        await db.SaveChangesAsync();
        return key;
    }

    public static SigningKey Key(SigningKeyStatus status) => new()
    {
        Id = Guid.NewGuid(),
        Kid = $"test-{Next()}",
        PublicKeyPem = "-----BEGIN PUBLIC KEY-----test-----END PUBLIC KEY-----",
        KeyVaultKeyRef = "file://test",
        Status = status,
        CreatedAt = DateTimeOffset.UtcNow,
    };

    public static SigningKey RetiredKey() => Key(SigningKeyStatus.Retired);

    /// <summary>Saves an issued certificate made by one user and approved by another.</summary>
    public static async Task<Certificate> AddIssuedAsync(CertVerifyDbContext db, string? token = null)
    {
        var maker = await AddUserAsync(db);
        var checker = await AddUserAsync(db);
        var key = await AddRetiredKeyAsync(db);

        var certificate = Draft(maker.Id);
        certificate.Status = CertificateStatus.Issued;
        certificate.CertificateNo = $"DEB-2025-{Next():D7}";
        certificate.VerificationToken = token ?? $"T{certificate.CertificateNo}";
        certificate.ApprovedById = checker.Id;
        certificate.SubmittedAt = DateTimeOffset.UtcNow;
        certificate.IssuedAt = DateTimeOffset.UtcNow;
        certificate.PrivateSalt = new byte[16];
        certificate.CanonicalHash = new byte[32];
        certificate.Signature = new byte[64];
        certificate.SigningKeyId = key.Id;

        db.Certificates.Add(certificate);
        await db.SaveChangesAsync();
        return certificate;
    }

    public static async Task<Guid> AddBulkUploadAsync(CertVerifyDbContext db, Guid uploadedById)
    {
        var upload = new BulkUpload { Id = Guid.NewGuid(), FileName = "a.csv", FileHash = [1], UploadedById = uploadedById };
        db.BulkUploads.Add(upload);
        await db.SaveChangesAsync();
        return upload.Id;
    }

    public static async Task<LedgerEntry> AddLedgerEntryAsync(CertVerifyDbContext db)
    {
        var certificate = await AddIssuedAsync(db);
        var entry = new LedgerEntry
        {
            Sequence = Next(),
            EventType = LedgerEventType.Issued,
            CertificateId = certificate.Id,
            CertificateNo = certificate.CertificateNo!,
            PayloadHash = Guid.NewGuid().ToByteArray(),
            PreviousHash = new byte[32],
            EntryHash = Guid.NewGuid().ToByteArray(),
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.LedgerEntries.Add(entry);
        await db.SaveChangesAsync();
        return entry;
    }
}
