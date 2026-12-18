namespace CertVerify.Domain.Ledger;

/// <summary>The result of one check of the whole ledger (US-23). Rows are never changed or deleted.</summary>
public class LedgerCheck
{
    public long Id { get; init; }
    public DateTimeOffset CheckedAt { get; init; }

    /// <summary>Entries found good, counted from the first.</summary>
    public long EntriesChecked { get; init; }

    /// <summary>EntryHash of the last good entry; the next check must find it unchanged. Null for an empty ledger.</summary>
    public byte[]? LastEntryHash { get; init; }

    /// <summary>The first bad entry; null when healthy.</summary>
    public long? BrokenSequence { get; init; }

    public LedgerProblem? Problem { get; init; }

    /// <summary>Who pressed "Check now"; null for the daily job.</summary>
    public Guid? CheckedById { get; init; }

    public bool IsHealthy => Problem is null;
}
