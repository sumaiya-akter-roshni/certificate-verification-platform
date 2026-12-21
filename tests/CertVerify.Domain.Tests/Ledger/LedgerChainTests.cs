using System.Security.Cryptography;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Ledger;

namespace CertVerify.Domain.Tests.Ledger;

public class LedgerChainTests
{
    private static readonly Guid Certificate = Guid.Parse("00112233-4455-6677-8899-aabbccddeeff");
    private static readonly DateTimeOffset At = new(2026, 12, 22, 4, 30, 15, 123, TimeSpan.Zero);

    private static LedgerEntry Entry(byte[]? previous = null) => new()
    {
        Sequence = 7,
        EventType = LedgerEventType.Issued,
        CertificateId = Certificate,
        CertificateNo = "DEB-2026-0000007",
        PayloadHash = SHA256.HashData("payload"u8),
        PreviousHash = previous ?? LedgerChain.Genesis,
        EntryHash = [],
        CreatedAt = At,
    };

    /// <summary>The format in docs/02_Database_Design_ERD.md. It can never change once real certificates exist.</summary>
    [Fact]
    public void Entry_hash_covers_every_column_in_the_documented_order()
    {
        var ticks = At.UtcTicks;
        byte[] bytes =
        [
            .. "DEB-LEDGER-1"u8,
            0, 0, 0, 0, 0, 0, 0, 7,
            0, 1,
            0x00, 0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77, 0x88, 0x99, 0xaa, 0xbb, 0xcc, 0xdd, 0xee, 0xff,
            0, 16, .. "DEB-2026-0000007"u8,
            .. Enumerable.Range(0, 8).Select(i => (byte)(ticks >> (56 - (8 * i)))),
            .. SHA256.HashData("payload"u8),
            .. new byte[32],
        ];

        Assert.Equal(SHA256.HashData(bytes), LedgerChain.EntryHash(Entry()));
    }

    [Fact]
    public void Changing_any_column_changes_the_hash()
    {
        var hash = LedgerChain.EntryHash(Entry());
        LedgerEntry[] changed =
        [
            new() { Sequence = 8, EventType = LedgerEventType.Issued, CertificateId = Certificate, CertificateNo = "DEB-2026-0000007", PayloadHash = Entry().PayloadHash, PreviousHash = LedgerChain.Genesis, EntryHash = [], CreatedAt = At },
            new() { Sequence = 7, EventType = LedgerEventType.Revoked, CertificateId = Certificate, CertificateNo = "DEB-2026-0000007", PayloadHash = Entry().PayloadHash, PreviousHash = LedgerChain.Genesis, EntryHash = [], CreatedAt = At },
            new() { Sequence = 7, EventType = LedgerEventType.Issued, CertificateId = Guid.NewGuid(), CertificateNo = "DEB-2026-0000007", PayloadHash = Entry().PayloadHash, PreviousHash = LedgerChain.Genesis, EntryHash = [], CreatedAt = At },
            new() { Sequence = 7, EventType = LedgerEventType.Issued, CertificateId = Certificate, CertificateNo = "DEB-2026-0000008", PayloadHash = Entry().PayloadHash, PreviousHash = LedgerChain.Genesis, EntryHash = [], CreatedAt = At },
            new() { Sequence = 7, EventType = LedgerEventType.Issued, CertificateId = Certificate, CertificateNo = "DEB-2026-0000007", PayloadHash = SHA256.HashData("other"u8), PreviousHash = LedgerChain.Genesis, EntryHash = [], CreatedAt = At },
            new() { Sequence = 7, EventType = LedgerEventType.Issued, CertificateId = Certificate, CertificateNo = "DEB-2026-0000007", PayloadHash = Entry().PayloadHash, PreviousHash = SHA256.HashData("other"u8), EntryHash = [], CreatedAt = At },
            new() { Sequence = 7, EventType = LedgerEventType.Issued, CertificateId = Certificate, CertificateNo = "DEB-2026-0000007", PayloadHash = Entry().PayloadHash, PreviousHash = LedgerChain.Genesis, EntryHash = [], CreatedAt = At.AddTicks(1) },
        ];

        Assert.All(changed, entry => Assert.NotEqual(hash, LedgerChain.EntryHash(entry)));
        // Sequence, type, certificate, number, payload, previous hash, time. EntryHash is the result itself.
        Assert.Equal(typeof(LedgerEntry).GetProperties().Length - 1, changed.Length);
    }

    [Fact]
    public void The_same_moment_in_another_time_zone_gives_the_same_hash()
    {
        var first = LedgerChain.Next(null, LedgerEventType.Issued, Certificate, "DEB-2026-0000001", new byte[32], At);
        var same = LedgerChain.Next(null, LedgerEventType.Issued, Certificate, "DEB-2026-0000001", new byte[32], At.ToOffset(TimeSpan.FromHours(6)));

        Assert.Equal(first.EntryHash, same.EntryHash);
    }

    [Fact]
    public void The_next_entry_continues_the_chain()
    {
        var first = LedgerChain.Next(null, LedgerEventType.Issued, Certificate, "DEB-2026-0000001", new byte[32], At);
        var second = LedgerChain.Next(first, LedgerEventType.Revoked, Certificate, "DEB-2026-0000001", new byte[32], At);

        Assert.Equal((1, 2), (first.Sequence, second.Sequence));
        Assert.Equal(LedgerChain.Genesis, first.PreviousHash);
        Assert.Equal(first.EntryHash, second.PreviousHash);
        Assert.Equal(LedgerChain.EntryHash(second), second.EntryHash);
    }

    [Fact]
    public void Hashes_of_the_wrong_length_are_refused()
    {
        Assert.Throws<ArgumentException>(() => LedgerChain.EntryHash(Entry(previous: new byte[31])));
    }

    [Fact]
    public void Changing_any_column_of_a_revocation_changes_its_hash()
    {
        var by = Guid.NewGuid();
        Revocation Row(Guid? certificate = null, string reason = "Wrong name", Guid? revokedBy = null, DateTimeOffset? at = null) =>
            new() { Id = Guid.NewGuid(), CertificateId = certificate ?? Certificate, Reason = reason, RevokedById = revokedBy ?? by, RevokedAt = at ?? At };

        var hash = LedgerChain.RevocationHash(Row());

        Assert.Equal(hash, LedgerChain.RevocationHash(Row()));
        Assert.NotEqual(hash, LedgerChain.RevocationHash(Row(certificate: Guid.NewGuid())));
        Assert.NotEqual(hash, LedgerChain.RevocationHash(Row(reason: "wrong name")));
        Assert.NotEqual(hash, LedgerChain.RevocationHash(Row(revokedBy: Guid.NewGuid())));
        Assert.NotEqual(hash, LedgerChain.RevocationHash(Row(at: At.AddDays(1))));
    }
}
