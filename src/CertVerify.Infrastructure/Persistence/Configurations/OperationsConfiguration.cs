using CertVerify.Domain.Auditing;
using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;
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
        builder.Property(b => b.StoragePath).HasMaxLength(500);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(b => b.UploadedById).OnDelete(DeleteBehavior.Restrict);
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
        builder.HasIndex(e => e.EntryHash).IsUnique();
        builder.HasIndex(e => e.CertificateId);
        builder.HasOne<Certificate>().WithMany().HasForeignKey(e => e.CertificateId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class LedgerCheckConfiguration : IEntityTypeConfiguration<LedgerCheck>
{
    public void Configure(EntityTypeBuilder<LedgerCheck> builder)
    {
        builder.ToTable("LedgerChecks", table => table.HasCheckConstraint(
            "CK_LedgerChecks_Problem", "(\"Problem\" IS NULL) = (\"BrokenSequence\" IS NULL)"));
        builder.Ignore(c => c.IsHealthy);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.CheckedById).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class DailyMerkleRootConfiguration : IEntityTypeConfiguration<DailyMerkleRoot>
{
    public void Configure(EntityTypeBuilder<DailyMerkleRoot> builder)
    {
        builder.ToTable("MerkleRoots");
        builder.HasKey(r => r.Day);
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
        builder.Property(a => a.Details).HasColumnType("jsonb");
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
