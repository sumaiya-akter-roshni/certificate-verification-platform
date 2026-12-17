namespace CertVerify.Application.Common;

/// <summary>The database refused a save because a unique rule was broken, for example two users saving the same roll at once.</summary>
public sealed class UniqueConstraintException(string constraintName, Exception innerException)
    : Exception($"Unique constraint '{constraintName}' was violated.", innerException)
{
    public string ConstraintName { get; } = constraintName;
}
