namespace CertVerify.Tools.TestData.Models;

public class ErrorExpectation
{
    public int RowNumber { get; set; }
    public required string Column { get; set; }
    public required string Mistake { get; set; }
}