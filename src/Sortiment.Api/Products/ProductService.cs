using Sortiment.Api.Http;
using Sortiment.Core;
using Sortiment.Core.Attributes;
using Sortiment.Core.Catalog;
using Sortiment.Core.Categories;
using Sortiment.Core.Families;
using Sortiment.Core.Products;
using Sortiment.Storage.PostgreSql;

namespace Sortiment.Api.Products;

/// <summary>
/// The operations on products. Each one is one unit of work of the request's store.
/// </summary>
/// <remarks>
/// Values are set through the family schema of a simple product, or the variant context of a variant, so they are
/// validated against the current attribute definitions. The axis values of a variant must differ from those of its
/// siblings, which this service checks because a variant cannot see its siblings (ADR 0015).
/// </remarks>
internal sealed class ProductService(SortimentStore store)
{
    private static readonly ResourceKind Kind = new("product", ErrorContextKeys.Product);

    public async Task<Result<Page<ProductResponse>>> ListAsync(
        string? after,
        int? limit,
        IReadOnlyList<string>? families,
        IReadOnlyList<string>? categories,
        bool? enabledOnly,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var pageSize = Paging.Limit(limit);
        foreach (var error in pageSize.Errors)
        {
            input.Add(error);
        }

        var cursor = after is null ? null : input.Parse(Sku.Create, after, "after");
        var catalog = await ProductCatalog.LoadAsync(store, cancellationToken);
        var query = new ProductQuery
        {
            Families = await FamilyFilterAsync(input, families, cancellationToken),
            Categories = CategoryFilter(catalog, input, categories),
            EnabledOnly = enabledOnly ?? false,
        };
        if (input.HasErrors)
        {
            return Result.Failure<Page<ProductResponse>>(input.Errors);
        }

        var products = await store.ListProductsAsync(query, cursor, pageSize.Value + 1, cancellationToken);
        var page = products.Take(pageSize.Value).ToList();
        var items = new List<ProductResponse>();
        foreach (var product in page)
        {
            items.Add(await ResponseAsync(catalog, product, cancellationToken));
        }

        return Result.Success(new Page<ProductResponse>(items, products.Count > page.Count ? page[^1].Sku.Value : null));
    }

    public async Task<Result<Versioned<ProductResponse>>> GetAsync(string sku, CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var parsed = input.Parse(Sku.Create, sku, "sku");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<ProductResponse>>(input.Errors);
        }

        var batch = await store.LoadAsync([parsed!], [], cancellationToken);
        var found = Changes.Found(batch.Products.SingleOrDefault(), store.VersionOf, Kind, sku);
        return await RespondAsync(await ProductCatalog.LoadAsync(store, cancellationToken), found, cancellationToken);
    }

    public async Task<Result<Versioned<ProductResponse>>> CreateAsync(
        CreateProductRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var catalog = await ProductCatalog.LoadAsync(store, cancellationToken);
        var sku = input.Parse(Sku.Create, request.Sku, "sku");
        FamilySchema? schema = null;
        VariantContext? context = null;
        if (request.Family is not null && request.Model is not null)
        {
            input.Add(ApiErrors.OutOfRange("model", "cannot be given together with 'family'"));
        }
        else if (request.Model is not null)
        {
            context = await ModelContextAsync(catalog, input, request.Model, cancellationToken);
        }
        else if (request.Family is not null)
        {
            schema = await FamilySchemaAsync(input, request.Family, "family", cancellationToken);
        }
        else
        {
            input.Add(ApiErrors.Missing("family"));
        }

        var values = request.Values is null ? [] : Values.Read(catalog, input, request.Values, "values");
        var categories = ProductParts.ReadCategories(catalog, input, request.Categories, "categories");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<ProductResponse>>(input.Errors);
        }

        var created = context is null ? Product.Create(sku!, schema!) : Product.CreateVariant(sku!, context);
        if (created.IsFailure)
        {
            return Result.Failure<Versioned<ProductResponse>>(created.Errors);
        }

        var product = created.Value;
        if (request.Enabled == false)
        {
            product.Disable();
        }

        var target = new Target(product, context, context?.Schema.FamilySchema ?? schema!);
        var outcome = SetValues(target, values);
        if (outcome.IsSuccess)
        {
            outcome = ProductParts.ApplyEach(categories, category => category.Field, category => product.AddCategory(category.Tree, category.Code));
        }

        if (outcome.IsSuccess && context is not null)
        {
            outcome = AxesSet(product, context);
        }

        if (outcome.IsSuccess)
        {
            outcome = await CheckAxesAsync(target, cancellationToken);
        }

        if (outcome.IsSuccess)
        {
            outcome = await store.SaveAsync(new ProductBatch([product], []), cancellationToken);
        }

        return outcome.IsSuccess
            ? await RespondAsync(catalog, Result.Success(new Versioned<Product>(product, store.VersionOf(product)!.Value)), cancellationToken)
            : Result.Failure<Versioned<ProductResponse>>(outcome.Errors);
    }

    public async Task<Result<Versioned<ProductResponse>>> ChangeSkuAsync(
        string sku,
        string? ifMatch,
        ChangeSkuRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var changed = input.Parse(Sku.Create, request.Sku, "sku");
        return await ChangeAsync(
            await ProductCatalog.LoadAsync(store, cancellationToken),
            sku,
            ifMatch,
            input,
            target =>
            {
                target.Product.ChangeSku(changed!);
                return Task.FromResult(Result.Success());
            },
            cancellationToken);
    }

    public async Task<Result<Versioned<ProductResponse>>> SetEnabledAsync(
        string sku,
        string? ifMatch,
        bool enabled,
        CancellationToken cancellationToken) =>
        await ChangeAsync(
            await ProductCatalog.LoadAsync(store, cancellationToken),
            sku,
            ifMatch,
            new RequestReader(),
            target =>
            {
                if (enabled)
                {
                    target.Product.Enable();
                }
                else
                {
                    target.Product.Disable();
                }

                return Task.FromResult(Result.Success());
            },
            cancellationToken);

    public async Task<Result<Versioned<ProductResponse>>> SetValuesAsync(
        string sku,
        string? ifMatch,
        SetValuesRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var catalog = await ProductCatalog.LoadAsync(store, cancellationToken);
        var values = Values.ReadChange(catalog, input, request.Values, "values");
        return await ChangeAsync(
            catalog,
            sku,
            ifMatch,
            input,
            async target =>
            {
                var outcome = SetValues(target, values);
                return outcome.IsSuccess ? await CheckAxesAsync(target, cancellationToken) : outcome;
            },
            cancellationToken);
    }

    public async Task<Result<Versioned<ProductResponse>>> RemoveValueAsync(
        string sku,
        string attribute,
        string? locale,
        string? channel,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var catalog = await ProductCatalog.LoadAsync(store, cancellationToken);
        var definition = AttributeInUrl(catalog, input, attribute);
        var scope = Values.ReadScope(
            catalog,
            input,
            locale,
            channel,
            string.Empty,
            code => ApiErrors.NotFound("channel", ErrorContextKeys.Channel, code));
        return await ChangeAsync(
            catalog,
            sku,
            ifMatch,
            input,
            target =>
            {
                var product = target.Product;
                if (target.Context is { } context && context.Schema.FamilyVariant.Axes.Contains(definition!.Id))
                {
                    return Task.FromResult(Result.Failure(ProductRules.AxisValueRequired(product, definition.Code)));
                }

                return Task.FromResult(product.RemoveValue(definition!.Id, scope!)
                    ? Result.Success()
                    : Result.Failure(ProductRules.NoValue(Kind.Name, sku, definition.Code)));
            },
            cancellationToken);
    }

    public async Task<Result<Versioned<ProductResponse>>> AddCategoryAsync(
        string sku,
        string? ifMatch,
        AddToCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var catalog = await ProductCatalog.LoadAsync(store, cancellationToken);
        var category = ProductParts.ReadCategory(catalog, input, request.Category, "category");
        return await ChangeAsync(
            catalog,
            sku,
            ifMatch,
            input,
            target => Task.FromResult(target.Product.AddCategory(category!.Tree, category.Code)),
            cancellationToken);
    }

    public async Task<Result<Versioned<ProductResponse>>> RemoveCategoryAsync(
        string sku,
        string category,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var catalog = await ProductCatalog.LoadAsync(store, cancellationToken);
        var found = CategoryInUrl(catalog, input, category);
        return await ChangeAsync(
            catalog,
            sku,
            ifMatch,
            input,
            target => Task.FromResult(target.Product.RemoveCategory(found!.Id)
                ? Result.Success()
                : Result.Failure(ProductRules.NotInCategory(Kind.Name, sku, category))),
            cancellationToken);
    }

    public async Task<Result<Versioned<ProductResponse>>> ChangeFamilyAsync(
        string sku,
        string? ifMatch,
        ChangeFamilyRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var schema = request.Family is null
            ? Missing<FamilySchema>(input, "family")
            : await FamilySchemaAsync(input, request.Family, "family", cancellationToken);
        return await ChangeAsync(
            await ProductCatalog.LoadAsync(store, cancellationToken),
            sku,
            ifMatch,
            input,
            target =>
            {
                if (target.Product.IsVariant)
                {
                    return Task.FromResult(Result.Failure(ProductRules.FamilyOfVariant(target.Product)));
                }

                target.Product.ChangeFamily(schema!);
                return Task.FromResult(Result.Success());
            },
            cancellationToken);
    }

    /// <summary>
    /// Builds the response of a product, with its completeness in every channel.
    /// </summary>
    internal static async Task<ProductResponse> ResponseAsync(
        ProductCatalog catalog,
        Product product,
        CancellationToken cancellationToken)
    {
        var schema = await catalog.SchemaAsync(product.FamilyId, cancellationToken);
        var context = product.ProductModelId is { } model ? await catalog.ContextAsync(model, cancellationToken) : null;
        var completeness = catalog.Channels
            .OrderBy(channel => channel.Code.Value, StringComparer.Ordinal)
            .Select(channel => context is null
                ? product.CalculateCompleteness(schema, channel)
                : product.CalculateCompleteness(context, channel))
            .Select(channel => new ChannelCompletenessResponse(
                catalog.Channel(channel.ChannelId)!.Code.Value,
                channel.IsComplete,
                channel.Locales
                    .Select(locale => new LocaleCompletenessResponse(
                        locale.Locale.Code,
                        locale.RequiredCount,
                        locale.FilledCount,
                        locale.Percentage,
                        locale.MissingAttributes.Select(attribute => attribute.Value).ToList()))
                    .ToList()))
            .ToList();

        return new ProductResponse(
            product.Id.Value,
            product.Sku.Value,
            schema.Family.Code.Value,
            context?.Model.Code.Value,
            product.IsEnabled,
            product.Categories.Select(catalog.CategoryCodeOf).ToList(),
            Values.Write(catalog, product.Values),
            context is null ? [] : context.Model.Categories.Select(catalog.CategoryCodeOf).ToList(),
            context is null
                ? []
                : Values.Write(catalog, context.Model.Values.Where(value => context.Schema.IsModelAttribute(value.Attribute))),
            completeness);
    }

    /// <summary>
    /// Finds an attribute that the URL names. A code that no attribute has is not found.
    /// </summary>
    internal static AttributeDefinition? AttributeInUrl(ProductCatalog catalog, RequestReader input, string attribute)
    {
        var code = input.Parse(AttributeCode.Create, attribute, "attribute");
        var definition = code is null ? null : catalog.Attribute(code);
        if (code is not null && definition is null)
        {
            input.Add(ApiErrors.NotFound("attribute", ErrorContextKeys.Attribute, attribute));
        }

        return definition;
    }

    /// <summary>
    /// Finds a category that the URL names. A code that no tree has is not found.
    /// </summary>
    internal static Category? CategoryInUrl(ProductCatalog catalog, RequestReader input, string category)
    {
        var code = input.Parse(CategoryCode.Create, category, "category");
        var found = code is null ? null : catalog.Category(code);
        if (code is not null && found is null)
        {
            input.Add(ApiErrors.NotFound("category", ErrorContextKeys.Category, category));
        }

        return found;
    }

    private static T? Missing<T>(RequestReader input, string field)
        where T : class
    {
        input.Add(ApiErrors.Missing(field));
        return null;
    }

    private static Result SetValues(Target target, IEnumerable<RequestedValue> values) =>
        ProductParts.ApplyEach(
            values,
            value => value.Field,
            value => target.Context is { } context
                ? target.Product.SetValue(context, value.Attribute.Code, value.Scope, value.Value)
                : target.Product.SetValue(target.Schema, value.Attribute.Code, value.Scope, value.Value));

    /// <summary>
    /// Checks that a new variant has a value for each axis, which identifies it among its siblings.
    /// </summary>
    private static Result AxesSet(Product product, VariantContext context)
    {
        var missing = product.Validate(context).Errors
            .Where(error => error.Code == ProductRules.AxisValueMissingCode)
            .ToList();
        return missing.Count == 0 ? Result.Success() : Result.Failure(missing);
    }

    private static HashSet<CategoryId>? CategoryFilter(
        ProductCatalog catalog,
        RequestReader input,
        IReadOnlyList<string>? categories)
    {
        if (categories is null || categories.Count == 0)
        {
            return null;
        }

        var ids = new HashSet<CategoryId>();
        foreach (var category in categories)
        {
            if (input.Parse(CategoryCode.Create, category, "category") is not { } code)
            {
                continue;
            }

            if (catalog.Category(code) is { } found)
            {
                ids.Add(found.Id);
            }
            else
            {
                input.Add(ApiErrors.UnknownReference("category", "category", category));
            }
        }

        return ids;
    }

    private async Task<HashSet<FamilyId>?> FamilyFilterAsync(
        RequestReader input,
        IReadOnlyList<string>? families,
        CancellationToken cancellationToken)
    {
        if (families is null || families.Count == 0)
        {
            return null;
        }

        var stored = (await store.ListFamiliesAsync(cancellationToken))
            .ToDictionary(family => family.Code.Value, family => family.Id, StringComparer.Ordinal);
        var ids = new HashSet<FamilyId>();
        foreach (var family in families)
        {
            if (input.Parse(FamilyCode.Create, family, "family") is not { } code)
            {
                continue;
            }

            if (stored.TryGetValue(code.Value, out var id))
            {
                ids.Add(id);
            }
            else
            {
                input.Add(ApiErrors.UnknownReference("family", "family", family));
            }
        }

        return ids;
    }

    private async Task<FamilySchema?> FamilySchemaAsync(
        RequestReader input,
        string family,
        string field,
        CancellationToken cancellationToken)
    {
        if (input.Parse(FamilyCode.Create, family, field) is not { } code)
        {
            return null;
        }

        var schema = await store.FindFamilySchemaAsync(code, cancellationToken);
        if (schema is null)
        {
            input.Add(ApiErrors.UnknownReference(field, "family", family));
        }

        return schema;
    }

    private async Task<VariantContext?> ModelContextAsync(
        ProductCatalog catalog,
        RequestReader input,
        string model,
        CancellationToken cancellationToken)
    {
        if (input.Parse(ProductModelCode.Create, model, "model") is not { } code)
        {
            return null;
        }

        var batch = await store.LoadAsync([], [code], cancellationToken);
        if (batch.ProductModels.SingleOrDefault() is not { } found)
        {
            input.Add(ApiErrors.UnknownReference("model", "product model", model));
            return null;
        }

        return await catalog.ContextAsync(found, cancellationToken);
    }

    /// <summary>
    /// Checks that a variant's axis values differ from those of every other variant of its model.
    /// </summary>
    private async Task<Result> CheckAxesAsync(Target target, CancellationToken cancellationToken)
    {
        if (target.Context is not { } context || target.Product.AxisCombination(context) is not { } combination)
        {
            return Result.Success();
        }

        var siblings = await store.ListVariantsAsync(context.Model.Id, cancellationToken);
        var taken = siblings.FirstOrDefault(sibling =>
            sibling.Id != target.Product.Id && combination.Equals(sibling.AxisCombination(context)));
        return taken is null
            ? Result.Success()
            : Result.Failure(ProductRules.AxisCombinationTaken(target.Product, context.Model, taken));
    }

    private async Task<Result<Versioned<ProductResponse>>> ChangeAsync(
        ProductCatalog catalog,
        string sku,
        string? ifMatch,
        RequestReader input,
        Func<Target, Task<Result>> change,
        CancellationToken cancellationToken)
    {
        var parsed = input.Parse(Sku.Create, sku, "sku");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<ProductResponse>>(input.Errors);
        }

        var batch = await store.LoadAsync([parsed!], [], cancellationToken);
        var changed = await Changes.ApplyAsync(
            batch.Products.SingleOrDefault(),
            store.VersionOf,
            Kind,
            sku,
            ifMatch,
            async product => await change(await TargetAsync(catalog, batch, product, cancellationToken)),
            product => store.SaveAsync(new ProductBatch([product], []), cancellationToken));
        return await RespondAsync(catalog, changed, cancellationToken);
    }

    private static async Task<Target> TargetAsync(
        ProductCatalog catalog,
        ProductBatch batch,
        Product product,
        CancellationToken cancellationToken)
    {
        if (product.ProductModelId is not { } model)
        {
            return new Target(product, null, await catalog.SchemaAsync(product.FamilyId, cancellationToken));
        }

        var context = await catalog.ContextAsync(
            batch.FindProductModel(model) ?? throw new InvalidOperationException($"The model of variant '{product.Sku}' was not loaded."),
            cancellationToken);
        return new Target(product, context, context.Schema.FamilySchema);
    }

    private static async Task<Result<Versioned<ProductResponse>>> RespondAsync(
        ProductCatalog catalog,
        Result<Versioned<Product>> result,
        CancellationToken cancellationToken) =>
        result.IsSuccess
            ? Result.Success(new Versioned<ProductResponse>(
                await ResponseAsync(catalog, result.Value.Value, cancellationToken),
                result.Value.Version))
            : Result.Failure<Versioned<ProductResponse>>(result.Errors);

    /// <summary>
    /// A product being changed, with the schema or variant context its values are set through.
    /// </summary>
    private sealed record Target(Product Product, VariantContext? Context, FamilySchema Schema);
}
