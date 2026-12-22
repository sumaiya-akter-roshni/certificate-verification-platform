using System.Security.Claims;
using CertVerify.Application.Certificates;
using CertVerify.Domain.Certificates;
using CertVerify.Infrastructure.Identity;
using CertVerify.Infrastructure.Persistence;
using CertVerify.Infrastructure.Signing;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace CertVerify.Api.Setup;

/// <summary>One made-up certificate that <see cref="DemoCertificates"/> added.</summary>
internal sealed record DemoCertificate(Guid Id, string StudentName, string RegistrationNo, CertificateStatus Status, string? CertificateNo);

/// <summary>
/// Made-up certificates for a test site, so there is something to verify: setup-database adds them when
/// Seed:DemoCertificates is true. They are made the way staff make them, through the same handlers: the demo Issuer
/// drafts and submits, the demo Approver signs 10 and revokes 1, one waits for approval and one stays a draft.
/// Signing needs the server's own key (Signing:PrivateKeyPem and Signing:Kid). Once there, they are not added again.
/// </summary>
internal static class DemoCertificates
{
    public const string Setting = "Seed:DemoCertificates";
    private const string RevokeReason = "Demo data: the result was changed after a re-check of the answer scripts.";

    private enum Outcome { Issued, Revoked, Pending, Draft }

    private sealed record Student(
        string Name, string Father, string Mother, string Born, int Exam, int School, StudentGroup Group, decimal Gpa,
        string Roll, string Registration, Outcome Outcome = Outcome.Issued);

    // Exams and institutes are the seeded ones (SeedData): exam 0 SSC 2024, 1 HSC 2024, 2 SSC 2025, 3 HSC 2025,
    // 4 SSC 2026, 5 HSC 2026; institute 0 Govt. High School, 1 Model College, 2 Girls' School and College, 3 Ideal School.
    private static readonly Student[] Students =
    [
        new("Ayesha Rahman", "Abdur Rahman", "Salma Begum", "2008-03-14", 0, 0, StudentGroup.Science, 5.00m, "241001", "2024000101"),
        new("Tanvir Hasan", "Mahbub Hasan", "Rokeya Khatun", "2008-07-02", 0, 3, StudentGroup.Humanities, 4.25m, "241002", "2024000102"),
        new("Nusrat Jahan", "Nurul Islam", "Shirin Akter", "2006-01-21", 1, 1, StudentGroup.Science, 4.83m, "242001", "2022000201"),
        new("Rafiul Islam", "Shafiqul Islam", "Hasina Begum", "2006-09-10", 1, 1, StudentGroup.BusinessStudies, 4.50m, "242002", "2022000202"),
        new("Sadia Akter", "Abul Kalam", "Nasima Akter", "2009-05-30", 2, 2, StudentGroup.BusinessStudies, 4.67m, "251001", "2025000101"),
        new("Mehedi Hasan", "Kamal Hossain", "Rehana Parvin", "2009-11-08", 2, 0, StudentGroup.Science, 3.94m, "251002", "2025000102"),
        new("Farhana Sultana", "Golam Mostafa", "Jesmin Nahar", "2007-02-17", 3, 2, StudentGroup.Humanities, 4.92m, "252001", "2023000201"),
        new("Arif Chowdhury", "Anwar Chowdhury", "Dilruba Yasmin", "2007-08-25", 3, 1, StudentGroup.Science, 4.08m, "252002", "2023000202"),
        new("Jannatul Ferdous", "Abdul Karim", "Kohinoor Begum", "2010-04-12", 4, 2, StudentGroup.Science, 5.00m, "261001", "2026000101"),
        new("Kamrul Ahsan", "Mizanur Rahman", "Parveen Sultana", "2008-12-01", 0, 3, StudentGroup.BusinessStudies, 3.50m, "241003", "2024000103", Outcome.Revoked),
        new("Lamia Haque", "Enamul Haque", "Shahnaz Parvin", "2008-06-19", 5, 1, StudentGroup.Science, 4.75m, "262001", "2024000301", Outcome.Pending),
        new("Sabbir Ahmed", "Jamal Uddin Ahmed", "Rina Akter", "2010-10-05", 4, 0, StudentGroup.Humanities, 4.17m, "261002", "2026000102", Outcome.Draft),
    ];

    /// <returns>What was added; empty when the demo Issuer's certificates are there already.</returns>
    public static async Task<IReadOnlyList<DemoCertificate>> AddAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var (issuerId, approverId) = await FindDemoStaffAsync(services);
        if (await InScopeAsync(services, (CertVerifyDbContext db) => db.Certificates.AnyAsync(c => c.CreatedById == issuerId, cancellationToken)))
        {
            return [];
        }

        // Stops here when the key is not the server's: the same Signing:Kid with another key is refused.
        await services.RegisterSigningKeyAsync(cancellationToken);

        var accessor = services.GetRequiredService<IHttpContextAccessor>();
        var added = new List<DemoCertificate>();
        try
        {
            foreach (var student in Students)
            {
                added.Add(await AddAsync(services, accessor, student, issuerId, approverId, cancellationToken));
            }
        }
        finally
        {
            accessor.HttpContext = null;
        }

        return added;
    }

    private static async Task<DemoCertificate> AddAsync(
        IServiceProvider services, IHttpContextAccessor accessor, Student student, Guid issuerId, Guid approverId, CancellationToken cancellationToken)
    {
        // The handlers read who acts from the current request, as they do for a logged-in member of staff.
        ActAs(accessor, issuerId);
        var fields = new DraftFields(
            SeedData.Exams[student.Exam].Id, SeedData.Institutions[student.School].Id, student.Roll, student.Registration,
            student.Group.ToString(), student.Gpa, student.Name, student.Father, student.Mother, DateOnly.Parse(student.Born, System.Globalization.CultureInfo.InvariantCulture));
        var draft = Check(await InScopeAsync(services, (CreateDraftHandler h) => h.HandleAsync(fields, cancellationToken)), student);
        var id = draft.Id!.Value;
        if (student.Outcome == Outcome.Draft)
        {
            return new DemoCertificate(id, student.Name, student.Registration, CertificateStatus.Draft, null);
        }

        Check(await InScopeAsync(services, (SubmitDraftHandler h) => h.HandleAsync(id, cancellationToken)), student);
        if (student.Outcome == Outcome.Pending)
        {
            return new DemoCertificate(id, student.Name, student.Registration, CertificateStatus.PendingApproval, null);
        }

        ActAs(accessor, approverId);
        var issued = Check(await InScopeAsync(services, (ApproveCertificateHandler h) => h.HandleAsync(id, cancellationToken)), student).Issued!;
        if (student.Outcome == Outcome.Revoked)
        {
            Check(await InScopeAsync(services, (RevokeCertificateHandler h) => h.HandleAsync(id, RevokeReason, issued.CertificateNo, cancellationToken)), student);
            return new DemoCertificate(id, student.Name, student.Registration, CertificateStatus.Revoked, issued.CertificateNo);
        }

        return new DemoCertificate(id, student.Name, student.Registration, CertificateStatus.Issued, issued.CertificateNo);
    }

    private static async Task<(Guid IssuerId, Guid ApproverId)> FindDemoStaffAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var issuer = await users.FindByEmailAsync(StaffSeeder.DemoIssuer);
        var approver = await users.FindByEmailAsync(StaffSeeder.DemoApprover);
        return issuer is null || approver is null
            ? throw new InvalidOperationException(
                $"The demo certificates need the demo Issuer and Approver. Set Seed:DemoPassword, so setup-database creates them, and run it again.")
            : (issuer.Id, approver.Id);
    }

    private static void ActAs(IHttpContextAccessor accessor, Guid userId) =>
        accessor.HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, userId.ToString())], authenticationType: "setup")),
        };

    /// <summary>Each step in a scope of its own, as each request has.</summary>
    private static async Task<TResult> InScopeAsync<TService, TResult>(IServiceProvider services, Func<TService, Task<TResult>> step)
        where TService : notnull
    {
        await using var scope = services.CreateAsyncScope();
        return await step(scope.ServiceProvider.GetRequiredService<TService>());
    }

    private static DraftResult Check(DraftResult result, Student student) =>
        result.Status == DraftStatus.Done ? result : throw Failed(student, result.Status.ToString(), result.Message, result.Errors);

    private static ReviewResult Check(ReviewResult result, Student student) =>
        result.Status == ReviewStatus.Done ? result : throw Failed(student, result.Status.ToString(), result.Message, result.Errors);

    private static InvalidOperationException Failed(Student student, string status, string? message, IReadOnlyDictionary<string, string[]>? errors) =>
        new($"Demo certificate for {student.Name}: {status}. {message} " +
            string.Join(" ", (errors ?? new Dictionary<string, string[]>()).SelectMany(e => e.Value)));
}
