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

    public LocalSigningKey(IOptions<SigningOptions> options, IHostEnvironment environment)
    {
        var pem = options.Value.PrivateKeyPem;
        if (string.IsNullOrWhiteSpace(pem))
        {
            pem = environment.IsDevelopment()
                ? DevelopmentKeyPem()
                : throw new InvalidOperationException("Signing:PrivateKeyPem is not set. Certificates cannot be signed without the Board's key.");
        }

        // Not ImportFromPem: on Windows that needs the user profile, which a shared IIS host does not load.
        Key = ECDsa.Create(SigningKeyPem.ReadPrivateKey(pem));

        PublicKeyPem = Key.ExportSubjectPublicKeyInfoPem();
        Kid = string.IsNullOrWhiteSpace(options.Value.Kid)
            ? "deb-local-" + Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(PublicKeyPem)))[..8]
            : options.Value.Kid.Trim();
    }

    public ECDsa Key { get; }

    public string Kid { get; }

    public string PublicKeyPem { get; }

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
