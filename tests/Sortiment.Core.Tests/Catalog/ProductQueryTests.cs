using Sortiment.Core.Catalog;
using Sortiment.Core.Categories;
using Sortiment.Core.Families;
using Sortiment.Core.Products;
using Sortiment.Core.Tests.Fixtures;

namespace Sortiment.Core.Tests.Catalog;

public sealed class ProductQueryTests
{
    private readonly TShirtCatalog _catalog = new();
    private readonly Product _product;
    private readonly ProductModel _model;
    private readonly Product _variant;

    public ProductQueryTests()
    {
        _product = Product.Create(Sku.Parse("TS-001"), _catalog.TShirtSchema()).Value;
        var schema = _catalog.ColorAndSizeSchema();
        _model = ProductModel.Create(ProductModelCode.Parse("linen_shirt"), schema).Value;
        _variant = Product.CreateVariant(Sku.Parse("LS-RED-M"), new VariantContext(schema, _model)).Value;
    }

    [Fact]
    public void AllMatchesEveryProduct()
    {
        _product.Disable();

        ProductQuery.All.Matches(_product, null).ShouldBeTrue();
        ProductQuery.All.Matches(_variant, _model).ShouldBeTrue();
    }

    [Fact]
    public void EnabledOnlyLeavesOutDisabledProducts()
    {
        var query = ProductQuery.All with { EnabledOnly = true };

        query.Matches(_product, null).ShouldBeTrue();

        _product.Disable();
        query.Matches(_product, null).ShouldBeFalse();
    }

    [Fact]
    public void FamiliesNarrowTheQueryToTheirProducts()
    {
        var tShirts = ProductQuery.All with { Families = new HashSet<FamilyId> { _catalog.TShirts.Id } };
        var accessories = ProductQuery.All with { Families = new HashSet<FamilyId> { _catalog.Accessories.Id } };

        tShirts.Matches(_product, null).ShouldBeTrue();
        accessories.Matches(_product, null).ShouldBeFalse();
    }

    [Fact]
    public void AProductMatchesACategoryItIsInDirectly()
    {
        _product.AddCategory(_catalog.WebShop, CategoryCode.Parse("linen_t_shirts")).ShouldSucceed();

        InCategories(_catalog.LinenCategory.Id).Matches(_product, null).ShouldBeTrue();
        InCategories(_catalog.Summer.Id).Matches(_product, null).ShouldBeFalse();
    }

    [Fact]
    public void SubcategoriesAreNotIncluded()
    {
        _product.AddCategory(_catalog.WebShop, CategoryCode.Parse("linen_t_shirts")).ShouldSucceed();

        InCategories(_catalog.Clothing.Id).Matches(_product, null).ShouldBeFalse();
    }

    [Fact]
    public void AVariantMatchesTheCategoriesOfItsModel()
    {
        _model.AddCategory(_catalog.WebShop, CategoryCode.Parse("summer")).ShouldSucceed();

        InCategories(_catalog.Summer.Id).Matches(_variant, _model).ShouldBeTrue();
    }

    [Fact]
    public void EmptySetsMatchNoProduct()
    {
        _product.AddCategory(_catalog.WebShop, CategoryCode.Parse("summer")).ShouldSucceed();

        (ProductQuery.All with { Families = new HashSet<FamilyId>() }).Matches(_product, null).ShouldBeFalse();
        (ProductQuery.All with { Categories = new HashSet<CategoryId>() }).Matches(_product, null).ShouldBeFalse();
    }

    [Fact]
    public void EveryFilterMustMatch()
    {
        _product.AddCategory(_catalog.WebShop, CategoryCode.Parse("summer")).ShouldSucceed();
        _product.Disable();
        var query = InCategories(_catalog.Summer.Id) with { EnabledOnly = true };

        query.Matches(_product, null).ShouldBeFalse();
    }

    [Fact]
    public void AVariantMustBeMatchedWithItsOwnModel()
    {
        var otherModel = ProductModel.Create(ProductModelCode.Parse("wool_shirt"), _catalog.ColorAndSizeSchema()).Value;

        Should.Throw<ArgumentException>(() => ProductQuery.All.Matches(_variant, null));
        Should.Throw<ArgumentException>(() => ProductQuery.All.Matches(_variant, otherModel));
        Should.Throw<ArgumentException>(() => ProductQuery.All.Matches(_product, _model));
    }

    private static ProductQuery InCategories(params CategoryId[] categories) =>
        ProductQuery.All with { Categories = categories.ToHashSet() };
}
