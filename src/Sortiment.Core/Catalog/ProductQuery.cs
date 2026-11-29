using Sortiment.Core.Categories;
using Sortiment.Core.Families;
using Sortiment.Core.Products;

namespace Sortiment.Core.Catalog;

/// <summary>
/// Which products an <see cref="IProductSource"/> returns (ADR 0020). Each filter that is set narrows the result, and
/// a product must match all of them.
/// </summary>
/// <example>
/// <code>
/// var query = ProductQuery.All with { Families = new HashSet&lt;FamilyId&gt; { tShirts.Id }, EnabledOnly = true };
/// </code>
/// </example>
public sealed record ProductQuery
{
    /// <summary>
    /// Gets a query that matches every product.
    /// </summary>
    public static ProductQuery All { get; } = new();

    /// <summary>
    /// Gets the families whose products match, or <see langword="null"/> for every family. An empty set matches no
    /// product.
    /// </summary>
    public IReadOnlySet<FamilyId>? Families { get; init; }

    /// <summary>
    /// Gets the categories whose products match, or <see langword="null"/> for products in any category or none. A
    /// product matches if it is in at least one of them itself or through its product model. Subcategories are not
    /// included; list them to match their products too. An empty set matches no product.
    /// </summary>
    public IReadOnlySet<CategoryId>? Categories { get; init; }

    /// <summary>
    /// Gets a value indicating whether only enabled products match.
    /// </summary>
    public bool EnabledOnly { get; init; }

    /// <summary>
    /// Gets a value indicating whether a product matches the query, for sources that filter in memory.
    /// </summary>
    /// <param name="product">The product.</param>
    /// <param name="productModel">The product's model if it is a variant, otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if the product matches every filter.</returns>
    /// <exception cref="ArgumentException">
    /// The product is a variant and <paramref name="productModel"/> is not its model, or the product is not a variant
    /// and a model is given.
    /// </exception>
    public bool Matches(Product product, ProductModel? productModel)
    {
        ArgumentNullException.ThrowIfNull(product);

        if (product.ProductModelId != productModel?.Id)
        {
            throw new ArgumentException(
                product.ProductModelId is null
                    ? $"Product '{product.Sku}' is not a variant, so it has no product model."
                    : $"The product model must be the model of variant '{product.Sku}'.",
                nameof(productModel));
        }

        if (EnabledOnly && !product.IsEnabled)
        {
            return false;
        }

        if (Families is not null && !Families.Contains(product.FamilyId))
        {
            return false;
        }

        if (Categories is null)
        {
            return true;
        }

        var categories = productModel is null ? product.Categories : product.EffectiveCategories(productModel);
        return categories.Any(Categories.Contains);
    }
}
