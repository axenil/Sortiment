using Sortiment.Api.Http;
using Sortiment.Core;
using Sortiment.Core.Attributes;
using Sortiment.Core.Products;

namespace Sortiment.Api.Products;

/// <summary>
/// The errors of rules that span products and product models, which the application services check (ADR 0015), and
/// of product parts that a URL names but that are not there.
/// </summary>
internal static class ProductRules
{
    /// <summary>
    /// The code of the domain's error for a variant without a value for an axis.
    /// </summary>
    public const string AxisValueMissingCode = "product.axis_value_missing";

    public static ResultError AxisCombinationTaken(Product product, ProductModel model, Product sibling) =>
        new ResultError(
                "product.axis_combination_taken",
                $"Product model '{model.Code}' already has variant '{sibling.Sku}' with the axis values of product '{product.Sku}'.")
            .WithContext(ErrorContextKeys.Product, product.Sku.Value)
            .WithContext(ErrorContextKeys.ProductModel, model.Code.Value);

    public static ResultError AxisValueRequired(Product product, AttributeCode axis) =>
        new ResultError(
                "product.axis_value_required",
                $"The value of axis '{axis}' cannot be removed from variant '{product.Sku}'. Set another value instead.")
            .WithContext(ErrorContextKeys.Product, product.Sku.Value)
            .WithContext(ErrorContextKeys.Attribute, axis.Value);

    public static ResultError FamilyOfVariant(Product product) =>
        new ResultError(
                "product.family_of_variant",
                $"Product '{product.Sku}' is a variant, so its family is its product model's and cannot be changed.")
            .WithContext(ErrorContextKeys.Product, product.Sku.Value);

    public static ResultError NoValue(string kind, string code, AttributeCode attribute) =>
        new ResultError(ApiErrors.NotFoundCode, $"The {kind} '{code}' has no value of attribute '{attribute}' in that scope.")
            .WithContext(ErrorContextKeys.Attribute, attribute.Value);

    public static ResultError NotInCategory(string kind, string code, string category) =>
        new ResultError(ApiErrors.NotFoundCode, $"The {kind} '{code}' is not in category '{category}'.")
            .WithContext(ErrorContextKeys.Category, category);
}
