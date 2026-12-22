namespace CertVerify.Application.Auditing;

/// <summary>Writes staff actions to the audit log.</summary>
public interface IAuditLog
{
    /// <summary>
    /// Adds the entry with the current user, IP address and time, then saves.
    /// Changes already made in the same request are saved in the same transaction,
    /// so the action and its audit row are stored together or not at all.
    /// </summary>
    Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds many entries in one command, in the transaction that is open, without saving anything else. For the
    /// drafts of a bulk import, which would otherwise take one command each.
    /// </summary>
    Task WriteManyAsync(IReadOnlyList<AuditEntry> entries, CancellationToken cancellationToken = default);
}
