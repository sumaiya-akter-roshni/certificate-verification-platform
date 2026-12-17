using System.Buffers.Text;
using System.Security.Cryptography;

namespace CertVerify.Verification;

/// <summary>
/// The <c>pd</c> field: base64url of SHA-256 over the canonical JSON of the private fields and the
/// certificate's random salt (docs/05_API_Design.md 4.1). Changing any private field changes it.
/// </summary>
public static class PrivateDigest
{
    public const int SaltLength = 16;

    public static string Compute(string fatherName, string motherName, DateOnly dateOfBirth, string registrationNo, ReadOnlySpan<byte> salt)
    {
        if (salt.Length != SaltLength)
        {
            throw new ArgumentException($"The salt must be {SaltLength} bytes.", nameof(salt));
        }

        var json = CanonicalJson.Serialize(new Dictionary<string, object>
        {
            ["father"] = fatherName,
            ["mother"] = motherName,
            ["dob"] = CertificatePayload.FormatDate(dateOfBirth),
            ["reg"] = registrationNo,
            ["salt"] = Base64Url.EncodeToString(salt),
        });
        return Base64Url.EncodeToString(SHA256.HashData(json));
    }

    public static byte[] NewSalt() => RandomNumberGenerator.GetBytes(SaltLength);
}
