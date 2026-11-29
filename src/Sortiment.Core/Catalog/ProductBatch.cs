using Sortiment.Core.Products;

namespace Sortiment.Core.Catalog;

/// <summary>
/// The products and product models that one unit of work loads from an <see cref="IProductTarget"/>, changes and saves
/// (ADR 0020).
/// </summary>
/// <remarks>
/// A target fills the batch with what exists. The caller changes those objects in place and adds new ones, and
/// <see cref="IProductTarget.SaveAsync"/> saves everything in the batch. The batch holds each product and model once,
/// by ID. SKUs and model codes are checked when objects are added; a SKU changed after that is checked when the batch
/// is saved.
/// </remarks>
public sealed class ProductBatch
{
    private readonly List<Product> _products = [];
    private readonly List<ProductModel> _productModels = [];

    /// <summary>
    /// Creates an empty batch.
    /// </summary>
    public ProductBatch()
    {
    }

    /// <summary>
    /// Creates a batch with products and product models, for example those a target loaded.
    /// </summary>
    /// <param name="products">The products.</param>
    /// <param name="productModels">The product models.</param>
    /// <exception cref="ArgumentException">A product or model, or its SKU or code, is listed more than once.</exception>
    public ProductBatch(IEnumerable<Product> products, IEnumerable<ProductModel> productModels)
    {
        ArgumentNullException.ThrowIfNull(products);
        ArgumentNullException.ThrowIfNull(productModels);

        foreach (var model in productModels)
        {
            Add(model);
        }

        foreach (var product in products)
        {
            Add(product);
        }
    }

    /// <summary>
    /// Gets the products in the batch, in the order they were added.
    /// </summary>
    public IReadOnlyList<Product> Products => _products.AsReadOnly();

    /// <summary>
    /// Gets the product models in the batch, in the order they were added.
    /// </summary>
    public IReadOnlyList<ProductModel> ProductModels => _productModels.AsReadOnly();

    /// <summary>
    /// Finds a product in the batch by SKU, without regard to casing.
    /// </summary>
    /// <param name="sku">The product's SKU.</param>
    /// <returns>The product, or <see langword="null"/> if the batch has no product with that SKU.</returns>
    public Product? FindProduct(Sku sku)
    {
        ArgumentNullException.ThrowIfNull(sku);

        return _products.Find(product => product.Sku == sku);
    }

    /// <summary>
    /// Finds a product model in the batch by code.
    /// </summary>
    /// <param name="code">The model's code.</param>
    /// <returns>The model, or <see langword="null"/> if the batch has no model with that code.</returns>
    public ProductModel? FindProductModel(ProductModelCode code)
    {
        ArgumentNullException.ThrowIfNull(code);

        return _productModels.Find(model => model.Code == code);
    }

    /// <summary>
    /// Finds a product model in the batch by ID, for example the model of a variant.
    /// </summary>
    /// <param name="id">The model's ID.</param>
    /// <returns>The model, or <see langword="null"/> if the batch has no model with that ID.</returns>
    public ProductModel? FindProductModel(ProductModelId id) => _productModels.Find(model => model.Id == id);

    /// <summary>
    /// Adds a product, for example a new one, to the batch.
    /// </summary>
    /// <param name="product">The product.</param>
    /// <exception cref="ArgumentException">The batch already has this product, or another product with its SKU.</exception>
    public void Add(Product product)
    {
        ArgumentNullException.ThrowIfNull(product);

        if (_products.Exists(existing => existing.Id == product.Id))
        {
            throw new ArgumentException($"The batch already has product {product.Id}.", nameof(product));
        }

        if (FindProduct(product.Sku) is not null)
        {
            throw new ArgumentException($"The batch already has a product with SKU '{product.Sku}'.", nameof(product));
        }

        _products.Add(product);
    }

    /// <summary>
    /// Adds a product model, for example a new one, to the batch.
    /// </summary>
    /// <param name="productModel">The product model.</param>
    /// <exception cref="ArgumentException">The batch already has this model, or another model with its code.</exception>
    public void Add(ProductModel productModel)
    {
        ArgumentNullException.ThrowIfNull(productModel);

        if (FindProductModel(productModel.Id) is not null)
        {
            throw new ArgumentException($"The batch already has product model {productModel.Id}.", nameof(productModel));
        }

        if (FindProductModel(productModel.Code) is not null)
        {
            throw new ArgumentException(
                $"The batch already has a product model with code '{productModel.Code}'.",
                nameof(productModel));
        }

        _productModels.Add(productModel);
    }
}
