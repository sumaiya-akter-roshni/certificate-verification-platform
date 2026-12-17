using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.Auditing;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Exams;
using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Api.IntegrationTests.Certificates;

/// <summary>US-03: create a certificate draft.</summary>
public class CreateDraftTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static int _roll = 200000;
    private static readonly Guid Ssc2025 = SeedData.Exams.Single(e => e.Type == ExamType.Ssc && e.Year == 2025).Id;
    private static readonly Guid Institution = SeedData.Institutions[0].Id;

    private static object Draft(string? rollNo = null, decimal gpa = 4.75m, Guid? examId = null) => new
    {
        examId = examId ?? Ssc2025,
        institutionId = Institution,
        rollNo = rollNo ?? NextRoll(),
        registrationNo = "2122334455",
        studentGroup = "Science",
        gpa,
        studentName = "Student A",
        fatherName = "Father A",
        motherName = "Mother A",
        dateOfBirth = "2009-01-01",
    };

    private static string NextRoll() => Interlocked.Increment(ref _roll).ToString(System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public async Task Issuer_saves_a_draft()
    {
        var (client, user) = await api.SignedInAsync(StaffRoles.Issuer);

        var response = await client.PostAsJsonAsync("/api/v1/certificates", Draft());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Draft", body.GetProperty("status").GetString());
        var id = body.GetProperty("id").GetGuid();
        Assert.Equal($"/api/v1/certificates/{id}", response.Headers.Location?.ToString());

        var saved = await api.QueryAsync(db => db.Certificates.SingleAsync(c => c.Id == id));
        Assert.Equal(CertificateStatus.Draft, saved.Status);
        Assert.Equal(user.Id, saved.CreatedById);
        Assert.Equal(4.75m, saved.Gpa);
        Assert.Null(saved.CertificateNo);

        var audit = await api.QueryAsync(db => db.AuditLogs.SingleAsync(a => a.EntityId == id.ToString()));
        Assert.Equal(AuditActions.Create, audit.Action);
        Assert.Equal(user.Id, audit.UserId);
    }

    [Fact]
    public async Task Same_exam_and_roll_is_rejected_with_409()
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var roll = NextRoll();
        await client.PostAsJsonAsync("/api/v1/certificates", Draft(roll));

        var second = await client.PostAsJsonAsync("/api/v1/certificates", Draft(roll));

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var problem = await second.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("https://verify.example/errors/duplicate-roll", problem.GetProperty("type").GetString());
        Assert.Equal($"SSC 2025 roll {roll} already exists.", problem.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Same_roll_in_another_exam_is_fine()
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var roll = NextRoll();
        var hsc2025 = SeedData.Exams.Single(e => e.Type == ExamType.Hsc && e.Year == 2025).Id;
        await client.PostAsJsonAsync("/api/v1/certificates", Draft(roll));

        var other = await client.PostAsJsonAsync("/api/v1/certificates", Draft(roll, examId: hsc2025));

        Assert.Equal(HttpStatusCode.Created, other.StatusCode);
    }

    [Theory]
    [InlineData(5.01)]
    [InlineData(-1)]
    public async Task Gpa_outside_0_to_5_gets_422_on_the_gpa_field(double gpa)
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var response = await client.PostAsJsonAsync("/api/v1/certificates", Draft(gpa: (decimal)gpa));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal("GPA must be between 0.00 and 5.00.", errors.GetProperty("gpa")[0].GetString());
    }

    [Fact]
    public async Task Missing_fields_are_listed_one_by_one()
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var response = await client.PostAsJsonAsync("/api/v1/certificates", new { rollNo = "123" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        foreach (var field in new[] { "examId", "institutionId", "registrationNo", "studentGroup", "gpa", "studentName", "fatherName", "motherName", "dateOfBirth" })
        {
            Assert.True(errors.TryGetProperty(field, out _), $"No message for {field}");
        }
        Assert.False(errors.TryGetProperty("rollNo", out _));
    }

    [Fact]
    public async Task Exam_year_in_the_future_is_rejected()
    {
        var future = (short)(DateTime.UtcNow.Year + 1);
        var examId = await api.QueryAsync(async db =>
        {
            var exam = await db.Exams.SingleOrDefaultAsync(e => e.Type == ExamType.Ssc && e.Year == future);
            if (exam is null)
            {
                exam = new Exam { Id = Guid.NewGuid(), Type = ExamType.Ssc, Year = future, DisplayName = $"SSC {future}" };
                db.Exams.Add(exam);
                await db.SaveChangesAsync();
            }
            return exam.Id;
        });
        var (client, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var response = await client.PostAsJsonAsync("/api/v1/certificates", Draft(examId: examId));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("examId", out _));
    }

    [Fact]
    public async Task Approver_cannot_create_a_draft()
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.Approver);

        var response = await client.PostAsJsonAsync("/api/v1/certificates", Draft());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Without_login_the_answer_is_401()
    {
        var response = await api.CreateHttpsClient().PostAsJsonAsync("/api/v1/certificates", Draft());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
