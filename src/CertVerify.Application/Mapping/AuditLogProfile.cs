using AutoMapper;
using CertVerify.Application.Auditing;
using CertVerify.Domain.Auditing;

namespace CertVerify.Application.Mapping;

/// <summary>AuditLog model → DTO.</summary>
public sealed class AuditLogProfile : Profile
{
    public AuditLogProfile()
    {
        CreateMap<AuditLogRow, AuditLogItem>()
            .IncludeMembers(r => r.Log)
            .ForMember(i => i.CertificateNo, o => o.Ignore()); // AuditLogReader looks these up for a whole page at once
        CreateMap<AuditLog, AuditLogItem>(MemberList.None);
    }
}
