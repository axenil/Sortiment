using Sortiment.Core.Catalog;
using Sortiment.Core.Products;
using Sortiment.Core.Tests.Fixtures;

namespace Sortiment.Core.Tests.Catalog;

public sealed class ProductBatchTests
{
    private readonly TShirtCatalog _catalog = new();

    [Fact]
    public void ANewBatchIsEmpty()
    {
        var batch = new ProductBatch();

        batch.Products.ShouldBeEmpty();
        batch.ProductModels.ShouldBeEmpty();
    }

    [Fact]
    public void ProductsAreFoundBySkuWithoutRegardToCasing()
    {
        var product = NewProduct("TS-001");
        var batch = new ProductBatch([product], []);

        batch.FindProduct(Sku.Parse("ts-001")).ShouldBe(product);
        batch.FindProduct(Sku.Parse("TS-002")).ShouldBeNull();
    }

    [Fact]
    public void AProductIsFoundByItsCurrentSku()
    {
        var product = NewProduct("TS-001");
        var batch = new ProductBatch([product], []);

        product.ChangeSku(Sku.Parse("TS-001-B"));

        batch.FindProduct(Sku.Parse("TS-001-B")).ShouldBe(product);
        batch.FindProduct(Sku.Parse("TS-001")).ShouldBeNull();
    }

    [Fact]
    public void ProductModelsAreFoundByCodeAndId()
    {
        var model = NewModel("linen_shirt");
        var batch = new ProductBatch([], [model]);

        batch.FindProductModel(ProductModelCode.Parse("linen_shirt")).ShouldBe(model);
        batch.FindProductModel(model.Id).ShouldBe(model);
        batch.FindProductModel(ProductModelCode.Parse("wool_shirt")).ShouldBeNull();
        batch.FindProductModel(ProductModelId.New()).ShouldBeNull();
    }

    [Fact]
    public void AddedProductsAndModelsKeepTheirOrder()
    {
        var batch = new ProductBatch();
        var first = NewProduct("TS-002");
        var second = NewProduct("TS-001");
        var model = NewModel("linen_shirt");

        batch.Add(first);
        batch.Add(second);
        batch.Add(model);

        batch.Products.ShouldBe([first, second]);
        batch.ProductModels.ShouldBe([model]);
    }

    [Fact]
    public void AProductCannotBeAddedTwice()
    {
        var product = NewProduct("TS-001");
        var batch = new ProductBatch([product], []);

        Should.Throw<ArgumentException>(() => batch.Add(product));
    }

    [Fact]
    public void TwoProductsCannotHaveTheSameSku()
    {
        var batch = new ProductBatch([NewProduct("TS-001")], []);

        Should.Throw<ArgumentException>(() => batch.Add(NewProduct("ts-001")));
    }

    [Fact]
    public void TwoProductModelsCannotHaveTheSameIdOrCode()
    {
        var model = NewModel("linen_shirt");
        var batch = new ProductBatch([], [model]);

        Should.Throw<ArgumentException>(() => batch.Add(model));
        Should.Throw<ArgumentException>(() => batch.Add(NewModel("linen_shirt")));
    }

    private Product NewProduct(string sku) => Product.Create(Sku.Parse(sku), _catalog.TShirtSchema()).Value;

    private ProductModel NewModel(string code) =>
        ProductModel.Create(ProductModelCode.Parse(code), _catalog.ColorAndSizeSchema()).Value;
}
