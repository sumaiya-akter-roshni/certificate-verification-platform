using AutoMapper;
using CertVerify.Application.BulkUploads;
using CertVerify.Application.Certificates;
using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.Mapping;

/// <summary>Checked rows → BulkUpload models, and saved errors → DTOs.</summary>
public sealed class BulkUploadProfile : Profile
{
    /// <summary>The key, in the options of <c>Map</c>, of the upload that the rows belong to.</summary>
    public const string UploadId = nameof(BulkUploadRow.BulkUploadId);

    public BulkUploadProfile()
    {
        CreateMap<ValidRow, BulkUploadRow>()
            .IncludeMembers(r => r.Fields)
            .ForMember(r => r.BulkUploadId, o => o.MapFrom((_, _, _, context) => (Guid)context.Items[UploadId]))
            .ForMember(r => r.ExamId, o => o.MapFrom(r => r.Exam.Id));
        CreateMap<DraftFields, BulkUploadRow>(MemberList.None)
            .ForMember(r => r.StudentGroup, o => o.MapFrom(f => Enum.Parse<StudentGroup>(f.StudentGroup!, true)));

        // An imported row becomes a draft: the handler sets who made it, when, and its state.
        CreateMap<BulkUploadRow, Certificate>(MemberList.None)
            .ForMember(c => c.Id, o => o.Ignore())
            .ForMember(c => c.Status, o => o.Ignore())
            .ForMember(c => c.CreatedAt, o => o.Ignore())
            .ForMember(c => c.BulkUploadId, o => o.MapFrom(r => r.BulkUploadId));

        CreateMap<RowError, BulkUploadRowError>()
            .ForMember(e => e.Id, o => o.Ignore())
            .ForMember(e => e.BulkUploadId, o => o.MapFrom((_, _, _, context) => (Guid)context.Items[UploadId]))
            .ForMember(e => e.ColumnName, o => o.MapFrom(e => e.Column));
        CreateMap<BulkUploadRowError, RowError>()
            .ForCtorParam(nameof(RowError.Column), o => o.MapFrom(e => e.ColumnName));
    }
}
