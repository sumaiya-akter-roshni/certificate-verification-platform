using System.Globalization;
using System.Text;

namespace CertVerify.Verification;

/// <summary>
/// RFC 8785 (JSON Canonicalization Scheme) for flat objects of strings and integers, which is all the
/// certificate format uses. Keys sorted by UTF-16 code units, no spaces, minimal escaping, UTF-8.
/// The same data always gives the same bytes, so the same hash (docs/05_API_Design.md 4.1).
/// </summary>
public static class CanonicalJson
{
    /// <param name="members">Values must be <see cref="string"/>, <see cref="int"/> or <see cref="long"/>.</param>
    public static byte[] Serialize(IReadOnlyDictionary<string, object> members)
    {
        ArgumentNullException.ThrowIfNull(members);

        var json = new StringBuilder("{");
        var first = true;
        foreach (var key in members.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            if (!first)
            {
                json.Append(',');
            }
            first = false;
            WriteString(json, key);
            json.Append(':');
            WriteValue(json, key, members[key]);
        }
        json.Append('}');

        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetBytes(json.ToString());
    }

    private static void WriteValue(StringBuilder json, string key, object value)
    {
        switch (value)
        {
            case string text:
                WriteString(json, text);
                break;
            case int number:
                json.Append(number.ToString(CultureInfo.InvariantCulture));
                break;
            case long number:
                json.Append(number.ToString(CultureInfo.InvariantCulture));
                break;
            default:
                throw new ArgumentException($"Member '{key}' has a type the certificate format does not use: {value?.GetType().Name ?? "null"}.", nameof(value));
        }
    }

    private static void WriteString(StringBuilder json, string text)
    {
        json.Append('"');
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            switch (c)
            {
                case '"': json.Append("\\\""); break;
                case '\\': json.Append("\\\\"); break;
                case '\b': json.Append("\\b"); break;
                case '\f': json.Append("\\f"); break;
                case '\n': json.Append("\\n"); break;
                case '\r': json.Append("\\r"); break;
                case '\t': json.Append("\\t"); break;
                case < ' ':
                    json.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    break;
                default:
                    if (char.IsSurrogate(c) && !(char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])))
                    {
                        throw new ArgumentException("Text contains a broken Unicode character.", nameof(text));
                    }
                    if (char.IsHighSurrogate(c))
                    {
                        json.Append(c).Append(text[++i]);
                    }
                    else
                    {
                        json.Append(c);
                    }
                    break;
            }
        }
        json.Append('"');
    }
}
