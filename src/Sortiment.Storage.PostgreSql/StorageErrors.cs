using Sortiment.Core;
using Sortiment.Core.Categories;

namespace Sortiment.Storage.PostgreSql;

/// <summary>
/// The expected failures of saving and deleting definitions (ADR 0021).
/// </summary>
internal static class StorageErrors
{
    public static ResultError CodeTaken(DefinitionKind kind, string code) =>
        new ResultError(
                "storage.code_taken",
                $"{kind.Capitalized} code '{code}' is already used by another {kind.Name}.")
            .WithContext(kind.ContextKey, code);

    public static ResultError CategoryCodeTaken(CategoryTreeCode tree) =>
        new ResultError(
                "storage.code_taken",
                $"A category in tree '{tree}' has a code that a category in another tree already uses. Category codes are unique across all trees.")
            .WithContext(ErrorContextKeys.CategoryTree, tree.Value);

    public static ResultError Conflict(DefinitionKind kind, string code) =>
        new ResultError(
                "storage.conflict",
                $"{kind.Capitalized} '{code}' was changed or deleted by someone else after it was loaded. Load it again and reapply the changes.")
            .WithContext(kind.ContextKey, code);

    public static ResultError InUse(DefinitionKind kind, string code) =>
        new ResultError(
                "storage.in_use",
                $"{kind.Capitalized} '{code}' cannot be deleted because other definitions or products still use it.")
            .WithContext(kind.ContextKey, code);
}
