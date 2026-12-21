using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CertVerify.Infrastructure.Signing;

/// <summary>The private key held by this process (development and tests). Replaced by Key Vault in production.</summary>
internal sealed class LocalSigningKey : IDisposable
{
    public const string StoreName = "local";
    private const string DevelopmentKeyFile = "dev-signing-key.pem";
    private const string P256Oid = "1.2.840.10045.3.1.7";

    public LocalSigningKey(IOptions<SigningOptions> options, IHostEnvironment environment)
    {
        var pem = options.Value.PrivateKeyPem;
        if (string.IsNullOrWhiteSpace(pem))
        {
            pem = environment.IsDevelopment()
                ? DevelopmentKeyPem()
                : throw new InvalidOperationException("Signing:PrivateKeyPem is not set. Certificates cannot be signed without the Board's key.");
        }

        Key = ECDsa.Create();
        Key.ImportFromPem(pem);
        if (Key.ExportParameters(false).Curve.Oid.Value != P256Oid)
        {
            throw new InvalidOperationException("Signing:PrivateKeyPem must be an ECDSA P-256 key.");
        }

        PublicKeyPem = Key.ExportSubjectPublicKeyInfoPem();
        Fingerprint = PublicKeys.Fingerprint(Key);
        Kid = string.IsNullOrWhiteSpace(options.Value.Kid)
            ? "deb-local-" + Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(PublicKeyPem)))[..8]
            : options.Value.Kid.Trim();
    }

    public ECDsa Key { get; }

    public string Kid { get; }

    public string PublicKeyPem { get; }

    public string Fingerprint { get; }

    public void Dispose() => Key.Dispose();

    private static string DevelopmentKeyPem()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CertVerify");
        var file = Path.Combine(folder, DevelopmentKeyFile);
        if (File.Exists(file))
        {
            return File.ReadAllText(file);
        }

        Directory.CreateDirectory(folder);
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pem = key.ExportPkcs8PrivateKeyPem();
        File.WriteAllText(file, pem);
        return pem;
    }
}
