namespace CertVerify.Application.Common;

/// <summary>One page of a list.</summary>
/// <param name="Items">The entries of this page. Empty after the last page.</param>
/// <param name="Page">Which page this is, from 1.</param>
/// <param name="PageSize">How many entries a full page has.</param>
/// <param name="TotalCount">How many entries there are on all pages together.</param>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public const int MaxPageSize = 100;

    public static (int Page, int PageSize) Clamp(int? page, int? pageSize) =>
        (Math.Clamp(page ?? 1, 1, int.MaxValue / MaxPageSize), Math.Clamp(pageSize ?? 20, 1, MaxPageSize));
}
