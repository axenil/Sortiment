using System.Reflection;

namespace Sortiment.ArchitectureTests;

public sealed class StorageDependencyTests
{
    private static readonly Assembly StorageAssembly = Assembly.Load("Sortiment.Storage.PostgreSql");

    [Fact]
    public void StorageReferencesNoSortimentPackageButCore()
    {
        var sortimentReferences = StorageAssembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .Where(name => name?.StartsWith("Sortiment.", StringComparison.Ordinal) ?? false)
            .ToList();

        sortimentReferences.ShouldBe(["Sortiment.Core"]);
    }

    [Fact]
    public void StorageReferencesNoHostingFramework()
    {
        var hostingReferences = StorageAssembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .Where(name => name.StartsWith("Aspire.", StringComparison.Ordinal)
                || name.StartsWith("Microsoft.AspNetCore.", StringComparison.Ordinal))
            .ToList();

        hostingReferences.ShouldBeEmpty();
    }
}
