using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Sortiment.Core.Assets;
using Sortiment.Core.Attributes;
using Sortiment.Core.Catalog;
using Sortiment.Core.Categories;
using Sortiment.Core.Channels;
using Sortiment.Core.Families;
using Sortiment.Storage.PostgreSql.Persistence;

namespace Sortiment.Storage.PostgreSql;

/// <summary>
/// A Sortiment catalog stored in PostgreSQL (ADR 0021). One instance is one unit of work: register it as scoped, and
/// load and save the definitions of one operation through the same instance.
/// </summary>
/// <remarks>
/// <para>
/// The store remembers the version of every definition it loads. Saving a definition that was loaded updates it, and
/// fails with <c>storage.conflict</c> if someone else changed or deleted it in the meantime. Saving a definition that
/// was not loaded inserts it.
/// </para>
/// <para>
/// Every read returns new domain objects, and every save is one transaction. Failures to reach the database are
/// exceptions.
/// </para>
/// </remarks>
public sealed partial class SortimentStore : IProductTarget, IProductSource
{
    private readonly SortimentDbContext _db;
    private readonly Dictionary<Guid, uint> _versions = [];

    internal SortimentStore(SortimentDbContext db) => _db = db;

    /// <inheritdoc />
    public Task<Channel?> FindChannelAsync(ChannelId id, CancellationToken cancellationToken) =>
        FindChannelAsync(row => row.Id == id.Value, cancellationToken);

    /// <inheritdoc />
    public Task<Channel?> FindChannelAsync(ChannelCode code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);

        return FindChannelAsync(row => row.Code == code.Value, cancellationToken);
    }

    /// <summary>
    /// Lists every channel, by code.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The channels.</returns>
    public async Task<IReadOnlyList<Channel>> ListChannelsAsync(CancellationToken cancellationToken)
    {
        var rows = await _db.Channels.AsNoTracking().OrderBy(row => row.Code).ToListAsync(cancellationToken);
        return rows.Select(row => Remember(row.Id, row.Version, DefinitionMapper.ToChannel(row))).ToList();
    }

    /// <summary>
    /// Finds an attribute by ID.
    /// </summary>
    /// <param name="id">The attribute's ID.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The attribute, or <see langword="null"/> if there is none.</returns>
    public async Task<AttributeDefinition?> FindAttributeAsync(AttributeId id, CancellationToken cancellationToken) =>
        (await LoadAttributesAsync(row => row.Id == id.Value, cancellationToken)).SingleOrDefault();

    /// <summary>
    /// Finds an attribute by code.
    /// </summary>
    /// <param name="code">The attribute's code.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The attribute, or <see langword="null"/> if there is none.</returns>
    public async Task<AttributeDefinition?> FindAttributeAsync(AttributeCode code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);

        return (await LoadAttributesAsync(row => row.Code == code.Value, cancellationToken)).SingleOrDefault();
    }

    /// <summary>
    /// Lists every attribute, by code.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The attributes.</returns>
    public Task<IReadOnlyList<AttributeDefinition>> ListAttributesAsync(CancellationToken cancellationToken) =>
        LoadAttributesAsync(_ => true, cancellationToken);

    /// <summary>
    /// Finds a family by ID.
    /// </summary>
    /// <param name="id">The family's ID.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The family, or <see langword="null"/> if there is none.</returns>
    public async Task<Family?> FindFamilyAsync(FamilyId id, CancellationToken cancellationToken) =>
        (await LoadFamiliesAsync(row => row.Id == id.Value, cancellationToken)).SingleOrDefault();

    /// <summary>
    /// Finds a family by code.
    /// </summary>
    /// <param name="code">The family's code.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The family, or <see langword="null"/> if there is none.</returns>
    public async Task<Family?> FindFamilyAsync(FamilyCode code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);

        return (await LoadFamiliesAsync(row => row.Code == code.Value, cancellationToken)).SingleOrDefault();
    }

    /// <summary>
    /// Lists every family, by code.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The families.</returns>
    public Task<IReadOnlyList<Family>> ListFamiliesAsync(CancellationToken cancellationToken) =>
        LoadFamiliesAsync(_ => true, cancellationToken);

    /// <inheritdoc />
    public async Task<FamilySchema?> FindFamilySchemaAsync(FamilyId id, CancellationToken cancellationToken)
    {
        var family = await FindFamilyAsync(id, cancellationToken);
        return family is null ? null : await SchemaOfAsync(family, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<FamilySchema?> FindFamilySchemaAsync(FamilyCode code, CancellationToken cancellationToken)
    {
        var family = await FindFamilyAsync(code, cancellationToken);
        return family is null ? null : await SchemaOfAsync(family, cancellationToken);
    }

    /// <summary>
    /// Finds a family variant by ID.
    /// </summary>
    /// <param name="id">The family variant's ID.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The family variant, or <see langword="null"/> if there is none.</returns>
    public async Task<FamilyVariant?> FindFamilyVariantAsync(FamilyVariantId id, CancellationToken cancellationToken) =>
        (await LoadFamilyVariantsAsync(row => row.Id == id.Value, cancellationToken)).SingleOrDefault();

    /// <summary>
    /// Finds a family variant by code.
    /// </summary>
    /// <param name="code">The family variant's code.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The family variant, or <see langword="null"/> if there is none.</returns>
    public async Task<FamilyVariant?> FindFamilyVariantAsync(FamilyVariantCode code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);

        return (await LoadFamilyVariantsAsync(row => row.Code == code.Value, cancellationToken)).SingleOrDefault();
    }

    /// <summary>
    /// Lists the family variants of a family, by code.
    /// </summary>
    /// <param name="family">The family's ID.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The family variants.</returns>
    public Task<IReadOnlyList<FamilyVariant>> ListFamilyVariantsAsync(FamilyId family, CancellationToken cancellationToken) =>
        LoadFamilyVariantsAsync(row => row.FamilyId == family.Value, cancellationToken);

    /// <inheritdoc />
    public async Task<VariantSchema?> FindVariantSchemaAsync(FamilyVariantId id, CancellationToken cancellationToken)
    {
        var familyVariant = await FindFamilyVariantAsync(id, cancellationToken);
        return familyVariant is null ? null : await VariantSchemaOfAsync(familyVariant, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<VariantSchema?> FindVariantSchemaAsync(FamilyVariantCode code, CancellationToken cancellationToken)
    {
        var familyVariant = await FindFamilyVariantAsync(code, cancellationToken);
        return familyVariant is null ? null : await VariantSchemaOfAsync(familyVariant, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<CategoryTree?> FindCategoryTreeAsync(CategoryTreeId id, CancellationToken cancellationToken) =>
        (await LoadCategoryTreesAsync(row => row.Id == id.Value, cancellationToken)).SingleOrDefault();

    /// <inheritdoc />
    public async Task<CategoryTree?> FindCategoryTreeAsync(CategoryTreeCode code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);

        return (await LoadCategoryTreesAsync(row => row.Code == code.Value, cancellationToken)).SingleOrDefault();
    }

    /// <summary>
    /// Lists every category tree, by code.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The category trees.</returns>
    public Task<IReadOnlyList<CategoryTree>> ListCategoryTreesAsync(CancellationToken cancellationToken) =>
        LoadCategoryTreesAsync(_ => true, cancellationToken);

    /// <inheritdoc />
    public Task<AssetFamily?> FindAssetFamilyAsync(AssetFamilyId id, CancellationToken cancellationToken) =>
        FindAssetFamilyAsync(row => row.Id == id.Value, cancellationToken);

    /// <inheritdoc />
    public Task<AssetFamily?> FindAssetFamilyAsync(AssetFamilyCode code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);

        return FindAssetFamilyAsync(row => row.Code == code.Value, cancellationToken);
    }

    /// <summary>
    /// Lists every asset family, by code.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The asset families.</returns>
    public async Task<IReadOnlyList<AssetFamily>> ListAssetFamiliesAsync(CancellationToken cancellationToken)
    {
        var rows = await _db.AssetFamilies.AsNoTracking().OrderBy(row => row.Code).ToListAsync(cancellationToken);
        return rows.Select(row => Remember(row.Id, row.Version, DefinitionMapper.ToAssetFamily(row))).ToList();
    }

    private T Remember<T>(Guid id, uint version, T definition)
    {
        _versions[id] = version;
        return definition;
    }

    private async Task<Channel?> FindChannelAsync(
        Expression<Func<ChannelRow, bool>> predicate,
        CancellationToken cancellationToken)
    {
        var row = await _db.Channels.AsNoTracking().SingleOrDefaultAsync(predicate, cancellationToken);
        return row is null ? null : Remember(row.Id, row.Version, DefinitionMapper.ToChannel(row));
    }

    private async Task<AssetFamily?> FindAssetFamilyAsync(
        Expression<Func<AssetFamilyRow, bool>> predicate,
        CancellationToken cancellationToken)
    {
        var row = await _db.AssetFamilies.AsNoTracking().SingleOrDefaultAsync(predicate, cancellationToken);
        return row is null ? null : Remember(row.Id, row.Version, DefinitionMapper.ToAssetFamily(row));
    }

    private async Task<IReadOnlyList<AttributeDefinition>> LoadAttributesAsync(
        Expression<Func<AttributeRow, bool>> predicate,
        CancellationToken cancellationToken)
    {
        var rows = await _db.Attributes.AsNoTracking().Where(predicate).OrderBy(row => row.Code)
            .ToListAsync(cancellationToken);
        var ids = rows.Select(row => row.Id).ToList();
        var options = (await _db.AttributeOptions.AsNoTracking()
                .Where(option => ids.Contains(option.AttributeId))
                .ToListAsync(cancellationToken))
            .ToLookup(option => option.AttributeId);

        return rows
            .Select(row => Remember(row.Id, row.Version, DefinitionMapper.ToAttribute(row, options[row.Id])))
            .ToList();
    }

    private async Task<IReadOnlyList<Family>> LoadFamiliesAsync(
        Expression<Func<FamilyRow, bool>> predicate,
        CancellationToken cancellationToken)
    {
        var rows = await _db.Families.AsNoTracking().Where(predicate).OrderBy(row => row.Code)
            .ToListAsync(cancellationToken);
        var ids = rows.Select(row => row.Id).ToList();
        var attributes = (await _db.FamilyAttributes.AsNoTracking()
                .Where(attribute => ids.Contains(attribute.FamilyId))
                .ToListAsync(cancellationToken))
            .ToLookup(attribute => attribute.FamilyId);
        var requirements = (await _db.FamilyRequirements.AsNoTracking()
                .Where(requirement => ids.Contains(requirement.FamilyId))
                .ToListAsync(cancellationToken))
            .ToLookup(requirement => requirement.FamilyId);

        return rows
            .Select(row => Remember(
                row.Id,
                row.Version,
                DefinitionMapper.ToFamily(row, attributes[row.Id], requirements[row.Id])))
            .ToList();
    }

    private async Task<IReadOnlyList<FamilyVariant>> LoadFamilyVariantsAsync(
        Expression<Func<FamilyVariantRow, bool>> predicate,
        CancellationToken cancellationToken)
    {
        var rows = await _db.FamilyVariants.AsNoTracking().Where(predicate).OrderBy(row => row.Code)
            .ToListAsync(cancellationToken);
        return rows.Select(row => Remember(row.Id, row.Version, DefinitionMapper.ToFamilyVariant(row))).ToList();
    }

    private async Task<IReadOnlyList<CategoryTree>> LoadCategoryTreesAsync(
        Expression<Func<CategoryTreeRow, bool>> predicate,
        CancellationToken cancellationToken)
    {
        var rows = await _db.CategoryTrees.AsNoTracking().Where(predicate).OrderBy(row => row.Code)
            .ToListAsync(cancellationToken);
        var ids = rows.Select(row => row.Id).ToList();
        var categories = (await _db.Categories.AsNoTracking()
                .Where(category => ids.Contains(category.TreeId))
                .ToListAsync(cancellationToken))
            .ToLookup(category => category.TreeId);

        return rows
            .Select(row => Remember(row.Id, row.Version, DefinitionMapper.ToCategoryTree(row, categories[row.Id])))
            .ToList();
    }

    private async Task<FamilySchema> SchemaOfAsync(Family family, CancellationToken cancellationToken)
    {
        var ids = family.Attributes.Select(attribute => attribute.Value).ToList();
        var attributes = await LoadAttributesAsync(row => ids.Contains(row.Id), cancellationToken);
        var schema = FamilySchema.Create(family, attributes);
        return schema.IsSuccess
            ? schema.Value
            : throw new InvalidOperationException(
                $"The stored family '{family.Code}' cannot be loaded: {string.Join(" ", schema.Errors.Select(error => error.Message))}");
    }

    private async Task<VariantSchema> VariantSchemaOfAsync(
        FamilyVariant familyVariant,
        CancellationToken cancellationToken)
    {
        var family = await FindFamilyAsync(familyVariant.FamilyId, cancellationToken)
            ?? throw new InvalidOperationException(
                $"The family of the stored family variant '{familyVariant.Code}' does not exist.");
        return new VariantSchema(await SchemaOfAsync(family, cancellationToken), familyVariant);
    }
}
