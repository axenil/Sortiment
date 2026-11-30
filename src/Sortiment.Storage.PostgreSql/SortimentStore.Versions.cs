using Sortiment.Core.Assets;
using Sortiment.Core.Attributes;
using Sortiment.Core.Categories;
using Sortiment.Core.Channels;
using Sortiment.Core.Families;
using Sortiment.Core.Products;

namespace Sortiment.Storage.PostgreSql;

public sealed partial class SortimentStore
{
    /// <summary>
    /// Gets the version that a channel was loaded or last saved with through this store, for example to send as an
    /// HTTP <c>ETag</c>. The version changes with every save.
    /// </summary>
    /// <param name="channel">The channel.</param>
    /// <returns>The version, or <see langword="null"/> if the channel was not loaded or saved through this store.</returns>
    public uint? VersionOf(Channel channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        return VersionOf(channel.Id.Value);
    }

    /// <summary>
    /// Gets the version that an attribute was loaded or last saved with through this store.
    /// </summary>
    /// <param name="attribute">The attribute.</param>
    /// <returns>The version, or <see langword="null"/> if the attribute was not loaded or saved through this store.</returns>
    public uint? VersionOf(AttributeDefinition attribute)
    {
        ArgumentNullException.ThrowIfNull(attribute);

        return VersionOf(attribute.Id.Value);
    }

    /// <summary>
    /// Gets the version that a family was loaded or last saved with through this store.
    /// </summary>
    /// <param name="family">The family.</param>
    /// <returns>The version, or <see langword="null"/> if the family was not loaded or saved through this store.</returns>
    public uint? VersionOf(Family family)
    {
        ArgumentNullException.ThrowIfNull(family);

        return VersionOf(family.Id.Value);
    }

    /// <summary>
    /// Gets the version that a family variant was loaded or last saved with through this store.
    /// </summary>
    /// <param name="familyVariant">The family variant.</param>
    /// <returns>
    /// The version, or <see langword="null"/> if the family variant was not loaded or saved through this store.
    /// </returns>
    public uint? VersionOf(FamilyVariant familyVariant)
    {
        ArgumentNullException.ThrowIfNull(familyVariant);

        return VersionOf(familyVariant.Id.Value);
    }

    /// <summary>
    /// Gets the version that a category tree was loaded or last saved with through this store.
    /// </summary>
    /// <param name="tree">The category tree.</param>
    /// <returns>The version, or <see langword="null"/> if the tree was not loaded or saved through this store.</returns>
    public uint? VersionOf(CategoryTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        return VersionOf(tree.Id.Value);
    }

    /// <summary>
    /// Gets the version that an asset family was loaded or last saved with through this store.
    /// </summary>
    /// <param name="assetFamily">The asset family.</param>
    /// <returns>
    /// The version, or <see langword="null"/> if the asset family was not loaded or saved through this store.
    /// </returns>
    public uint? VersionOf(AssetFamily assetFamily)
    {
        ArgumentNullException.ThrowIfNull(assetFamily);

        return VersionOf(assetFamily.Id.Value);
    }

    /// <summary>
    /// Gets the version that a product was loaded or last saved with through this store. Products returned by
    /// <see cref="GetProductsAsync"/> are not loaded for saving and have no version.
    /// </summary>
    /// <param name="product">The product.</param>
    /// <returns>The version, or <see langword="null"/> if the product was not loaded or saved through this store.</returns>
    public uint? VersionOf(Product product)
    {
        ArgumentNullException.ThrowIfNull(product);

        return VersionOf(product.Id.Value);
    }

    /// <summary>
    /// Gets the version that a product model was loaded or last saved with through this store.
    /// </summary>
    /// <param name="productModel">The product model.</param>
    /// <returns>
    /// The version, or <see langword="null"/> if the product model was not loaded or saved through this store.
    /// </returns>
    public uint? VersionOf(ProductModel productModel)
    {
        ArgumentNullException.ThrowIfNull(productModel);

        return VersionOf(productModel.Id.Value);
    }

    private uint? VersionOf(Guid id) => _versions.TryGetValue(id, out var version) ? version : null;
}
