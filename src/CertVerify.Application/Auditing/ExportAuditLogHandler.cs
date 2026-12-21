namespace CertVerify.Application.Auditing;

/// <summary>US-24: the audit log as a file. Every export is written to the audit log itself, before the first row is read.</summary>
public sealed class ExportAuditLogHandler(IAuditLogReader reader, IAuditLog audit)
{
    /// <summary>The filter must be valid. The entries are read while the file is written, so a long log does not fill the memory.</summary>
    public async Task<IAsyncEnumerable<AuditLogItem>> HandleAsync(AuditLogFilter filter, CancellationToken cancellationToken = default)
    {
        await audit.WriteAsync(new AuditEntry(AuditActions.Export, AuditEntities.AuditLog, Details: filter), cancellationToken);
        return reader.ReadAllAsync(filter, cancellationToken);
    }
}
