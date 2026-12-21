namespace CertVerify.Application.Common;

/// <summary>Writes one cell of a CSV file that people open in a spreadsheet.</summary>
public static class CsvCell
{
    /// <summary>
    /// The text in quotes. A spreadsheet runs a cell that starts with one of = + - @ as a formula, so such text gets a ' in front.
    /// </summary>
    public static string Text(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }

        var start = text.AsSpan().TrimStart();
        var safe = !start.IsEmpty && "=+-@".Contains(start[0], StringComparison.Ordinal) ? "'" + text : text;
        return $"\"{safe.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
