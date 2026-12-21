namespace CertVerify.Application.Common;

/// <summary>The database refused a save because a unique rule was broken, for example two users saving the same roll at once.</summary>
/// <param name="constraintName">A name from <see cref="UniqueRules"/>, or the index name for a rule no use case looks at.</param>
public sealed class UniqueConstraintException(string constraintName, Exception innerException)
    : Exception($"Unique constraint '{constraintName}' was violated.", innerException)
{
    public string ConstraintName { get; } = constraintName;
}

/// <summary>The unique rules a use case reacts to. Data Access knows which database index stands for which rule.</summary>
public static class UniqueRules
{
    /// <summary>R1: one certificate for each roll of an exam.</summary>
    public const string RollPerExam = "roll-per-exam";
}
