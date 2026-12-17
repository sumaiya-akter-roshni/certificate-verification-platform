namespace CertVerify.Application.Tests;

public class LayerDependencyTests
{
    private static readonly string[] Allowed = ["CertVerify.Domain", "CertVerify.Verification"];

    [Fact]
    public void Application_references_only_allowed_project_layers()
    {
        var projectReferences = AssemblyReference.Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => name.StartsWith("CertVerify.", StringComparison.Ordinal));

        Assert.All(projectReferences, name => Assert.Contains(name, Allowed));
    }
}
