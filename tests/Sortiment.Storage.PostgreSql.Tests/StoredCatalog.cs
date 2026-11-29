using Sortiment.Testing;

namespace Sortiment.Storage.PostgreSql.Tests;

/// <summary>
/// Saves the definitions of a <see cref="TShirtCatalog"/>, in the order their references need.
/// </summary>
public static class StoredCatalog
{
    public static async Task SaveAsync(SortimentStore store, TShirtCatalog catalog, CancellationToken cancellationToken)
    {
        foreach (var channel in new[] { catalog.Ecommerce, catalog.Print })
        {
            (await store.SaveAsync(channel, cancellationToken)).ShouldSucceed();
        }

        foreach (var attribute in catalog.AllAttributes)
        {
            (await store.SaveAsync(attribute, cancellationToken)).ShouldSucceed();
        }

        (await store.SaveAsync(catalog.TShirts, cancellationToken)).ShouldSucceed();
        (await store.SaveAsync(catalog.Accessories, cancellationToken)).ShouldSucceed();
        (await store.SaveAsync(catalog.ByColorAndSize, cancellationToken)).ShouldSucceed();
        (await store.SaveAsync(catalog.WebShop, cancellationToken)).ShouldSucceed();
    }
}
