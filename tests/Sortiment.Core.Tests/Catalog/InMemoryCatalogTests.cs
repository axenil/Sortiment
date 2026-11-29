using Sortiment.Core.Attributes;
using Sortiment.Core.Catalog;
using Sortiment.Core.Families;
using Sortiment.Core.Products;
using Sortiment.Testing;
using static Sortiment.Testing.AssetTestData;

namespace Sortiment.Core.Tests.Catalog;

public sealed class InMemoryCatalogTests : ProductCatalogContractTests<InMemoryCatalog>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void ADefinitionCannotBeAddedTwice()
    {
        Should.Throw<ArgumentException>(() => Catalog.Add(Definitions.Ecommerce));
        Should.Throw<ArgumentException>(() => Catalog.Add(Definitions.TShirts));
        Should.Throw<ArgumentException>(() => Catalog.Add(Definitions.Name));
    }

    [Fact]
    public void TwoDefinitionsCannotHaveTheSameCode()
    {
        var family = Family.Create(Definitions.TShirts.Code).Value;

        Should.Throw<ArgumentException>(() => Catalog.Add(family));
    }

    [Fact]
    public async Task AssetFamiliesAreFoundByIdAndCodeAsync()
    {
        var packshots = Packshots();
        Catalog.Add(packshots);

        (await Catalog.FindAssetFamilyAsync(packshots.Id, Token)).ShouldBe(packshots);
        (await Catalog.FindAssetFamilyAsync(packshots.Code, Token)).ShouldBe(packshots);
    }

    [Fact]
    public async Task SchemasFollowChangesToTheirFamilyAsync()
    {
        var careInstructions =
            AttributeDefinition.Create(AttributeCode.Parse("care_instructions"), AttributeType.TextArea).Value;
        Catalog.Add(careInstructions);
        Definitions.TShirts.AddAttribute(careInstructions).ShouldSucceed();

        var schema = (await Catalog.FindFamilySchemaAsync(Definitions.TShirts.Id, Token))!;

        schema.IsCurrent.ShouldBeTrue();
        schema.FindAttribute(careInstructions.Code).ShouldNotBeNull();
    }

    [Fact]
    public async Task AFamilyWhoseAttributesAreMissingCannotBeServedAsync()
    {
        var catalog = new InMemoryCatalog();
        catalog.Add(Definitions.TShirts);

        await Should.ThrowAsync<InvalidOperationException>(() =>
            catalog.FindFamilySchemaAsync(Definitions.TShirts.Id, Token));
    }

    [Fact]
    public async Task AVariantWithoutItsModelCannotBeSavedAsync()
    {
        var (_, variant) = await NewVariantAsync("linen_shirt", "LS-RED-M");

        await Should.ThrowAsync<ArgumentException>(() => SaveAsync(variant));
    }

    [Fact]
    public async Task ProductsThatAreReadAreCopiesAsync()
    {
        var product = await NewProductAsync("TS-001", "Linnetröja");
        (await SaveAsync(product)).ShouldSucceed();
        product.Disable();

        await foreach (var streamed in Catalog.GetProductsAsync(ProductQuery.All, Token))
        {
            streamed.IsEnabled.ShouldBeTrue();
            streamed.Disable();
        }

        (await Catalog.LoadAsync([Sku.Parse("TS-001")], [], Token)).Products[0].IsEnabled.ShouldBeTrue();
    }

    protected override ValueTask<InMemoryCatalog> CreateCatalogAsync(TShirtCatalog definitions)
    {
        var catalog = new InMemoryCatalog();
        catalog.Add(definitions.Ecommerce);
        catalog.Add(definitions.Print);
        foreach (var attribute in definitions.AllAttributes)
        {
            catalog.Add(attribute);
        }

        catalog.Add(definitions.TShirts);
        catalog.Add(definitions.Accessories);
        catalog.Add(definitions.ByColorAndSize);
        catalog.Add(definitions.WebShop);
        return ValueTask.FromResult(catalog);
    }
}
