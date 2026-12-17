using CertVerify.Domain.Exams;
using CertVerify.Domain.Institutions;
using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Identity;

namespace CertVerify.Infrastructure.Persistence;

/// <summary>
/// Rows every database starts with. IDs are fixed so the migration never changes.
/// The institutions are sample data for development and the demo.
/// </summary>
public static class SeedData
{
    public static IReadOnlyList<ApplicationRole> Roles { get; } =
    [
        Role("0b1f4c1e-5d7a-4c55-9a51-1a2b3c4d5e01", StaffRoles.SuperAdmin),
        Role("0b1f4c1e-5d7a-4c55-9a51-1a2b3c4d5e02", StaffRoles.Issuer),
        Role("0b1f4c1e-5d7a-4c55-9a51-1a2b3c4d5e03", StaffRoles.Approver),
        Role("0b1f4c1e-5d7a-4c55-9a51-1a2b3c4d5e04", StaffRoles.Auditor),
    ];

    public static IReadOnlyList<Exam> Exams { get; } =
    [
        Exam("6a0c2f9b-3e1d-4b7a-8c21-0f1e2d3c4b01", ExamType.Ssc, 2024),
        Exam("6a0c2f9b-3e1d-4b7a-8c21-0f1e2d3c4b02", ExamType.Hsc, 2024),
        Exam("6a0c2f9b-3e1d-4b7a-8c21-0f1e2d3c4b03", ExamType.Ssc, 2025),
        Exam("6a0c2f9b-3e1d-4b7a-8c21-0f1e2d3c4b04", ExamType.Hsc, 2025),
        Exam("6a0c2f9b-3e1d-4b7a-8c21-0f1e2d3c4b05", ExamType.Ssc, 2026),
        Exam("6a0c2f9b-3e1d-4b7a-8c21-0f1e2d3c4b06", ExamType.Hsc, 2026),
    ];

    public static IReadOnlyList<Institution> Institutions { get; } =
    [
        Institution("9d3e7a10-2b4c-4f6e-8a1b-3c5d7e9f1a01", "100001", "Sample Govt. High School", "Dhaka"),
        Institution("9d3e7a10-2b4c-4f6e-8a1b-3c5d7e9f1a02", "100002", "Sample Model College", "Dhaka"),
        Institution("9d3e7a10-2b4c-4f6e-8a1b-3c5d7e9f1a03", "100003", "Sample Girls' School and College", "Narayanganj"),
        Institution("9d3e7a10-2b4c-4f6e-8a1b-3c5d7e9f1a04", "100004", "Sample Ideal School", "Gazipur"),
    ];

    private static ApplicationRole Role(string id, string name) => new()
    {
        Id = Guid.Parse(id),
        Name = name,
        NormalizedName = name.ToUpperInvariant(),
        ConcurrencyStamp = id,
    };

    private static Exam Exam(string id, ExamType type, short year) => new()
    {
        Id = Guid.Parse(id),
        Type = type,
        Year = year,
        DisplayName = $"{type.ToString().ToUpperInvariant()} {year}",
    };

    private static Institution Institution(string id, string eiin, string name, string district) => new()
    {
        Id = Guid.Parse(id),
        Eiin = eiin,
        Name = name,
        District = district,
        IsActive = true,
    };
}
