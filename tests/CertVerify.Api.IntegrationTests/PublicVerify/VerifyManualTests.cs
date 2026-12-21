using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Users;
using CertVerify.Domain.VerificationLogs;
using Microsoft.EntityFrameworkCore;
using static CertVerify.Api.IntegrationTests.Support.DraftData;

namespace CertVerify.Api.IntegrationTests.PublicVerify;

/// <summary>US-16: verify without the QR, by certificate number + registration or by exam + year + roll + registration.</summary>
public class VerifyManualTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private sealed record Issued(Guid Id, string Number, string ExamType, int Year, string Roll, string Registration);

    private async Task<Issued> IssuedAsync()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync();
        var approved = await (await approver.PostAsync($"/api/v1/certificates/{id}/approve", null)).Content.ReadFromJsonAsync<JsonElement>();
        return await DescribeAsync(id, approved.GetProperty("certificateNo").GetString()!);
    }

    private Task<Issued> DescribeAsync(Guid id, string number) => api.QueryAsync(db =>
        (from c in db.Certificates
         join e in db.Exams on c.ExamId equals e.Id
         where c.Id == id
         select new Issued(c.Id, number, e.Type.ToString().ToUpperInvariant(), e.Year, c.RollNo, c.RegistrationNo)).SingleAsync());

    private async Task<JsonElement> ByNumberAsync(string? number, string? registrationNo)
    {
        using var anonymous = api.CreateHttpsClient();
        var response = await anonymous.PostAsJsonAsync("/api/v1/public/verify/number", new { certificateNo = number, registrationNo });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<JsonElement> SearchAsync(object body)
    {
        using var anonymous = api.CreateHttpsClient();
        var response = await anonymous.PostAsJsonAsync("/api/v1/public/verify/search", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static string WithoutTime(JsonElement answer) =>
        JsonSerializer.Serialize(answer.EnumerateObject().Where(p => p.Name != "checkedAt").ToDictionary(p => p.Name, p => p.Value));

    [Fact]
    public async Task By_number_is_Authentic_even_typed_in_lower_case_with_spaces()
    {
        var issued = await IssuedAsync();

        var answer = await ByNumberAsync($"  {issued.Number.ToLowerInvariant()} ", $" {issued.Registration} ");

        Assert.Equal("Authentic", answer.GetProperty("result").GetString());
        Assert.Equal(issued.Number, answer.GetProperty("certificate").GetProperty("certificateNo").GetString());
        var entry = await api.QueryAsync(db => db.VerificationLogs.SingleAsync(l => l.CertificateId == issued.Id));
        Assert.Equal((VerificationChannel.Web, VerificationMethod.CertificateNo), (entry.Channel, entry.Method));
    }

    [Theory]
    [InlineData("DEB-2026-9999999")]
    [InlineData("DEB-26-1")]
    [InlineData("")]
    [InlineData("'; DROP TABLE \"Certificates\"; --")]
    public async Task An_unknown_or_malformed_number_is_Invalid(string number)
    {
        var answer = await ByNumberAsync(number, "2122334455");

        Assert.Equal("Invalid", answer.GetProperty("result").GetString());
        Assert.False(answer.TryGetProperty("certificate", out _));
    }

    [Fact]
    public async Task By_exam_year_roll_and_registration_is_Authentic()
    {
        var issued = await IssuedAsync();

        var answer = await SearchAsync(new { examType = issued.ExamType.ToLowerInvariant(), year = issued.Year, rollNo = issued.Roll, registrationNo = $" {issued.Registration} " });

        Assert.Equal("Authentic", answer.GetProperty("result").GetString());
        Assert.Equal(issued.Number, answer.GetProperty("certificate").GetProperty("certificateNo").GetString());
        var entry = await api.QueryAsync(db => db.VerificationLogs.SingleAsync(l => l.CertificateId == issued.Id));
        Assert.Equal((VerificationChannel.Web, VerificationMethod.RollSearch), (entry.Channel, entry.Method));
    }

    [Fact]
    public async Task Any_one_wrong_field_gives_the_same_Invalid_answer()
    {
        var i = await IssuedAsync();
        var otherType = i.ExamType == "SSC" ? "HSC" : "SSC";

        object[] wrong =
        [
            new { examType = otherType, year = i.Year, rollNo = i.Roll, registrationNo = i.Registration },
            new { examType = i.ExamType, year = i.Year - 1, rollNo = i.Roll, registrationNo = i.Registration },
            new { examType = i.ExamType, year = i.Year, rollNo = "999999999", registrationNo = i.Registration },
            new { examType = i.ExamType, year = i.Year, rollNo = i.Roll, registrationNo = "1" + i.Registration },
        ];
        var answers = new List<string>();
        foreach (var body in wrong)
        {
            answers.Add(WithoutTime(await SearchAsync(body)));
        }

        Assert.All(answers, a => Assert.Equal("""{"result":"Invalid"}""", a));
        Assert.False(await api.QueryAsync(db => db.VerificationLogs.AnyAsync(l => l.CertificateId == i.Id)));
    }

    [Fact]
    public async Task Missing_or_badly_formed_parts_are_Invalid()
    {
        var i = await IssuedAsync();

        Assert.Equal("Invalid", (await SearchAsync(new { })).GetProperty("result").GetString());
        Assert.Equal("Invalid", (await SearchAsync(new { examType = "1", year = i.Year, rollNo = i.Roll, registrationNo = i.Registration })).GetProperty("result").GetString());
        Assert.Equal("Invalid", (await SearchAsync(new { examType = i.ExamType, year = i.Year, rollNo = i.Roll + "x", registrationNo = i.Registration })).GetProperty("result").GetString());
    }

    [Fact]
    public async Task A_draft_or_pending_certificate_is_Invalid_even_with_all_details_right()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (draftId, _) = await issuer.CreateDraftAsync();
        var pendingId = await issuer.CreatePendingAsync();

        foreach (var id in new[] { draftId, pendingId })
        {
            var d = await DescribeAsync(id, "");
            var answer = await SearchAsync(new { examType = d.ExamType, year = d.Year, rollNo = d.Roll, registrationNo = d.Registration });
            Assert.Equal("Invalid", answer.GetProperty("result").GetString());
        }
    }

    [Fact]
    public async Task A_changed_row_found_by_number_is_Tampered()
    {
        var issued = await IssuedAsync();
        await api.TamperAsync(db => db.Certificates.Where(c => c.Id == issued.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.StudentName, "Someone Else")));

        Assert.Equal("Tampered", (await ByNumberAsync(issued.Number, issued.Registration)).GetProperty("result").GetString());
    }

    /// <summary>Numbers are given in order, so a number alone would let anyone read every certificate one after the other.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("9999999999")]
    public async Task A_right_number_without_the_right_registration_number_is_the_same_Invalid(string? registrationNo)
    {
        var issued = await IssuedAsync();

        var answer = await ByNumberAsync(issued.Number, registrationNo);

        Assert.Equal(WithoutTime(await ByNumberAsync("DEB-2026-9999999", issued.Registration)), WithoutTime(answer));
        Assert.False(await api.QueryAsync(db => db.VerificationLogs.AnyAsync(l => l.CertificateId == issued.Id)));
    }

    [Fact]
    public async Task A_number_in_the_address_is_not_a_way_around_the_registration_number()
    {
        var issued = await IssuedAsync();
        using var anonymous = api.CreateHttpsClient();

        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/api/v1/public/verify?certificateNo={issued.Number}")).StatusCode);
    }
}
