using AutoMapper;
using CertVerify.Api.Auth;
using CertVerify.Application.Auth;
using CertVerify.Application.Certificates;
using CertVerify.Application.MasterData;
using CertVerify.Application.PublicVerify;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Ledger;
using static CertVerify.Api.Certificates.CertificateEndpoints;
using static CertVerify.Api.Ledger.LedgerEndpoints;
using static CertVerify.Api.MasterData.MasterDataEndpoints;
using static CertVerify.Api.PublicVerify.PublicVerifyEndpoints;

namespace CertVerify.Api.Mapping;

/// <summary>What the use cases return → the JSON the API sends.</summary>
internal sealed class ApiProfile : Profile
{
    public ApiProfile()
    {
        CreateMap<UserProfile, MeResponse>();
        CreateMap<TwoFactorSetup, TwoFactorSetupResponse>();
        CreateMap<VerificationAnswer, VerifyResponse>();

        CreateMap<ExamItem, ExamResponse>()
            .ForCtorParam(nameof(ExamResponse.Type), o => o.MapFrom(e => e.Type.ToString().ToUpperInvariant()));

        CreateMap<IssuedCertificate, ApprovedResponse>()
            .ForCtorParam(nameof(ApprovedResponse.Status), o => o.MapFrom(_ => CertificateStatus.Issued))
            .ForCtorParam(nameof(ApprovedResponse.KeyId), o => o.MapFrom(c => c.Kid));

        CreateMap<LedgerCheck, LedgerHealthResponse>()
            .ForCtorParam(nameof(LedgerHealthResponse.Status), o => o.MapFrom(c => c.IsHealthy ? LedgerStatus.Healthy : LedgerStatus.Broken));
    }
}
