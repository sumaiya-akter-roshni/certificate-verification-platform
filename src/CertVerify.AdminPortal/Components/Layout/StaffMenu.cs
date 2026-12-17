using System.Security.Claims;

namespace CertVerify.AdminPortal.Components.Layout;

/// <summary>
/// The left menu by role (wireframe A2). Super Admin sees everything.
/// Hiding a link is only for convenience: the API checks the role on every call.
/// </summary>
public static class StaffMenu
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Issuer = "Issuer";
    public const string Approver = "Approver";
    public const string Auditor = "Auditor";

    public static IReadOnlyList<MenuItem> Items { get; } =
    [
        new("", "Dashboard", []),
        new("certificates", "Certificates", []),
        new("approvals", "Approval queue", [Approver]),
        new("bulk-upload", "Bulk upload", [Issuer]),
        new("audit-log", "Audit log", [Auditor]),
        new("users", "Users", [SuperAdmin]),
        new("signing-keys", "Signing keys", [SuperAdmin]),
    ];

    public static IEnumerable<MenuItem> For(ClaimsPrincipal user) =>
        Items.Where(item => item.Roles.Count == 0 || user.IsInRole(SuperAdmin) || item.Roles.Any(user.IsInRole));

    public static string DisplayName(string role) => role switch
    {
        SuperAdmin => "Super Admin",
        _ => role,
    };
}

public sealed record MenuItem(string Href, string Title, IReadOnlyList<string> Roles);
