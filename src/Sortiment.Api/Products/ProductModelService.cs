using Sortiment.Api.Http;
using Sortiment.Core;
using Sortiment.Core.Catalog;
using Sortiment.Core.Families;
using Sortiment.Core.Products;
using Sortiment.Storage.PostgreSql;

namespace Sortiment.Api.Products;

/// <summary>
/// The operations on product models. Each one is one unit of work of the request's store.
/// </summary>
/// <remarks>
/// A model holds the values of the attributes on the model level of its family variant, and its variants inherit
/// them, so changing a model changes the effective values and completeness of every variant.
/// </remarks>
internal sealed class ProductModelService(SortimentStore store)
{
    private static readonly ResourceKind Kind = new("product model", ErrorContextKeys.ProductModel);

    public async Task<Result<Versioned<ProductModelResponse>>> GetAsync(string code, CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var parsed = input.Parse(ProductModelCode.Create, code, "code");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<ProductModelResponse>>(input.Errors);
        }

        var batch = await store.LoadAsync([], [parsed!], cancellationToken);
        var found = Changes.Found(batch.ProductModels.SingleOrDefault(), store.VersionOf, Kind, code);
        return await RespondAsync(await ProductCatalog.LoadAsync(store, cancellationToken), found, cancellationToken);
    }

    public async Task<Result<Page<ProductResponse>>> ListVariantsAsync(
        string code,
        string? after,
        int? limit,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var parsed = input.Parse(ProductModelCode.Create, code, "code");
        var pageSize = Paging.Limit(limit);
        foreach (var error in pageSize.Errors)
        {
            input.Add(error);
        }

        if (input.HasErrors)
        {
            return Result.Failure<Page<ProductResponse>>(input.Errors);
        }

        var batch = await store.LoadAsync([], [parsed!], cancellationToken);
        if (batch.ProductModels.SingleOrDefault() is not { } model)
        {
            return Result.Failure<Page<ProductResponse>>(ApiErrors.NotFound(Kind.Name, Kind.ContextKey, code));
        }

        var catalog = await ProductCatalog.LoadAsync(store, cancellationToken);
        await catalog.ContextAsync(model, cancellationToken);
        var variants = await store.ListVariantsAsync(model.Id, cancellationToken);
        var page = Paging.Take(variants, variant => variant.Sku.Value, after, pageSize.Value, products => products);
        var items = new List<ProductResponse>();
        foreach (var variant in page.Items)
        {
            items.Add(await ProductService.ResponseAsync(catalog, variant, cancellationToken));
        }

        return Result.Success(new Page<ProductResponse>(items, page.Next));
    }

    public async Task<Result<Versioned<ProductModelResponse>>> CreateAsync(
        CreateProductModelRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var catalog = await ProductCatalog.LoadAsync(store, cancellationToken);
        var code = input.Parse(ProductModelCode.Create, request.Code, "code");
        VariantSchema? schema = null;
        if (request.FamilyVariant is null)
        {
            input.Add(ApiErrors.Missing("familyVariant"));
        }
        else if (input.Parse(FamilyVariantCode.Create, request.FamilyVariant, "familyVariant") is { } familyVariant)
        {
            schema = await store.FindVariantSchemaAsync(familyVariant, cancellationToken);
            if (schema is null)
            {
                input.Add(ApiErrors.UnknownReference("familyVariant", "family variant", request.FamilyVariant));
            }
        }

        var values = request.Values is null ? [] : Values.Read(catalog, input, request.Values, "values");
        var categories = ProductParts.ReadCategories(catalog, input, request.Categories, "categories");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<ProductModelResponse>>(input.Errors);
        }

        var created = ProductModel.Create(code!, schema!);
        if (created.IsFailure)
        {
            return Result.Failure<Versioned<ProductModelResponse>>(created.Errors);
        }

        var model = created.Value;
        var outcome = SetValues(model, schema!, values);
        if (outcome.IsSuccess)
        {
            outcome = ProductParts.ApplyEach(categories, category => category.Field, category => model.AddCategory(category.Tree, category.Code));
        }

        if (outcome.IsSuccess)
        {
            outcome = await store.SaveAsync(new ProductBatch([], [model]), cancellationToken);
        }

        return outcome.IsSuccess
            ? await RespondAsync(catalog, Result.Success(new Versioned<ProductModel>(model, store.VersionOf(model)!.Value)), cancellationToken)
            : Result.Failure<Versioned<ProductModelResponse>>(outcome.Errors);
    }

    public async Task<Result<Versioned<ProductModelResponse>>> SetValuesAsync(
        string code,
        string? ifMatch,
        SetValuesRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var catalog = await ProductCatalog.LoadAsync(store, cancellationToken);
        var values = Values.ReadChange(catalog, input, request.Values, "values");
        return await ChangeAsync(
            catalog,
            code,
            ifMatch,
            input,
            (model, schema) => SetValues(model, schema, values),
            cancellationToken);
    }

    public async Task<Result<Versioned<ProductModelResponse>>> RemoveValueAsync(
        string code,
        string attribute,
        string? locale,
        string? channel,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var catalog = await ProductCatalog.LoadAsync(store, cancellationToken);
        var definition = ProductService.AttributeInUrl(catalog, input, attribute);
        var scope = Values.ReadScope(
            catalog,
            input,
            locale,
            channel,
            string.Empty,
            channelCode => ApiErrors.NotFound("channel", ErrorContextKeys.Channel, channelCode));
        return await ChangeAsync(
            catalog,
            code,
            ifMatch,
            input,
            (model, _) => model.RemoveValue(definition!.Id, scope!)
                ? Result.Success()
                : Result.Failure(ProductRules.NoValue(Kind.Name, code, definition.Code)),
            cancellationToken);
    }

    public async Task<Result<Versioned<ProductModelResponse>>> AddCategoryAsync(
        string code,
        string? ifMatch,
        AddToCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var catalog = await ProductCatalog.LoadAsync(store, cancellationToken);
        var category = ProductParts.ReadCategory(catalog, input, request.Category, "category");
        return await ChangeAsync(
            catalog,
            code,
            ifMatch,
            input,
            (model, _) => model.AddCategory(category!.Tree, category.Code),
            cancellationToken);
    }

    public async Task<Result<Versioned<ProductModelResponse>>> RemoveCategoryAsync(
        string code,
        string category,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var catalog = await ProductCatalog.LoadAsync(store, cancellationToken);
        var found = ProductService.CategoryInUrl(catalog, input, category);
        return await ChangeAsync(
            catalog,
            code,
            ifMatch,
            input,
            (model, _) => model.RemoveCategory(found!.Id)
                ? Result.Success()
                : Result.Failure(ProductRules.NotInCategory(Kind.Name, code, category)),
            cancellationToken);
    }

    private static Result SetValues(ProductModel model, VariantSchema schema, IEnumerable<RequestedValue> values) =>
        ProductParts.ApplyEach(
            values,
            value => value.Field,
            value => model.SetValue(schema, value.Attribute.Code, value.Scope, value.Value));

    private static async Task<Result<Versioned<ProductModelResponse>>> RespondAsync(
        ProductCatalog catalog,
        Result<Versioned<ProductModel>> result,
        CancellationToken cancellationToken)
    {
        if (result.IsFailure)
        {
            return Result.Failure<Versioned<ProductModelResponse>>(result.Errors);
        }

        var model = result.Value.Value;
        var schema = (await catalog.ContextAsync(model, cancellationToken)).Schema;
        return Result.Success(new Versioned<ProductModelResponse>(
            new ProductModelResponse(
                model.Id.Value,
                model.Code.Value,
                schema.FamilySchema.Family.Code.Value,
                schema.FamilyVariant.Code.Value,
                model.Categories.Select(catalog.CategoryCodeOf).ToList(),
                Values.Write(catalog, model.Values)),
            result.Value.Version));
    }

    private async Task<Result<Versioned<ProductModelResponse>>> ChangeAsync(
        ProductCatalog catalog,
        string code,
        string? ifMatch,
        RequestReader input,
        Func<ProductModel, VariantSchema, Result> change,
        CancellationToken cancellationToken)
    {
        var parsed = input.Parse(ProductModelCode.Create, code, "code");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<ProductModelResponse>>(input.Errors);
        }

        var batch = await store.LoadAsync([], [parsed!], cancellationToken);
        var changed = await Changes.ApplyAsync(
            batch.ProductModels.SingleOrDefault(),
            store.VersionOf,
            Kind,
            code,
            ifMatch,
            async model => change(model, (await catalog.ContextAsync(model, cancellationToken)).Schema),
            model => store.SaveAsync(new ProductBatch([], [model]), cancellationToken));
        return await RespondAsync(catalog, changed, cancellationToken);
    }
}
