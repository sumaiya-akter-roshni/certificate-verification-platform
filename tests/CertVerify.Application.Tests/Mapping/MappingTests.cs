using AutoMapper;
using CertVerify.Application.BulkUploads;
using CertVerify.Application.Certificates;
using CertVerify.Application.Mapping;
using CertVerify.Application.MasterData;
using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Exams;
using CertVerify.Domain.Institutions;
using Microsoft.Extensions.Logging.Abstractions;

namespace CertVerify.Application.Tests.Mapping;

public class MappingTests
{
    private static readonly DateTimeOffset Day = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly MapperConfiguration _configuration = new(c => c.AddMaps(typeof(CertificateProfile).Assembly), NullLoggerFactory.Instance);

    private IMapper Mapper => _configuration.CreateMapper();

    [Fact]
    public void Every_dto_field_has_a_source() => _configuration.AssertConfigurationIsValid();

    [Fact]
    public void A_checked_row_of_an_upload_is_kept_with_the_id_of_its_upload()
    {
        var uploadId = Guid.NewGuid();
        var exam = new ExamItem(Guid.NewGuid(), ExamType.Ssc, 2026, "SSC 2026");
        var fields = new DraftFields(exam.Id, Guid.NewGuid(), "000501", "2122334455", "BusinessStudies", 4.83m, "Nusrat Jahan", "Abdul Karim", "Salma Begum", new DateOnly(2010, 5, 14));

        var row = Mapper.Map<BulkUploadRow>(new ValidRow(7, exam, fields), o => o.Items[BulkUploadProfile.UploadId] = uploadId);
        var error = Mapper.Map<BulkUploadRowError>(new RowError(8, "GPA", "Enter the GPA."), o => o.Items[BulkUploadProfile.UploadId] = uploadId);

        Assert.Equal((uploadId, 7, exam.Id, fields.InstitutionId!.Value), (row.BulkUploadId, row.RowNumber, row.ExamId, row.InstitutionId));
        Assert.Equal(("000501", "2122334455", StudentGroup.BusinessStudies, 4.83m), (row.RollNo, row.RegistrationNo, row.StudentGroup, row.Gpa));
        Assert.Equal(("Nusrat Jahan", "Abdul Karim", "Salma Begum", new DateOnly(2010, 5, 14)), (row.StudentName, row.FatherName, row.MotherName, row.DateOfBirth));
        Assert.Equal((uploadId, 8, "GPA", "Enter the GPA."), (error.BulkUploadId, error.RowNumber, error.ColumnName, error.Message));
        Assert.Equal(new RowError(8, "GPA", "Enter the GPA."), Mapper.Map<RowError>(error));
    }

    [Fact]
    public void Form_fields_are_trimmed_and_written_to_the_certificate()
    {
        var fields = new DraftFields(Guid.NewGuid(), Guid.NewGuid(), " 104520 ", " 2122334455 ", " businessstudies ", 4.50m, " Student A ", " Father A ", " Mother A ", new DateOnly(2009, 1, 2));
        var certificate = NewCertificate();

        Mapper.Map(fields, certificate);

        Assert.Equal(fields.ExamId, certificate.ExamId);
        Assert.Equal(fields.InstitutionId, certificate.InstitutionId);
        Assert.Equal("104520", certificate.RollNo);
        Assert.Equal("2122334455", certificate.RegistrationNo);
        Assert.Equal(StudentGroup.BusinessStudies, certificate.StudentGroup);
        Assert.Equal(4.50m, certificate.Gpa);
        Assert.Equal("Student A", certificate.StudentName);
        Assert.Equal("Father A", certificate.FatherName);
        Assert.Equal("Mother A", certificate.MotherName);
        Assert.Equal(new DateOnly(2009, 1, 2), certificate.DateOfBirth);
    }

    [Fact]
    public void Form_never_changes_status_owner_or_signature()
    {
        var fields = new DraftFields(Guid.NewGuid(), Guid.NewGuid(), "1", "2", "Science", 1m, "S", "F", "M", new DateOnly(2009, 1, 2));
        var expected = NewCertificate();
        var certificate = NewCertificate();
        certificate.Id = expected.Id;
        certificate.CreatedById = expected.CreatedById;
        certificate.ApprovedById = expected.ApprovedById;

        Mapper.Map(fields, certificate);

        var formFields = typeof(DraftFields).GetProperties().Select(p => p.Name).ToHashSet();
        foreach (var property in typeof(Certificate).GetProperties().Where(p => !formFields.Contains(p.Name)))
        {
            Assert.Equal(property.GetValue(expected), property.GetValue(certificate));
        }
    }

    [Fact]
    public void Certificate_row_becomes_the_staff_details()
    {
        var row = NewRow();
        var (c, e, i) = (row.Certificate, row.Exam, row.Institution);

        var details = Mapper.Map<CertificateDetails>(row);

        Assert.Equal(
            new CertificateDetails
            {
                Id = c.Id,
                CertificateNo = c.CertificateNo,
                Status = c.Status,
                ExamId = e.Id,
                ExamName = "SSC 2025",
                InstitutionId = i.Id,
                InstitutionName = "Sample School",
                Eiin = "100001",
                RollNo = "77",
                RegistrationNo = "88",
                StudentGroup = StudentGroup.Humanities,
                Gpa = 3.25m,
                StudentName = "Student",
                FatherName = "Father",
                MotherName = "Mother",
                DateOfBirth = new DateOnly(2008, 5, 6),
                RejectionReason = "Wrong GPA",
                CreatedById = c.CreatedById,
                CreatedByName = "Issuer One",
                CreatedAt = Day,
                UpdatedAt = Day.AddDays(1),
                SubmittedAt = Day.AddDays(2),
                IssuedAt = Day.AddDays(3),
                ApprovedByName = "Approver One",
                KeyId = "key-1",
                Version = 42,
            },
            details);
    }

    [Fact]
    public void Certificate_row_becomes_a_list_row()
    {
        var row = NewRow();
        var c = row.Certificate;

        var summary = Mapper.Map<CertificateSummary>(row);

        Assert.Equal(
            new CertificateSummary
            {
                Id = c.Id,
                CertificateNo = c.CertificateNo,
                Status = c.Status,
                ExamName = "SSC 2025",
                RollNo = "77",
                StudentName = "Student",
                InstitutionName = "Sample School",
                Gpa = 3.25m,
                CreatedById = c.CreatedById,
                CreatedByName = "Issuer One",
                CreatedAt = Day,
                SubmittedAt = Day.AddDays(2),
            },
            summary);
    }

    [Fact]
    public void Exam_and_institution_become_items()
    {
        var row = NewRow();

        Assert.Equal(new ExamItem(row.Exam.Id, ExamType.Ssc, 2025, "SSC 2025"), Mapper.Map<ExamItem>(row.Exam));
        Assert.Equal(new InstitutionItem(row.Institution.Id, "100001", "Sample School", "Dhaka", true), Mapper.Map<InstitutionItem>(row.Institution));
    }

    private static CertificateRow NewRow()
    {
        var exam = new Exam { Id = Guid.NewGuid(), Type = ExamType.Ssc, Year = 2025, DisplayName = "SSC 2025" };
        var institution = new Institution { Id = Guid.NewGuid(), Eiin = "100001", Name = "Sample School", District = "Dhaka" };
        var certificate = NewCertificate();
        certificate.ExamId = exam.Id;
        certificate.InstitutionId = institution.Id;
        return new CertificateRow
        {
            Certificate = certificate,
            Exam = exam,
            Institution = institution,
            CreatedByName = "Issuer One",
            ApprovedByName = "Approver One",
            KeyId = "key-1",
        };
    }

    private static Certificate NewCertificate() => new()
    {
        Id = Guid.NewGuid(),
        CertificateNo = "DEB-2025-0000001",
        VerificationToken = "token",
        RollNo = "77",
        RegistrationNo = "88",
        StudentName = "Student",
        FatherName = "Father",
        MotherName = "Mother",
        DateOfBirth = new DateOnly(2008, 5, 6),
        StudentGroup = StudentGroup.Humanities,
        Gpa = 3.25m,
        Status = CertificateStatus.Issued,
        RejectionReason = "Wrong GPA",
        CreatedById = Guid.NewGuid(),
        CreatedAt = Day,
        UpdatedAt = Day.AddDays(1),
        SubmittedAt = Day.AddDays(2),
        IssuedAt = Day.AddDays(3),
        ApprovedById = Guid.NewGuid(),
        Signature = [1, 2],
        RowVersion = 42,
    };
}
