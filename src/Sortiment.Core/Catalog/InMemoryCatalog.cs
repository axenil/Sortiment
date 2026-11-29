using System.Runtime.CompilerServices;
using Sortiment.Core.Assets;
using Sortiment.Core.Attributes;
using Sortiment.Core.Categories;
using Sortiment.Core.Channels;
using Sortiment.Core.Families;
using Sortiment.Core.Products;

namespace Sortiment.Core.Catalog;

/// <summary>
/// A catalog kept in memory, for tests, samples and trying out the packages without storage (ADR 0020). It is not
/// meant for production: nothing is persisted, and changes made by others after a batch was loaded are not detected.
/// </summary>
/// <remarks>
/// <para>
/// Definitions are added with the <c>Add</c> methods and shared as they are: changing a family that was added changes
/// the family the catalog serves. Schemas are created on every lookup, so they always match their family.
/// </para>
/// <para>
/// Products and product models are copied when they are saved and when they are read, as a database would. Changing
/// a loaded product changes nothing in the catalog until its batch is saved, and a batch that fails to save leaves the
/// catalog as it was. The catalog is safe to use from several threads.
/// </para>
/// </remarks>
public sealed class InMemoryCatalog : IProductTarget, IProductSource
{
    private readonly Lock _lock = new();
    private readonly Dictionary<ChannelId, Channel> _channels = [];
    private readonly Dictionary<AttributeId, AttributeDefinition> _attributes = [];
    private readonly Dictionary<FamilyId, Family> _families = [];
    private readonly Dictionary<FamilyVariantId, FamilyVariant> _familyVariants = [];
    private readonly Dictionary<CategoryTreeId, CategoryTree> _categoryTrees = [];
    private readonly Dictionary<AssetFamilyId, AssetFamily> _assetFamilies = [];
    private readonly Dictionary<ProductId, Product> _products = [];
    private readonly Dictionary<ProductModelId, ProductModel> _productModels = [];

    /// <summary>
    /// Adds a channel.
    /// </summary>
    /// <param name="channel">The channel.</param>
    /// <exception cref="ArgumentException">The catalog already has a channel with this ID or code.</exception>
    public void Add(Channel channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        lock (_lock)
        {
            AddUnique(_channels, channel.Id, channel, existing => existing.Code == channel.Code, $"channel '{channel.Code}'");
        }
    }

    /// <summary>
    /// Adds an attribute, so that families can be served with its definition.
    /// </summary>
    /// <param name="attribute">The attribute.</param>
    /// <exception cref="ArgumentException">The catalog already has an attribute with this ID or code.</exception>
    public void Add(AttributeDefinition attribute)
    {
        ArgumentNullException.ThrowIfNull(attribute);

        lock (_lock)
        {
            AddUnique(
                _attributes,
                attribute.Id,
                attribute,
                existing => existing.Code == attribute.Code,
                $"attribute '{attribute.Code}'");
        }
    }

    /// <summary>
    /// Adds a family. Its attributes must be added too before its schema is looked up.
    /// </summary>
    /// <param name="family">The family.</param>
    /// <exception cref="ArgumentException">The catalog already has a family with this ID or code.</exception>
    public void Add(Family family)
    {
        ArgumentNullException.ThrowIfNull(family);

        lock (_lock)
        {
            AddUnique(_families, family.Id, family, existing => existing.Code == family.Code, $"family '{family.Code}'");
        }
    }

    /// <summary>
    /// Adds a family variant. Its family must be added too before its schema is looked up.
    /// </summary>
    /// <param name="familyVariant">The family variant.</param>
    /// <exception cref="ArgumentException">The catalog already has a family variant with this ID or code.</exception>
    public void Add(FamilyVariant familyVariant)
    {
        ArgumentNullException.ThrowIfNull(familyVariant);

        lock (_lock)
        {
            AddUnique(
                _familyVariants,
                familyVariant.Id,
                familyVariant,
                existing => existing.Code == familyVariant.Code,
                $"family variant '{familyVariant.Code}'");
        }
    }

    /// <summary>
    /// Adds a category tree.
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <exception cref="ArgumentException">The catalog already has a tree with this ID or code.</exception>
    public void Add(CategoryTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        lock (_lock)
        {
            AddUnique(_categoryTrees, tree.Id, tree, existing => existing.Code == tree.Code, $"category tree '{tree.Code}'");
        }
    }

    /// <summary>
    /// Adds an asset family.
    /// </summary>
    /// <param name="assetFamily">The asset family.</param>
    /// <exception cref="ArgumentException">The catalog already has an asset family with this ID or code.</exception>
    public void Add(AssetFamily assetFamily)
    {
        ArgumentNullException.ThrowIfNull(assetFamily);

        lock (_lock)
        {
            AddUnique(
                _assetFamilies,
                assetFamily.Id,
                assetFamily,
                existing => existing.Code == assetFamily.Code,
                $"asset family '{assetFamily.Code}'");
        }
    }

    /// <inheritdoc />
    public Task<Channel?> FindChannelAsync(ChannelId id, CancellationToken cancellationToken) =>
        Find(() => _channels.GetValueOrDefault(id), cancellationToken);

    /// <inheritdoc />
    public Task<Channel?> FindChannelAsync(ChannelCode code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);

        return Find(() => _channels.Values.FirstOrDefault(channel => channel.Code == code), cancellationToken);
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">An attribute of the family has not been added to the catalog.</exception>
    public Task<FamilySchema?> FindFamilySchemaAsync(FamilyId id, CancellationToken cancellationToken) =>
        Find(() => SchemaOf(_families.GetValueOrDefault(id)), cancellationToken);

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">An attribute of the family has not been added to the catalog.</exception>
    public Task<FamilySchema?> FindFamilySchemaAsync(FamilyCode code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);

        return Find(() => SchemaOf(_families.Values.FirstOrDefault(family => family.Code == code)), cancellationToken);
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">
    /// The family of the family variant, or one of its attributes, has not been added to the catalog.
    /// </exception>
    public Task<VariantSchema?> FindVariantSchemaAsync(FamilyVariantId id, CancellationToken cancellationToken) =>
        Find(() => SchemaOf(_familyVariants.GetValueOrDefault(id)), cancellationToken);

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">
    /// The family of the family variant, or one of its attributes, has not been added to the catalog.
    /// </exception>
    public Task<VariantSchema?> FindVariantSchemaAsync(FamilyVariantCode code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);

        return Find(
            () => SchemaOf(_familyVariants.Values.FirstOrDefault(familyVariant => familyVariant.Code == code)),
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<CategoryTree?> FindCategoryTreeAsync(CategoryTreeId id, CancellationToken cancellationToken) =>
        Find(() => _categoryTrees.GetValueOrDefault(id), cancellationToken);

    /// <inheritdoc />
    public Task<CategoryTree?> FindCategoryTreeAsync(CategoryTreeCode code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);

        return Find(() => _categoryTrees.Values.FirstOrDefault(tree => tree.Code == code), cancellationToken);
    }

    /// <inheritdoc />
    public Task<AssetFamily?> FindAssetFamilyAsync(AssetFamilyId id, CancellationToken cancellationToken) =>
        Find(() => _assetFamilies.GetValueOrDefault(id), cancellationToken);

    /// <inheritdoc />
    public Task<AssetFamily?> FindAssetFamilyAsync(AssetFamilyCode code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);

        return Find(() => _assetFamilies.Values.FirstOrDefault(family => family.Code == code), cancellationToken);
    }

    /// <inheritdoc />
    public Task<ProductBatch> LoadAsync(
        IReadOnlyCollection<Sku> skus,
        IReadOnlyCollection<ProductModelCode> productModels,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(skus);
        ArgumentNullException.ThrowIfNull(productModels);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_lock)
        {
            var wantedSkus = skus.ToHashSet();
            var products = _products.Values.Where(product => wantedSkus.Contains(product.Sku)).ToList();
            var modelIds = products
                .Where(product => product.ProductModelId is not null)
                .Select(product => product.ProductModelId!.Value)
                .ToHashSet();
            var wantedCodes = productModels.ToHashSet();
            var models = _productModels.Values
                .Where(model => wantedCodes.Contains(model.Code) || modelIds.Contains(model.Id))
                .ToList();

            return Task.FromResult(new ProductBatch(products.Select(Copy), models.Select(Copy)));
        }
    }

    /// <inheritdoc />
    /// <remarks>Changes made by others after the batch was loaded are not detected; the last save wins.</remarks>
    /// <exception cref="ArgumentException">
    /// A variant in the batch belongs to a product model that is neither in the batch nor in the catalog.
    /// </exception>
    public Task<Result> SaveAsync(ProductBatch batch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(batch);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_lock)
        {
            var orphan = batch.Products.FirstOrDefault(product =>
                product.ProductModelId is { } model
                && batch.FindProductModel(model) is null
                && !_productModels.ContainsKey(model));
            if (orphan is not null)
            {
                throw new ArgumentException(
                    $"Variant '{orphan.Sku}' belongs to product model {orphan.ProductModelId}, which is neither in the batch nor in the catalog.",
                    nameof(batch));
            }

            var errors = TakenSkus(batch).Select(ProductTargetErrors.SkuTaken)
                .Concat(TakenModelCodes(batch).Select(ProductTargetErrors.ModelCodeTaken))
                .ToList();
            if (errors.Count > 0)
            {
                return Task.FromResult(Result.Failure(errors));
            }

            foreach (var model in batch.ProductModels)
            {
                _productModels[model.Id] = Copy(model);
            }

            foreach (var product in batch.Products)
            {
                _products[product.Id] = Copy(product);
            }

            return Task.FromResult(Result.Success());
        }
    }

    /// <inheritdoc />
    /// <remarks>Products are returned in SKU order, ignoring casing, as copies of what the catalog holds.</remarks>
    public async IAsyncEnumerable<Product> GetProductsAsync(
        ProductQuery query,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        List<Product> matches;
        lock (_lock)
        {
            matches = _products.Values
                .Where(product => query.Matches(product, ModelOf(product)))
                .OrderBy(product => product.Sku.Value, StringComparer.OrdinalIgnoreCase)
                .Select(Copy)
                .ToList();
        }

        foreach (var product in matches)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return product;
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<ProductModel?> FindProductModelAsync(ProductModelId id, CancellationToken cancellationToken) =>
        Find(() => _productModels.TryGetValue(id, out var model) ? Copy(model) : null, cancellationToken);

    private static void AddUnique<TId, TDefinition>(
        Dictionary<TId, TDefinition> definitions,
        TId id,
        TDefinition definition,
        Func<TDefinition, bool> hasSameCode,
        string description)
        where TId : notnull
    {
        if (definitions.ContainsKey(id) || definitions.Values.Any(hasSameCode))
        {
            throw new ArgumentException($"The catalog already has {description} or another with its ID.", nameof(definition));
        }

        definitions.Add(id, definition);
    }

    private static Product Copy(Product product) =>
        Product.Restore(
            product.Id,
            product.Sku,
            product.FamilyId,
            product.IsEnabled,
            product.Values,
            product.ProductModelId,
            product.Categories);

    private static ProductModel Copy(ProductModel model) =>
        ProductModel.Restore(model.Id, model.Code, model.FamilyVariantId, model.Values, model.Categories);

    private Task<T?> Find<T>(Func<T?> find, CancellationToken cancellationToken)
        where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_lock)
        {
            return Task.FromResult(find());
        }
    }

    private FamilySchema? SchemaOf(Family? family)
    {
        if (family is null)
        {
            return null;
        }

        var missing = family.Attributes.Where(attribute => !_attributes.ContainsKey(attribute)).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                $"Family '{family.Code}' has attributes that have not been added to the catalog: {string.Join(", ", missing)}.");
        }

        return FamilySchema.Create(family, family.Attributes.Select(attribute => _attributes[attribute])).Value;
    }

    private VariantSchema? SchemaOf(FamilyVariant? familyVariant)
    {
        if (familyVariant is null)
        {
            return null;
        }

        var family = _families.GetValueOrDefault(familyVariant.FamilyId)
            ?? throw new InvalidOperationException(
                $"The family of family variant '{familyVariant.Code}' has not been added to the catalog.");
        return new VariantSchema(SchemaOf(family)!, familyVariant);
    }

    private ProductModel? ModelOf(Product product) =>
        product.ProductModelId is { } id ? _productModels.GetValueOrDefault(id) : null;

    private List<Sku> TakenSkus(ProductBatch batch)
    {
        var batchIds = batch.Products.Select(product => product.Id).ToHashSet();
        var used = _products.Values.Where(product => !batchIds.Contains(product.Id)).Select(product => product.Sku).ToHashSet();
        return batch.Products.Select(product => product.Sku).Where(sku => !used.Add(sku)).ToList();
    }

    private List<ProductModelCode> TakenModelCodes(ProductBatch batch)
    {
        var batchIds = batch.ProductModels.Select(model => model.Id).ToHashSet();
        var used = _productModels.Values.Where(model => !batchIds.Contains(model.Id)).Select(model => model.Code).ToHashSet();
        return batch.ProductModels.Select(model => model.Code).Where(code => !used.Add(code)).ToList();
    }
}
