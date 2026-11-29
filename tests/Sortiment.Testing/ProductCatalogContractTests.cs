using Sortiment.Core;
using Sortiment.Core.Attributes;
using Sortiment.Core.Catalog;
using Sortiment.Core.Categories;
using Sortiment.Core.Channels;
using Sortiment.Core.Families;
using Sortiment.Core.Products;
using Sortiment.Core.Values;
using static Sortiment.Testing.TShirtCatalog;

namespace Sortiment.Testing;

/// <summary>
/// The rules every catalog that is both an <see cref="IProductTarget"/> and an <see cref="IProductSource"/> must follow
/// (ADR 0020). Each implementation runs these tests by deriving from this class.
/// </summary>
/// <typeparam name="TCatalog">The catalog type under test.</typeparam>
public abstract class ProductCatalogContractTests<TCatalog> : IAsyncLifetime
    where TCatalog : IProductTarget, IProductSource
{
    private static readonly AttributeCode NameCode = AttributeCode.Parse("name");

    private TCatalog? _catalog;

    protected TShirtCatalog Definitions { get; } = new();

    protected TCatalog Catalog => _catalog ?? throw new InvalidOperationException("The catalog is created in InitializeAsync.");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task DefinitionsAreFoundByIdAndCodeAsync()
    {
        (await Catalog.FindChannelAsync(Definitions.Ecommerce.Id, Token))!.Code.ShouldBe(Definitions.Ecommerce.Code);
        (await Catalog.FindChannelAsync(Definitions.Ecommerce.Code, Token))!.Id.ShouldBe(Definitions.Ecommerce.Id);
        (await Catalog.FindFamilySchemaAsync(Definitions.TShirts.Id, Token))!.Family.Id.ShouldBe(Definitions.TShirts.Id);
        (await Catalog.FindFamilySchemaAsync(Definitions.TShirts.Code, Token))!.FindAttribute(NameCode).ShouldNotBeNull();
        (await Catalog.FindVariantSchemaAsync(Definitions.ByColorAndSize.Id, Token))!.FamilyVariant.Id
            .ShouldBe(Definitions.ByColorAndSize.Id);
        (await Catalog.FindVariantSchemaAsync(Definitions.ByColorAndSize.Code, Token)).ShouldNotBeNull();
        (await Catalog.FindCategoryTreeAsync(Definitions.WebShop.Id, Token))!.Code.ShouldBe(Definitions.WebShop.Code);
        (await Catalog.FindCategoryTreeAsync(Definitions.WebShop.Code, Token)).ShouldNotBeNull();
    }

    [Fact]
    public async Task UnknownDefinitionsAreNotFoundAsync()
    {
        (await Catalog.FindChannelAsync(ChannelCode.Parse("marketplace"), Token)).ShouldBeNull();
        (await Catalog.FindFamilySchemaAsync(FamilyCode.Parse("televisions"), Token)).ShouldBeNull();
        (await Catalog.FindVariantSchemaAsync(FamilyVariantCode.Parse("by_material"), Token)).ShouldBeNull();
        (await Catalog.FindCategoryTreeAsync(CategoryTreeCode.Parse("print_catalog"), Token)).ShouldBeNull();
        (await Catalog.FindProductModelAsync(ProductModelId.New(), Token)).ShouldBeNull();
    }

    [Fact]
    public async Task LoadingUnknownSkusAndCodesGivesAnEmptyBatchAsync()
    {
        var batch = await Catalog.LoadAsync([Sku.Parse("TS-404")], [ProductModelCode.Parse("missing")], Token);

        batch.Products.ShouldBeEmpty();
        batch.ProductModels.ShouldBeEmpty();
    }

    [Fact]
    public async Task SavedProductsAreLoadedBySkuWithoutRegardToCasingAsync()
    {
        var product = await NewProductAsync("TS-001", "Linnetröja");
        product.AddCategory(Definitions.WebShop, CategoryCode.Parse("linen_t_shirts")).ShouldSucceed();
        product.Disable();
        (await SaveAsync(product)).ShouldSucceed();

        var loaded = (await Catalog.LoadAsync([Sku.Parse("ts-001")], [], Token)).Products.ShouldHaveSingleItem();

        loaded.Id.ShouldBe(product.Id);
        loaded.Sku.Value.ShouldBe("TS-001");
        loaded.FamilyId.ShouldBe(product.FamilyId);
        loaded.IsEnabled.ShouldBeFalse();
        loaded.Values.ShouldBe(product.Values);
        loaded.Categories.ShouldBe(product.Categories);
    }

    [Fact]
    public async Task LoadingAVariantAlsoLoadsItsModelAsync()
    {
        var (model, variant) = await NewVariantAsync("linen_shirt", "LS-RED-M");
        (await SaveAsync(variant, model)).ShouldSucceed();

        var batch = await Catalog.LoadAsync([variant.Sku], [], Token);

        batch.Products.ShouldHaveSingleItem().ProductModelId.ShouldBe(model.Id);
        batch.FindProductModel(model.Id)!.Code.ShouldBe(model.Code);
    }

    [Fact]
    public async Task ProductModelsAreLoadedByCodeAndFoundByIdAsync()
    {
        var (model, _) = await NewVariantAsync("linen_shirt", "LS-RED-M");
        (await SaveAsync(model: model)).ShouldSucceed();

        (await Catalog.LoadAsync([], [model.Code], Token)).ProductModels.ShouldHaveSingleItem().Id.ShouldBe(model.Id);
        (await Catalog.FindProductModelAsync(model.Id, Token))!.Code.ShouldBe(model.Code);
    }

    [Fact]
    public async Task ChangesAreNotStoredUntilTheBatchIsSavedAsync()
    {
        (await SaveAsync(await NewProductAsync("TS-001", "Linnetröja"))).ShouldSucceed();
        var batch = await Catalog.LoadAsync([Sku.Parse("TS-001")], [], Token);
        var schema = (await Catalog.FindFamilySchemaAsync(Definitions.TShirts.Id, Token))!;

        SetName(batch.Products[0], schema, "Ändrad");

        NameOf((await Catalog.LoadAsync([Sku.Parse("TS-001")], [], Token)).Products[0]).ShouldBe("Linnetröja");
    }

    [Fact]
    public async Task SavingABatchUpdatesItsProductsAsync()
    {
        (await SaveAsync(await NewProductAsync("TS-001", "Linnetröja"))).ShouldSucceed();
        var batch = await Catalog.LoadAsync([Sku.Parse("TS-001")], [], Token);
        var schema = (await Catalog.FindFamilySchemaAsync(Definitions.TShirts.Id, Token))!;
        SetName(batch.Products[0], schema, "Ändrad");

        (await Catalog.SaveAsync(batch, Token)).ShouldSucceed();

        NameOf((await Catalog.LoadAsync([Sku.Parse("TS-001")], [], Token)).Products[0]).ShouldBe("Ändrad");
    }

    [Fact]
    public async Task ASkuTakenByAnotherProductFailsTheWholeBatchAsync()
    {
        (await SaveAsync(await NewProductAsync("TS-001", "Linnetröja"))).ShouldSucceed();
        var batch = new ProductBatch();
        batch.Add(await NewProductAsync("TS-002", "Bomullströja"));
        batch.Add(await NewProductAsync("ts-001", "Dubblett"));

        var error = (await Catalog.SaveAsync(batch, Token)).Errors.ShouldHaveSingleItem();

        error.Code.ShouldBe("product_target.sku_taken");
        error.Context[ErrorContextKeys.Product].ShouldBe("ts-001");
        (await Catalog.LoadAsync([Sku.Parse("TS-002")], [], Token)).Products.ShouldBeEmpty();
    }

    [Fact]
    public async Task TwoProductsInABatchCannotEndUpWithTheSameSkuAsync()
    {
        var first = await NewProductAsync("TS-001", "Linnetröja");
        var second = await NewProductAsync("TS-002", "Bomullströja");
        var batch = new ProductBatch([first, second], []);
        second.ChangeSku(Sku.Parse("TS-001"));

        (await Catalog.SaveAsync(batch, Token)).Errors.ShouldHaveSingleItem().Code.ShouldBe("product_target.sku_taken");
    }

    [Fact]
    public async Task AProductCanTakeOverASkuThatAnotherProductInTheBatchGivesUpAsync()
    {
        var first = await NewProductAsync("TS-001", "Linnetröja");
        (await SaveAsync(first)).ShouldSucceed();
        var batch = await Catalog.LoadAsync([first.Sku], [], Token);
        batch.Products[0].ChangeSku(Sku.Parse("TS-001-OLD"));
        batch.Add(await NewProductAsync("TS-001", "Ny tröja"));

        (await Catalog.SaveAsync(batch, Token)).ShouldSucceed();

        (await Catalog.LoadAsync([Sku.Parse("TS-001")], [], Token)).Products[0].Id.ShouldNotBe(first.Id);
    }

    [Fact]
    public async Task AModelCodeTakenByAnotherModelFailsTheBatchAsync()
    {
        var (model, _) = await NewVariantAsync("linen_shirt", "LS-RED-M");
        (await SaveAsync(model: model)).ShouldSucceed();
        var (duplicate, _) = await NewVariantAsync("linen_shirt", "LS-BLUE-M");

        var error = (await SaveAsync(model: duplicate)).Errors.ShouldHaveSingleItem();

        error.Code.ShouldBe("product_target.model_code_taken");
        error.Context[ErrorContextKeys.ProductModel].ShouldBe("linen_shirt");
    }

    [Fact]
    public async Task ProductsAreStreamedByQueryAsync()
    {
        var enabled = await NewProductAsync("TS-001", "Linnetröja");
        var disabled = await NewProductAsync("TS-002", "Bomullströja");
        disabled.Disable();
        var (model, variant) = await NewVariantAsync("linen_shirt", "LS-RED-M");
        model.AddCategory(Definitions.WebShop, CategoryCode.Parse("summer")).ShouldSucceed();
        (await Catalog.SaveAsync(new ProductBatch([enabled, disabled, variant], [model]), Token)).ShouldSucceed();

        (await SkusAsync(ProductQuery.All)).ShouldBe(["LS-RED-M", "TS-001", "TS-002"], ignoreOrder: true);
        (await SkusAsync(ProductQuery.All with { EnabledOnly = true }))
            .ShouldBe(["LS-RED-M", "TS-001"], ignoreOrder: true);
        (await SkusAsync(ProductQuery.All with { Categories = new HashSet<CategoryId> { Definitions.Summer.Id } }))
            .ShouldBe(["LS-RED-M"]);
        (await SkusAsync(ProductQuery.All with { Families = new HashSet<FamilyId> { Definitions.Accessories.Id } }))
            .ShouldBeEmpty();
    }

    [Fact]
    public async Task CancelledOperationsThrowAsync()
    {
        var cancelled = new CancellationToken(canceled: true);

        await Should.ThrowAsync<OperationCanceledException>(() => Catalog.LoadAsync([], [], cancelled));
        await Should.ThrowAsync<OperationCanceledException>(() => Catalog.SaveAsync(new ProductBatch(), cancelled));
        await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await foreach (var product in Catalog.GetProductsAsync(ProductQuery.All, cancelled))
            {
                product.ShouldNotBeNull();
            }
        });
    }

    public virtual async ValueTask InitializeAsync() => _catalog = await CreateCatalogAsync(Definitions);

    public virtual ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Creates the catalog under test, with the definitions of <paramref name="definitions"/> in it.
    /// </summary>
    protected abstract ValueTask<TCatalog> CreateCatalogAsync(TShirtCatalog definitions);

    protected async Task<Product> NewProductAsync(string sku, string name)
    {
        var schema = (await Catalog.FindFamilySchemaAsync(Definitions.TShirts.Id, Token))!;
        var product = Product.Create(Sku.Parse(sku), schema).Value;
        SetName(product, schema, name);
        return product;
    }

    protected async Task<(ProductModel Model, Product Variant)> NewVariantAsync(string modelCode, string sku)
    {
        var schema = (await Catalog.FindVariantSchemaAsync(Definitions.ByColorAndSize.Id, Token))!;
        var model = ProductModel.Create(ProductModelCode.Parse(modelCode), schema).Value;
        var variant = Product.CreateVariant(Sku.Parse(sku), new VariantContext(schema, model)).Value;
        return (model, variant);
    }

    protected Task<Result> SaveAsync(Product? product = null, ProductModel? model = null) =>
        Catalog.SaveAsync(
            new ProductBatch(product is null ? [] : [product], model is null ? [] : [model]),
            Token);

    private static void SetName(Product product, FamilySchema schema, string name) =>
        product.SetValue(schema, NameCode, ValueScope.ForLocale(Swedish), new TextValue(name)).ShouldSucceed();

    private string? NameOf(Product product) =>
        product.Values
            .Where(value => value.Attribute == Definitions.Name.Id)
            .Select(value => ((TextValue)value.Value).Text)
            .SingleOrDefault();

    private async Task<List<string>> SkusAsync(ProductQuery query)
    {
        var skus = new List<string>();
        await foreach (var product in Catalog.GetProductsAsync(query, Token))
        {
            skus.Add(product.Sku.Value);
        }

        return skus;
    }
}
