using CertVerify.Domain.Ledger;

namespace CertVerify.Application.Ledger;

public interface ILedgerChecks
{
    /// <summary>Checks the whole ledger and saves the result.</summary>
    Task<LedgerCheck> RunAsync(Guid? checkedById, CancellationToken cancellationToken = default);

    /// <summary>The newest result; null when the ledger was never checked.</summary>
    Task<LedgerCheck?> LatestAsync(CancellationToken cancellationToken = default);
}
