using System.Globalization;
using System.Text.Json;

namespace CertVerify.Verification;

/// <summary>
/// The signed content of a certificate (docs/05_API_Design.md 4.1). Only public fields, plus
/// <see cref="PrivateDigest"/> which protects the private fields without showing them.
/// </summary>
public sealed record CertificatePayload(
    string CertificateNo,
    string StudentName,
    string Exam,
    int Year,
    string Group,
    string InstitutionEiin,
    string Gpa,
    string IssueDate,
    string PrivateDigest)
{
    public const int FormatVersion = 1;

    /// <summary>GPA as the payload writes it: always 2 decimals, so no rounding can change it.</summary>
    public static string FormatGpa(decimal gpa) => gpa.ToString("0.00", CultureInfo.InvariantCulture);

    public static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public byte[] ToCanonicalJson() => CanonicalJson.Serialize(new Dictionary<string, object>
    {
        ["v"] = FormatVersion,
        ["no"] = CertificateNo,
        ["name"] = StudentName,
        ["exam"] = Exam,
        ["year"] = Year,
        ["grp"] = Group,
        ["inst"] = InstitutionEiin,
        ["gpa"] = Gpa,
        ["iss"] = IssueDate,
        ["pd"] = PrivateDigest,
    });

    /// <summary>Reads a payload; null if it is not a version-1 certificate payload.</summary>
    public static CertificatePayload? TryParse(ReadOnlySpan<byte> json)
    {
        try
        {
            using var document = JsonDocument.Parse(json.ToArray());
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("v", out var v) || v.ValueKind != JsonValueKind.Number || v.GetInt32() != FormatVersion)
            {
                return null;
            }

            return new CertificatePayload(
                Text(root, "no"), Text(root, "name"), Text(root, "exam"), root.GetProperty("year").GetInt32(),
                Text(root, "grp"), Text(root, "inst"), Text(root, "gpa"), Text(root, "iss"), Text(root, "pd"));
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private static string Text(JsonElement root, string name) =>
        root.GetProperty(name).GetString() ?? throw new FormatException($"'{name}' is empty.");
}
