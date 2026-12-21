namespace CertVerify.Application.Common;

/// <summary>One page of a list (docs/05_API_Design.md section 1: paging).</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public const int MaxPageSize = 100;

    public static (int Page, int PageSize) Clamp(int? page, int? pageSize) =>
        (Math.Clamp(page ?? 1, 1, int.MaxValue / MaxPageSize), Math.Clamp(pageSize ?? 20, 1, MaxPageSize));
}
