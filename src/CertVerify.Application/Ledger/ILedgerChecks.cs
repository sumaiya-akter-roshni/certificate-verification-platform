using CertVerify.Domain.Ledger;

namespace CertVerify.Application.Ledger;

public interface ILedgerChecks
{
    /// <summary>Checks the whole ledger and saves the result.</summary>
    Task<LedgerCheck> RunAsync(Guid? checkedById, CancellationToken cancellationToken = default);

    /// <summary>The newest result; null when the ledger was never checked.</summary>
    Task<LedgerCheck?> LatestAsync(CancellationToken cancellationToken = default);

    /// <summary>The newest check that found no problem and had something to check; null when there is none.</summary>
    Task<LedgerCheck?> LatestHealthyAsync(CancellationToken cancellationToken = default);

    /// <summary>The hash of one entry; null when there is no such entry.</summary>
    Task<byte[]?> FindEntryHashAsync(long sequence, CancellationToken cancellationToken = default);
}
