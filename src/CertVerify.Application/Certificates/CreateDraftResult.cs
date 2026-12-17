namespace CertVerify.Application.Certificates;

public enum CreateDraftStatus
{
    Created,
    Invalid,
    DuplicateRoll,
}

/// <summary>
/// <see cref="Errors"/> is keyed by camelCase field name (as in the API's JSON), so the form can show each message next to its field.
/// </summary>
public sealed record CreateDraftResult(
    CreateDraftStatus Status,
    Guid? Id = null,
    IReadOnlyDictionary<string, string[]>? Errors = null,
    string? Message = null);
