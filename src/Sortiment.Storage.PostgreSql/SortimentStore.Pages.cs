using Microsoft.EntityFrameworkCore;
using Sortiment.Core.Attributes;
using Sortiment.Core.Catalog;
using Sortiment.Core.Products;
using Sortiment.Storage.PostgreSql.Persistence;

namespace Sortiment.Storage.PostgreSql;

public sealed partial class SortimentStore
{
    /// <summary>
    /// Lists one page of the products that match a query, in SKU order without regard to casing, for example for a
    /// paged list in an HTTP API. The products are not loaded for saving; load them with <see cref="LoadAsync"/>.
    /// </summary>
    /// <param name="query">Which products to list.</param>
    /// <param name="after">The SKU of the last product of the previous page, or <see langword="null"/> for the first page.</param>
    /// <param name="limit">The maximum number of products, at least 1.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The products of the page.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is less than 1.</exception>
    public async Task<IReadOnlyList<Product>> ListProductsAsync(
        ProductQuery query,
        Sku? after,
        int limit,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);

        var rows = Filter(query);
        if (after is not null)
        {
            var key = ProductMapper.SkuKey(after);
            rows = rows.Where(row => row.SkuKey.CompareTo(key) > 0);
        }

        var page = await rows.OrderBy(row => row.SkuKey).Take(limit).ToListAsync(cancellationToken);
        return await ToProductsAsync(page, remember: false, cancellationToken);
    }

    /// <summary>
    /// Lists the variants of a product model, in SKU order without regard to casing, for example to check that a
    /// variant's axis values are unique among its siblings (ADR 0015). The variants are not loaded for saving.
    /// </summary>
    /// <param name="productModel">The product model's ID.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The variants.</returns>
    public async Task<IReadOnlyList<Product>> ListVariantsAsync(
        ProductModelId productModel,
        CancellationToken cancellationToken)
    {
        var id = productModel.Value;
        var rows = await _db.Products
            .Where(row => row.ProductModelId == id)
            .OrderBy(row => row.SkuKey)
            .ToListAsync(cancellationToken);
        return await ToProductsAsync(rows, remember: false, cancellationToken);
    }

    /// <summary>
    /// Gets a value indicating whether a product or product model has a value that selects an option, for example
    /// before the option is removed from its attribute.
    /// </summary>
    /// <param name="option">The option's ID.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns><see langword="true"/> if any value selects the option.</returns>
    public async Task<bool> IsOptionUsedAsync(AttributeOptionId option, CancellationToken cancellationToken)
    {
        // Containment of a partial value: any value whose option, or one of whose options, is this one.
        var single = $"[{{\"option\":\"{option.Value}\"}}]";
        var multiple = $"[{{\"options\":[\"{option.Value}\"]}}]";

        return await _db.Products.AnyAsync(
                row => EF.Functions.JsonContains(row.Values, single) || EF.Functions.JsonContains(row.Values, multiple),
                cancellationToken)
            || await _db.ProductModels.AnyAsync(
                row => EF.Functions.JsonContains(row.Values, single) || EF.Functions.JsonContains(row.Values, multiple),
                cancellationToken);
    }
}
