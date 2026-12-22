using System.Text.Json;
using AutoMapper;
using CertVerify.Api.Auth;
using CertVerify.Application.Auditing;
using CertVerify.Application.Auth;
using CertVerify.Application.Certificates;
using CertVerify.Application.Dashboard;
using CertVerify.Application.MasterData;
using CertVerify.Application.PublicVerify;
using CertVerify.Application.Signing;
using CertVerify.Application.Users;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.VerificationLogs;
using static CertVerify.Api.Auditing.AuditLogEndpoints;
using static CertVerify.Api.Certificates.CertificateEndpoints;
using static CertVerify.Api.Dashboard.DashboardEndpoints;
using static CertVerify.Api.Ledger.LedgerEndpoints;
using static CertVerify.Api.MasterData.MasterDataEndpoints;
using static CertVerify.Api.PublicVerify.PublicVerifyEndpoints;
using static CertVerify.Api.Signing.SigningKeyEndpoints;
using static CertVerify.Api.Users.UserEndpoints;

namespace CertVerify.Api.Mapping;

/// <summary>What the use cases return → the JSON the API sends.</summary>
internal sealed class ApiProfile : Profile
{
    public ApiProfile()
    {
        CreateMap<UserProfile, MeResponse>();
        CreateMap<StaffMember, StaffResponse>();
        CreateMap<StaffInvite, InviteResponse>()
            .ForCtorParam(nameof(InviteResponse.InviteToken), o => o.MapFrom(i => i.Token));
        CreateMap<TwoFactorSetup, TwoFactorSetupResponse>();
        CreateMap<VerificationAnswer, VerifyResponse>();

        CreateMap<ExamItem, ExamResponse>()
            .ForCtorParam(nameof(ExamResponse.Type), o => o.MapFrom(e => e.Type.ToString().ToUpperInvariant()));

        CreateMap<IssuedCertificate, ApprovedResponse>()
            .ForCtorParam(nameof(ApprovedResponse.Status), o => o.MapFrom(_ => CertificateStatus.Issued))
            .ForCtorParam(nameof(ApprovedResponse.KeyId), o => o.MapFrom(c => c.Kid));

        CreateMap<RevokedCertificate, RevokedResponse>()
            .ForCtorParam(nameof(RevokedResponse.Status), o => o.MapFrom(_ => CertificateStatus.Revoked));

        CreateMap<AuditLogItem, AuditLogResponse>()
            .ForCtorParam(nameof(AuditLogResponse.Details), o => o.MapFrom(i => Json(i.Details)))
            .ForCtorParam(nameof(AuditLogResponse.IpAddress), o => o.MapFrom(i => i.IpAddress == null ? null : i.IpAddress.ToString()));
        CreateMap<AuditLogItem, HistoryResponse>()
            .ForCtorParam(nameof(HistoryResponse.Details), o => o.MapFrom(i => Json(i.Details)));

        CreateMap<LedgerCheck, LedgerHealthResponse>()
            .ForCtorParam(nameof(LedgerHealthResponse.Status), o => o.MapFrom(c => StatusOf(c)));
        CreateMap<LedgerCheck, LedgerHeadResponse>()
            .ForCtorParam(nameof(LedgerHeadResponse.Sequence), o => o.MapFrom(c => c.EntriesChecked))
            .ForCtorParam(nameof(LedgerHeadResponse.EntryHash), o => o.MapFrom(c => Convert.ToHexStringLower(c.LastEntryHash!)));

        CreateMap<DailyMerkleRoot, DailyRootResponse>()
            .ForCtorParam(nameof(DailyRootResponse.RootHash), o => o.MapFrom(r => Convert.ToHexStringLower(r.RootHash)));

        CreateMap<SigningKeySummary, SigningKeyResponse>();
        CreateMap<SigningKeyList, SigningKeysResponse>()
            .ForCtorParam(nameof(SigningKeysResponse.ServerKey), o => o.MapFrom(l => new ServerKeyResponse(l.ServerKey.Kid, l.ServerKey.Fingerprint, l.ServerKeyStatus)));

        CreateMap<RecentVerification, RecentVerificationResponse>();
        CreateMap<IReadOnlyDictionary<CertificateStatus, int>, CertificateCounts>()
            .ForCtorParam(nameof(CertificateCounts.Draft), o => o.MapFrom(counts => counts.GetValueOrDefault(CertificateStatus.Draft)))
            .ForCtorParam(nameof(CertificateCounts.PendingApproval), o => o.MapFrom(counts => counts.GetValueOrDefault(CertificateStatus.PendingApproval)))
            .ForCtorParam(nameof(CertificateCounts.Issued), o => o.MapFrom(counts => counts.GetValueOrDefault(CertificateStatus.Issued)))
            .ForCtorParam(nameof(CertificateCounts.Revoked), o => o.MapFrom(counts => counts.GetValueOrDefault(CertificateStatus.Revoked)));
        CreateMap<IReadOnlyDictionary<VerificationResult, int>, VerificationCounts>()
            .ForCtorParam(nameof(VerificationCounts.Authentic), o => o.MapFrom(counts => counts.GetValueOrDefault(VerificationResult.Authentic)))
            .ForCtorParam(nameof(VerificationCounts.Revoked), o => o.MapFrom(counts => counts.GetValueOrDefault(VerificationResult.Revoked)))
            .ForCtorParam(nameof(VerificationCounts.Tampered), o => o.MapFrom(counts => counts.GetValueOrDefault(VerificationResult.Tampered)))
            .ForCtorParam(nameof(VerificationCounts.Invalid), o => o.MapFrom(counts => counts.GetValueOrDefault(VerificationResult.Invalid)));
        CreateMap<DashboardSummary, DashboardResponse>()
            .ForCtorParam(nameof(DashboardResponse.Ledger), o => o.MapFrom(s => new LedgerSummary(StatusOf(s.LastCheck), s.LastCheck == null ? null : s.LastCheck.CheckedAt)));
    }

    private static JsonElement? Json(string? document) => document is null ? null : JsonSerializer.Deserialize<JsonElement>(document);
}
