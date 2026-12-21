using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Exams;
using CertVerify.Domain.Institutions;
using CertVerify.Domain.Signing;
using CertVerify.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CertVerify.Infrastructure.Persistence.Configurations;

internal sealed class CertificateConfiguration : IEntityTypeConfiguration<Certificate>
{
    /// <summary>The name EF Core gives this index anyway; written out because <see cref="SaveChangesExtensions"/> needs it.</summary>
    public const string RollPerExamIndex = "IX_Certificates_ExamId_RollNo";

    public void Configure(EntityTypeBuilder<Certificate> builder)
    {
        builder.ToTable("Certificates", table =>
        {
            // R2: maker-checker.
            table.HasCheckConstraint(
                "CK_Certificates_ApproverIsNotCreator",
                "[ApprovedById] IS NULL OR [ApprovedById] <> [CreatedById]");

            // R3: GPA range.
            table.HasCheckConstraint("CK_Certificates_GpaRange", "[Gpa] BETWEEN 0 AND 5");

            // R4: an issued or revoked certificate has a number and a signature.
            table.HasCheckConstraint(
                "CK_Certificates_IssuedHasSignature",
                "[Status] < 2 OR ([CertificateNo] IS NOT NULL AND [Signature] IS NOT NULL AND [SigningKeyId] IS NOT NULL)");

            // R5: written in DatabaseScripts. EF Core must know about it, or it saves in a way that tables with triggers refuse.
            table.HasTrigger(DatabaseScripts.CertificateGuard);
        });

        builder.Property(c => c.CertificateNo).HasMaxLength(20);
        // Compared byte by byte. The usual comparison of SQL Server takes "aB3" and "Ab3" for the same token.
        builder.Property(c => c.VerificationToken).HasMaxLength(64).UseCollation("Latin1_General_100_BIN2");
        builder.Property(c => c.RollNo).HasMaxLength(20);
        builder.Property(c => c.RegistrationNo).HasMaxLength(20);
        builder.Property(c => c.StudentName).HasMaxLength(150);
        builder.Property(c => c.FatherName).HasMaxLength(150);
        builder.Property(c => c.MotherName).HasMaxLength(150);
        builder.Property(c => c.RejectionReason).HasMaxLength(500);
        builder.Property(c => c.Gpa).HasPrecision(3, 2);
        builder.Property(c => c.RowVersion).IsRowVersion().HasConversion<byte[]>();

        builder.HasIndex(c => c.CertificateNo).IsUnique();
        builder.HasIndex(c => c.VerificationToken).IsUnique();
        builder.HasIndex(c => new { c.ExamId, c.RollNo }).IsUnique().HasDatabaseName(RollPerExamIndex); // R1
        builder.HasIndex(c => new { c.Status, c.CreatedAt });
        builder.HasIndex(c => c.BulkUploadId);

        builder.HasOne<Exam>().WithMany().HasForeignKey(c => c.ExamId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Institution>().WithMany().HasForeignKey(c => c.InstitutionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<BulkUpload>().WithMany().HasForeignKey(c => c.BulkUploadId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SigningKey>().WithMany().HasForeignKey(c => c.SigningKeyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.CreatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.ApprovedById).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CertificateNumberCounterConfiguration : IEntityTypeConfiguration<CertificateNumberCounter>
{
    public void Configure(EntityTypeBuilder<CertificateNumberCounter> builder)
    {
        builder.ToTable("CertificateNumberCounters");
        builder.HasKey(c => c.Year);
        builder.Property(c => c.Year).ValueGeneratedNever();
    }
}

internal sealed class RevocationConfiguration : IEntityTypeConfiguration<Revocation>
{
    public void Configure(EntityTypeBuilder<Revocation> builder)
    {
        builder.ToTable("Revocations");
        builder.Property(r => r.Reason).HasMaxLength(500);
        builder.HasIndex(r => r.CertificateId).IsUnique(); // R8

        builder.HasOne<Certificate>().WithMany().HasForeignKey(r => r.CertificateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.RevokedById).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SigningKeyConfiguration : IEntityTypeConfiguration<SigningKey>
{
    public void Configure(EntityTypeBuilder<SigningKey> builder)
    {
        builder.ToTable("SigningKeys");
        builder.Property(k => k.Kid).HasMaxLength(50);
        builder.Property(k => k.Algorithm).HasMaxLength(10);
        builder.Property(k => k.KeyVaultKeyRef).HasMaxLength(500);
        builder.HasIndex(k => k.Kid).IsUnique();

        // R7: only one active key.
        builder.HasIndex(k => k.Status)
            .IsUnique()
            .HasFilter("[Status] = 0")
            .HasDatabaseName("IX_SigningKeys_OneActive");
    }
}
