using Sortiment.Core;
using Sortiment.Core.Assets;
using Sortiment.Core.Attributes;
using Sortiment.Core.Categories;
using Sortiment.Core.Channels;
using Sortiment.Core.Families;
using Sortiment.Testing;
using static Sortiment.Testing.AssetTestData;
using static Sortiment.Testing.TShirtCatalog;

namespace Sortiment.Storage.PostgreSql.Tests;

public sealed class DefinitionStorageTests(PostgreSqlServer postgres) : StorageTest(postgres)
{
    private readonly TShirtCatalog _catalog = new();

    [Fact]
    public async Task ChannelsRoundTripAsync()
    {
        _catalog.Ecommerce.SetLabel(Swedish, "Webbutik").ShouldSucceed();
        await SaveCatalogAsync();

        var byId = (await NewStore().FindChannelAsync(_catalog.Ecommerce.Id, Token))!;
        var byCode = (await NewStore().FindChannelAsync(_catalog.Ecommerce.Code, Token))!;

        foreach (var channel in new[] { byId, byCode })
        {
            channel.Id.ShouldBe(_catalog.Ecommerce.Id);
            channel.Code.ShouldBe(_catalog.Ecommerce.Code);
            channel.Locales.ShouldBe(_catalog.Ecommerce.Locales);
            channel.Labels.ShouldBe(_catalog.Ecommerce.Labels, ignoreOrder: true);
        }

        (await NewStore().ListChannelsAsync(Token)).Select(channel => channel.Code.Value).ShouldBe(["ecommerce", "print"]);
    }

    [Fact]
    public async Task TheStoreExposesTheVersionsItLoadedAndSavedAsync()
    {
        var store = NewStore();
        store.VersionOf(_catalog.Ecommerce).ShouldBeNull();
        (await store.SaveAsync(_catalog.Ecommerce, Token)).ShouldSucceed();
        var created = store.VersionOf(_catalog.Ecommerce).ShouldNotBeNull();

        var reader = NewStore();
        var loaded = (await reader.FindChannelAsync(_catalog.Ecommerce.Code, Token))!;
        reader.VersionOf(loaded).ShouldBe(created);
        loaded.SetLabel(Swedish, "Webbutik").ShouldSucceed();
        (await reader.SaveAsync(loaded, Token)).ShouldSucceed();

        reader.VersionOf(loaded).ShouldNotBeNull().ShouldNotBe(created);
        (await reader.DeleteAsync(loaded, Token)).ShouldSucceed();
        reader.VersionOf(loaded).ShouldBeNull();
    }

    [Fact]
    public async Task AttributesOfEveryTypeRoundTripAsync()
    {
        var packshots = Packshots();
        (await NewStore().SaveAsync(packshots, Token)).ShouldSucceed();
        var attributes = AttributesOfEveryType(packshots);
        foreach (var attribute in attributes)
        {
            (await NewStore().SaveAsync(attribute, Token)).ShouldSucceed();
        }

        foreach (var attribute in attributes)
        {
            var restored = (await NewStore().FindAttributeAsync(attribute.Code, Token))!;

            restored.Id.ShouldBe(attribute.Id);
            restored.Type.ShouldBe(attribute.Type);
            restored.IsLocalizable.ShouldBe(attribute.IsLocalizable);
            restored.IsScopable.ShouldBe(attribute.IsScopable);
            restored.Labels.ShouldBe(attribute.Labels, ignoreOrder: true);
            SettingsState(restored.Settings).ShouldBe(SettingsState(attribute.Settings), attribute.Code.Value);
        }

        (await NewStore().ListAttributesAsync(Token)).Count.ShouldBe(attributes.Count);
    }

    [Fact]
    public async Task FamiliesRoundTripWithTheirSchemaAsync()
    {
        _catalog.TShirts.SetLabel(Swedish, "T-tröjor").ShouldSucceed();
        await SaveCatalogAsync();

        var family = (await NewStore().FindFamilyAsync(_catalog.TShirts.Code, Token))!;
        var schema = (await NewStore().FindFamilySchemaAsync(_catalog.TShirts.Id, Token))!;

        family.Attributes.ShouldBe(_catalog.TShirts.Attributes);
        family.Labels.ShouldBe(_catalog.TShirts.Labels, ignoreOrder: true);
        foreach (var channel in new[] { _catalog.Ecommerce, _catalog.Print })
        {
            family.RequiredAttributes(channel.Id).ShouldBe(_catalog.TShirts.RequiredAttributes(channel.Id), ignoreOrder: true);
        }

        schema.Attributes.Select(attribute => attribute.Code).ShouldBe(_catalog.TShirtSchema().Attributes.Select(attribute => attribute.Code));
        (await NewStore().ListFamiliesAsync(Token)).Select(family => family.Code.Value).ShouldBe(["accessories", "t_shirts"]);
    }

    [Fact]
    public async Task FamilyVariantsRoundTripWithTheirSchemaAsync()
    {
        await SaveCatalogAsync();

        var familyVariant = (await NewStore().FindFamilyVariantAsync(_catalog.ByColorAndSize.Code, Token))!;
        var schema = (await NewStore().FindVariantSchemaAsync(_catalog.ByColorAndSize.Id, Token))!;

        familyVariant.FamilyId.ShouldBe(_catalog.TShirts.Id);
        familyVariant.Axes.ShouldBe(_catalog.ByColorAndSize.Axes);
        familyVariant.VariantAttributes.ShouldBe(_catalog.ByColorAndSize.VariantAttributes);
        schema.Axes.Select(axis => axis.Code.Value).ShouldBe(["color", "size"]);
        (await NewStore().ListFamilyVariantsAsync(_catalog.TShirts.Id, Token)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task CategoryTreesRoundTripInOrderAsync()
    {
        var tree = _catalog.WebShop;
        tree.MoveCategory(CategoryCode.Parse("summer"), null, 0).ShouldSucceed();
        tree.SetCategoryLabel(CategoryCode.Parse("linen_t_shirts"), Swedish, "T-tröjor i linne").ShouldSucceed();
        tree.SetLabel(English, "Web shop").ShouldSucceed();
        await SaveCatalogAsync();

        var restored = (await NewStore().FindCategoryTreeAsync(tree.Code, Token))!;

        restored.Categories.ShouldBe(tree.Categories);
        restored.Labels.ShouldBe(tree.Labels, ignoreOrder: true);
        restored.Children(null).Select(category => category.Code.Value).ShouldBe(["summer", "clothing"]);
    }

    [Fact]
    public async Task AssetFamiliesRoundTripAsync()
    {
        var packshots = Packshots(maxFileSize: 5_000_000);
        packshots.SetLabel(Swedish, "Produktbilder").ShouldSucceed();
        (await NewStore().SaveAsync(packshots, Token)).ShouldSucceed();

        var restored = (await NewStore().FindAssetFamilyAsync(packshots.Code, Token))!;

        restored.Id.ShouldBe(packshots.Id);
        restored.AllowedMediaTypes.ShouldBe(packshots.AllowedMediaTypes);
        restored.MaxFileSize.ShouldBe(5_000_000);
        restored.Labels.ShouldBe(packshots.Labels, ignoreOrder: true);
        (await NewStore().ListAssetFamiliesAsync(Token)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task ChangesToALoadedFamilyAreSavedAsync()
    {
        await SaveCatalogAsync();
        var store = NewStore();
        var family = (await store.FindFamilyAsync(_catalog.TShirts.Id, Token))!;

        family.RemoveAttribute(_catalog.Gtin.Id).ShouldSucceed();
        family.RequireAttribute(_catalog.Size, _catalog.Print.Id).ShouldSucceed();
        family.SetLabel(English, "T-shirts").ShouldSucceed();
        (await store.SaveAsync(family, Token)).ShouldSucceed();

        var restored = (await NewStore().FindFamilyAsync(family.Id, Token))!;
        restored.Attributes.ShouldNotContain(_catalog.Gtin.Id);
        restored.RequiredAttributes(_catalog.Print.Id).ShouldBe([_catalog.Name.Id, _catalog.Size.Id], ignoreOrder: true);
        restored.GetLabel(English).ShouldBe("T-shirts");
    }

    [Fact]
    public async Task ChangesToTheOptionsOfALoadedAttributeAreSavedAsync()
    {
        await SaveCatalogAsync();
        var store = NewStore();
        var color = (await store.FindAttributeAsync(_catalog.Color.Id, Token))!;
        var settings = color.SettingsAs<SelectSettings>();

        settings.RemoveOption(AttributeOptionCode.Parse("blue")).ShouldSucceed();
        settings.AddOption(AttributeOptionCode.Parse("green")).ShouldSucceed();
        settings.SetOptionLabel(AttributeOptionCode.Parse("red"), Swedish, "Röd").ShouldSucceed();
        (await store.SaveAsync(color, Token)).ShouldSucceed();

        var options = (await NewStore().FindAttributeAsync(color.Id, Token))!.SettingsAs<SelectSettings>().Options;
        options.Select(option => option.Code.Value).ShouldBe(["red", "green"]);
        options[0].Id.ShouldBe(_catalog.Red.Id);
        options[0].GetLabel(Swedish).ShouldBe("Röd");
    }

    [Fact]
    public async Task ChangesToALoadedCategoryTreeAreSavedAsync()
    {
        await SaveCatalogAsync();
        var store = NewStore();
        var tree = (await store.FindCategoryTreeAsync(_catalog.WebShop.Id, Token))!;

        tree.RemoveCategory(CategoryCode.Parse("linen_t_shirts")).ShouldSucceed();
        tree.AddCategory(CategoryCode.Parse("cotton_t_shirts"), CategoryCode.Parse("t_shirts")).ShouldSucceed();
        tree.MoveCategory(CategoryCode.Parse("t_shirts"), CategoryCode.Parse("summer"), 0).ShouldSucceed();
        (await store.SaveAsync(tree, Token)).ShouldSucceed();

        (await NewStore().FindCategoryTreeAsync(tree.Id, Token))!.Categories.ShouldBe(tree.Categories);
    }

    [Fact]
    public async Task ADefinitionCanBeSavedAgainThroughTheSameStoreAsync()
    {
        var store = NewStore();
        var channel = Channel.Create(ChannelCode.Parse("marketplace"), [Swedish]).Value;
        (await store.SaveAsync(channel, Token)).ShouldSucceed();

        channel.AddLocale(English).ShouldSucceed();
        (await store.SaveAsync(channel, Token)).ShouldSucceed();

        (await NewStore().FindChannelAsync(channel.Id, Token))!.Locales.ShouldBe([Swedish, English]);
    }

    [Fact]
    public async Task ACodeThatIsTakenFailsTheSaveAsync()
    {
        await SaveCatalogAsync();

        var error = (await NewStore().SaveAsync(Channel.Create(ChannelCode.Parse("ecommerce"), [Swedish]).Value, Token))
            .Errors.ShouldHaveSingleItem();

        error.Code.ShouldBe("storage.code_taken");
        error.Context[ErrorContextKeys.Channel].ShouldBe("ecommerce");
    }

    [Fact]
    public async Task CategoryCodesAreUniqueAcrossTreesAsync()
    {
        await SaveCatalogAsync();
        var print = CategoryTree.Create(CategoryTreeCode.Parse("print_catalog")).Value;
        print.AddCategory(CategoryCode.Parse("summer"), null).ShouldSucceed();

        var error = (await NewStore().SaveAsync(print, Token)).Errors.ShouldHaveSingleItem();

        error.Code.ShouldBe("storage.code_taken");
        error.Context[ErrorContextKeys.CategoryTree].ShouldBe("print_catalog");
        (await NewStore().FindCategoryTreeAsync(print.Id, Token)).ShouldBeNull();
    }

    [Fact]
    public async Task AChangeByAnotherStoreIsAConflictAsync()
    {
        await SaveCatalogAsync();
        var first = NewStore();
        var second = NewStore();
        var family = (await first.FindFamilyAsync(_catalog.TShirts.Id, Token))!;
        var sameFamily = (await second.FindFamilyAsync(_catalog.TShirts.Id, Token))!;

        sameFamily.SetLabel(Swedish, "T-tröjor").ShouldSucceed();
        (await second.SaveAsync(sameFamily, Token)).ShouldSucceed();
        family.SetLabel(Swedish, "Tröjor").ShouldSucceed();

        var error = (await first.SaveAsync(family, Token)).Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("storage.conflict");
        error.Context[ErrorContextKeys.Family].ShouldBe("t_shirts");
        (await NewStore().FindFamilyAsync(family.Id, Token))!.GetLabel(Swedish).ShouldBe("T-tröjor");
    }

    [Fact]
    public async Task AChangeToOnlyTheChildrenOfADefinitionIsAlsoAConflictAsync()
    {
        await SaveCatalogAsync();
        var first = NewStore();
        var second = NewStore();
        var color = (await first.FindAttributeAsync(_catalog.Color.Id, Token))!;
        var sameColor = (await second.FindAttributeAsync(_catalog.Color.Id, Token))!;

        sameColor.SettingsAs<SelectSettings>().AddOption(AttributeOptionCode.Parse("green")).ShouldSucceed();
        (await second.SaveAsync(sameColor, Token)).ShouldSucceed();
        color.SettingsAs<SelectSettings>().AddOption(AttributeOptionCode.Parse("black")).ShouldSucceed();

        (await first.SaveAsync(color, Token)).Errors.ShouldHaveSingleItem().Code.ShouldBe("storage.conflict");
    }

    [Fact]
    public async Task SavingADeletedDefinitionIsAConflictAsync()
    {
        await SaveCatalogAsync();
        var store = NewStore();
        var channel = Channel.Create(ChannelCode.Parse("marketplace"), [Swedish]).Value;
        (await store.SaveAsync(channel, Token)).ShouldSucceed();
        (await NewStore().DeleteAsync(channel, Token)).ShouldSucceed();

        (await store.SaveAsync(channel, Token)).Errors.ShouldHaveSingleItem().Code.ShouldBe("storage.conflict");
    }

    [Fact]
    public async Task SavingAStoredDefinitionThatWasNotLoadedThrowsAsync()
    {
        await SaveCatalogAsync();

        await Should.ThrowAsync<InvalidOperationException>(() => NewStore().SaveAsync(_catalog.Ecommerce, Token));
    }

    [Fact]
    public async Task AFamilyWhoseAttributesAreNotStoredCannotBeSavedAsync()
    {
        await Should.ThrowAsync<InvalidOperationException>(() => NewStore().SaveAsync(_catalog.Accessories, Token));
    }

    [Fact]
    public async Task DefinitionsThatAreInUseCannotBeDeletedAsync()
    {
        await SaveCatalogAsync();
        var store = NewStore();

        (await store.DeleteAsync(_catalog.Gtin, Token)).Errors.ShouldHaveSingleItem().Code.ShouldBe("storage.in_use");
        (await store.DeleteAsync(_catalog.Print, Token)).Errors.ShouldHaveSingleItem().Code.ShouldBe("storage.in_use");
        (await store.DeleteAsync(_catalog.TShirts, Token)).Errors.ShouldHaveSingleItem().Code.ShouldBe("storage.in_use");

        (await NewStore().FindAttributeAsync(_catalog.Gtin.Id, Token)).ShouldNotBeNull();
    }

    [Fact]
    public async Task AnAssetFamilyUsedByAnAttributeCannotBeDeletedAsync()
    {
        var packshots = Packshots();
        (await NewStore().SaveAsync(packshots, Token)).ShouldSucceed();
        var images = AttributeDefinition.CreateAssetCollection(AttributeCode.Parse("images"), packshots).Value;
        (await NewStore().SaveAsync(images, Token)).ShouldSucceed();

        var error = (await NewStore().DeleteAsync(packshots, Token)).Errors.ShouldHaveSingleItem();

        error.Code.ShouldBe("storage.in_use");
        error.Context[ErrorContextKeys.AssetFamily].ShouldBe("packshots");
    }

    [Fact]
    public async Task DeletingRemovesADefinitionWithItsPartsAsync()
    {
        await SaveCatalogAsync();

        (await NewStore().DeleteAsync(_catalog.ByColorAndSize, Token)).ShouldSucceed();
        (await NewStore().DeleteAsync(_catalog.TShirts, Token)).ShouldSucceed();
        (await NewStore().DeleteAsync(_catalog.WebShop, Token)).ShouldSucceed();
        (await NewStore().DeleteAsync(_catalog.Gtin, Token)).ShouldSucceed();

        (await NewStore().FindFamilyAsync(_catalog.TShirts.Id, Token)).ShouldBeNull();
        (await NewStore().FindCategoryTreeAsync(_catalog.WebShop.Id, Token)).ShouldBeNull();
        (await NewStore().FindAttributeAsync(_catalog.Gtin.Id, Token)).ShouldBeNull();
    }

    [Fact]
    public async Task DeletingADefinitionThatIsNotStoredSucceedsAsync()
    {
        (await NewStore().DeleteAsync(Packshots(), Token)).ShouldSucceed();
    }

    [Fact]
    public async Task UnknownDefinitionsAreNotFoundAsync()
    {
        var store = NewStore();

        (await store.FindChannelAsync(ChannelId.New(), Token)).ShouldBeNull();
        (await store.FindAttributeAsync(AttributeCode.Parse("material"), Token)).ShouldBeNull();
        (await store.FindFamilySchemaAsync(FamilyCode.Parse("televisions"), Token)).ShouldBeNull();
        (await store.FindVariantSchemaAsync(FamilyVariantId.New(), Token)).ShouldBeNull();
        (await store.FindCategoryTreeAsync(CategoryTreeCode.Parse("print_catalog"), Token)).ShouldBeNull();
        (await store.FindAssetFamilyAsync(AssetFamilyId.New(), Token)).ShouldBeNull();
    }

    private static List<AttributeDefinition> AttributesOfEveryType(AssetFamily packshots)
    {
        var catalog = new TShirtCatalog();
        catalog.Warranty.SettingsAs<NumberSettings>().SetRange(0m, 10m).ShouldSucceed();
        catalog.Warranty.SettingsAs<NumberSettings>().SetDecimalPlaces(0).ShouldSucceed();
        catalog.Name.SetLabel(Swedish, "Namn").ShouldSucceed();

        var materials = AttributeDefinition.Create(AttributeCode.Parse("materials"), AttributeType.MultiSelect).Value;
        var select = materials.SettingsAs<SelectSettings>();
        select.AddOption(AttributeOptionCode.Parse("linen")).ShouldSucceed();
        select.AddOption(AttributeOptionCode.Parse("cotton")).ShouldSucceed();
        select.SetOptionLabel(AttributeOptionCode.Parse("linen"), Swedish, "Linne").ShouldSucceed();

        var images = AttributeDefinition.CreateAssetCollection(AttributeCode.Parse("images"), packshots, isScopable: true).Value;
        images.SettingsAs<AssetCollectionSettings>().SetMaxCount(8).ShouldSucceed();

        return
        [
            .. catalog.AllAttributes,
            AttributeDefinition.Create(AttributeCode.Parse("organic"), AttributeType.Boolean).Value,
            AttributeDefinition.Create(AttributeCode.Parse("launch_date"), AttributeType.Date).Value,
            materials,
            images,
        ];
    }

    private static string SettingsState(AttributeSettings settings) =>
        settings switch
        {
            TextSettings text => $"text max={text.MaxLength}",
            NumberSettings number => $"number {number.MinValue}..{number.MaxValue} decimals={number.DecimalPlaces}",
            SelectSettings select => "select " + string.Join(
                ",",
                select.Options.Select(option =>
                    $"{option.Id}:{option.Code}:{string.Join("|", option.Labels.OrderBy(label => label.Key.Code, StringComparer.Ordinal).Select(label => $"{label.Key}={label.Value}"))}")),
            MeasurementSettings measurement => $"measurement {measurement.Family.Id}",
            AssetCollectionSettings assets => $"assets {assets.AssetFamilyId} max={assets.MaxCount}",
            BooleanSettings => "boolean",
            DateSettings => "date",
            _ => throw new ArgumentOutOfRangeException(nameof(settings), settings.GetType().Name, "Unknown settings type."),
        };

    private Task SaveCatalogAsync() => StoredCatalog.SaveAsync(NewStore(), _catalog, Token);
}
