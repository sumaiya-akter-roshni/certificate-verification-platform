using System.Text;

namespace CertVerify.Verification.Tests;

public class CanonicalJsonTests
{
    private static string Json(Dictionary<string, object> members) => Encoding.UTF8.GetString(CanonicalJson.Serialize(members));

    [Fact]
    public void Keys_are_sorted_and_there_are_no_spaces()
    {
        var json = Json(new() { ["year"] = 2025, ["no"] = "DEB-2025-0000001", ["v"] = 1, ["gpa"] = "5.00" });

        Assert.Equal("""{"gpa":"5.00","no":"DEB-2025-0000001","v":1,"year":2025}""", json);
    }

    [Fact]
    public void Insertion_order_does_not_change_the_bytes()
    {
        var a = CanonicalJson.Serialize(new Dictionary<string, object> { ["a"] = "1", ["b"] = "2" });
        var b = CanonicalJson.Serialize(new Dictionary<string, object> { ["b"] = "2", ["a"] = "1" });

        Assert.Equal(a, b);
    }

    [Fact]
    public void Only_the_required_characters_are_escaped()
    {
        var json = Json(new() { ["s"] = "a\"b\\c\nd\te\u0001f/g<h>" });

        Assert.Equal("{\"s\":\"a\\\"b\\\\c\\nd\\te\\u0001f/g<h>\"}", json);
    }

    [Fact]
    public void Bangla_text_is_written_as_plain_UTF8()
    {
        var bytes = CanonicalJson.Serialize(new Dictionary<string, object> { ["name"] = "সুমাইয়া" });

        Assert.Equal("{\"name\":\"সুমাইয়া\"}", Encoding.UTF8.GetString(bytes));
        Assert.DoesNotContain("\\u", Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
    }

    [Fact]
    public void Broken_unicode_and_other_types_are_refused()
    {
        Assert.Throws<ArgumentException>(() => CanonicalJson.Serialize(new Dictionary<string, object> { ["s"] = "\ud800" }));
        Assert.Throws<ArgumentException>(() => CanonicalJson.Serialize(new Dictionary<string, object> { ["gpa"] = 5.0m }));
    }
}
