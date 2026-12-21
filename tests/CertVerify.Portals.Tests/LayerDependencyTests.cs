using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace CertVerify.Portals.Tests;

/// <summary>Presentation tier: the portals reach the business logic and the data only through the API.</summary>
public class LayerDependencyTests
{
    [Theory]
    [InlineData("CertVerify.AdminPortal")]
    [InlineData("CertVerify.PublicPortal")]
    public void Portal_references_no_other_tier(string project)
    {
        var references = XDocument.Load(ProjectFile(project)).Descendants("ProjectReference")
            .Select(r => r.Attribute("Include")!.Value.Split('\\', '/')[^1]);

        Assert.Equal(["CertVerify.WebDefaults.csproj"], references);
    }

    private static string ProjectFile(string project, [CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "src", project, project + ".csproj"));
}
