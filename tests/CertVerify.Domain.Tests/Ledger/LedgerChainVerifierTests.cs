using System.Security.Cryptography;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Ledger;

namespace CertVerify.Domain.Tests.Ledger;

public class LedgerChainVerifierTests
{
    private static byte[] Hash(int n) => SHA256.HashData([(byte)n]);

    private static LedgerCertificate Certificate(int n, CertificateStatus status = CertificateStatus.Issued) => new($"DEB-2026-{n:D7}", Hash(n), status);

    private static LedgerEntry Entry(int n, byte[] previous, LedgerEventType type = LedgerEventType.Issued, byte[]? payload = null, byte[]? entryHash = null, string? number = null) => new()
    {
        Sequence = n,
        EventType = type,
        CertificateNo = number ?? $"DEB-2026-{n:D7}",
        PayloadHash = payload ?? Hash(n),
        PreviousHash = previous,
        EntryHash = entryHash ?? LedgerChain.EntryHash(payload ?? Hash(n), previous),
    };

    private static List<LedgerEntry> Chain(int length)
    {
        var entries = new List<LedgerEntry>();
        for (var n = 1; n <= length; n++)
        {
            entries.Add(Entry(n, n == 1 ? LedgerChain.Genesis : entries[^1].EntryHash));
        }
        return entries;
    }

    private static LedgerChainVerifier Run(IEnumerable<LedgerEntry> entries, LedgerChainVerifier? verifier = null, bool certificateWithoutEntry = false)
    {
        verifier ??= new LedgerChainVerifier();
        foreach (var entry in entries)
        {
            if (!verifier.Accept(entry, Certificate((int)entry.Sequence)))
            {
                return verifier;
            }
        }
        verifier.Finish(certificateWithoutEntry);
        return verifier;
    }

    private static void AssertBroken(LedgerChainVerifier result, long sequence, LedgerProblem problem)
    {
        Assert.Equal(problem, result.Problem);
        Assert.Equal(sequence, result.BrokenSequence);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    public void An_untouched_chain_is_healthy(int length)
    {
        var chain = Chain(length);

        var result = Run(chain);

        Assert.Null(result.Problem);
        Assert.Null(result.BrokenSequence);
        Assert.Equal(length, result.EntriesChecked);
        Assert.Equal(chain.LastOrDefault()?.EntryHash, result.LastEntryHash);
    }

    [Fact]
    public void A_changed_payload_hash_breaks_at_that_entry()
    {
        var chain = Chain(4);
        chain[1] = Entry(2, chain[0].EntryHash, payload: Hash(99), entryHash: chain[1].EntryHash);

        AssertBroken(Run(chain), 2, LedgerProblem.ChangedEntry);
    }

    [Fact]
    public void A_payload_hash_of_the_wrong_length_is_a_changed_entry_not_a_crash()
    {
        var chain = Chain(2);
        chain[1] = Entry(2, chain[0].EntryHash, payload: new byte[5], entryHash: chain[1].EntryHash);

        AssertBroken(Run(chain), 2, LedgerProblem.ChangedEntry);
    }

    [Fact]
    public void Recomputing_only_the_changed_entry_breaks_the_next_link()
    {
        var chain = Chain(4);
        chain[1] = Entry(2, chain[0].EntryHash, payload: Hash(99));
        var verifier = new LedgerChainVerifier();

        verifier.Accept(chain[0], Certificate(1));
        verifier.Accept(chain[1], new LedgerCertificate(chain[1].CertificateNo, Hash(99), CertificateStatus.Issued));
        verifier.Accept(chain[2], Certificate(3));

        AssertBroken(verifier, 3, LedgerProblem.BrokenLink);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 3)]
    public void A_removed_entry_is_missing(int index, long expected)
    {
        var chain = Chain(5);
        chain.RemoveAt(index);

        AssertBroken(Run(chain), expected, LedgerProblem.MissingEntry);
    }

    [Fact]
    public void An_entry_that_disagrees_with_its_certificate_is_a_mismatch()
    {
        var otherPayload = Entry(1, LedgerChain.Genesis, payload: Hash(99));
        var otherNumber = Entry(1, LedgerChain.Genesis, number: "DEB-2026-9999999");
        var revokedButStillIssued = Entry(1, LedgerChain.Genesis, LedgerEventType.Revoked);

        AssertBroken(Run([otherPayload]), 1, LedgerProblem.CertificateMismatch);
        AssertBroken(Run([otherNumber]), 1, LedgerProblem.CertificateMismatch);
        AssertBroken(Run([revokedButStillIssued]), 1, LedgerProblem.CertificateMismatch);
    }

    [Fact]
    public void Issue_then_revoke_of_one_certificate_is_healthy()
    {
        var issued = Entry(1, LedgerChain.Genesis);
        var revoked = Entry(2, issued.EntryHash, LedgerEventType.Revoked, number: issued.CertificateNo);
        var certificate = Certificate(1, CertificateStatus.Revoked);
        var verifier = new LedgerChainVerifier();

        Assert.True(verifier.Accept(issued, certificate));
        Assert.True(verifier.Accept(revoked, certificate));
        verifier.Finish(certificateWithoutEntry: false);

        Assert.Null(verifier.Problem);
    }

    [Fact]
    public void Entries_cut_off_the_end_are_noticed_from_the_last_healthy_check()
    {
        var chain = Chain(5);

        AssertBroken(Run(chain.Take(3), new LedgerChainVerifier(5, chain[4].EntryHash)), 4, LedgerProblem.MissingEntry);
    }

    [Fact]
    public void Entries_cut_off_the_end_are_noticed_from_a_certificate_without_an_entry()
    {
        AssertBroken(Run(Chain(3), certificateWithoutEntry: true), 4, LedgerProblem.MissingEntry);
    }

    [Fact]
    public void A_fully_recomputed_chain_differs_from_the_last_healthy_check()
    {
        var chain = Chain(5);

        AssertBroken(Run(chain, new LedgerChainVerifier(3, Hash(77))), 3, LedgerProblem.HistoryRewritten);
        Assert.Null(Run(chain, new LedgerChainVerifier(3, chain[2].EntryHash)).Problem);
    }
}
