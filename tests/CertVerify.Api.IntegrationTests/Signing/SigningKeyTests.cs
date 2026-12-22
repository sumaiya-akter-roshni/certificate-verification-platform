using System.Net;
using System.Security.Cryptography;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Signing;
using CertVerify.Domain.Users;
using Microsoft.EntityFrameworkCore;
using static CertVerify.Api.IntegrationTests.Support.KeyData;

namespace CertVerify.Api.IntegrationTests.Signing;

/// <summary>
/// US-25: the Super Admin sees the signing keys, and a rotation is refused whenever it would leave a certificate
/// unverifiable or use a key twice. None of these tests changes the active key, so they share one database.
/// </summary>
public class SigningKeyTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private async Task<int> RotationsAsync() => await api.QueryAsync(db => db.AuditLogs.CountAsync(a => a.Action == "KeyRotation"));

    [Fact]
    public async Task A_Super_Admin_sees_each_key_and_the_key_of_this_server()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        await approver.ApproveAsync(await issuer.CreatePendingAsync());
        var (admin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);

        var list = await admin.KeysAsync();

        var active = Assert.Single(list.Keys, k => k.Kid == ApiFactory.CertificateKid);
        Assert.Equal(("ES256", "Active", (DateTimeOffset?)null, true), (active.Algorithm, active.Status, active.RetiredAt, active.IsTrusted));
        Assert.True(active.CertificatesSigned >= 1);
        Assert.Equal(new ServerKey(ApiFactory.CertificateKid, Fingerprint(ApiFactory.CertificateKey), "Active"), list.ServerKey);
    }

    [Theory]
    [InlineData(StaffRoles.Issuer)]
    [InlineData(StaffRoles.Approver)]
    [InlineData(StaffRoles.Auditor)]
    public async Task Only_a_Super_Admin_sees_or_rotates_the_keys(string role)
    {
        var (client, _) = await api.SignedInAsync(role);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Keys)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.RotateAsync(ApiFactory.CertificateKid)).StatusCode);
    }

    [Fact]
    public async Task The_active_key_is_not_rotated_in_again()
    {
        var (admin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);
        var before = await RotationsAsync();

        var response = await admin.RotateAsync(ApiFactory.CertificateKid);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.EndsWith("/already-active", await AuthClient.ProblemTypeAsync(response));
        Assert.Equal(before, await RotationsAsync());
    }

    [Fact]
    public async Task A_rotation_needs_the_key_ID_of_this_server_typed_again()
    {
        using var newKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        await using var app = api.WithKey(newKey, "deb-2027-01", ApiFactory.CertificateKey);
        var admin = await api.SignedInAsync(app, StaffRoles.SuperAdmin);
        var before = await RotationsAsync();

        var empty = await admin.RotateAsync("");
        var other = await admin.RotateAsync("deb-2027-02");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, empty.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, other.StatusCode);
        Assert.EndsWith("/kid-mismatch", await AuthClient.ProblemTypeAsync(other));
        Assert.Equal(SigningKeyStatus.Active, await api.KeyStatusAsync(ApiFactory.CertificateKid));
        Assert.Null(await api.KeyStatusAsync("deb-2027-01"));
        Assert.Equal(before, await RotationsAsync());
    }

    [Fact]
    public async Task A_new_key_is_not_made_active_while_this_server_does_not_trust_the_old_one()
    {
        using var newKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        await using var app = api.WithKey(newKey, "deb-2027-03");
        var admin = await api.SignedInAsync(app, StaffRoles.SuperAdmin);

        var list = await admin.KeysAsync();
        var response = await admin.RotateAsync("deb-2027-03");

        // Before: this server's key is not in the table yet, and the active key is not trusted here.
        Assert.Equal(new ServerKey("deb-2027-03", Fingerprint(newKey), null), list.ServerKey);
        Assert.False(Assert.Single(list.Keys, k => k.Kid == ApiFactory.CertificateKid).IsTrusted);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.EndsWith("/old-key-not-trusted", await AuthClient.ProblemTypeAsync(response));
        Assert.Contains("Signing:TrustedFingerprints", await response.Content.ReadAsStringAsync());
        Assert.Equal(SigningKeyStatus.Active, await api.KeyStatusAsync(ApiFactory.CertificateKid));
        Assert.Null(await api.KeyStatusAsync("deb-2027-03"));
    }

    [Fact]
    public async Task A_key_used_before_is_never_made_active_again()
    {
        using var oldKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        await api.TamperAsync(async db =>
        {
            db.SigningKeys.Add(new SigningKey
            {
                Id = Guid.NewGuid(),
                Kid = "deb-2019-01",
                PublicKeyPem = oldKey.ExportSubjectPublicKeyInfoPem(),
                KeyVaultKeyRef = "local",
                Status = SigningKeyStatus.Retired,
                CreatedAt = DateTimeOffset.UtcNow.AddYears(-7),
                RetiredAt = DateTimeOffset.UtcNow.AddYears(-6),
            });
            await db.SaveChangesAsync();
        });
        await using var app = api.WithKey(oldKey, "deb-2019-01", ApiFactory.CertificateKey);
        var admin = await api.SignedInAsync(app, StaffRoles.SuperAdmin);

        var response = await admin.RotateAsync("deb-2019-01");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.EndsWith("/key-used-before", await AuthClient.ProblemTypeAsync(response));
        Assert.Equal(SigningKeyStatus.Retired, await api.KeyStatusAsync("deb-2019-01"));
        Assert.Equal(SigningKeyStatus.Active, await api.KeyStatusAsync(ApiFactory.CertificateKid));
    }
}
