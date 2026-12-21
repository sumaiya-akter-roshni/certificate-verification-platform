using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using CertVerify.Domain.Certificates;

namespace CertVerify.Domain.Ledger;

/// <summary>
/// The hash chain rule (ERD LEDGER_ENTRY). EntryHash is the SHA-256 of a format label, every other column and the hash
/// of the entry before, so no column of any entry can change unnoticed. Numbers are big-endian, text has its length in front.
/// The formats can never change once real certificates exist.
/// </summary>
public static class LedgerChain
{
    public const int HashLength = 32;

    /// <summary>PreviousHash of the very first entry.</summary>
    public static byte[] Genesis => new byte[HashLength];

    /// <summary>Makes the entry that follows <paramref name="last"/>, or the first one.</summary>
    public static LedgerEntry Next(LedgerEntry? last, LedgerEventType eventType, Guid certificateId, string certificateNo, byte[] payloadHash, DateTimeOffset createdAt)
    {
        var sequence = (last?.Sequence ?? 0) + 1;
        var previousHash = last?.EntryHash ?? Genesis;
        return new LedgerEntry
        {
            Sequence = sequence,
            EventType = eventType,
            CertificateId = certificateId,
            CertificateNo = certificateNo,
            PayloadHash = payloadHash,
            PreviousHash = previousHash,
            EntryHash = Hash(sequence, eventType, certificateId, certificateNo, createdAt, payloadHash, previousHash),
            CreatedAt = createdAt,
        };
    }

    /// <summary>What EntryHash must be for the other columns of this entry.</summary>
    public static byte[] EntryHash(LedgerEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return Hash(entry.Sequence, entry.EventType, entry.CertificateId, entry.CertificateNo, entry.CreatedAt, entry.PayloadHash, entry.PreviousHash);
    }

    /// <summary>PayloadHash of a Revoked entry: who revoked which certificate, when and why.</summary>
    public static byte[] RevocationHash(Revocation revocation)
    {
        ArgumentNullException.ThrowIfNull(revocation);
        using var content = new HashContent("DEB-REVOCATION-1"u8);
        content.Add(revocation.CertificateId);
        content.Add(revocation.RevokedById);
        content.Add(revocation.RevokedAt.UtcTicks);
        content.Add(revocation.Reason);
        return content.ToHash();
    }

    private static byte[] Hash(
        long sequence, LedgerEventType eventType, Guid certificateId, string certificateNo, DateTimeOffset createdAt, byte[] payloadHash, byte[] previousHash)
    {
        if (payloadHash.Length != HashLength || previousHash.Length != HashLength)
        {
            throw new ArgumentException($"Ledger hashes are {HashLength} bytes.");
        }

        using var content = new HashContent("DEB-LEDGER-1"u8);
        content.Add(sequence);
        content.Add((short)eventType);
        content.Add(certificateId);
        content.Add(certificateNo);
        content.Add(createdAt.UtcTicks);
        content.Add(payloadHash);
        content.Add(previousHash);
        return content.ToHash();
    }

    private sealed class HashContent : IDisposable
    {
        private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        public HashContent(ReadOnlySpan<byte> format) => _hash.AppendData(format);

        public void Add(long value)
        {
            Span<byte> bytes = stackalloc byte[sizeof(long)];
            BinaryPrimitives.WriteInt64BigEndian(bytes, value);
            _hash.AppendData(bytes);
        }

        public void Add(short value)
        {
            Span<byte> bytes = stackalloc byte[sizeof(short)];
            BinaryPrimitives.WriteInt16BigEndian(bytes, value);
            _hash.AppendData(bytes);
        }

        public void Add(Guid value) => _hash.AppendData(value.ToByteArray(bigEndian: true));

        public void Add(string value)
        {
            var bytes = Encoding.UTF8.GetBytes(value);
            Add(checked((short)bytes.Length));
            _hash.AppendData(bytes);
        }

        public void Add(byte[] value) => _hash.AppendData(value);

        public byte[] ToHash() => _hash.GetHashAndReset();

        public void Dispose() => _hash.Dispose();
    }
}
