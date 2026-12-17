using Microsoft.AspNetCore.Identity;

namespace CertVerify.Infrastructure.Identity;

/// <summary>A staff account. Lockout uses Identity's AccessFailedCount and LockoutEnd.</summary>
public class ApplicationUser : IdentityUser<Guid>
{
    public required string FullName { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
}
