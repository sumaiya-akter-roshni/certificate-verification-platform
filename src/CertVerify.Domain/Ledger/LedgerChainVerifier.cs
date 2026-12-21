namespace CertVerify.Domain.Ledger;

/// <summary>
/// Re-computes the chain entry by entry, in sequence order, and stops at the first problem.
/// <paramref name="knownSequence"/> and <paramref name="knownHash"/> come from an earlier healthy check: without them,
/// someone who re-computes every hash after a change would not be noticed.
/// </summary>
public sealed class LedgerChainVerifier(long knownSequence = 0, byte[]? knownHash = null)
{
    public long EntriesChecked { get; private set; }

    public byte[]? LastEntryHash { get; private set; }

    public LedgerProblem? Problem { get; private set; }

    public long? BrokenSequence => Problem is null ? null : EntriesChecked + 1;

    /// <summary>False when the entry is bad: the check is over.</summary>
    public bool Accept(LedgerEntry entry, LedgerCertificate? certificate)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (Problem is not null)
        {
            return false;
        }

        Problem = FindProblem(entry, certificate);
        if (Problem is not null)
        {
            return false;
        }

        EntriesChecked = entry.Sequence;
        LastEntryHash = entry.EntryHash;
        return true;
    }

    /// <summary>Call after the last entry: finds entries cut off the end, which leave the rest of the chain intact.</summary>
    public void Finish(bool certificateWithoutEntry)
    {
        if (Problem is null && (EntriesChecked < knownSequence || certificateWithoutEntry))
        {
            Problem = LedgerProblem.MissingEntry;
        }
    }

    private LedgerProblem? FindProblem(LedgerEntry entry, LedgerCertificate? certificate)
    {
        if (entry.Sequence != EntriesChecked + 1)
        {
            return LedgerProblem.MissingEntry;
        }
        var previous = LastEntryHash ?? LedgerChain.Genesis;
        if (!Same(entry.PreviousHash, previous))
        {
            return LedgerProblem.BrokenLink;
        }
        if (entry.PayloadHash.Length != LedgerChain.HashLength || !Same(entry.EntryHash, LedgerChain.EntryHash(entry.PayloadHash, previous)))
        {
            return LedgerProblem.ChangedEntry;
        }
        if (certificate is null || !certificate.AgreesWith(entry))
        {
            return LedgerProblem.CertificateMismatch;
        }
        return entry.Sequence == knownSequence && !Same(entry.EntryHash, knownHash) ? LedgerProblem.HistoryRewritten : null;
    }

    private static bool Same(byte[] a, byte[]? b) => b is not null && a.AsSpan().SequenceEqual(b);
}
