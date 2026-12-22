using CertVerify.Application.Common;
using CertVerify.Domain.Exams;

namespace CertVerify.Application.MasterData;

public sealed record ExamItem(Guid Id, ExamType Type, short Year, string DisplayName);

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
