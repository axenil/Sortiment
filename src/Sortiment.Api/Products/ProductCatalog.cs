using Sortiment.Core.Attributes;
using Sortiment.Core.Categories;
using Sortiment.Core.Channels;
using Sortiment.Core.Families;
using Sortiment.Core.Products;
using Sortiment.Storage.PostgreSql;

namespace Sortiment.Api.Products;

/// <summary>
/// The definitions that product requests need, loaded once per request (ADR 0010, ADR 0015): attributes, channels
/// and category trees to resolve codes, and the family and variant schemas of the products involved.
/// </summary>
internal sealed class ProductCatalog
{
    private readonly SortimentStore _store;
    private readonly Dictionary<AttributeId, AttributeDefinition> _attributes;
    private readonly Dictionary<string, AttributeDefinition> _attributesByCode;
    private readonly Dictionary<string, Channel> _channelsByCode;
    private readonly Dictionary<ChannelId, Channel> _channels;
    private readonly IReadOnlyList<CategoryTree> _trees;
    private readonly Dictionary<FamilyId, FamilySchema?> _schemas = [];
    private readonly Dictionary<ProductModelId, VariantContext?> _contexts = [];
    private readonly Dictionary<FamilyVariantId, FamilyVariant?> _familyVariants = [];

    private ProductCatalog(
        SortimentStore store,
        IReadOnlyList<AttributeDefinition> attributes,
        IReadOnlyList<Channel> channels,
        IReadOnlyList<CategoryTree> trees)
    {
        _store = store;
        _attributes = attributes.ToDictionary(attribute => attribute.Id);
        _attributesByCode = attributes.ToDictionary(attribute => attribute.Code.Value, StringComparer.Ordinal);
        _channels = channels.ToDictionary(channel => channel.Id);
        _channelsByCode = channels.ToDictionary(channel => channel.Code.Value, StringComparer.Ordinal);
        Channels = channels;
        _trees = trees;
    }

    /// <summary>
    /// Gets every channel, by code.
    /// </summary>
    public IReadOnlyList<Channel> Channels { get; }

    public static async Task<ProductCatalog> LoadAsync(SortimentStore store, CancellationToken cancellationToken) =>
        new(
            store,
            await store.ListAttributesAsync(cancellationToken),
            await store.ListChannelsAsync(cancellationToken),
            await store.ListCategoryTreesAsync(cancellationToken));

    public AttributeDefinition? Attribute(AttributeId id) => _attributes.GetValueOrDefault(id);

    public AttributeDefinition? Attribute(AttributeCode code) => _attributesByCode.GetValueOrDefault(code.Value);

    public Channel? Channel(ChannelId id) => _channels.GetValueOrDefault(id);

    public Channel? Channel(ChannelCode code) => _channelsByCode.GetValueOrDefault(code.Value);

    /// <summary>
    /// Finds the tree that has a category. Category codes are unique across trees.
    /// </summary>
    public CategoryTree? TreeOf(CategoryCode category) =>
        _trees.FirstOrDefault(tree => tree.FindCategory(category) is not null);

    public Category? Category(CategoryCode code) => TreeOf(code)?.FindCategory(code);

    public string CategoryCodeOf(CategoryId id) =>
        _trees.Select(tree => tree.FindCategory(id)).FirstOrDefault(category => category is not null)?.Code.Value
        ?? id.ToString();

    public async Task<FamilySchema> SchemaAsync(FamilyId family, CancellationToken cancellationToken)
    {
        if (!_schemas.TryGetValue(family, out var schema))
        {
            schema = await _store.FindFamilySchemaAsync(family, cancellationToken);
            _schemas[family] = schema;
        }

        return schema ?? throw new InvalidOperationException($"Family {family} of a stored product is not stored.");
    }

    /// <summary>
    /// Gets the variant context of a product model: the model and the schema of its family variant.
    /// </summary>
    public async Task<VariantContext> ContextAsync(ProductModel model, CancellationToken cancellationToken)
    {
        if (!_contexts.TryGetValue(model.Id, out var context) || context?.Model != model)
        {
            var schema = await _store.FindVariantSchemaAsync(model.FamilyVariantId, cancellationToken)
                ?? throw new InvalidOperationException($"The family variant of product model '{model.Code}' is not stored.");
            context = new VariantContext(schema, model);
            _contexts[model.Id] = context;
        }

        return context!;
    }

    /// <summary>
    /// Gets the variant context of a stored product model by ID.
    /// </summary>
    public async Task<VariantContext> ContextAsync(ProductModelId model, CancellationToken cancellationToken)
    {
        if (_contexts.TryGetValue(model, out var context) && context is not null)
        {
            return context;
        }

        var stored = await _store.FindProductModelAsync(model, cancellationToken)
            ?? throw new InvalidOperationException($"Product model {model} of a stored variant is not stored.");
        return await ContextAsync(stored, cancellationToken);
    }

    public async Task<FamilyVariant> FamilyVariantAsync(FamilyVariantId id, CancellationToken cancellationToken)
    {
        if (!_familyVariants.TryGetValue(id, out var familyVariant))
        {
            familyVariant = await _store.FindFamilyVariantAsync(id, cancellationToken);
            _familyVariants[id] = familyVariant;
        }

        return familyVariant ?? throw new InvalidOperationException($"Family variant {id} is not stored.");
    }
}
