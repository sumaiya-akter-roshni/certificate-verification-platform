using CertVerify.Domain.Auditing;
using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Exams;
using CertVerify.Domain.Institutions;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.Signing;
using CertVerify.Domain.VerificationLogs;
using CertVerify.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Persistence;

public class CertVerifyDbContext(DbContextOptions<CertVerifyDbContext> options)
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>(options)
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Institution> Institutions => Set<Institution>();
    public DbSet<Exam> Exams => Set<Exam>();
    public DbSet<Certificate> Certificates => Set<Certificate>();
    public DbSet<CertificateNumberCounter> CertificateNumberCounters => Set<CertificateNumberCounter>();
    public DbSet<SigningKey> SigningKeys => Set<SigningKey>();
    public DbSet<Revocation> Revocations => Set<Revocation>();
    public DbSet<BulkUpload> BulkUploads => Set<BulkUpload>();
    public DbSet<BulkUploadRowError> BulkUploadRowErrors => Set<BulkUploadRowError>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();
    public DbSet<LedgerCheck> LedgerChecks => Set<LedgerCheck>();
    public DbSet<DailyMerkleRoot> MerkleRoots => Set<DailyMerkleRoot>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<VerificationLog> VerificationLogs => Set<VerificationLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(CertVerifyDbContext).Assembly);
    }
}
