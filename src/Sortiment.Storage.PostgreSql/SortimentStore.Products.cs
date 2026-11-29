using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sortiment.Core;
using Sortiment.Core.Catalog;
using Sortiment.Core.Products;
using Sortiment.Storage.PostgreSql.Persistence;

namespace Sortiment.Storage.PostgreSql;

public sealed partial class SortimentStore
{
    /// <summary>
    /// The deferrable unique constraint on the normalized SKU, created by the <c>AddProducts</c> migration.
    /// </summary>
    internal const string SkuConstraint = "uq_products_sku_key";

    private const int StreamPageSize = 500;

    /// <inheritdoc />
    public async Task<ProductBatch> LoadAsync(
        IReadOnlyCollection<Sku> skus,
        IReadOnlyCollection<ProductModelCode> productModels,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(skus);
        ArgumentNullException.ThrowIfNull(productModels);
        cancellationToken.ThrowIfCancellationRequested();

        var keys = skus.Select(ProductMapper.SkuKey).Distinct().ToList();
        var products = await LoadProductsAsync(_db.Products.Where(row => keys.Contains(row.SkuKey)), cancellationToken);
        var codes = productModels.Select(code => code.Value).Distinct().ToList();
        var modelIds = products
            .Where(product => product.ProductModelId is not null)
            .Select(product => product.ProductModelId!.Value.Value)
            .Distinct()
            .ToList();
        var models = await LoadProductModelsAsync(
            _db.ProductModels.Where(row => codes.Contains(row.Code) || modelIds.Contains(row.Id)),
            cancellationToken);

        return new ProductBatch(products, models);
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">
    /// A product or model in the batch is stored already but was not loaded through this store, or refers to a
    /// family, family variant, product model or category that is not stored.
    /// </exception>
    public async Task<Result> SaveAsync(ProductBatch batch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(batch);
        cancellationToken.ThrowIfCancellationRequested();

        var taken = await TakenAsync(batch, cancellationToken);
        if (taken.Count > 0)
        {
            return Result.Failure(taken);
        }

        var tracked = new List<(object Row, Guid Id)>();
        try
        {
            foreach (var model in batch.ProductModels)
            {
                var row = ProductMapper.ToRow(model);
                var categories = ProductMapper.CategoryRows(model);
                await TrackAsync(
                    row,
                    row.Id,
                    categories,
                    token => SyncAsync(
                        _db.ProductModelCategories.Where(category => category.ProductModelId == row.Id),
                        categories,
                        category => category.CategoryId,
                        token),
                    cancellationToken);
                tracked.Add((row, row.Id));
            }

            foreach (var product in batch.Products)
            {
                var row = ProductMapper.ToRow(product);
                var categories = ProductMapper.CategoryRows(product);
                await TrackAsync(
                    row,
                    row.Id,
                    categories,
                    token => SyncAsync(
                        _db.ProductCategories.Where(category => category.ProductId == row.Id),
                        categories,
                        category => category.CategoryId,
                        token),
                    cancellationToken);
                tracked.Add((row, row.Id));
            }

            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            foreach (var (row, id) in tracked)
            {
                _versions[id] = (uint)_db.Entry(row).Property("Version").CurrentValue!;
            }

            return Result.Success();
        }
        catch (DbUpdateConcurrencyException exception)
        {
            return Result.Failure(exception.Entries.Select(entry => entry.Entity switch
            {
                ProductRow product => ProductTargetErrors.Conflict(Sku.Parse(product.Sku)),
                ProductModelRow model => ProductTargetErrors.Conflict(ProductModelCode.Parse(model.Code)),
                _ => throw new InvalidOperationException("A row that is not part of the batch was in conflict.", exception),
            }));
        }
        catch (Exception exception) when (IsViolation(exception, PostgresErrorCodes.UniqueViolation, out var postgres))
        {
            if (IsPrimaryKey(postgres!.ConstraintName))
            {
                throw new InvalidOperationException(
                    "A product or product model in the batch is stored already. Load it through this store before saving it.",
                    exception);
            }

            // Another writer took a SKU or code between the check and the commit. Checking again names it.
            _db.ChangeTracker.Clear();
            var takenNow = await TakenAsync(batch, cancellationToken);
            return takenNow.Count > 0
                ? Result.Failure(takenNow)
                : throw new InvalidOperationException("The batch broke a unique constraint.", exception);
        }
        catch (Exception exception) when (IsViolation(exception, PostgresErrorCodes.ForeignKeyViolation, out _))
        {
            throw new InvalidOperationException(
                "A product or product model in the batch refers to a family, family variant, product model or category that is not stored.",
                exception);
        }
        finally
        {
            _db.ChangeTracker.Clear();
        }
    }

    /// <inheritdoc />
    /// <remarks>Products are returned in SKU order, ignoring casing, and read in pages of 500.</remarks>
    public async IAsyncEnumerable<Product> GetProductsAsync(
        ProductQuery query,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        var matching = Filter(query);
        string? after = null;
        while (true)
        {
            var page = matching;
            if (after is not null)
            {
                var last = after;
                page = page.Where(row => row.SkuKey.CompareTo(last) > 0);
            }

            var rows = await page.OrderBy(row => row.SkuKey).Take(StreamPageSize).ToListAsync(cancellationToken);
            if (rows.Count == 0)
            {
                yield break;
            }

            foreach (var product in await ToProductsAsync(rows, remember: false, cancellationToken))
            {
                yield return product;
            }

            after = rows[^1].SkuKey;
        }
    }

    /// <inheritdoc />
    public async Task<ProductModel?> FindProductModelAsync(ProductModelId id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return (await LoadProductModelsAsync(_db.ProductModels.Where(row => row.Id == id.Value), cancellationToken))
            .SingleOrDefault();
    }

    private IQueryable<ProductRow> Filter(ProductQuery query)
    {
        var rows = _db.Products.AsQueryable();
        if (query.EnabledOnly)
        {
            rows = rows.Where(row => row.IsEnabled);
        }

        if (query.Families is not null)
        {
            var families = query.Families.Select(family => family.Value).ToList();
            rows = rows.Where(row => families.Contains(row.FamilyId));
        }

        if (query.Categories is not null)
        {
            var categories = query.Categories.Select(category => category.Value).ToList();
            rows = rows.Where(row =>
                _db.ProductCategories.Any(category =>
                    category.ProductId == row.Id && categories.Contains(category.CategoryId))
                || _db.ProductModelCategories.Any(category =>
                    category.ProductModelId == row.ProductModelId && categories.Contains(category.CategoryId)));
        }

        return rows;
    }

    private async Task<List<Product>> LoadProductsAsync(IQueryable<ProductRow> rows, CancellationToken cancellationToken) =>
        await ToProductsAsync(await rows.ToListAsync(cancellationToken), remember: true, cancellationToken);

    private async Task<List<Product>> ToProductsAsync(
        List<ProductRow> rows,
        bool remember,
        CancellationToken cancellationToken)
    {
        var ids = rows.Select(row => row.Id).ToList();
        var categories = (await _db.ProductCategories
                .Where(category => ids.Contains(category.ProductId))
                .ToListAsync(cancellationToken))
            .ToLookup(category => category.ProductId);

        return rows
            .Select(row =>
            {
                var product = ProductMapper.ToProduct(row, categories[row.Id]);
                return remember ? Remember(row.Id, row.Version, product) : product;
            })
            .ToList();
    }

    private async Task<List<ProductModel>> LoadProductModelsAsync(
        IQueryable<ProductModelRow> rows,
        CancellationToken cancellationToken)
    {
        var models = await rows.ToListAsync(cancellationToken);
        var ids = models.Select(row => row.Id).ToList();
        var categories = (await _db.ProductModelCategories
                .Where(category => ids.Contains(category.ProductModelId))
                .ToListAsync(cancellationToken))
            .ToLookup(category => category.ProductModelId);

        return models
            .Select(row => Remember(row.Id, row.Version, ProductMapper.ToProductModel(row, categories[row.Id])))
            .ToList();
    }

    /// <summary>
    /// Adds a new row with its children, or attaches a loaded row as modified with the version it was loaded with.
    /// </summary>
    private async Task TrackAsync<TRow, TChild>(
        TRow row,
        Guid id,
        List<TChild> children,
        Func<CancellationToken, Task> syncChildrenAsync,
        CancellationToken cancellationToken)
        where TRow : class
        where TChild : class
    {
        if (_versions.TryGetValue(id, out var version))
        {
            var entry = _db.Entry(row);
            entry.State = EntityState.Modified;
            entry.Property("Version").OriginalValue = version;
            await syncChildrenAsync(cancellationToken);
        }
        else
        {
            _db.Add(row);
            _db.AddRange(children);
        }
    }

    /// <summary>
    /// Finds the SKUs and model codes in a batch that two of its products or models share, or that other stored
    /// products or models already have.
    /// </summary>
    private async Task<List<ResultError>> TakenAsync(ProductBatch batch, CancellationToken cancellationToken)
    {
        var errors = new List<ResultError>();

        var productIds = batch.Products.Select(product => product.Id.Value).ToList();
        var keys = batch.Products.Select(product => ProductMapper.SkuKey(product.Sku)).ToList();
        var usedKeys = (await _db.Products
                .Where(row => keys.Contains(row.SkuKey) && !productIds.Contains(row.Id))
                .Select(row => row.SkuKey)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);
        foreach (var product in batch.Products)
        {
            if (!usedKeys.Add(ProductMapper.SkuKey(product.Sku)))
            {
                errors.Add(ProductTargetErrors.SkuTaken(product.Sku));
            }
        }

        var modelIds = batch.ProductModels.Select(model => model.Id.Value).ToList();
        var codes = batch.ProductModels.Select(model => model.Code.Value).ToList();
        var usedCodes = (await _db.ProductModels
                .Where(row => codes.Contains(row.Code) && !modelIds.Contains(row.Id))
                .Select(row => row.Code)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);
        foreach (var model in batch.ProductModels)
        {
            if (!usedCodes.Add(model.Code.Value))
            {
                errors.Add(ProductTargetErrors.ModelCodeTaken(model.Code));
            }
        }

        return errors;
    }

    private bool IsPrimaryKey(string? constraintName) =>
        _db.Model.GetEntityTypes().Any(entity => entity.FindPrimaryKey()?.GetName() == constraintName);
}
