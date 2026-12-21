using System.Security.Cryptography;
using CertVerify.Domain.Ledger;

namespace CertVerify.Domain.Tests.Ledger;

public class MerkleRootCalculatorTests
{
    [Fact]
    public void Single_entry_returns_the_same_hash()
    {
        var entryHash = SHA256.HashData("entry"u8);

        var root = MerkleRootCalculator.Calculate([entryHash]);

        Assert.Equal(entryHash, root);
    }

    [Fact]
    public void Two_entries_produce_SHA256_of_both_hashes()
    {
        var first = SHA256.HashData("first"u8);
        var second = SHA256.HashData("second"u8);

        var root = MerkleRootCalculator.Calculate([first, second]);

        Assert.Equal(
            SHA256.HashData([.. first, .. second]),
            root);
    }

    [Fact]
    public void Odd_number_of_entries_duplicates_the_last_hash()
    {
        var first = SHA256.HashData("first"u8);
        var second = SHA256.HashData("second"u8);
        var third = SHA256.HashData("third"u8);

        var secondLevel = SHA256.HashData([.. third, .. third]);
        var expectedRoot = SHA256.HashData(
            [.. SHA256.HashData([.. first, .. second]), .. secondLevel]);

        var root = MerkleRootCalculator.Calculate([first, second, third]);

        Assert.Equal(expectedRoot, root);
    }

    [Fact]
    public void Empty_entries_are_rejected()
    {
        Assert.Throws<ArgumentException>(
            () => MerkleRootCalculator.Calculate([]));
    }

    [Fact]
    public void Invalid_hash_length_is_rejected()
    {
        Assert.Throws<ArgumentException>(
            () => MerkleRootCalculator.Calculate([new byte[31]]));
    }
}