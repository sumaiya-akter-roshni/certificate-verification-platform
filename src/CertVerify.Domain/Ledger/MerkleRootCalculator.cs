using System.Security.Cryptography;

namespace CertVerify.Domain.Ledger;

/// <summary>
/// Calculates a Merkle root from ledger entry hashes.
/// When a level has an odd number of hashes, the last hash is duplicated.
/// </summary>
public static class MerkleRootCalculator
{
    public static byte[] Calculate(IEnumerable<byte[]> entryHashes)
    {
        ArgumentNullException.ThrowIfNull(entryHashes);

        var level = entryHashes.Select(hash =>
        {
            ArgumentNullException.ThrowIfNull(hash);

            if (hash.Length != LedgerChain.HashLength)
            {
                throw new ArgumentException(
                    $"Each entry hash must be {LedgerChain.HashLength} bytes.");
            }

            return hash.ToArray();
        }).ToList();

        if (level.Count == 0)
        {
            throw new ArgumentException(
                "At least one entry hash is required.",
                nameof(entryHashes));
        }

        while (level.Count > 1)
        {
            var nextLevel = new List<byte[]>();

            for (var i = 0; i < level.Count; i += 2)
            {
                var left = level[i];
                var right = i + 1 < level.Count ? level[i + 1] : left;

                var combined = new byte[LedgerChain.HashLength * 2];

                left.CopyTo(combined, 0);
                right.CopyTo(combined, LedgerChain.HashLength);

                nextLevel.Add(SHA256.HashData(combined));
            }

            level = nextLevel;
        }

        return level[0];
    }
}