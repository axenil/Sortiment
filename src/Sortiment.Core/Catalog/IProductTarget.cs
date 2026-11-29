using Sortiment.Core.Products;

namespace Sortiment.Core.Catalog;

/// <summary>
/// A catalog that products and product models are written to in batches, such as Sortiment's storage or a web shop
/// that an import writes to directly (ADR 0020).
/// </summary>
/// <remarks>
/// Load the existing products and models of a batch with <see cref="LoadAsync"/>, change them and add new ones with
/// the normal domain API, and save the whole batch with <see cref="SaveAsync"/>. A batch that is never saved changes
/// nothing, which is how dry runs work. The target does not delete.
/// </remarks>
public interface IProductTarget : ICatalogReader
{
    /// <summary>
    /// Loads the existing products and product models of a batch.
    /// </summary>
    /// <param name="skus">The SKUs of the products to load. SKUs compare without regard to casing.</param>
    /// <param name="productModels">The codes of the product models to load.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A batch with the products and models that exist. Those that do not exist are missing from it. The batch also
    /// holds the product model of every loaded variant, so that its <see cref="VariantContext"/> can be built.
    /// </returns>
    Task<ProductBatch> LoadAsync(
        IReadOnlyCollection<Sku> skus,
        IReadOnlyCollection<ProductModelCode> productModels,
        CancellationToken cancellationToken);

    /// <summary>
    /// Saves every product and product model in a batch, inserting new ones and updating existing ones by ID. The
    /// batch is saved completely or not at all.
    /// </summary>
    /// <param name="batch">The batch to save.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// Success, or the errors <c>product_target.sku_taken</c>, <c>product_target.model_code_taken</c> and
    /// <c>product_target.conflict</c> for every problem in the batch, in which case nothing is saved.
    /// </returns>
    Task<Result> SaveAsync(ProductBatch batch, CancellationToken cancellationToken);
}
