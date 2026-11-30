using Sortiment.Core.Categories;

namespace Sortiment.Api.Categories;

/// <summary>
/// A category tree, such as the navigation of a web shop.
/// </summary>
/// <param name="Id">The tree's ID. It is read-only.</param>
/// <param name="Code">The tree's code.</param>
/// <param name="Labels">The tree's labels by locale tag.</param>
/// <param name="Categories">
/// Every category of the tree, depth first: each category is followed by its subcategories, and siblings appear in
/// their order.
/// </param>
internal sealed record CategoryTreeResponse(
    Guid Id,
    string Code,
    IReadOnlyDictionary<string, string> Labels,
    IReadOnlyList<CategoryResponse> Categories)
{
    public static CategoryTreeResponse From(CategoryTree tree) =>
        new(
            tree.Id.Value,
            tree.Code.Value,
            Http.Labels.ToResponse(tree.Labels),
            tree.Categories
                .Select(category => new CategoryResponse(
                    category.Id.Value,
                    category.Code.Value,
                    category.ParentId is { } parent ? tree.FindCategory(parent)!.Code.Value : null,
                    Http.Labels.ToResponse(category.Labels)))
                .ToList());
}

/// <summary>
/// A category of a tree.
/// </summary>
/// <param name="Id">The category's ID. It is read-only.</param>
/// <param name="Code">The category's code, unique across all trees.</param>
/// <param name="Parent">The parent category's code, or <see langword="null"/> for a top-level category.</param>
/// <param name="Labels">The category's labels by locale tag.</param>
internal sealed record CategoryResponse(
    Guid Id,
    string Code,
    string? Parent,
    IReadOnlyDictionary<string, string> Labels);

/// <summary>
/// Creates a category tree without categories.
/// </summary>
/// <param name="Code">The tree's code, for example <c>web_shop</c>.</param>
/// <param name="Labels">The tree's labels by locale tag.</param>
internal sealed record CreateCategoryTreeRequest(string? Code, IReadOnlyDictionary<string, string?>? Labels = null);

/// <summary>
/// Adds a category as the last child of a parent category, or as the last top-level category.
/// </summary>
/// <param name="Code">The category's code, for example <c>t_shirts</c>.</param>
/// <param name="Parent">The parent category's code, or <see langword="null"/> for the top level.</param>
/// <param name="Labels">The category's labels by locale tag.</param>
internal sealed record AddCategoryRequest(
    string? Code,
    string? Parent = null,
    IReadOnlyDictionary<string, string?>? Labels = null);

/// <summary>
/// Moves a category, with its subcategories, to a position under a parent category or at the top level. Products in
/// it stay in it.
/// </summary>
/// <param name="Parent">The new parent category's code, or <see langword="null"/> for the top level.</param>
/// <param name="Position">The zero-based position among the new siblings.</param>
internal sealed record MoveCategoryRequest(string? Parent, int? Position);
