using CertVerify.Domain.Ledger;

namespace CertVerify.Application.Ledger;

/// <summary>Tells every active Super Admin that the ledger is broken.</summary>
public interface ILedgerAlert
{
    Task SendAsync(LedgerCheck check, CancellationToken cancellationToken = default);
}
