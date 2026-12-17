namespace CertVerify.Domain.Tests;

public class LayerDependencyTests
{
    private static readonly string[] Allowed = [];

    [Fact]
    public void Domain_references_only_allowed_project_layers()
    {
        var projectReferences = AssemblyReference.Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => name.StartsWith("CertVerify.", StringComparison.Ordinal));

        Assert.All(projectReferences, name => Assert.Contains(name, Allowed));
    }
}
