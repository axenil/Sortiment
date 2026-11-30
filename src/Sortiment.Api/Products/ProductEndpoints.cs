using Microsoft.AspNetCore.Mvc;
using Sortiment.Api.Http;

namespace Sortiment.Api.Products;

/// <summary>
/// The product endpoints under <c>/api/v1/products</c> and the product model endpoints under
/// <c>/api/v1/product-models</c>.
/// </summary>
internal static class ProductEndpoints
{
    public static void MapProducts(this IEndpointRouteBuilder api)
    {
        var products = api.MapGroup("/products").WithTags("Products");

        products.MapGet(
                "/",
                async (ProductService service, string? after, int? limit, [FromQuery] string[]? family, [FromQuery] string[]? category, bool? enabledOnly, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.ListAsync(after, limit, family, category, enabledOnly, cancellationToken)))
            .WithName("ListProducts")
            .WithSummary("Lists products by SKU, with their completeness, optionally only those of some families or categories, or only enabled ones.")
            .Produces<Page<ProductResponse>>()
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status422UnprocessableEntity);

        products.MapPost(
                "/",
                async (ProductService service, CreateProductRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Created(
                        await service.CreateAsync(request, cancellationToken),
                        product => $"/api/v1/products/{Uri.EscapeDataString(product.Sku)}",
                        product => product))
            .WithName("CreateProduct")
            .WithSummary("Creates a simple product of a family, or a variant of a product model.")
            .Produces<ProductResponse>(StatusCodes.Status201Created)
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status409Conflict, StatusCodes.Status422UnprocessableEntity);

        products.MapGet(
                "/{sku}",
                async (ProductService service, string sku, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.GetAsync(sku, cancellationToken), product => product))
            .WithName("GetProduct")
            .WithSummary("Gets a product with its completeness, with its version as the ETag.")
            .Produces<ProductResponse>()
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound);

        products.MapPut(
                "/{sku}/sku",
                async (ProductService service, string sku, [FromHeader(Name = "If-Match")] string? ifMatch, ChangeSkuRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.ChangeSkuAsync(sku, ifMatch, request, cancellationToken), product => product))
            .WithName("ChangeProductSku")
            .WithSummary("Changes a product's SKU.")
            .Produces<ProductResponse>()
            .ProducesChangeProblems();

        products.MapPost(
                "/{sku}/enable",
                async (ProductService service, string sku, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.SetEnabledAsync(sku, ifMatch, enabled: true, cancellationToken), product => product))
            .WithName("EnableProduct")
            .WithSummary("Enables a product.")
            .Produces<ProductResponse>()
            .ProducesChangeProblems();

        products.MapPost(
                "/{sku}/disable",
                async (ProductService service, string sku, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.SetEnabledAsync(sku, ifMatch, enabled: false, cancellationToken), product => product))
            .WithName("DisableProduct")
            .WithSummary("Disables a product.")
            .Produces<ProductResponse>()
            .ProducesChangeProblems();

        products.MapPut(
                "/{sku}/family",
                async (ProductService service, string sku, [FromHeader(Name = "If-Match")] string? ifMatch, ChangeFamilyRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.ChangeFamilyAsync(sku, ifMatch, request, cancellationToken), product => product))
            .WithName("ChangeProductFamily")
            .WithSummary("Moves a simple product to another family, removing its values for attributes that the family does not have.")
            .Produces<ProductResponse>()
            .ProducesChangeProblems();

        products.MapPut(
                "/{sku}/values",
                async (ProductService service, string sku, [FromHeader(Name = "If-Match")] string? ifMatch, SetValuesRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.SetValuesAsync(sku, ifMatch, request, cancellationToken), product => product))
            .WithName("SetProductValues")
            .WithSummary("Sets values of a product in one save, each replacing the value of its attribute in its scope.")
            .Produces<ProductResponse>()
            .ProducesChangeProblems();

        products.MapDelete(
                "/{sku}/values/{attribute}",
                async (ProductService service, string sku, string attribute, string? locale, string? channel, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.RemoveValueAsync(sku, attribute, locale, channel, ifMatch, cancellationToken), product => product))
            .WithName("RemoveProductValue")
            .WithSummary("Removes a product's value of an attribute in the scope of the locale and channel query parameters.")
            .Produces<ProductResponse>()
            .ProducesChangeProblems();

        products.MapPost(
                "/{sku}/categories",
                async (ProductService service, string sku, [FromHeader(Name = "If-Match")] string? ifMatch, AddToCategoryRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.AddCategoryAsync(sku, ifMatch, request, cancellationToken), product => product))
            .WithName("AddProductToCategory")
            .WithSummary("Adds a product to a category.")
            .Produces<ProductResponse>()
            .ProducesChangeProblems();

        products.MapDelete(
                "/{sku}/categories/{category}",
                async (ProductService service, string sku, string category, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.RemoveCategoryAsync(sku, category, ifMatch, cancellationToken), product => product))
            .WithName("RemoveProductFromCategory")
            .WithSummary("Removes a product from a category that it is in itself.")
            .Produces<ProductResponse>()
            .ProducesChangeProblems();
    }

    public static void MapProductModels(this IEndpointRouteBuilder api)
    {
        var models = api.MapGroup("/product-models").WithTags("Product models");

        models.MapPost(
                "/",
                async (ProductModelService service, CreateProductModelRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Created(
                        await service.CreateAsync(request, cancellationToken),
                        model => $"/api/v1/product-models/{model.Code}",
                        model => model))
            .WithName("CreateProductModel")
            .WithSummary("Creates a product model of a family variant.")
            .Produces<ProductModelResponse>(StatusCodes.Status201Created)
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status409Conflict, StatusCodes.Status422UnprocessableEntity);

        models.MapGet(
                "/{code}",
                async (ProductModelService service, string code, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.GetAsync(code, cancellationToken), model => model))
            .WithName("GetProductModel")
            .WithSummary("Gets a product model, with its version as the ETag.")
            .Produces<ProductModelResponse>()
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound);

        models.MapGet(
                "/{code}/variants",
                async (ProductModelService service, string code, string? after, int? limit, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.ListVariantsAsync(code, after, limit, cancellationToken)))
            .WithName("ListProductModelVariants")
            .WithSummary("Lists the variants of a product model by SKU, with their completeness.")
            .Produces<Page<ProductResponse>>()
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound);

        models.MapPut(
                "/{code}/values",
                async (ProductModelService service, string code, [FromHeader(Name = "If-Match")] string? ifMatch, SetValuesRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.SetValuesAsync(code, ifMatch, request, cancellationToken), model => model))
            .WithName("SetProductModelValues")
            .WithSummary("Sets values of a product model in one save, each replacing the value of its attribute in its scope.")
            .Produces<ProductModelResponse>()
            .ProducesChangeProblems();

        models.MapDelete(
                "/{code}/values/{attribute}",
                async (ProductModelService service, string code, string attribute, string? locale, string? channel, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.RemoveValueAsync(code, attribute, locale, channel, ifMatch, cancellationToken), model => model))
            .WithName("RemoveProductModelValue")
            .WithSummary("Removes a product model's value of an attribute in the scope of the locale and channel query parameters.")
            .Produces<ProductModelResponse>()
            .ProducesChangeProblems();

        models.MapPost(
                "/{code}/categories",
                async (ProductModelService service, string code, [FromHeader(Name = "If-Match")] string? ifMatch, AddToCategoryRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.AddCategoryAsync(code, ifMatch, request, cancellationToken), model => model))
            .WithName("AddProductModelToCategory")
            .WithSummary("Adds a product model, and with it its variants, to a category.")
            .Produces<ProductModelResponse>()
            .ProducesChangeProblems();

        models.MapDelete(
                "/{code}/categories/{category}",
                async (ProductModelService service, string code, string category, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.RemoveCategoryAsync(code, category, ifMatch, cancellationToken), model => model))
            .WithName("RemoveProductModelFromCategory")
            .WithSummary("Removes a product model from a category.")
            .Produces<ProductModelResponse>()
            .ProducesChangeProblems();
    }
}
