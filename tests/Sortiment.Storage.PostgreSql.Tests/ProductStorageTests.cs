using Sortiment.Core;
using Sortiment.Core.Assets;
using Sortiment.Core.Attributes;
using Sortiment.Core.Catalog;
using Sortiment.Core.Categories;
using Sortiment.Core.Families;
using Sortiment.Core.Measurements;
using Sortiment.Core.Products;
using Sortiment.Core.Values;
using Sortiment.Testing;
using static Sortiment.Testing.AssetTestData;
using static Sortiment.Testing.TShirtCatalog;

namespace Sortiment.Storage.PostgreSql.Tests;

public sealed class ProductStorageTests(PostgreSqlServer postgres) : StorageTest(postgres)
{
    private readonly TShirtCatalog _catalog = new();

    [Fact]
    public async Task ValuesOfEveryTypeRoundTripAsync()
    {
        await StoredCatalog.SaveAsync(NewStore(), _catalog, Token);
        var packshots = Packshots();
        var organic = AttributeDefinition.Create(AttributeCode.Parse("organic"), AttributeType.Boolean).Value;
        var launch = AttributeDefinition.Create(AttributeCode.Parse("launch_date"), AttributeType.Date).Value;
        var materials = AttributeDefinition.Create(AttributeCode.Parse("materials"), AttributeType.MultiSelect).Value;
        var linen = materials.SettingsAs<SelectSettings>().AddOption(AttributeOptionCode.Parse("linen")).Value;
        var cotton = materials.SettingsAs<SelectSettings>().AddOption(AttributeOptionCode.Parse("cotton")).Value;
        var images = AttributeDefinition.CreateAssetCollection(AttributeCode.Parse("images"), packshots).Value;
        var store = NewStore();
        (await store.SaveAsync(packshots, Token)).ShouldSucceed();
        foreach (var attribute in new[] { organic, launch, materials, images })
        {
            (await store.SaveAsync(attribute, Token)).ShouldSucceed();
        }

        var family = (await store.FindFamilyAsync(_catalog.TShirts.Id, Token))!;
        foreach (var attribute in new[] { _catalog.Warranty, organic, launch, materials, images })
        {
            family.AddAttribute(attribute).ShouldSucceed();
        }

        (await store.SaveAsync(family, Token)).ShouldSucceed();
        var schema = (await store.FindFamilySchemaAsync(family.Id, Token))!;
        var product = Product.Create(Sku.Parse("TS-001"), schema).Value;
        var grams = MeasurementFamilies.Weight.UnitId("g");
        Set(product, schema, "name", ValueScope.ForLocale(Swedish), new TextValue("Linnetröja"));
        Set(product, schema, "description", ValueScope.For(English, _catalog.Ecommerce.Id), new TextValue("Airy linen tee.\nMachine wash."));
        Set(product, schema, "color", ValueScope.Global, new SingleSelectValue(_catalog.Red.Id));
        Set(product, schema, "weight", ValueScope.Global, new MeasurementValue(180.5m, grams));
        Set(product, schema, "gtin", ValueScope.Global, new TextValue("07350000000011"));
        Set(product, schema, "warranty_years", ValueScope.Global, new NumberValue(2.50m));
        Set(product, schema, "organic", ValueScope.Global, new BooleanValue(true));
        Set(product, schema, "launch_date", ValueScope.Global, new DateValue(new DateOnly(2027, 3, 1)));
        Set(product, schema, "materials", ValueScope.Global, new MultiSelectValue([linen.Id, cotton.Id]));
        Set(product, schema, "images", ValueScope.Global, new AssetCollectionValue([AssetId.New(), AssetId.New()]));
        (await store.SaveAsync(new ProductBatch([product], []), Token)).ShouldSucceed();

        var loaded = (await NewStore().LoadAsync([product.Sku], [], Token)).Products.ShouldHaveSingleItem();

        loaded.Values.ShouldBe(product.Values, ignoreOrder: true);
        loaded.Validate(schema).ShouldSucceed();
    }

    [Fact]
    public async Task AProductChangedByAnotherStoreIsAConflictAsync()
    {
        await StoredCatalog.SaveAsync(NewStore(), _catalog, Token);
        (await NewStore().SaveAsync(new ProductBatch([NewProduct("TS-001")], []), Token)).ShouldSucceed();
        var first = NewStore();
        var second = NewStore();
        var batch = await first.LoadAsync([Sku.Parse("TS-001")], [], Token);
        var sameBatch = await second.LoadAsync([Sku.Parse("TS-001")], [], Token);

        sameBatch.Products[0].Disable();
        (await second.SaveAsync(sameBatch, Token)).ShouldSucceed();
        batch.Products[0].ChangeSku(Sku.Parse("TS-001-B"));

        var error = (await first.SaveAsync(batch, Token)).Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("product_target.conflict");
        error.Context[ErrorContextKeys.Product].ShouldBe("TS-001-B");
        (await NewStore().LoadAsync([Sku.Parse("TS-001")], [], Token)).Products[0].IsEnabled.ShouldBeFalse();
        first.VersionOf(batch.Products[0]).ShouldNotBe(second.VersionOf(sameBatch.Products[0]));
    }

    [Fact]
    public async Task SavingAStoredProductThatWasNotLoadedThrowsAsync()
    {
        await StoredCatalog.SaveAsync(NewStore(), _catalog, Token);
        var product = NewProduct("TS-001");
        (await NewStore().SaveAsync(new ProductBatch([product], []), Token)).ShouldSucceed();

        await Should.ThrowAsync<InvalidOperationException>(() =>
            NewStore().SaveAsync(new ProductBatch([product], []), Token));
    }

    [Fact]
    public async Task AProductOfAFamilyThatIsNotStoredCannotBeSavedAsync()
    {
        await Should.ThrowAsync<InvalidOperationException>(() =>
            NewStore().SaveAsync(new ProductBatch([NewProduct("TS-001")], []), Token));
    }

    [Fact]
    public async Task DefinitionsThatProductsUseCannotBeDeletedAsync()
    {
        await StoredCatalog.SaveAsync(NewStore(), _catalog, Token);
        var product = NewProduct("TS-001");
        product.AddCategory(_catalog.WebShop, CategoryCode.Parse("linen_t_shirts")).ShouldSucceed();
        (await NewStore().SaveAsync(new ProductBatch([product], []), Token)).ShouldSucceed();
        var store = NewStore();
        var tree = (await store.FindCategoryTreeAsync(_catalog.WebShop.Id, Token))!;
        tree.RemoveCategory(CategoryCode.Parse("linen_t_shirts")).ShouldSucceed();

        (await store.SaveAsync(tree, Token)).Errors.ShouldHaveSingleItem().Code.ShouldBe("storage.in_use");
        (await NewStore().DeleteAsync(_catalog.WebShop, Token)).Errors.ShouldHaveSingleItem().Code.ShouldBe("storage.in_use");
        (await NewStore().DeleteAsync(_catalog.Accessories, Token)).ShouldSucceed();
        (await NewStore().DeleteAsync(_catalog.ByColorAndSize, Token)).ShouldSucceed();
        (await NewStore().DeleteAsync(_catalog.TShirts, Token)).Errors.ShouldHaveSingleItem().Code.ShouldBe("storage.in_use");
    }

    [Fact]
    public async Task ManyProductsAreStreamedInSkuOrderAsync()
    {
        await StoredCatalog.SaveAsync(NewStore(), _catalog, Token);
        var skus = Enumerable.Range(1, 1_201).Select(number => $"TS-{number:D5}").ToList();
        var batch = new ProductBatch();
        foreach (var sku in skus.OrderBy(_ => Random.Shared.Next()))
        {
            batch.Add(NewProduct(sku));
        }

        (await NewStore().SaveAsync(batch, Token)).ShouldSucceed();

        var streamed = new List<string>();
        await foreach (var product in NewStore().GetProductsAsync(ProductQuery.All, Token))
        {
            streamed.Add(product.Sku.Value);
        }

        streamed.ShouldBe(skus);
    }

    [Fact]
    public async Task StreamingFiltersByCategoryThroughTheModelAsync()
    {
        await StoredCatalog.SaveAsync(NewStore(), _catalog, Token);
        var schema = new VariantSchema(_catalog.TShirtSchema(), _catalog.ByColorAndSize);
        var model = ProductModel.Create(ProductModelCode.Parse("linen_shirt"), schema).Value;
        model.AddCategory(_catalog.WebShop, CategoryCode.Parse("summer")).ShouldSucceed();
        var variant = Product.CreateVariant(Sku.Parse("LS-RED-M"), new VariantContext(schema, model)).Value;
        var plain = NewProduct("TS-001");
        plain.AddCategory(_catalog.WebShop, CategoryCode.Parse("linen_t_shirts")).ShouldSucceed();
        (await NewStore().SaveAsync(new ProductBatch([variant, plain], [model]), Token)).ShouldSucceed();

        var summer = new List<string>();
        var query = ProductQuery.All with { Categories = new HashSet<CategoryId> { _catalog.Summer.Id, _catalog.Clothing.Id } };
        await foreach (var product in NewStore().GetProductsAsync(query, Token))
        {
            summer.Add(product.Sku.Value);
        }

        summer.ShouldBe(["LS-RED-M"]);
    }

    [Fact]
    public async Task ProductsAreListedInPagesAfterASkuAsync()
    {
        await StoredCatalog.SaveAsync(NewStore(), _catalog, Token);
        var batch = new ProductBatch();
        foreach (var sku in new[] { "TS-004", "TS-001", "TS-003", "TS-002", "TS-005" })
        {
            batch.Add(NewProduct(sku));
        }

        (await NewStore().SaveAsync(batch, Token)).ShouldSucceed();

        var first = await NewStore().ListProductsAsync(ProductQuery.All, after: null, limit: 2, Token);
        var next = await NewStore().ListProductsAsync(ProductQuery.All, Sku.Parse("ts-002"), limit: 2, Token);

        first.Select(product => product.Sku.Value).ShouldBe(["TS-001", "TS-002"]);
        next.Select(product => product.Sku.Value).ShouldBe(["TS-003", "TS-004"]);
    }

    [Fact]
    public async Task TheVariantsOfAModelAreListedAsync()
    {
        await StoredCatalog.SaveAsync(NewStore(), _catalog, Token);
        var schema = _catalog.ColorAndSizeSchema();
        var model = ProductModel.Create(ProductModelCode.Parse("linen_shirt"), schema).Value;
        var context = new VariantContext(schema, model);
        var batch = new ProductBatch(
            [
                Product.CreateVariant(Sku.Parse("LS-RED-M"), context).Value,
                Product.CreateVariant(Sku.Parse("LS-BLUE-M"), context).Value,
                NewProduct("TS-001"),
            ],
            [model]);
        (await NewStore().SaveAsync(batch, Token)).ShouldSucceed();

        var variants = await NewStore().ListVariantsAsync(model.Id, Token);

        variants.Select(variant => variant.Sku.Value).ShouldBe(["LS-BLUE-M", "LS-RED-M"]);
    }

    [Fact]
    public async Task OptionsThatValuesSelectAreFoundAsync()
    {
        await StoredCatalog.SaveAsync(NewStore(), _catalog, Token);
        var schema = _catalog.TShirtSchema();
        var product = NewProduct("TS-001");
        Set(product, schema, "color", ValueScope.Global, new SingleSelectValue(_catalog.Red.Id));
        (await NewStore().SaveAsync(new ProductBatch([product], []), Token)).ShouldSucceed();

        (await NewStore().IsOptionUsedAsync(_catalog.Red.Id, Token)).ShouldBeTrue();
        (await NewStore().IsOptionUsedAsync(_catalog.Blue.Id, Token)).ShouldBeFalse();
    }

    [Fact]
    public async Task OptionsThatMultiSelectValuesSelectAreFoundAsync()
    {
        await StoredCatalog.SaveAsync(NewStore(), _catalog, Token);
        var materials = AttributeDefinition.Create(AttributeCode.Parse("materials"), AttributeType.MultiSelect).Value;
        var linen = materials.SettingsAs<SelectSettings>().AddOption(AttributeOptionCode.Parse("linen")).Value;
        var cotton = materials.SettingsAs<SelectSettings>().AddOption(AttributeOptionCode.Parse("cotton")).Value;
        var wool = materials.SettingsAs<SelectSettings>().AddOption(AttributeOptionCode.Parse("wool")).Value;
        var store = NewStore();
        (await store.SaveAsync(materials, Token)).ShouldSucceed();
        var family = (await store.FindFamilyAsync(_catalog.TShirts.Id, Token))!;
        family.AddAttribute(materials).ShouldSucceed();
        (await store.SaveAsync(family, Token)).ShouldSucceed();
        var schema = (await store.FindFamilySchemaAsync(family.Id, Token))!;
        var product = Product.Create(Sku.Parse("TS-001"), schema).Value;
        Set(product, schema, "materials", ValueScope.Global, new MultiSelectValue([linen.Id, cotton.Id]));
        (await store.SaveAsync(new ProductBatch([product], []), Token)).ShouldSucceed();

        (await NewStore().IsOptionUsedAsync(cotton.Id, Token)).ShouldBeTrue();
        (await NewStore().IsOptionUsedAsync(wool.Id, Token)).ShouldBeFalse();
    }

    private static void Set(Product product, FamilySchema schema, string attribute, ValueScope scope, AttributeValue value) =>
        product.SetValue(schema, AttributeCode.Parse(attribute), scope, value).ShouldSucceed();

    private Product NewProduct(string sku) => Product.Create(Sku.Parse(sku), _catalog.TShirtSchema()).Value;
}
