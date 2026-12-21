using AutoMapper;
using CertVerify.Application.MasterData;
using CertVerify.Domain.Exams;
using CertVerify.Domain.Institutions;

namespace CertVerify.Application.Mapping;

/// <summary>Exam and Institution models → DTOs.</summary>
public sealed class MasterDataProfile : Profile
{
    public MasterDataProfile()
    {
        CreateMap<Exam, ExamItem>();
        CreateMap<Institution, InstitutionItem>();
    }
}
