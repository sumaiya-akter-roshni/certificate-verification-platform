using System.Security.Cryptography;
using CertVerify.Infrastructure.Signing;

namespace CertVerify.Infrastructure.Tests.Signing;

/// <summary>
/// The Board's key is read in managed code and given to the platform as parameters. On Windows a PKCS#8 import goes
/// through CngKey.Import, which needs the user profile; a shared IIS host (MonsterASP.NET) does not load one, and the
/// API stopped at start with "The system cannot find the file specified".
/// </summary>
public class SigningKeyPemTests
{
    [Fact]
    public void Reads_a_PKCS8_key_into_its_numbers()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        AssertSame(key.ExportParameters(true), SigningKeyPem.ReadPrivateKey(key.ExportPkcs8PrivateKeyPem()));
    }

    [Fact]
    public void Reads_an_EC_PRIVATE_KEY_as_well()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        AssertSame(key.ExportParameters(true), SigningKeyPem.ReadPrivateKey(key.ExportECPrivateKeyPem()));
    }

    [Fact]
    public void Reads_a_key_written_on_one_line_as_a_host_setting_holds_it()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var oneLine = key.ExportPkcs8PrivateKeyPem().ReplaceLineEndings(" ");

        AssertSame(key.ExportParameters(true), SigningKeyPem.ReadPrivateKey(oneLine));
    }

    [Fact]
    public void The_numbers_sign_and_verify_with_the_same_public_key()
    {
        using var original = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var read = ECDsa.Create(SigningKeyPem.ReadPrivateKey(original.ExportPkcs8PrivateKeyPem()));
        var data = "DEB-2026-0000001"u8.ToArray();

        Assert.True(original.VerifyData(data, read.SignData(data, HashAlgorithmName.SHA256), HashAlgorithmName.SHA256));
        Assert.Equal(original.ExportSubjectPublicKeyInfoPem(), read.ExportSubjectPublicKeyInfoPem());
    }

    [Fact]
    public void Another_curve_is_refused()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP384);

        var error = Assert.Throws<InvalidOperationException>(() => SigningKeyPem.ReadPrivateKey(key.ExportPkcs8PrivateKeyPem()));
        Assert.Contains("P-256", error.Message);
    }

    [Fact]
    public void An_RSA_key_is_refused()
    {
        using var key = RSA.Create(2048);

        var error = Assert.Throws<InvalidOperationException>(() => SigningKeyPem.ReadPrivateKey(key.ExportPkcs8PrivateKeyPem()));
        Assert.Contains("P-256", error.Message);
    }

    [Theory]
    [InlineData("not a key")]
    [InlineData("-----BEGIN PUBLIC KEY----- MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE -----END PUBLIC KEY-----")]
    public void Text_that_is_no_private_key_is_refused_without_showing_it(string pem)
    {
        var error = Assert.Throws<InvalidOperationException>(() => SigningKeyPem.ReadPrivateKey(pem));
        Assert.StartsWith("Signing:PrivateKeyPem", error.Message);
        Assert.DoesNotContain("MFkw", error.Message);
    }

    private static void AssertSame(ECParameters expected, ECParameters actual)
    {
        Assert.Equal("1.2.840.10045.3.1.7", actual.Curve.Oid.Value);
        Assert.Equal(expected.D, actual.D);
        Assert.Equal(expected.Q.X, actual.Q.X);
        Assert.Equal(expected.Q.Y, actual.Q.Y);
    }
}
