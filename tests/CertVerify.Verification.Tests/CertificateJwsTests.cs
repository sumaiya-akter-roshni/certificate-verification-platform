using System.Security.Cryptography;

namespace CertVerify.Verification.Tests;

public class CertificateJwsTests
{
    private const string Kid = "deb-test-01";
    private static readonly byte[] Salt = Enumerable.Range(1, 16).Select(i => (byte)i).ToArray();
    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    private static CertificatePayload Payload(string name = "Student A", string gpa = "5.00") => new(
        "DEB-2026-0000001", name, "SSC", 2025, "Science", "100002", gpa, "2026-12-17",
        PrivateDigest.Compute("Father A", "Mother A", new DateOnly(2009, 1, 1), "2122334455", Salt));

    private string Sign(CertificatePayload payload, ECDsa? key = null, string kid = Kid)
    {
        var input = CertificateJws.SigningInput(kid, payload.ToCanonicalJson());
        var signature = (key ?? _key).SignHash(CertificateJws.Digest(input), DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return CertificateJws.Compact(input, signature);
    }

    private ECDsa? Keys(string kid) => kid == Kid ? _key : null;

    [Fact]
    public void A_signed_certificate_checks_as_valid_and_gives_back_the_payload()
    {
        var payload = Payload();

        var result = CertificateJws.Verify(Sign(payload), Keys);

        Assert.Equal(SignatureCheck.Valid, result.Result);
        Assert.Equal(Kid, result.Kid);
        Assert.Equal(payload, result.Payload);
    }

    [Fact]
    public void Changing_the_payload_breaks_the_signature()
    {
        var jws = Sign(Payload(gpa: "4.00"));
        var forged = Sign(Payload(gpa: "5.00"));
        var parts = jws.Split('.');
        var tampered = parts[0] + "." + forged.Split('.')[1] + "." + parts[2];

        Assert.Equal(SignatureCheck.BadSignature, CertificateJws.Verify(tampered, Keys).Result);
    }

    [Fact]
    public void A_different_key_or_unknown_kid_is_a_bad_signature()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        Assert.Equal(SignatureCheck.BadSignature, CertificateJws.Verify(Sign(Payload(), other), Keys).Result);
        Assert.Equal(SignatureCheck.BadSignature, CertificateJws.Verify(Sign(Payload(), kid: "deb-unknown"), Keys).Result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-jws")]
    [InlineData("a.b.c")]
    [InlineData("e30.e30.AAAA")]
    public void Garbage_is_unreadable(string? input)
    {
        Assert.Equal(SignatureCheck.Unreadable, CertificateJws.Verify(input, Keys).Result);
    }

    [Fact]
    public void Signing_input_starts_with_the_fixed_ES256_header()
    {
        var input = CertificateJws.SigningInput(Kid, Payload().ToCanonicalJson());
        var header = System.Text.Encoding.UTF8.GetString(System.Buffers.Text.Base64Url.DecodeFromChars(input.Split('.')[0]));

        Assert.Equal("""{"alg":"ES256","kid":"deb-test-01","typ":"deb-cert+jws"}""", header);
    }

    [Fact]
    public void Private_digest_changes_when_any_private_field_or_the_salt_changes()
    {
        var dob = new DateOnly(2009, 1, 1);
        var original = PrivateDigest.Compute("Father A", "Mother A", dob, "2122334455", Salt);
        var otherSalt = (byte[])Salt.Clone();
        otherSalt[0] ^= 1;

        Assert.Equal(original, PrivateDigest.Compute("Father A", "Mother A", dob, "2122334455", Salt));
        Assert.NotEqual(original, PrivateDigest.Compute("Father B", "Mother A", dob, "2122334455", Salt));
        Assert.NotEqual(original, PrivateDigest.Compute("Father A", "Mother B", dob, "2122334455", Salt));
        Assert.NotEqual(original, PrivateDigest.Compute("Father A", "Mother A", dob.AddDays(1), "2122334455", Salt));
        Assert.NotEqual(original, PrivateDigest.Compute("Father A", "Mother A", dob, "2122334456", Salt));
        Assert.NotEqual(original, PrivateDigest.Compute("Father A", "Mother A", dob, "2122334455", otherSalt));
    }

    [Fact]
    public void The_whole_QR_JWS_stays_short_enough_for_a_small_QR()
    {
        var jws = Sign(Payload(name: new string('A', 60)));

        Assert.InRange(jws.Length, 300, 520);
    }
}
