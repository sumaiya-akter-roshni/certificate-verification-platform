using System.Formats.Asn1;
using System.Security.Cryptography;

namespace CertVerify.Infrastructure.Signing;

/// <summary>
/// Reads the Board's P-256 private key from PEM into its numbers, in managed code. On Windows a PKCS#8 import goes
/// through CngKey.Import, which needs the user profile; a shared IIS host does not load one ("The system cannot find
/// the file specified"). ECDsa.Create(parameters) makes an in-memory key and needs no profile.
/// </summary>
internal static class SigningKeyPem
{
    private const string P256Oid = "1.2.840.10045.3.1.7";
    private const string EcPublicKeyOid = "1.2.840.10045.2.1";
    private const string MustBeP256 = "Signing:PrivateKeyPem must be an ECDSA P-256 private key";

    private static readonly Asn1Tag Parameters = new(TagClass.ContextSpecific, 0, isConstructed: true);
    private static readonly Asn1Tag PublicKey = new(TagClass.ContextSpecific, 1, isConstructed: true);

    public static ECParameters ReadPrivateKey(string pem)
    {
        try
        {
            var fields = PemEncoding.Find(pem);
            var der = Convert.FromBase64String(pem[fields.Base64Data]);
            return pem[fields.Label] switch
            {
                "PRIVATE KEY" => FromPkcs8(der),
                "EC PRIVATE KEY" => FromEcPrivateKey(der, curveOid: null),
                _ => throw new InvalidOperationException($"{MustBeP256} (\"PRIVATE KEY\" or \"EC PRIVATE KEY\")."),
            };
        }
        catch (Exception error) when (error is ArgumentException or FormatException or AsnContentException)
        {
            // The message never repeats the text: it is a secret.
            throw new InvalidOperationException($"{MustBeP256} in PEM.", error);
        }
    }

    /// <summary>PrivateKeyInfo (RFC 5208): version, the algorithm with the curve, and the EC key inside.</summary>
    private static ECParameters FromPkcs8(byte[] der)
    {
        var info = new AsnReader(der, AsnEncodingRules.BER).ReadSequence();
        info.ReadInteger();
        var algorithm = info.ReadSequence();
        if (algorithm.ReadObjectIdentifier() != EcPublicKeyOid || !algorithm.HasData || algorithm.PeekTag() != Asn1Tag.ObjectIdentifier)
        {
            throw new InvalidOperationException($"{MustBeP256}.");
        }

        var curve = algorithm.ReadObjectIdentifier();
        return FromEcPrivateKey(info.ReadOctetString(), curve);
    }

    /// <summary>ECPrivateKey (RFC 5915): version, the private number, then the curve and the public point, both optional.</summary>
    private static ECParameters FromEcPrivateKey(byte[] der, string? curveOid)
    {
        var key = new AsnReader(der, AsnEncodingRules.BER).ReadSequence();
        key.ReadInteger();
        var d = key.ReadOctetString();
        string? innerCurve = null;
        byte[]? point = null;
        if (key.HasData && key.PeekTag().HasSameClassAndValue(Parameters))
        {
            innerCurve = key.ReadSequence(Parameters).ReadObjectIdentifier();
        }

        if (key.HasData && key.PeekTag().HasSameClassAndValue(PublicKey))
        {
            point = key.ReadSequence(PublicKey).ReadBitString(out _);
        }

        if ((curveOid ?? innerCurve) != P256Oid)
        {
            throw new InvalidOperationException($"{MustBeP256}.");
        }

        // An uncompressed point: 0x04, then X and Y of 32 bytes each.
        const int Size = 32;
        if (point is not { Length: 1 + 2 * Size } || point[0] != 0x04 || d.Length > Size)
        {
            throw new InvalidOperationException($"{MustBeP256} that holds its public key.");
        }

        var privateNumber = new byte[Size];
        d.CopyTo(privateNumber, Size - d.Length);
        return new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = privateNumber,
            Q = new ECPoint { X = point[1..(1 + Size)], Y = point[(1 + Size)..] },
        };
    }
}
