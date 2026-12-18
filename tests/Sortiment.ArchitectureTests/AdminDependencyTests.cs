using System.Reflection;

namespace Sortiment.ArchitectureTests;

public sealed class AdminDependencyTests
{
    [Fact]
    public void TheAdminReferencesNoSortimentProjectButServiceDefaults()
    {
        // The admin is a client of the public API, so everything it does an integration can do too (ADR 0023).
        var sortimentReferences = Assembly.Load("Sortiment.Admin")
            .GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .Where(name => name?.StartsWith("Sortiment.", StringComparison.Ordinal) ?? false)
            .ToList();

        sortimentReferences.ShouldBe(["Sortiment.ServiceDefaults"]);
    }
}
