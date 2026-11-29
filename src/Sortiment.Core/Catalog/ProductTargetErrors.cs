using Sortiment.Core.Products;

namespace Sortiment.Core.Catalog;

/// <summary>
/// The expected failures of <see cref="IProductTarget.SaveAsync"/> (ADR 0020). Targets outside Sortiment.Core use
/// these so that every target reports the same codes, messages and context.
/// </summary>
public static class ProductTargetErrors
{
    /// <summary>
    /// The error <c>product_target.sku_taken</c>: a product in the batch has a SKU that another product already has.
    /// </summary>
    /// <param name="sku">The SKU.</param>
    /// <returns>The error, with the SKU in its context.</returns>
    public static ResultError SkuTaken(Sku sku)
    {
        ArgumentNullException.ThrowIfNull(sku);

        return new ResultError("product_target.sku_taken", $"SKU '{sku}' is already used by another product.")
            .WithContext(ErrorContextKeys.Product, sku.Value);
    }

    /// <summary>
    /// The error <c>product_target.model_code_taken</c>: a product model in the batch has a code that another product
    /// model already has.
    /// </summary>
    /// <param name="code">The model code.</param>
    /// <returns>The error, with the code in its context.</returns>
    public static ResultError ModelCodeTaken(ProductModelCode code)
    {
        ArgumentNullException.ThrowIfNull(code);

        return new ResultError(
                "product_target.model_code_taken",
                $"Product model code '{code}' is already used by another product model.")
            .WithContext(ErrorContextKeys.ProductModel, code.Value);
    }

    /// <summary>
    /// The error <c>product_target.conflict</c> for a product that was changed in the target after it was loaded.
    /// </summary>
    /// <param name="sku">The product's SKU, as loaded.</param>
    /// <returns>The error, with the SKU in its context.</returns>
    public static ResultError Conflict(Sku sku)
    {
        ArgumentNullException.ThrowIfNull(sku);

        return new ResultError(
                "product_target.conflict",
                $"Product '{sku}' was changed by someone else after it was loaded. Load it again and reapply the changes.")
            .WithContext(ErrorContextKeys.Product, sku.Value);
    }

    /// <summary>
    /// The error <c>product_target.conflict</c> for a product model that was changed in the target after it was
    /// loaded.
    /// </summary>
    /// <param name="code">The model's code.</param>
    /// <returns>The error, with the code in its context.</returns>
    public static ResultError Conflict(ProductModelCode code)
    {
        ArgumentNullException.ThrowIfNull(code);

        return new ResultError(
                "product_target.conflict",
                $"Product model '{code}' was changed by someone else after it was loaded. Load it again and reapply the changes.")
            .WithContext(ErrorContextKeys.ProductModel, code.Value);
    }
}
