using Sortiment.Api.Http;
using Sortiment.Core;
using Sortiment.Core.Categories;
using Sortiment.Storage.PostgreSql;

namespace Sortiment.Api.Categories;

/// <summary>
/// The operations on category trees and their categories. Each one is one unit of work of the request's store.
/// </summary>
/// <remarks>
/// Removing a category that products or product models are in fails with <c>storage.in_use</c>, so a category is
/// emptied before it is removed.
/// </remarks>
internal sealed class CategoryTreeService(SortimentStore store)
{
    private static readonly ResourceKind Kind = new("category tree", ErrorContextKeys.CategoryTree);

    public async Task<Result<Page<CategoryTreeResponse>>> ListAsync(
        string? after,
        int? limit,
        CancellationToken cancellationToken)
    {
        var pageSize = Paging.Limit(limit);
        if (pageSize.IsFailure)
        {
            return Result.Failure<Page<CategoryTreeResponse>>(pageSize.Errors);
        }

        var trees = await store.ListCategoryTreesAsync(cancellationToken);
        return Result.Success(Paging.Take(
            trees,
            tree => tree.Code.Value,
            after,
            pageSize.Value,
            page => page.Select(CategoryTreeResponse.From).ToList()));
    }

    public async Task<Result<Versioned<CategoryTree>>> GetAsync(string code, CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var treeCode = input.Parse(CategoryTreeCode.Create, code, "code");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<CategoryTree>>(input.Errors);
        }

        return Changes.Found(await store.FindCategoryTreeAsync(treeCode!, cancellationToken), store.VersionOf, Kind, code);
    }

    public async Task<Result<Versioned<CategoryTree>>> CreateAsync(
        CreateCategoryTreeRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var code = input.Parse(CategoryTreeCode.Create, request.Code, "code");
        var labels = input.ParseLabels(request.Labels, "labels");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<CategoryTree>>(input.Errors);
        }

        var created = CategoryTree.Create(code!);
        if (created.IsFailure)
        {
            return Result.Failure<Versioned<CategoryTree>>(created.Errors);
        }

        var tree = created.Value;
        var outcome = Labels.SetAll(labels, tree.SetLabel);
        if (outcome.IsSuccess)
        {
            outcome = await store.SaveAsync(tree, cancellationToken);
        }

        return outcome.IsSuccess
            ? Result.Success(new Versioned<CategoryTree>(tree, store.VersionOf(tree)!.Value))
            : Result.Failure<Versioned<CategoryTree>>(outcome.Errors);
    }

    public Task<Result<Versioned<CategoryTree>>> AddCategoryAsync(
        string code,
        string? ifMatch,
        AddCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var category = input.Parse(CategoryCode.Create, request.Code, "code");
        var parent = request.Parent is null ? null : input.Parse(CategoryCode.Create, request.Parent, "parent");
        var labels = input.ParseLabels(request.Labels, "labels");
        return ChangeAsync(
            code,
            ifMatch,
            input,
            tree =>
            {
                if (UnknownParent(tree, parent) is { } unknown)
                {
                    return Result.Failure(unknown);
                }

                var added = tree.AddCategory(category!, parent);
                return added.IsFailure
                    ? Result.Failure(added.Errors)
                    : Labels.SetAll(labels, (locale, text) => tree.SetCategoryLabel(category!, locale, text));
            },
            cancellationToken);
    }

    public Task<Result<Versioned<CategoryTree>>> MoveCategoryAsync(
        string code,
        string category,
        string? ifMatch,
        MoveCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var moved = input.Parse(CategoryCode.Create, category, "category");
        var parent = request.Parent is null ? null : input.Parse(CategoryCode.Create, request.Parent, "parent");
        if (request.Position is null)
        {
            input.Add(ApiErrors.Missing("position"));
        }

        return ChangeAsync(
            code,
            ifMatch,
            input,
            tree => UnknownParent(tree, parent) is { } unknown
                ? Result.Failure(unknown)
                : tree.MoveCategory(moved!, parent, request.Position!.Value),
            cancellationToken);
    }

    public Task<Result<Versioned<CategoryTree>>> RemoveCategoryAsync(
        string code,
        string category,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var removed = input.Parse(CategoryCode.Create, category, "category");
        return ChangeAsync(
            code,
            ifMatch,
            input,
            tree =>
            {
                var result = tree.RemoveCategory(removed!);
                return result.IsSuccess ? Result.Success() : Result.Failure(result.Errors);
            },
            cancellationToken);
    }

    public Task<Result<Versioned<CategoryTree>>> SetCategoryLabelAsync(
        string code,
        string category,
        string locale,
        string? ifMatch,
        SetLabelRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var categoryCode = input.Parse(CategoryCode.Create, category, "category");
        var parsed = input.Parse(Locale.Create, locale, "locale");
        return ChangeAsync(
            code,
            ifMatch,
            input,
            tree => tree.SetCategoryLabel(categoryCode!, parsed!, request.Text),
            cancellationToken);
    }

    public Task<Result<Versioned<CategoryTree>>> RemoveCategoryLabelAsync(
        string code,
        string category,
        string locale,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var categoryCode = input.Parse(CategoryCode.Create, category, "category");
        var parsed = input.Parse(Locale.Create, locale, "locale");
        return ChangeAsync(
            code,
            ifMatch,
            input,
            tree =>
            {
                var removed = tree.RemoveCategoryLabel(categoryCode!, parsed!);
                return removed.IsFailure
                    ? Result.Failure(removed.Errors)
                    : Labels.Remove(removed.Value, "category", category, parsed!);
            },
            cancellationToken);
    }

    public Task<Result<Versioned<CategoryTree>>> SetLabelAsync(
        string code,
        string locale,
        string? ifMatch,
        SetLabelRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var parsed = input.Parse(Locale.Create, locale, "locale");
        return ChangeAsync(code, ifMatch, input, tree => tree.SetLabel(parsed!, request.Text), cancellationToken);
    }

    public Task<Result<Versioned<CategoryTree>>> RemoveLabelAsync(
        string code,
        string locale,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var parsed = input.Parse(Locale.Create, locale, "locale");
        return ChangeAsync(
            code,
            ifMatch,
            input,
            tree => Labels.Remove(tree.RemoveLabel(parsed!), Kind.Name, code, parsed!),
            cancellationToken);
    }

    public async Task<Result> DeleteAsync(string code, string? ifMatch, CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var treeCode = input.Parse(CategoryTreeCode.Create, code, "code");
        if (input.HasErrors)
        {
            return input.ToResult();
        }

        return await Changes.DeleteAsync(
            await store.FindCategoryTreeAsync(treeCode!, cancellationToken),
            store.VersionOf,
            Kind,
            code,
            ifMatch,
            tree => store.DeleteAsync(tree, cancellationToken));
    }

    /// <summary>
    /// Reports a parent in the request body that is not in the tree. The domain reports it as not found, which the
    /// API keeps for codes in the URL.
    /// </summary>
    private static ResultError? UnknownParent(CategoryTree tree, CategoryCode? parent) =>
        parent is not null && tree.FindCategory(parent) is null
            ? ApiErrors.UnknownReference("parent", "category", parent.Value)
            : null;

    private async Task<Result<Versioned<CategoryTree>>> ChangeAsync(
        string code,
        string? ifMatch,
        RequestReader input,
        Func<CategoryTree, Result> change,
        CancellationToken cancellationToken)
    {
        var treeCode = input.Parse(CategoryTreeCode.Create, code, "code");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<CategoryTree>>(input.Errors);
        }

        return await Changes.ApplyAsync(
            await store.FindCategoryTreeAsync(treeCode!, cancellationToken),
            store.VersionOf,
            Kind,
            code,
            ifMatch,
            change,
            tree => store.SaveAsync(tree, cancellationToken));
    }
}
