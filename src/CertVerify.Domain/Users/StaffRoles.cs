namespace CertVerify.Domain.Users;

/// <summary>The four staff roles. Verifiers never log in, so they have no role.</summary>
public static class StaffRoles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Issuer = "Issuer";
    public const string Approver = "Approver";
    public const string Auditor = "Auditor";

    public static IReadOnlyList<string> All { get; } = [SuperAdmin, Issuer, Approver, Auditor];
}
