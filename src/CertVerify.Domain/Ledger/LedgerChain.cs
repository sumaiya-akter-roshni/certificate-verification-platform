using System.Security.Cryptography;

namespace CertVerify.Domain.Ledger;

/// <summary>The hash chain rule (ERD LEDGER_ENTRY): EntryHash = SHA-256(PayloadHash ‖ PreviousHash).</summary>
public static class LedgerChain
{
    public const int HashLength = 32;

    /// <summary>PreviousHash of the very first entry.</summary>
    public static byte[] Genesis => new byte[HashLength];

    public static byte[] EntryHash(ReadOnlySpan<byte> payloadHash, ReadOnlySpan<byte> previousHash)
    {
        if (payloadHash.Length != HashLength || previousHash.Length != HashLength)
        {
            throw new ArgumentException($"Ledger hashes are {HashLength} bytes.");
        }

        Span<byte> joined = stackalloc byte[HashLength * 2];
        payloadHash.CopyTo(joined);
        previousHash.CopyTo(joined[HashLength..]);
        return SHA256.HashData(joined);
    }
}
