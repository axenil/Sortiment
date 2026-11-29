using Sortiment.Core.Assets;
using Sortiment.Core.Categories;
using Sortiment.Core.Channels;
using Sortiment.Core.Families;

namespace Sortiment.Core.Catalog;

/// <summary>
/// Finds the definitions that product operations need, such as the schema of a product's family (ADR 0020).
/// </summary>
/// <remarks>
/// Domain types never look anything up, so whoever works with products resolves their definitions through a reader
/// and reuses them for every product in a unit of work. Each method returns <see langword="null"/> when the catalog
/// has no such definition. Failures to reach the catalog are exceptions.
/// </remarks>
public interface ICatalogReader
{
    /// <summary>
    /// Finds a channel by ID.
    /// </summary>
    /// <param name="id">The channel's ID.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The channel, or <see langword="null"/> if there is none.</returns>
    Task<Channel?> FindChannelAsync(ChannelId id, CancellationToken cancellationToken);

    /// <summary>
    /// Finds a channel by code.
    /// </summary>
    /// <param name="code">The channel's code.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The channel, or <see langword="null"/> if there is none.</returns>
    Task<Channel?> FindChannelAsync(ChannelCode code, CancellationToken cancellationToken);

    /// <summary>
    /// Finds a family together with the definitions of its attributes, by the family's ID.
    /// </summary>
    /// <param name="id">The family's ID.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>A new schema of the family, or <see langword="null"/> if there is no such family.</returns>
    Task<FamilySchema?> FindFamilySchemaAsync(FamilyId id, CancellationToken cancellationToken);

    /// <summary>
    /// Finds a family together with the definitions of its attributes, by the family's code.
    /// </summary>
    /// <param name="code">The family's code.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>A new schema of the family, or <see langword="null"/> if there is no such family.</returns>
    Task<FamilySchema?> FindFamilySchemaAsync(FamilyCode code, CancellationToken cancellationToken);

    /// <summary>
    /// Finds a family variant together with the schema of its family, by the family variant's ID.
    /// </summary>
    /// <param name="id">The family variant's ID.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>A new schema of the family variant, or <see langword="null"/> if there is no such family variant.</returns>
    Task<VariantSchema?> FindVariantSchemaAsync(FamilyVariantId id, CancellationToken cancellationToken);

    /// <summary>
    /// Finds a family variant together with the schema of its family, by the family variant's code.
    /// </summary>
    /// <param name="code">The family variant's code.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>A new schema of the family variant, or <see langword="null"/> if there is no such family variant.</returns>
    Task<VariantSchema?> FindVariantSchemaAsync(FamilyVariantCode code, CancellationToken cancellationToken);

    /// <summary>
    /// Finds a category tree by ID.
    /// </summary>
    /// <param name="id">The tree's ID.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The tree, or <see langword="null"/> if there is none.</returns>
    Task<CategoryTree?> FindCategoryTreeAsync(CategoryTreeId id, CancellationToken cancellationToken);

    /// <summary>
    /// Finds a category tree by code.
    /// </summary>
    /// <param name="code">The tree's code.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The tree, or <see langword="null"/> if there is none.</returns>
    Task<CategoryTree?> FindCategoryTreeAsync(CategoryTreeCode code, CancellationToken cancellationToken);

    /// <summary>
    /// Finds an asset family by ID.
    /// </summary>
    /// <param name="id">The asset family's ID.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The asset family, or <see langword="null"/> if there is none.</returns>
    Task<AssetFamily?> FindAssetFamilyAsync(AssetFamilyId id, CancellationToken cancellationToken);

    /// <summary>
    /// Finds an asset family by code.
    /// </summary>
    /// <param name="code">The asset family's code.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The asset family, or <see langword="null"/> if there is none.</returns>
    Task<AssetFamily?> FindAssetFamilyAsync(AssetFamilyCode code, CancellationToken cancellationToken);
}
