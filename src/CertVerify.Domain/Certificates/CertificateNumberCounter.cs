namespace CertVerify.Domain.Certificates;

/// <summary>Last certificate number used in a year. The row is locked while a number is taken.</summary>
public class CertificateNumberCounter
{
    public short Year { get; set; }
    public int LastValue { get; set; }
}
