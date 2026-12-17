using CertVerify.Domain.Exams;
using CertVerify.Domain.Institutions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CertVerify.Infrastructure.Persistence.Configurations;

internal sealed class InstitutionConfiguration : IEntityTypeConfiguration<Institution>
{
    public void Configure(EntityTypeBuilder<Institution> builder)
    {
        builder.ToTable("Institutions");
        builder.Property(i => i.Eiin).HasMaxLength(10);
        builder.Property(i => i.Name).HasMaxLength(200);
        builder.Property(i => i.District).HasMaxLength(50);
        builder.HasIndex(i => i.Eiin).IsUnique();
        builder.HasData(SeedData.Institutions);
    }
}

internal sealed class ExamConfiguration : IEntityTypeConfiguration<Exam>
{
    public void Configure(EntityTypeBuilder<Exam> builder)
    {
        builder.ToTable("Exams");
        builder.Property(e => e.DisplayName).HasMaxLength(50);
        builder.HasIndex(e => new { e.Type, e.Year }).IsUnique();
        builder.HasData(SeedData.Exams);
    }
}
