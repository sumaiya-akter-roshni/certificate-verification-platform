using CertVerify.Domain.Auditing;
using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Exams;
using CertVerify.Domain.Institutions;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.VerificationLogs;
using CertVerify.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CertVerify.Infrastructure.Persistence.Configurations;

internal sealed class BulkUploadConfiguration : IEntityTypeConfiguration<BulkUpload>
{
    public void Configure(EntityTypeBuilder<BulkUpload> builder)
    {
        builder.ToTable("BulkUploads");
        builder.Property(b => b.FileName).HasMaxLength(260);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(b => b.UploadedById).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>The columns have the sizes of <see cref="CertificateConfiguration"/>, so every row kept here fits a certificate.</summary>
internal sealed class BulkUploadRowConfiguration : IEntityTypeConfiguration<BulkUploadRow>
{
    public void Configure(EntityTypeBuilder<BulkUploadRow> builder)
    {
        builder.ToTable("BulkUploadRows", table => table.HasCheckConstraint("CK_BulkUploadRows_GpaRange", "[Gpa] BETWEEN 0 AND 5"));
        builder.HasKey(r => new { r.BulkUploadId, r.RowNumber });
        builder.Property(r => r.RollNo).HasMaxLength(20);
        builder.Property(r => r.RegistrationNo).HasMaxLength(20);
        builder.Property(r => r.StudentName).HasMaxLength(150);
        builder.Property(r => r.FatherName).HasMaxLength(150);
        builder.Property(r => r.MotherName).HasMaxLength(150);
        builder.Property(r => r.Gpa).HasPrecision(3, 2);
        builder.HasOne<BulkUpload>().WithMany().HasForeignKey(r => r.BulkUploadId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Exam>().WithMany().HasForeignKey(r => r.ExamId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Institution>().WithMany().HasForeignKey(r => r.InstitutionId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BulkUploadRowErrorConfiguration : IEntityTypeConfiguration<BulkUploadRowError>
{
    public void Configure(EntityTypeBuilder<BulkUploadRowError> builder)
    {
        builder.ToTable("BulkUploadRowErrors");
        builder.Property(e => e.ColumnName).HasMaxLength(100);
        builder.Property(e => e.Message).HasMaxLength(500);
        builder.HasOne<BulkUpload>().WithMany().HasForeignKey(e => e.BulkUploadId).OnDelete(DeleteBehavior.Cascade);

        // The preview pages through the reasons of one upload by row.
        builder.HasIndex(e => new { e.BulkUploadId, e.RowNumber });
    }
}

internal sealed class BatchApprovalConfiguration : IEntityTypeConfiguration<BatchApproval>
{
    public void Configure(EntityTypeBuilder<BatchApproval> builder)
    {
        builder.ToTable("BatchApprovals");
        builder.HasOne<BulkUpload>().WithMany().HasForeignKey(a => a.BulkUploadId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.ApproverId).OnDelete(DeleteBehavior.Restrict);

        // One "approve all" at a time for an upload; the list shows the newest one.
        builder.HasIndex(a => a.BulkUploadId).IsUnique().HasFilter("[Status] = 0").HasDatabaseName("IX_BatchApprovals_OneRunning");
        builder.HasIndex(a => new { a.BulkUploadId, a.StartedAt });
    }
}

internal sealed class LedgerEntryConfiguration : IEntityTypeConfiguration<LedgerEntry>
{
    public void Configure(EntityTypeBuilder<LedgerEntry> builder)
    {
        builder.ToTable("LedgerEntries");
        builder.HasKey(e => e.Sequence);
        builder.Property(e => e.Sequence).ValueGeneratedNever();
        builder.Property(e => e.CertificateNo).HasMaxLength(20);
        builder.Property(e => e.PayloadHash).HasMaxLength(LedgerChain.HashLength);
        builder.Property(e => e.PreviousHash).HasMaxLength(LedgerChain.HashLength);
        builder.Property(e => e.EntryHash).HasMaxLength(LedgerChain.HashLength);
        builder.HasIndex(e => e.EntryHash).IsUnique();

        // A certificate is issued once and revoked once.
        builder.HasIndex(e => new { e.CertificateId, e.EventType }).IsUnique();
        builder.HasOne<Certificate>().WithMany().HasForeignKey(e => e.CertificateId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class LedgerCheckConfiguration : IEntityTypeConfiguration<LedgerCheck>
{
    public void Configure(EntityTypeBuilder<LedgerCheck> builder)
    {
        builder.ToTable("LedgerChecks", table => table.HasCheckConstraint(
            "CK_LedgerChecks_Problem",
            "([Problem] IS NULL AND [BrokenSequence] IS NULL) OR ([Problem] IS NOT NULL AND [BrokenSequence] IS NOT NULL)"));
        builder.Ignore(c => c.IsHealthy);
        builder.Property(c => c.LastEntryHash).HasMaxLength(LedgerChain.HashLength);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.CheckedById).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class DailyMerkleRootConfiguration : IEntityTypeConfiguration<DailyMerkleRoot>
{
    public void Configure(EntityTypeBuilder<DailyMerkleRoot> builder)
    {
        builder.ToTable("MerkleRoots", table =>
        {
            table.HasCheckConstraint("CK_MerkleRoots_Entries", "[EntryCount] > 0 AND [LastSequence] - [FirstSequence] + 1 = [EntryCount]");
            table.HasCheckConstraint("CK_MerkleRoots_RootHash", $"DATALENGTH([RootHash]) = {LedgerChain.HashLength}");
        });
        builder.HasKey(r => r.Day);
        builder.Property(r => r.RootHash).HasMaxLength(LedgerChain.HashLength);
    }
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.Property(a => a.Action).HasMaxLength(50);
        builder.Property(a => a.EntityType).HasMaxLength(100);
        builder.Property(a => a.EntityId).HasMaxLength(100);
        builder.HasIndex(a => new { a.UserId, a.OccurredAt });
        builder.HasIndex(a => new { a.EntityType, a.EntityId });
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class VerificationLogConfiguration : IEntityTypeConfiguration<VerificationLog>
{
    public void Configure(EntityTypeBuilder<VerificationLog> builder)
    {
        builder.ToTable("VerificationLogs");
        builder.HasIndex(v => v.VerifiedAt);
        builder.HasOne<Certificate>().WithMany().HasForeignKey(v => v.CertificateId).OnDelete(DeleteBehavior.Restrict);
    }
}
