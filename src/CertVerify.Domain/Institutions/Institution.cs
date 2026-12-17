namespace CertVerify.Domain.Institutions;

/// <summary>A school or college under the Board. Deactivated, never deleted.</summary>
public class Institution
{
    public Guid Id { get; set; }

    /// <summary>The Board's own institute code.</summary>
    public required string Eiin { get; set; }
    public required string Name { get; set; }
    public required string District { get; set; }
    public bool IsActive { get; set; } = true;
}
