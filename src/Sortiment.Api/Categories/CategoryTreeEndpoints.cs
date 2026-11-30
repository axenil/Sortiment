using Microsoft.AspNetCore.Mvc;
using Sortiment.Api.Http;

namespace Sortiment.Api.Categories;

/// <summary>
/// The category tree endpoints under <c>/api/v1/category-trees</c>.
/// </summary>
internal static class CategoryTreeEndpoints
{
    public static void MapCategoryTrees(this IEndpointRouteBuilder api)
    {
        var trees = api.MapGroup("/category-trees").WithTags("Category trees");

        trees.MapGet(
                "/",
                async (CategoryTreeService service, string? after, int? limit, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.ListAsync(after, limit, cancellationToken)))
            .WithName("ListCategoryTrees")
            .WithSummary("Lists category trees by code, with their categories.")
            .Produces<Page<CategoryTreeResponse>>()
            .ProducesApiProblems(StatusCodes.Status400BadRequest);

        trees.MapPost(
                "/",
                async (CategoryTreeService service, CreateCategoryTreeRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Created(
                        await service.CreateAsync(request, cancellationToken),
                        tree => $"/api/v1/category-trees/{tree.Code}",
                        CategoryTreeResponse.From))
            .WithName("CreateCategoryTree")
            .WithSummary("Creates a category tree.")
            .Produces<CategoryTreeResponse>(StatusCodes.Status201Created)
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status409Conflict, StatusCodes.Status422UnprocessableEntity);

        trees.MapGet(
                "/{code}",
                async (CategoryTreeService service, string code, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.GetAsync(code, cancellationToken), CategoryTreeResponse.From))
            .WithName("GetCategoryTree")
            .WithSummary("Gets a category tree with its categories, with its version as the ETag.")
            .Produces<CategoryTreeResponse>()
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound);

        trees.MapDelete(
                "/{code}",
                async (CategoryTreeService service, string code, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.NoContent(await service.DeleteAsync(code, ifMatch, cancellationToken)))
            .WithName("DeleteCategoryTree")
            .WithSummary("Deletes a category tree whose categories have no products.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesChangeProblems();

        trees.MapPut(
                "/{code}/labels/{locale}",
                async (CategoryTreeService service, string code, string locale, [FromHeader(Name = "If-Match")] string? ifMatch, SetLabelRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.SetLabelAsync(code, locale, ifMatch, request, cancellationToken), CategoryTreeResponse.From))
            .WithName("SetCategoryTreeLabel")
            .WithSummary("Sets a category tree's label in a locale.")
            .Produces<CategoryTreeResponse>()
            .ProducesChangeProblems();

        trees.MapDelete(
                "/{code}/labels/{locale}",
                async (CategoryTreeService service, string code, string locale, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.RemoveLabelAsync(code, locale, ifMatch, cancellationToken), CategoryTreeResponse.From))
            .WithName("RemoveCategoryTreeLabel")
            .WithSummary("Removes a category tree's label in a locale.")
            .Produces<CategoryTreeResponse>()
            .ProducesChangeProblems();

        trees.MapPost(
                "/{code}/categories",
                async (CategoryTreeService service, string code, [FromHeader(Name = "If-Match")] string? ifMatch, AddCategoryRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.AddCategoryAsync(code, ifMatch, request, cancellationToken), CategoryTreeResponse.From))
            .WithName("AddCategory")
            .WithSummary("Adds a category as the last child of its parent, or as the last top-level category.")
            .Produces<CategoryTreeResponse>()
            .ProducesChangeProblems();

        trees.MapDelete(
                "/{code}/categories/{category}",
                async (CategoryTreeService service, string code, string category, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.RemoveCategoryAsync(code, category, ifMatch, cancellationToken), CategoryTreeResponse.From))
            .WithName("RemoveCategory")
            .WithSummary("Removes a category that has no subcategories and no products.")
            .Produces<CategoryTreeResponse>()
            .ProducesChangeProblems();

        trees.MapPost(
                "/{code}/categories/{category}/move",
                async (CategoryTreeService service, string code, string category, [FromHeader(Name = "If-Match")] string? ifMatch, MoveCategoryRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.MoveCategoryAsync(code, category, ifMatch, request, cancellationToken), CategoryTreeResponse.From))
            .WithName("MoveCategory")
            .WithSummary("Moves a category, with its subcategories, to a position under a parent or at the top level.")
            .Produces<CategoryTreeResponse>()
            .ProducesChangeProblems();

        trees.MapPut(
                "/{code}/categories/{category}/labels/{locale}",
                async (CategoryTreeService service, string code, string category, string locale, [FromHeader(Name = "If-Match")] string? ifMatch, SetLabelRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.SetCategoryLabelAsync(code, category, locale, ifMatch, request, cancellationToken), CategoryTreeResponse.From))
            .WithName("SetCategoryLabel")
            .WithSummary("Sets a category's label in a locale.")
            .Produces<CategoryTreeResponse>()
            .ProducesChangeProblems();

        trees.MapDelete(
                "/{code}/categories/{category}/labels/{locale}",
                async (CategoryTreeService service, string code, string category, string locale, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.RemoveCategoryLabelAsync(code, category, locale, ifMatch, cancellationToken), CategoryTreeResponse.From))
            .WithName("RemoveCategoryLabel")
            .WithSummary("Removes a category's label in a locale.")
            .Produces<CategoryTreeResponse>()
            .ProducesChangeProblems();
    }
}
