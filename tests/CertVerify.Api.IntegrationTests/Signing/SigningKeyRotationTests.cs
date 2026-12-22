using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Signing;
using CertVerify.Domain.Users;
using Microsoft.EntityFrameworkCore;
using static CertVerify.Api.IntegrationTests.Support.KeyData;

namespace CertVerify.Api.IntegrationTests.Signing;

/// <summary>
/// US-25, the three criteria: new certificates use the new key, old certificates still verify, and the public key
/// list has both. A database of its own, because the rotation changes the active key.
/// </summary>
public class SigningKeyRotationTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string NewKid = "deb-2027-01";

    [Fact]
    public async Task After_a_rotation_new_certificates_use_the_new_key_and_old_ones_still_verify()
    {
        // Signed with the first key.
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var old = await issuer.CreatePendingAsync();
        await approver.ApproveAsync(old);

        // The operator gives the API a new key and names the old one as trusted, then starts it again.
        using var newKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        await using var app = api.WithKey(newKey, NewKid, ApiFactory.CertificateKey);
        var admin = await api.SignedInAsync(app, StaffRoles.SuperAdmin);
        var newIssuer = await api.SignedInAsync(app, StaffRoles.Issuer);
        var newApprover = await api.SignedInAsync(app, StaffRoles.Approver);
        var waiting = await newIssuer.CreatePendingAsync();

        // Until a Super Admin rotates, nothing is signed with a key that is not the active one.
        var early = await newApprover.PostAsync($"/api/v1/certificates/{waiting}/approve", null);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, early.StatusCode);
        Assert.Null((await admin.KeysAsync()).ServerKey.Status);

        var rotated = await admin.RotateAsync(NewKid);

        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var list = (await rotated.Content.ReadFromJsonAsync<KeyList>())!;
        Assert.Equal(new ServerKey(NewKid, Fingerprint(newKey), "Active"), list.ServerKey);
        Assert.Equal([NewKid, ApiFactory.CertificateKid], list.Keys.Select(k => k.Kid));
        var retired = list.Keys[1];
        Assert.Equal(("Retired", true, 1), (retired.Status, retired.IsTrusted, retired.CertificatesSigned));
        Assert.NotNull(retired.RetiredAt);

        // 1. New certificates use the new key.
        await newApprover.ApproveAsync(waiting);
        Assert.Equal(NewKid, await api.SignedWithAsync(waiting));

        // 2. Old certificates still verify, and so do new ones.
        using var anyone = api.CreateHttpsClient(app);
        Assert.Equal("Authentic", await anyone.VerifyAsync(api, old));
        Assert.Equal("Authentic", await anyone.VerifyAsync(api, waiting));

        // 3. The public key list has both.
        var published = await anyone.GetFromJsonAsync<JsonElement>("/.well-known/certificate-keys");
        Assert.Equal(
            [NewKid, ApiFactory.CertificateKid],
            published.GetProperty("keys").EnumerateArray().Select(k => k.GetProperty("kid").GetString()).Order());

        // Who rotated, from which key to which.
        var entry = await api.QueryAsync(db => db.AuditLogs.AsNoTracking().SingleAsync(a => a.Action == "KeyRotation"));
        var newId = await api.QueryAsync(db => db.SigningKeys.Where(k => k.Kid == NewKid).Select(k => k.Id).SingleAsync());
        Assert.Equal(("SigningKey", newId.ToString()), (entry.EntityType, entry.EntityId));
        Assert.NotNull(entry.UserId);
        var details = JsonDocument.Parse(entry.Details!).RootElement;
        Assert.Equal((ApiFactory.CertificateKid, NewKid), (details.GetProperty("from").GetString(), details.GetProperty("to").GetString()));
        Assert.Equal(SigningKeyStatus.Retired, await api.KeyStatusAsync(ApiFactory.CertificateKid));
    }
}
