namespace CertVerify.Application.Common;

/// <summary>The row changed (or was deleted) after it was read, so the save was refused.</summary>
public sealed class ConcurrencyConflictException(Exception innerException)
    : Exception("The record was changed by someone else.", innerException);
