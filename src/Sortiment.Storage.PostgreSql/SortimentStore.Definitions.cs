using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sortiment.Core;
using Sortiment.Core.Assets;
using Sortiment.Core.Attributes;
using Sortiment.Core.Categories;
using Sortiment.Core.Channels;
using Sortiment.Core.Families;
using Sortiment.Storage.PostgreSql.Persistence;

namespace Sortiment.Storage.PostgreSql;

public sealed partial class SortimentStore
{
    /// <summary>
    /// Saves a channel, inserting it if it was not loaded through this store and updating it if it was.
    /// </summary>
    /// <param name="channel">The channel.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Success, or the error <c>storage.code_taken</c> or <c>storage.conflict</c>.</returns>
    /// <exception cref="InvalidOperationException">The channel is stored already, but was not loaded through this store.</exception>
    public Task<Result> SaveAsync(Channel channel, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(channel);

        return SaveAsync(
            DefinitionKind.Channel,
            channel.Code.Value,
            DefinitionMapper.ToRow(channel),
            children: [],
            syncChildrenAsync: _ => Task.CompletedTask,
            cancellationToken);
    }

    /// <summary>
    /// Saves an attribute with its options, inserting it if it was not loaded through this store and updating it if it
    /// was.
    /// </summary>
    /// <param name="attribute">The attribute.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Success, or the error <c>storage.code_taken</c>, <c>storage.conflict</c> or <c>storage.in_use</c>.</returns>
    /// <exception cref="InvalidOperationException">
    /// The attribute is stored already but was not loaded through this store, or it refers to an asset family that is
    /// not stored.
    /// </exception>
    public Task<Result> SaveAsync(AttributeDefinition attribute, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attribute);

        var rows = DefinitionMapper.ToRows(attribute);
        return SaveAsync(
            DefinitionKind.Attribute,
            attribute.Code.Value,
            rows.Attribute,
            rows.Options,
            token => SyncAsync(
                _db.AttributeOptions.Where(option => option.AttributeId == attribute.Id.Value),
                rows.Options,
                option => option.Id,
                token),
            cancellationToken);
    }

    /// <summary>
    /// Saves a family with its attributes and requirements, inserting it if it was not loaded through this store and
    /// updating it if it was.
    /// </summary>
    /// <param name="family">The family.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Success, or the error <c>storage.code_taken</c> or <c>storage.conflict</c>.</returns>
    /// <exception cref="InvalidOperationException">
    /// The family is stored already but was not loaded through this store, or it refers to attributes or channels that
    /// are not stored.
    /// </exception>
    public Task<Result> SaveAsync(Family family, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(family);

        var rows = DefinitionMapper.ToRows(family);
        return SaveAsync(
            DefinitionKind.Family,
            family.Code.Value,
            rows.Family,
            [.. rows.Attributes, .. rows.Requirements],
            async token =>
            {
                await SyncAsync(
                    _db.FamilyAttributes.Where(attribute => attribute.FamilyId == family.Id.Value),
                    rows.Attributes,
                    attribute => attribute.AttributeId,
                    token);
                await SyncAsync(
                    _db.FamilyRequirements.Where(requirement => requirement.FamilyId == family.Id.Value),
                    rows.Requirements,
                    requirement => (requirement.ChannelId, requirement.AttributeId),
                    token);
            },
            cancellationToken);
    }

    /// <summary>
    /// Saves a family variant, inserting it if it was not loaded through this store and updating it if it was.
    /// </summary>
    /// <param name="familyVariant">The family variant.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Success, or the error <c>storage.code_taken</c> or <c>storage.conflict</c>.</returns>
    /// <exception cref="InvalidOperationException">
    /// The family variant is stored already but was not loaded through this store, or its family is not stored.
    /// </exception>
    public Task<Result> SaveAsync(FamilyVariant familyVariant, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(familyVariant);

        return SaveAsync(
            DefinitionKind.FamilyVariant,
            familyVariant.Code.Value,
            DefinitionMapper.ToRow(familyVariant),
            children: [],
            syncChildrenAsync: _ => Task.CompletedTask,
            cancellationToken);
    }

    /// <summary>
    /// Saves a category tree with its categories, inserting it if it was not loaded through this store and updating it
    /// if it was.
    /// </summary>
    /// <param name="tree">The category tree.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// Success, or the error <c>storage.code_taken</c> for the tree's code or a category code used in another tree,
    /// <c>storage.conflict</c>, or <c>storage.in_use</c> for a removed category that is still in use.
    /// </returns>
    /// <exception cref="InvalidOperationException">The tree is stored already, but was not loaded through this store.</exception>
    public Task<Result> SaveAsync(CategoryTree tree, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var rows = DefinitionMapper.ToRows(tree);
        return SaveAsync(
            DefinitionKind.CategoryTree,
            tree.Code.Value,
            rows.Tree,
            rows.Categories,
            token => SyncAsync(
                _db.Categories.Where(category => category.TreeId == tree.Id.Value),
                rows.Categories,
                category => category.Id,
                token),
            cancellationToken,
            categoryCodeTaken: () => StorageErrors.CategoryCodeTaken(tree.Code));
    }

    /// <summary>
    /// Saves an asset family, inserting it if it was not loaded through this store and updating it if it was.
    /// </summary>
    /// <param name="assetFamily">The asset family.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Success, or the error <c>storage.code_taken</c> or <c>storage.conflict</c>.</returns>
    /// <exception cref="InvalidOperationException">The asset family is stored already, but was not loaded through this store.</exception>
    public Task<Result> SaveAsync(AssetFamily assetFamily, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(assetFamily);

        return SaveAsync(
            DefinitionKind.AssetFamily,
            assetFamily.Code.Value,
            DefinitionMapper.ToRow(assetFamily),
            children: [],
            syncChildrenAsync: _ => Task.CompletedTask,
            cancellationToken);
    }

    /// <summary>
    /// Deletes a channel. Deleting a channel that is not stored succeeds.
    /// </summary>
    /// <param name="channel">The channel.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Success, or the error <c>storage.in_use</c> if a family still has requirements for the channel.</returns>
    public Task<Result> DeleteAsync(Channel channel, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(channel);

        return DeleteAsync(_db.Channels, row => row.Id == channel.Id.Value, channel.Id.Value, DefinitionKind.Channel, channel.Code.Value, cancellationToken);
    }

    /// <summary>
    /// Deletes an attribute with its options. Deleting an attribute that is not stored succeeds.
    /// </summary>
    /// <param name="attribute">The attribute.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Success, or the error <c>storage.in_use</c> if a family still has the attribute.</returns>
    public Task<Result> DeleteAsync(AttributeDefinition attribute, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attribute);

        return DeleteAsync(_db.Attributes, row => row.Id == attribute.Id.Value, attribute.Id.Value, DefinitionKind.Attribute, attribute.Code.Value, cancellationToken);
    }

    /// <summary>
    /// Deletes a family with its attribute list and requirements. Deleting a family that is not stored succeeds.
    /// </summary>
    /// <param name="family">The family.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Success, or the error <c>storage.in_use</c> if family variants or products still belong to it.</returns>
    public Task<Result> DeleteAsync(Family family, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(family);

        return DeleteAsync(_db.Families, row => row.Id == family.Id.Value, family.Id.Value, DefinitionKind.Family, family.Code.Value, cancellationToken);
    }

    /// <summary>
    /// Deletes a family variant. Deleting a family variant that is not stored succeeds.
    /// </summary>
    /// <param name="familyVariant">The family variant.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Success, or the error <c>storage.in_use</c> if product models still use it.</returns>
    public Task<Result> DeleteAsync(FamilyVariant familyVariant, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(familyVariant);

        return DeleteAsync(_db.FamilyVariants, row => row.Id == familyVariant.Id.Value, familyVariant.Id.Value, DefinitionKind.FamilyVariant, familyVariant.Code.Value, cancellationToken);
    }

    /// <summary>
    /// Deletes a category tree with its categories. Deleting a tree that is not stored succeeds.
    /// </summary>
    /// <param name="tree">The category tree.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Success, or the error <c>storage.in_use</c> if products are still in its categories.</returns>
    public Task<Result> DeleteAsync(CategoryTree tree, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tree);

        return DeleteAsync(_db.CategoryTrees, row => row.Id == tree.Id.Value, tree.Id.Value, DefinitionKind.CategoryTree, tree.Code.Value, cancellationToken);
    }

    /// <summary>
    /// Deletes an asset family. Deleting an asset family that is not stored succeeds.
    /// </summary>
    /// <param name="assetFamily">The asset family.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Success, or the error <c>storage.in_use</c> if attributes or assets still use it.</returns>
    public Task<Result> DeleteAsync(AssetFamily assetFamily, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(assetFamily);

        return DeleteAsync(_db.AssetFamilies, row => row.Id == assetFamily.Id.Value, assetFamily.Id.Value, DefinitionKind.AssetFamily, assetFamily.Code.Value, cancellationToken);
    }

    private static bool IsViolation(Exception exception, string sqlState, out PostgresException? postgres)
    {
        postgres = exception as PostgresException ?? exception.InnerException as PostgresException;
        return postgres?.SqlState == sqlState;
    }

    private async Task<Result> SaveAsync<TRoot>(
        DefinitionKind kind,
        string code,
        TRoot root,
        IReadOnlyList<object> children,
        Func<CancellationToken, Task> syncChildrenAsync,
        CancellationToken cancellationToken,
        Func<ResultError>? categoryCodeTaken = null)
        where TRoot : class
    {
        var rootEntry = _db.Entry(root);
        var id = (Guid)rootEntry.Property("Id").CurrentValue!;
        var isUpdate = _versions.TryGetValue(id, out var version);
        try
        {
            if (isUpdate)
            {
                // Every update writes the root row, even when only its children changed, so its version changes
                // and a concurrent save of the same definition is detected.
                rootEntry.State = EntityState.Modified;
                rootEntry.Property("Version").OriginalValue = version;
                await syncChildrenAsync(cancellationToken);
            }
            else
            {
                _db.Add(root);
                foreach (var child in children)
                {
                    _db.Add(child);
                }
            }

            await _db.SaveChangesAsync(cancellationToken);
            _versions[id] = (uint)rootEntry.Property("Version").CurrentValue!;
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(StorageErrors.Conflict(kind, code));
        }
        catch (DbUpdateException exception) when (IsViolation(exception, PostgresErrorCodes.UniqueViolation, out var postgres))
        {
            if (!isUpdate && postgres!.ConstraintName == PrimaryKeyName<TRoot>())
            {
                throw new InvalidOperationException(
                    $"{kind.Capitalized} '{code}' is stored already. Load it through this store before saving it.",
                    exception);
            }

            return Result.Failure(postgres!.ConstraintName == CategoryCodeIndexName() && categoryCodeTaken is not null
                ? categoryCodeTaken()
                : StorageErrors.CodeTaken(kind, code));
        }
        catch (DbUpdateException exception) when (IsViolation(exception, PostgresErrorCodes.ForeignKeyViolation, out var postgres))
        {
            if (WritesDependentOf(postgres!.ConstraintName, [root, .. children]))
            {
                throw new InvalidOperationException(
                    $"{kind.Capitalized} '{code}' refers to definitions that are not stored.",
                    exception);
            }

            return Result.Failure(StorageErrors.InUse(kind, code));
        }
        finally
        {
            _db.ChangeTracker.Clear();
        }
    }

    private async Task SyncAsync<TChild, TKey>(
        IQueryable<TChild> stored,
        IReadOnlyList<TChild> desired,
        Func<TChild, TKey> key,
        CancellationToken cancellationToken)
        where TChild : class
        where TKey : notnull
    {
        var existing = (await stored.AsTracking().ToListAsync(cancellationToken)).ToDictionary(key);
        foreach (var child in desired)
        {
            if (existing.Remove(key(child), out var current))
            {
                _db.Entry(current).CurrentValues.SetValues(child);
            }
            else
            {
                _db.Add(child);
            }
        }

        _db.RemoveRange(existing.Values);
    }

    private async Task<Result> DeleteAsync<TRow>(
        IQueryable<TRow> rows,
        Expression<Func<TRow, bool>> predicate,
        Guid id,
        DefinitionKind kind,
        string code,
        CancellationToken cancellationToken)
    {
        try
        {
            await rows.Where(predicate).ExecuteDeleteAsync(cancellationToken);
            _versions.Remove(id);
            return Result.Success();
        }
        catch (Exception exception) when (IsViolation(exception, PostgresErrorCodes.ForeignKeyViolation, out _))
        {
            return Result.Failure(StorageErrors.InUse(kind, code));
        }
    }

    private string PrimaryKeyName<TRow>() => _db.Model.FindEntityType(typeof(TRow))!.FindPrimaryKey()!.GetName()!;

    /// <summary>
    /// Gets a value indicating whether a violated foreign key belongs to one of the rows being written, which means
    /// they refer to something that is not stored. Otherwise a row that something else refers to was removed.
    /// </summary>
    private bool WritesDependentOf(string? constraintName, IEnumerable<object> rows)
    {
        var foreignKey = _db.Model.GetEntityTypes()
            .SelectMany(entity => entity.GetForeignKeys())
            .FirstOrDefault(foreignKey => foreignKey.GetConstraintName() == constraintName);
        return foreignKey is null || rows.Any(row => row.GetType() == foreignKey.DeclaringEntityType.ClrType);
    }

    private string CategoryCodeIndexName() =>
        _db.Model.FindEntityType(typeof(CategoryRow))!.GetIndexes()
            .Single(index => index.Properties.Single().Name == nameof(CategoryRow.Code))
            .GetDatabaseName()!;
}
