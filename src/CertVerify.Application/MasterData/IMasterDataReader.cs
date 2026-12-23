using CertVerify.Application.Common;
using CertVerify.Domain.Exams;

namespace CertVerify.Application.MasterData;

public sealed record ExamItem(Guid Id, ExamType Type, short Year, string DisplayName);

/// <summary>A school or college.</summary>
/// <param name="Id">The id of the institute. A draft names it in `institutionId`.</param>
/// <param name="Eiin">Its number, 6 digits.</param>
/// <param name="Name">Its name.</param>
/// <param name="District">The district it is in.</param>
/// <param name="IsActive">False when it is closed. New drafts cannot name it then.</param>
public sealed record InstitutionItem(Guid Id, string Eiin, string Name, string District, bool IsActive);

/// <summary>Exams and institutions for dropdowns and checks.</summary>
public interface IMasterDataReader
{
    Task<IReadOnlyList<ExamItem>> ListExamsAsync(CancellationToken cancellationToken = default);

    Task<ExamItem?> FindExamAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Institutions whose name or EIIN contains <paramref name="search"/>, ordered by name. Closed ones only when asked for.</summary>
    Task<PagedResult<InstitutionItem>> SearchInstitutionsAsync(string? search, bool includeInactive, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<InstitutionItem?> FindInstitutionAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> IsActiveInstitutionAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>The institutions with these EIINs, closed ones too. An EIIN nobody has is left out.</summary>
    Task<IReadOnlyList<InstitutionItem>> FindInstitutionsAsync(IReadOnlyCollection<string> eiins, CancellationToken cancellationToken = default);
}
