namespace CertVerify.Application.Certificates;

/// <summary>Hands out DEB-YYYY-NNNNNNN numbers (FR-SIGN-01). Starts from 1 each year; no gaps when a transaction rolls back.</summary>
public interface ICertificateNumbers
{
    /// <summary>Must run inside a transaction: the year's counter stays locked until it ends.</summary>
    Task<string> NextAsync(int year, CancellationToken cancellationToken = default);

    public static string Format(int year, int value) => $"DEB-{year:D4}-{value:D7}";
}
