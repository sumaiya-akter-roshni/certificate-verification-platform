namespace CertVerify.Application.Ledger;

/// <summary>Other entries were being written for too long. Nothing was saved, so trying again is safe.</summary>
public sealed class LedgerBusyException(Exception innerException)
    : Exception("The ledger is busy. Nothing was saved.", innerException);
