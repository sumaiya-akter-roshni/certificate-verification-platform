using AutoMapper;
using CertVerify.Application.Certificates;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.Mapping;

/// <summary>Certificate model ↔ DTOs.</summary>
public sealed class CertificateProfile : Profile
{
    public CertificateProfile()
    {
        // Form → model. Only the fields of the form are written; status, signature and dates are never touched.
        CreateMap<DraftFields, Certificate>(MemberList.Source)
            .ForMember(c => c.StudentGroup, o => o.MapFrom(f => Enum.Parse<StudentGroup>(f.StudentGroup!.Trim(), true)))
            .ForSourceMember(f => f.StudentGroup, o => o.DoNotValidate()) // used in the line above
            .AddTransform<string>(text => text.Trim());

        // Model → DTO. Fields not named here come from the certificate itself, by name.
        CreateMap<CertificateRow, CertificateDetails>()
            .IncludeMembers(r => r.Certificate)
            .ForMember(d => d.Id, o => o.MapFrom(r => r.Certificate.Id))
            .ForMember(d => d.ExamName, o => o.MapFrom(r => r.Exam.DisplayName))
            .ForMember(d => d.Eiin, o => o.MapFrom(r => r.Institution.Eiin))
            .ForMember(d => d.Version, o => o.MapFrom(r => r.Certificate.RowVersion));
        CreateMap<Certificate, CertificateDetails>(MemberList.None);

        CreateMap<CertificateRow, CertificateSummary>()
            .IncludeMembers(r => r.Certificate)
            .ForMember(d => d.Id, o => o.MapFrom(r => r.Certificate.Id))
            .ForMember(d => d.ExamName, o => o.MapFrom(r => r.Exam.DisplayName));
        CreateMap<Certificate, CertificateSummary>(MemberList.None);
    }
}
