using CertVerify.Domain.Certificates;
using CertVerify.Infrastructure.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Tests.Persistence;

/// <summary>Rules R1-R5 and R8 from the ERD, checked on a real database.</summary>
[Collection(PostgresCollection.Name)]
public class CertificateRulesTests(PostgresFixture postgres)
{
    [Fact]
    public async Task R1_same_exam_and_roll_cannot_be_saved_twice()
    {
        await using var db = postgres.CreateContext();
        var maker = await TestData.AddUserAsync(db);
        var first = TestData.Draft(maker.Id);
        db.Certificates.Add(first);
        await db.SaveChangesAsync();

        var second = TestData.Draft(maker.Id);
        second.RollNo = first.RollNo;
        db.Certificates.Add(second);

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.UniqueViolation);
        Assert.Equal("IX_Certificates_ExamId_RollNo", error.ConstraintName);
    }

    [Fact]
    public async Task R2_creator_cannot_be_the_approver()
    {
        await using var db = postgres.CreateContext();
        var maker = await TestData.AddUserAsync(db);
        var certificate = TestData.Draft(maker.Id);
        certificate.ApprovedById = maker.Id;
        db.Certificates.Add(certificate);

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.CheckViolation);
        Assert.Equal("CK_Certificates_ApproverIsNotCreator", error.ConstraintName);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(5.01)]
    public async Task R3_gpa_must_be_between_0_and_5(decimal gpa)
    {
        await using var db = postgres.CreateContext();
        var maker = await TestData.AddUserAsync(db);
        var certificate = TestData.Draft(maker.Id);
        certificate.Gpa = gpa;
        db.Certificates.Add(certificate);

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.CheckViolation);
        Assert.Equal("CK_Certificates_GpaRange", error.ConstraintName);
    }

    [Fact]
    public async Task R4_issued_certificate_needs_number_and_signature()
    {
        await using var db = postgres.CreateContext();
        var maker = await TestData.AddUserAsync(db);
        var certificate = TestData.Draft(maker.Id);
        certificate.Status = CertificateStatus.Issued;
        db.Certificates.Add(certificate);

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.CheckViolation);
        Assert.Equal("CK_Certificates_IssuedHasSignature", error.ConstraintName);
    }

    [Fact]
    public async Task R5_draft_can_still_be_edited()
    {
        await using var db = postgres.CreateContext();
        var maker = await TestData.AddUserAsync(db);
        var certificate = TestData.Draft(maker.Id);
        db.Certificates.Add(certificate);
        await db.SaveChangesAsync();

        certificate.StudentName = "Corrected Name";
        await db.SaveChangesAsync();

        await using var check = postgres.CreateContext();
        var saved = await check.Certificates.SingleAsync(c => c.Id == certificate.Id);
        Assert.Equal("Corrected Name", saved.StudentName);
    }

    [Fact]
    public async Task R5_issued_certificate_data_cannot_be_changed()
    {
        await using var setup = postgres.CreateContext();
        var issued = await TestData.AddIssuedAsync(setup);

        await using var db = postgres.CreateContext();
        var certificate = await db.Certificates.SingleAsync(c => c.Id == issued.Id);
        certificate.StudentName = "Changed Name";

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.RaisedByTrigger);
        Assert.Contains("cannot be changed", error.MessageText);
    }

    [Fact]
    public async Task R5_issued_certificate_can_be_revoked()
    {
        await using var setup = postgres.CreateContext();
        var issued = await TestData.AddIssuedAsync(setup);

        await using var db = postgres.CreateContext();
        var certificate = await db.Certificates.SingleAsync(c => c.Id == issued.Id);
        certificate.Status = CertificateStatus.Revoked;
        certificate.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();

        await using var check = postgres.CreateContext();
        Assert.Equal(CertificateStatus.Revoked, (await check.Certificates.SingleAsync(c => c.Id == issued.Id)).Status);
    }

    [Fact]
    public async Task R5_issued_certificate_cannot_go_back_to_draft()
    {
        await using var setup = postgres.CreateContext();
        var issued = await TestData.AddIssuedAsync(setup);

        await using var db = postgres.CreateContext();
        var certificate = await db.Certificates.SingleAsync(c => c.Id == issued.Id);
        certificate.Status = CertificateStatus.Draft;

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.RaisedByTrigger);
        Assert.Contains("only move to Revoked", error.MessageText);
    }

    [Fact]
    public async Task R5_issued_certificate_cannot_be_deleted()
    {
        await using var setup = postgres.CreateContext();
        var issued = await TestData.AddIssuedAsync(setup);

        await using var db = postgres.CreateContext();
        db.Certificates.Remove(await db.Certificates.SingleAsync(c => c.Id == issued.Id));

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.RaisedByTrigger);
        Assert.Contains("cannot be deleted", error.MessageText);
    }

    [Fact]
    public async Task R8_certificate_is_revoked_only_once()
    {
        await using var db = postgres.CreateContext();
        var issued = await TestData.AddIssuedAsync(db);
        var approver = issued.ApprovedById!.Value;
        db.Revocations.Add(new Revocation { Id = Guid.NewGuid(), CertificateId = issued.Id, Reason = "First", RevokedById = approver, RevokedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();

        db.Revocations.Add(new Revocation { Id = Guid.NewGuid(), CertificateId = issued.Id, Reason = "Second", RevokedById = approver, RevokedAt = DateTimeOffset.UtcNow });

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.UniqueViolation);
        Assert.Equal("IX_Revocations_CertificateId", error.ConstraintName);
    }

    [Fact]
    public async Task Two_people_saving_the_same_draft_do_not_overwrite_each_other()
    {
        await using var setup = postgres.CreateContext();
        var maker = await TestData.AddUserAsync(setup);
        var draft = TestData.Draft(maker.Id);
        setup.Certificates.Add(draft);
        await setup.SaveChangesAsync();

        await using var first = postgres.CreateContext();
        await using var second = postgres.CreateContext();
        var firstCopy = await first.Certificates.SingleAsync(c => c.Id == draft.Id);
        var secondCopy = await second.Certificates.SingleAsync(c => c.Id == draft.Id);

        firstCopy.StudentName = "First Edit";
        await first.SaveChangesAsync();
        secondCopy.StudentName = "Second Edit";

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }
}
