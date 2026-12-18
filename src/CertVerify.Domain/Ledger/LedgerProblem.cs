namespace CertVerify.Domain.Ledger;

/// <summary>Why a ledger check failed.</summary>
public enum LedgerProblem : short
{
    /// <summary>A sequence number is missing, or an issued or revoked certificate has no ledger entry.</summary>
    MissingEntry = 1,

    /// <summary>PreviousHash is not the hash of the entry before it.</summary>
    BrokenLink = 2,

    /// <summary>EntryHash does not match the entry's own content.</summary>
    ChangedEntry = 3,

    /// <summary>The entry does not agree with its certificate.</summary>
    CertificateMismatch = 4,

    /// <summary>The chain is consistent but differs from what an earlier healthy check saw.</summary>
    HistoryRewritten = 5,
}
