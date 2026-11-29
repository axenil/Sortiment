using Sortiment.Core.Channels;
using Sortiment.Core.Families;
using Sortiment.Core.Products;

namespace Sortiment.Core.Catalog;

/// <summary>
/// A catalog that products are read from, for example by a channel feed (ADR 0020).
/// </summary>
/// <remarks>
/// Products are streamed, so a whole catalog can be read without holding it in memory. Completeness is not part of the
/// query: calculate it with <see cref="Product.CalculateCompleteness(FamilySchema, Channel)"/>, using schemas from the reader.
/// </remarks>
public interface IProductSource : ICatalogReader
{
    /// <summary>
    /// Streams the products that match a query. Paging, batching and order are up to the source.
    /// </summary>
    /// <param name="query">Which products to return. <see cref="ProductQuery.All"/> returns every product.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The matching products, including variants.</returns>
    IAsyncEnumerable<Product> GetProductsAsync(ProductQuery query, CancellationToken cancellationToken);

    /// <summary>
    /// Finds a product model by ID, for example the model of a variant, to build its <see cref="VariantContext"/>.
    /// </summary>
    /// <param name="id">The model's ID.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The product model, or <see langword="null"/> if there is none.</returns>
    Task<ProductModel?> FindProductModelAsync(ProductModelId id, CancellationToken cancellationToken);
}
