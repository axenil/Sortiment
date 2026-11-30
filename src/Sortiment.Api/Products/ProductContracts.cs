namespace Sortiment.Api.Products;

/// <summary>
/// A product: a simple product of a family, or a variant of a product model.
/// </summary>
/// <param name="Id">The product's ID. It is read-only.</param>
/// <param name="Sku">The product's SKU.</param>
/// <param name="Family">The product's family code. A variant's family is its model's.</param>
/// <param name="Model">The product model's code of a variant, otherwise <see langword="null"/>.</param>
/// <param name="Enabled">Whether the product is enabled.</param>
/// <param name="Categories">The codes of the categories the product is in itself.</param>
/// <param name="Values">The product's own values.</param>
/// <param name="InheritedCategories">
/// The codes of the categories a variant is in through its model. It is read-only, and empty for a simple product.
/// </param>
/// <param name="InheritedValues">
/// The values a variant has through its model, for the attributes on the model level. It is read-only, and empty for
/// a simple product.
/// </param>
/// <param name="Completeness">The product's completeness in each channel. It is read-only.</param>
internal sealed record ProductResponse(
    Guid Id,
    string Sku,
    string Family,
    string? Model,
    bool Enabled,
    IReadOnlyList<string> Categories,
    IReadOnlyList<ProductValueContract> Values,
    IReadOnlyList<string> InheritedCategories,
    IReadOnlyList<ProductValueContract> InheritedValues,
    IReadOnlyList<ChannelCompletenessResponse> Completeness);

/// <summary>
/// How complete a product is in a channel: whether it has a value for each attribute that its family requires in
/// the channel, in each of the channel's locales.
/// </summary>
/// <param name="Channel">The channel's code.</param>
/// <param name="Complete">Whether the product is complete in every locale of the channel.</param>
/// <param name="Locales">The completeness in each locale of the channel.</param>
internal sealed record ChannelCompletenessResponse(
    string Channel,
    bool Complete,
    IReadOnlyList<LocaleCompletenessResponse> Locales);

/// <summary>
/// How complete a product is in a locale of a channel.
/// </summary>
/// <param name="Locale">The locale tag.</param>
/// <param name="Required">The number of required attributes.</param>
/// <param name="Filled">The number of required attributes that have a value.</param>
/// <param name="Percentage">The share of required attributes that have a value, rounded down, from 0 to 100.</param>
/// <param name="Missing">The codes of the required attributes without a value.</param>
internal sealed record LocaleCompletenessResponse(
    string Locale,
    int Required,
    int Filled,
    int Percentage,
    IReadOnlyList<string> Missing);

/// <summary>
/// Creates a product: a simple product of a family, or a variant of a product model. Exactly one of
/// <paramref name="Family"/> and <paramref name="Model"/> is given.
/// </summary>
/// <param name="Sku">The product's SKU, unique without regard to casing.</param>
/// <param name="Family">The family code of a simple product.</param>
/// <param name="Model">The product model's code of a variant.</param>
/// <param name="Enabled">Whether the product is enabled. It is enabled if this is not given.</param>
/// <param name="Values">The product's values. A variant needs a value for each axis of its family variant.</param>
/// <param name="Categories">The codes of the categories the product is in.</param>
internal sealed record CreateProductRequest(
    string? Sku,
    string? Family = null,
    string? Model = null,
    bool? Enabled = null,
    IReadOnlyList<ProductValueContract?>? Values = null,
    IReadOnlyList<string?>? Categories = null);

/// <summary>
/// Changes a product's SKU.
/// </summary>
/// <param name="Sku">The new SKU, unique without regard to casing.</param>
internal sealed record ChangeSkuRequest(string? Sku);

/// <summary>
/// Moves a simple product to another family. Its values for attributes that the new family does not have are removed.
/// </summary>
/// <param name="Family">The new family's code.</param>
internal sealed record ChangeFamilyRequest(string? Family);

/// <summary>
/// Adds a product or product model to a category.
/// </summary>
/// <param name="Category">The category's code.</param>
internal sealed record AddToCategoryRequest(string? Category);

/// <summary>
/// A product model: the values and categories that the variants of one model share.
/// </summary>
/// <param name="Id">The product model's ID. It is read-only.</param>
/// <param name="Code">The product model's code.</param>
/// <param name="Family">The family's code. It is read-only.</param>
/// <param name="FamilyVariant">The family variant's code.</param>
/// <param name="Categories">The codes of the categories the model is in, and its variants with it.</param>
/// <param name="Values">The model's values, for the attributes on the model level.</param>
internal sealed record ProductModelResponse(
    Guid Id,
    string Code,
    string Family,
    string FamilyVariant,
    IReadOnlyList<string> Categories,
    IReadOnlyList<ProductValueContract> Values);

/// <summary>
/// Creates a product model.
/// </summary>
/// <param name="Code">The product model's code, for example <c>tshirt_basic</c>.</param>
/// <param name="FamilyVariant">The family variant's code, which decides the axes and the attributes on each level.</param>
/// <param name="Values">The model's values, for the attributes on the model level.</param>
/// <param name="Categories">The codes of the categories the model is in.</param>
internal sealed record CreateProductModelRequest(
    string? Code,
    string? FamilyVariant,
    IReadOnlyList<ProductValueContract?>? Values = null,
    IReadOnlyList<string?>? Categories = null);
