using CertVerify.Application.Common;

namespace CertVerify.Application.Tests.Common;

public class CsvCellTests
{
    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("Dhaka Model School", "\"Dhaka Model School\"")]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [InlineData("two\nlines", "\"two\nlines\"")]
    public void Text_is_quoted(string? text, string expected) => Assert.Equal(expected, CsvCell.Text(text));

    /// <summary>A spreadsheet runs a cell that starts with one of these as a formula.</summary>
    [Theory]
    [InlineData("=1+1")]
    [InlineData("+880")]
    [InlineData("-5")]
    [InlineData("@SUM(A1)")]
    [InlineData("\t=1")]
    [InlineData("\r=1")]
    [InlineData("  =1+1")]
    public void A_formula_is_made_harmless(string text) => Assert.Equal($"\"'{text}\"", CsvCell.Text(text));
}
