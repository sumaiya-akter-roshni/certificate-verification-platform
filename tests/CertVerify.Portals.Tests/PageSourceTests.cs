using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace CertVerify.Portals.Tests;

/// <summary>Checks the source of every page, also those behind the login: the browser would silently ignore such code.</summary>
public partial class PageSourceTests
{
    // Lower case only: <EditForm OnSubmit="..."> is a Blazor component, not an inline handler.
    [GeneratedRegex("""<[a-z][^>]*\s(on[a-z]+|style)\s*=|<script(?![^>]*\bsrc=)""")]
    private static partial Regex BlockedByContentPolicy();

    [Fact]
    public void No_page_uses_inline_handlers_styles_or_scripts()
    {
        var pages = Directory.GetFiles(SourceFolder(), "*.razor", SearchOption.AllDirectories);

        Assert.NotEmpty(pages);
        Assert.Empty(pages.Where(page => BlockedByContentPolicy().IsMatch(File.ReadAllText(page))).Select(Path.GetFileName));
    }

    private static string SourceFolder([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "src"));
}
