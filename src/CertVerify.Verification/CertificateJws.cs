using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace CertVerify.Verification;

public enum SignatureCheck
{
    /// <summary>The signature matches the payload and a known key.</summary>
    Valid,

    /// <summary>Not a certificate JWS at all (step 1 of the check order: Invalid).</summary>
    Unreadable,

    /// <summary>Readable, but the key is unknown or the signature does not match (step 2: Tampered).</summary>
    BadSignature,
}

public sealed record JwsCheckResult(SignatureCheck Result, string? Kid = null, CertificatePayload? Payload = null);

/// <summary>
/// The compact JWS in the QR (docs/05_API_Design.md 4.2): ES256 (ECDSA P-256 + SHA-256),
/// header <c>{"alg":"ES256","kid":…,"typ":"deb-cert+jws"}</c>, signature as the 64 bytes R‖S.
/// </summary>
public static class CertificateJws
{
    public const string Algorithm = "ES256";
    public const string Type = "deb-cert+jws";
    public const int SignatureLength = 64;

    /// <summary>The text that is signed: base64url(header) "." base64url(payload).</summary>
    public static string SigningInput(string kid, ReadOnlySpan<byte> canonicalPayload)
    {
        var header = CanonicalJson.Serialize(new Dictionary<string, object> { ["alg"] = Algorithm, ["kid"] = kid, ["typ"] = Type });
        return Base64Url.EncodeToString(header) + "." + Base64Url.EncodeToString(canonicalPayload);
    }

    /// <summary>What the signer signs: SHA-256 of the signing input.</summary>
    public static byte[] Digest(string signingInput) => SHA256.HashData(Encoding.ASCII.GetBytes(signingInput));

    public static string Compact(string signingInput, ReadOnlySpan<byte> signature)
    {
        if (signature.Length != SignatureLength)
        {
            throw new ArgumentException($"An ES256 signature is {SignatureLength} bytes.", nameof(signature));
        }
        return signingInput + "." + Base64Url.EncodeToString(signature);
    }

    /// <summary>Checks a compact JWS. <paramref name="findKey"/> returns the public key for a kid, or null if unknown.</summary>
    /// <summary>The key ID in the header, without checking anything else; null when it cannot be read. Lets callers load the key first.</summary>
    public static string? PeekKid(string? compact)
    {
        var parts = compact?.Split('.');
        return parts is { Length: 3 } && TryDecode(parts[0], out var headerBytes) ? ReadKid(headerBytes) : null;
    }

    public static JwsCheckResult Verify(string? compact, Func<string, ECDsa?> findKey)
    {
        ArgumentNullException.ThrowIfNull(findKey);

        var parts = compact?.Split('.');
        if (parts is not { Length: 3 } || !TryDecode(parts[0], out var headerBytes) || !TryDecode(parts[1], out var payloadBytes) || !TryDecode(parts[2], out var signature))
        {
            return new(SignatureCheck.Unreadable);
        }

        var kid = ReadKid(headerBytes);
        var payload = CertificatePayload.TryParse(payloadBytes);
        if (kid is null || payload is null)
        {
            return new(SignatureCheck.Unreadable);
        }

        var key = findKey(kid);
        var signingInput = parts[0] + "." + parts[1];
        var valid = key is not null
            && signature.Length == SignatureLength
            && key.VerifyHash(Digest(signingInput), signature, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return new(valid ? SignatureCheck.Valid : SignatureCheck.BadSignature, kid, payload);
    }

    private static string? ReadKid(byte[] header)
    {
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(header);
            var root = document.RootElement;
            return root.TryGetProperty("alg", out var alg) && alg.GetString() == Algorithm
                && root.TryGetProperty("kid", out var kid) && kid.GetString() is { Length: > 0 } value
                ? value
                : null;
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static bool TryDecode(string part, out byte[] bytes)
    {
        bytes = [];
        if (part.Length == 0)
        {
            return false;
        }
        try
        {
            bytes = Base64Url.DecodeFromChars(part);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
