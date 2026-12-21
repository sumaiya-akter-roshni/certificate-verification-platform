namespace CertVerify.Application.Certificates;

public enum DraftStatus
{
    Done,
    Invalid,
    DuplicateRoll,
    NotFound,
    NotCreator,
    WrongStatus,
    VersionMismatch,
}

/// <summary>
/// The answer of every draft use case. <see cref="Errors"/> is keyed by camelCase field name
/// (as in the API's JSON), so the form can show each message next to its field.
/// <see cref="Version"/> is the row's version after the change, used as the ETag.
/// </summary>
public sealed record DraftResult(
    DraftStatus Status,
    Guid? Id = null,
    ulong? Version = null,
    IReadOnlyDictionary<string, string[]>? Errors = null,
    string? Message = null)
{
    public static DraftResult NotFound { get; } = new(DraftStatus.NotFound, Message: "This certificate does not exist.");

    public static DraftResult NotCreator { get; } =
        new(DraftStatus.NotCreator, Message: "Only the person who created this draft can change it.");

    public static DraftResult VersionMismatch { get; } =
        new(DraftStatus.VersionMismatch, Message: "Someone else saved this draft after you opened it. Reload to see the latest version.");
}
