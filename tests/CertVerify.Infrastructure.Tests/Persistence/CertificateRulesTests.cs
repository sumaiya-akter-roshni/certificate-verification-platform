using CertVerify.Domain.Certificates;
using CertVerify.Infrastructure.Persistence;
using CertVerify.Infrastructure.Tests.Support;
using CertVerify.Tests.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Tests.Persistence;

/// <summary>Rules R1-R5 and R8 from the ERD, checked on a real database.</summary>
[Collection(DatabaseCollection.Name)]
public class CertificateRulesTests(DatabaseFixture database)
{
    [Fact]
    public async Task R1_same_exam_and_roll_cannot_be_saved_twice()
    {
        await using var db = database.CreateContext();
        var maker = await TestData.AddUserAsync(db);
        var first = TestData.Draft(maker.Id);
        db.Certificates.Add(first);
        await db.SaveChangesAsync();

        var second = TestData.Draft(maker.Id);
        second.RollNo = first.RollNo;
        db.Certificates.Add(second);

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.UniqueViolation);
        Assert.Contains("IX_Certificates_ExamId_RollNo", error.Message);
    }

    [Fact]
    public async Task R2_creator_cannot_be_the_approver()
    {
        await using var db = database.CreateContext();
        var maker = await TestData.AddUserAsync(db);
        var certificate = TestData.Draft(maker.Id);
        certificate.ApprovedById = maker.Id;
        db.Certificates.Add(certificate);

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.CheckViolation);
        Assert.Contains("CK_Certificates_ApproverIsNotCreator", error.Message);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(5.01)]
    public async Task R3_gpa_must_be_between_0_and_5(decimal gpa)
    {
        await using var db = database.CreateContext();
        var maker = await TestData.AddUserAsync(db);
        var certificate = TestData.Draft(maker.Id);
        certificate.Gpa = gpa;
        db.Certificates.Add(certificate);

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.CheckViolation);
        Assert.Contains("CK_Certificates_GpaRange", error.Message);
    }

    [Fact]
    public async Task R4_issued_certificate_needs_number_and_signature()
    {
        await using var db = database.CreateContext();
        var maker = await TestData.AddUserAsync(db);
        var certificate = TestData.Draft(maker.Id);
        certificate.Status = CertificateStatus.Issued;
        db.Certificates.Add(certificate);

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.CheckViolation);
        Assert.Contains("CK_Certificates_IssuedHasSignature", error.Message);
    }

    [Fact]
    public async Task R5_draft_can_still_be_edited()
    {
        await using var db = database.CreateContext();
        var maker = await TestData.AddUserAsync(db);
        var certificate = TestData.Draft(maker.Id);
        db.Certificates.Add(certificate);
        await db.SaveChangesAsync();

        certificate.StudentName = "Corrected Name";
        await db.SaveChangesAsync();

        await using var check = database.CreateContext();
        var saved = await check.Certificates.SingleAsync(c => c.Id == certificate.Id);
        Assert.Equal("Corrected Name", saved.StudentName);
    }

    [Fact]
    public async Task R5_issued_certificate_data_cannot_be_changed()
    {
        await using var setup = database.CreateContext();
        var issued = await TestData.AddIssuedAsync(setup);

        await using var db = database.CreateContext();
        var certificate = await db.Certificates.SingleAsync(c => c.Id == issued.Id);
        certificate.StudentName = "Changed Name";

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.IssuedCannotBeChanged);
        Assert.Contains("cannot be changed", error.Message);
    }

    public static TheoryData<string> ProtectedColumns()
    {
        using var db = TestSqlServer.CreateContext("Server=none");
        return new TheoryData<string>(db.Model.FindEntityType(typeof(Certificate))!.GetProperties()
            .Select(p => p.Name)
            .Except([nameof(Certificate.Status), nameof(Certificate.UpdatedAt), nameof(Certificate.RowVersion)]));
    }

    /// <summary>A new column that the trigger does not know yet makes this test fail.</summary>
    [Theory]
    [MemberData(nameof(ProtectedColumns))]
    public async Task R5_no_column_of_an_issued_certificate_can_be_changed(string column)
    {
        await using var db = database.CreateContext();
        var issued = await TestData.AddIssuedAsync(db);
        var other = await TestData.AddIssuedAsync(db);
        // A change that SQL Server takes for "equal": other letter case for text; for the rest, another valid value.
        object value = typeof(Certificate).GetProperty(column)!.PropertyType switch
        {
            _ when column == nameof(Certificate.Id) => Guid.NewGuid(),
            _ when column == nameof(Certificate.ExamId) => SeedData.Exams[0].Id,
            _ when column == nameof(Certificate.InstitutionId) => SeedData.Institutions[1].Id,
            _ when column == nameof(Certificate.CreatedById) => other.CreatedById,
            _ when column == nameof(Certificate.ApprovedById) => other.ApprovedById!,
            _ when column == nameof(Certificate.SigningKeyId) => other.SigningKeyId!,
            _ when column == nameof(Certificate.BulkUploadId) => await TestData.AddBulkUploadAsync(db, issued.CreatedById),
            var t when t == typeof(string) => ((string?)typeof(Certificate).GetProperty(column)!.GetValue(issued) ?? "New Value").ToLowerInvariant(),
            var t when t == typeof(byte[]) => new byte[] { 1 },
            var t when t == typeof(decimal) => 1.11m,
            var t when t == typeof(DateOnly) => new DateOnly(2001, 1, 1),
            var t when t == typeof(StudentGroup) => (short)StudentGroup.Humanities,
            _ => DateTimeOffset.UnixEpoch,
        };

#pragma warning disable EF1002 // The column name comes from the model.
        var error = await Assert.ThrowsAsync<SqlException>(() =>
            db.Database.ExecuteSqlRawAsync($"UPDATE Certificates SET [{column}] = {{0}} WHERE Id = {{1}}", value, issued.Id));
#pragma warning restore EF1002

        Assert.Equal(column == nameof(Certificate.Id) ? DbAssert.IssuedCannotBeDeleted : DbAssert.IssuedCannotBeChanged, error.Number);
    }

    [Fact]
    public async Task Tokens_that_differ_only_in_upper_and_lower_case_are_two_tokens()
    {
        await using var db = database.CreateContext();
        var first = await TestData.AddIssuedAsync(db, token: "aB3aB3aB3aB3");
        var second = await TestData.AddIssuedAsync(db, token: "Ab3Ab3Ab3Ab3");

        Assert.Equal(first.Id, (await db.Certificates.SingleAsync(c => c.VerificationToken == "aB3aB3aB3aB3")).Id);
        Assert.Equal(second.Id, (await db.Certificates.SingleAsync(c => c.VerificationToken == "Ab3Ab3Ab3Ab3")).Id);
        Assert.False(await db.Certificates.AnyAsync(c => c.VerificationToken == "ab3ab3ab3ab3"));
    }

    [Fact]
    public async Task R5_issued_certificate_can_be_revoked()
    {
        await using var setup = database.CreateContext();
        var issued = await TestData.AddIssuedAsync(setup);

        await using var db = database.CreateContext();
        var certificate = await db.Certificates.SingleAsync(c => c.Id == issued.Id);
        certificate.Status = CertificateStatus.Revoked;
        certificate.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();

        await using var check = database.CreateContext();
        Assert.Equal(CertificateStatus.Revoked, (await check.Certificates.SingleAsync(c => c.Id == issued.Id)).Status);
    }

    [Fact]
    public async Task R5_issued_certificate_cannot_go_back_to_draft()
    {
        await using var setup = database.CreateContext();
        var issued = await TestData.AddIssuedAsync(setup);

        await using var db = database.CreateContext();
        var certificate = await db.Certificates.SingleAsync(c => c.Id == issued.Id);
        certificate.Status = CertificateStatus.Draft;

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.IssuedOnlyToRevoked);
        Assert.Contains("only move to Revoked", error.Message);
    }

    [Fact]
    public async Task R5_issued_certificate_cannot_be_deleted()
    {
        await using var setup = database.CreateContext();
        var issued = await TestData.AddIssuedAsync(setup);

        await using var db = database.CreateContext();
        db.Certificates.Remove(await db.Certificates.SingleAsync(c => c.Id == issued.Id));

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.IssuedCannotBeDeleted);
        Assert.Contains("cannot be deleted", error.Message);
    }

    [Fact]
    public async Task R8_certificate_is_revoked_only_once()
    {
        await using var db = database.CreateContext();
        var issued = await TestData.AddIssuedAsync(db);
        var approver = issued.ApprovedById!.Value;
        db.Revocations.Add(new Revocation { Id = Guid.NewGuid(), CertificateId = issued.Id, Reason = "First", RevokedById = approver, RevokedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();

        db.Revocations.Add(new Revocation { Id = Guid.NewGuid(), CertificateId = issued.Id, Reason = "Second", RevokedById = approver, RevokedAt = DateTimeOffset.UtcNow });

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.UniqueViolation);
        Assert.Contains("IX_Revocations_CertificateId", error.Message);
    }

    [Fact]
    public async Task Two_people_saving_the_same_draft_do_not_overwrite_each_other()
    {
        await using var setup = database.CreateContext();
        var maker = await TestData.AddUserAsync(setup);
        var draft = TestData.Draft(maker.Id);
        setup.Certificates.Add(draft);
        await setup.SaveChangesAsync();

        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var firstCopy = await first.Certificates.SingleAsync(c => c.Id == draft.Id);
        var secondCopy = await second.Certificates.SingleAsync(c => c.Id == draft.Id);

        firstCopy.StudentName = "First Edit";
        await first.SaveChangesAsync();
        secondCopy.StudentName = "Second Edit";

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }
}
