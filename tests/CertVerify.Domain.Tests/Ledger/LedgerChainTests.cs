using System.Security.Cryptography;
using CertVerify.Domain.Ledger;

namespace CertVerify.Domain.Tests.Ledger;

public class LedgerChainTests
{
    [Fact]
    public void Entry_hash_is_SHA256_of_payload_hash_then_previous_hash()
    {
        var payload = SHA256.HashData("payload"u8);

        var hash = LedgerChain.EntryHash(payload, LedgerChain.Genesis);

        Assert.Equal(SHA256.HashData([.. payload, .. new byte[32]]), hash);
    }

    [Fact]
    public void Changing_an_earlier_entry_changes_every_later_hash()
    {
        var first = LedgerChain.EntryHash(SHA256.HashData("a"u8), LedgerChain.Genesis);
        var changedFirst = LedgerChain.EntryHash(SHA256.HashData("A"u8), LedgerChain.Genesis);
        var payload = SHA256.HashData("b"u8);

        Assert.NotEqual(LedgerChain.EntryHash(payload, first), LedgerChain.EntryHash(payload, changedFirst));
    }

    [Fact]
    public void Hashes_of_the_wrong_length_are_refused()
    {
        Assert.Throws<ArgumentException>(() => LedgerChain.EntryHash(new byte[31], LedgerChain.Genesis));
    }
}
