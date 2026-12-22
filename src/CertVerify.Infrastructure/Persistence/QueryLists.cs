namespace CertVerify.Infrastructure.Persistence;

/// <summary>For queries with a list of values, such as the rolls of an upload.</summary>
internal static class QueryLists
{
    /// <summary>
    /// The most values sent in one query. SQL Server takes at most 2,100 parameters, and EF Core may send each value
    /// of a list as one parameter, so a long list is sent in parts of this size.
    /// </summary>
    public const int PartSize = 1000;
}
