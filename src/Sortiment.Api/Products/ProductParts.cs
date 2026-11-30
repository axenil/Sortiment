using Sortiment.Api.Http;
using Sortiment.Core;
using Sortiment.Core.Categories;

namespace Sortiment.Api.Products;

/// <summary>
/// A category named in a request, with the tree it is in.
/// </summary>
internal sealed record RequestedCategory(CategoryTree Tree, CategoryCode Code, string Field);

/// <summary>
/// Reads and applies the values and categories of product and product model requests.
/// </summary>
internal static class ProductParts
{
    /// <summary>
    /// Reads a category code from the request body. A code that no tree has is an unknown reference.
    /// </summary>
    public static RequestedCategory? ReadCategory(ProductCatalog catalog, RequestReader input, string? code, string field)
    {
        if (code is null)
        {
            input.Add(ApiErrors.Missing(field));
            return null;
        }

        if (input.Parse(CategoryCode.Create, code, field) is not { } parsed)
        {
            return null;
        }

        if (catalog.TreeOf(parsed) is not { } tree)
        {
            input.Add(ApiErrors.UnknownReference(field, "category", code));
            return null;
        }

        return new RequestedCategory(tree, parsed, field);
    }

    /// <summary>
    /// Reads a list of category codes from the request body. A missing list is empty.
    /// </summary>
    public static List<RequestedCategory> ReadCategories(
        ProductCatalog catalog,
        RequestReader input,
        IReadOnlyList<string?>? codes,
        string field)
    {
        var read = new List<RequestedCategory>();
        for (var index = 0; index < (codes?.Count ?? 0); index++)
        {
            if (ReadCategory(catalog, input, codes![index], $"{field}[{index}]") is { } category)
            {
                read.Add(category);
            }
        }

        return read;
    }

    /// <summary>
    /// Applies requested values or categories one by one, collecting every error with the request field it is about.
    /// </summary>
    public static Result ApplyEach<T>(IEnumerable<T> items, Func<T, string> fieldOf, Func<T, Result> apply)
    {
        var errors = new List<ResultError>();
        foreach (var item in items)
        {
            var result = apply(item);
            errors.AddRange(result.Errors.Select(error => error.WithContext(ApiErrors.FieldKey, fieldOf(item))));
        }

        return errors.Count == 0 ? Result.Success() : Result.Failure(errors);
    }
}
