using Sortiment.Core.Assets;
using Sortiment.Core.Attributes;
using Sortiment.Core.Categories;
using Sortiment.Core.Channels;
using Sortiment.Core.Families;
using Sortiment.Core.Measurements;
using Sortiment.Core.Products;
using Sortiment.Core.Tests.Fixtures;
using Sortiment.Core.Values;
using static Sortiment.Core.Tests.Assets.AssetTestData;
using static Sortiment.Core.Tests.Fixtures.TShirtCatalog;

namespace Sortiment.Core.Tests;

/// <summary>
/// Restores each aggregate from nothing but its public properties, the way storage does, to prove that the public
/// state is enough to persist it (ADR 0011).
/// </summary>
public sealed class RestoreRoundTripTests
{
    private readonly TShirtCatalog _catalog = new();

    [Fact]
    public void ChannelsRoundTrip()
    {
        var channel = _catalog.Ecommerce;
        AddLabels(channel.SetLabel, "Webbutik", "Web shop");

        var restored = Channel.Restore(channel.Id, channel.Code, channel.Locales, channel.Labels);

        restored.Id.ShouldBe(channel.Id);
        restored.Code.ShouldBe(channel.Code);
        restored.Locales.ShouldBe(channel.Locales);
        restored.Labels.ShouldBe(channel.Labels, ignoreOrder: true);
    }

    [Fact]
    public void MeasurementFamiliesRoundTrip()
    {
        foreach (var family in MeasurementFamilies.All)
        {
            var restored = MeasurementFamily.Restore(family.Id, family.Code, family.Units);

            restored.Id.ShouldBe(family.Id);
            restored.Code.ShouldBe(family.Code);
            restored.Units.ShouldBe(family.Units);
        }
    }

    [Fact]
    public void AttributesOfEveryTypeRoundTrip()
    {
        foreach (var attribute in AttributesOfEveryType())
        {
            var restored = RestoreAttribute(attribute);

            restored.Id.ShouldBe(attribute.Id);
            restored.Code.ShouldBe(attribute.Code);
            restored.Type.ShouldBe(attribute.Type);
            restored.IsLocalizable.ShouldBe(attribute.IsLocalizable);
            restored.IsScopable.ShouldBe(attribute.IsScopable);
            restored.Labels.ShouldBe(attribute.Labels, ignoreOrder: true);
            SettingsState(restored.Settings).ShouldBe(SettingsState(attribute.Settings), attribute.Code.Value);
        }
    }

    [Fact]
    public void CategoryTreesRoundTrip()
    {
        var tree = _catalog.WebShop;
        tree.MoveCategory(CategoryCode.Parse("summer"), null, 0).ShouldSucceed();
        AddLabels(tree.SetLabel, "Webbutik", "Web shop");
        AddLabels(
            (locale, text) => tree.SetCategoryLabel(CategoryCode.Parse("linen_t_shirts"), locale, text),
            "T-tröjor i linne",
            "Linen t-shirts");

        var restored = CategoryTree.Restore(tree.Id, tree.Code, tree.Categories, tree.Labels);

        restored.Id.ShouldBe(tree.Id);
        restored.Code.ShouldBe(tree.Code);
        restored.Categories.ShouldBe(tree.Categories);
        restored.Labels.ShouldBe(tree.Labels, ignoreOrder: true);
        foreach (var category in tree.Categories)
        {
            restored.Children(category.Id).ShouldBe(tree.Children(category.Id));
        }
    }

    [Fact]
    public void FamiliesRoundTrip()
    {
        var family = _catalog.TShirts;
        AddLabels(family.SetLabel, "T-tröjor", "T-shirts");

        var restored = Family.Restore(family.Id, family.Code, family.Attributes, family.Requirements, family.Labels);

        restored.Id.ShouldBe(family.Id);
        restored.Code.ShouldBe(family.Code);
        restored.Attributes.ShouldBe(family.Attributes);
        restored.Labels.ShouldBe(family.Labels, ignoreOrder: true);
        foreach (var channel in new[] { _catalog.Ecommerce, _catalog.Print })
        {
            restored.RequiredAttributes(channel.Id).ShouldBe(family.RequiredAttributes(channel.Id));
        }
    }

    [Fact]
    public void FamilyVariantsRoundTrip()
    {
        var familyVariant = FamilyVariant.Create(
                FamilyVariantCode.Parse("by_color_and_size"),
                _catalog.TShirtSchema(),
                [_catalog.Color.Code, _catalog.Size.Code],
                [_catalog.Gtin.Code, _catalog.Weight.Code])
            .Value;
        AddLabels(familyVariant.SetLabel, "Efter färg och storlek", "By color and size");

        var restored = FamilyVariant.Restore(
            familyVariant.Id,
            familyVariant.Code,
            familyVariant.FamilyId,
            familyVariant.Axes,
            familyVariant.VariantAttributes,
            familyVariant.Labels);

        restored.Id.ShouldBe(familyVariant.Id);
        restored.Code.ShouldBe(familyVariant.Code);
        restored.FamilyId.ShouldBe(familyVariant.FamilyId);
        restored.Axes.ShouldBe(familyVariant.Axes);
        restored.VariantAttributes.ShouldBe(familyVariant.VariantAttributes);
        restored.Labels.ShouldBe(familyVariant.Labels, ignoreOrder: true);
    }

    [Fact]
    public void ProductModelsRoundTrip()
    {
        var schema = _catalog.ColorAndSizeSchema();
        var model = ProductModel.Create(ProductModelCode.Parse("linen_shirt"), schema).Value;
        model.SetValue(schema, AttributeCode.Parse("name"), ValueScope.ForLocale(Swedish), new TextValue("Linneskjorta"))
            .ShouldSucceed();
        model.SetValue(
            schema,
            AttributeCode.Parse("description"),
            ValueScope.For(English, _catalog.Ecommerce.Id),
            new TextValue("A linen shirt.")).ShouldSucceed();
        model.Values.Count.ShouldBe(2);
        model.AddCategory(_catalog.WebShop, CategoryCode.Parse("linen_t_shirts")).ShouldSucceed();
        model.AddCategory(_catalog.WebShop, CategoryCode.Parse("summer")).ShouldSucceed();

        var restored = ProductModel.Restore(
            model.Id,
            model.Code,
            model.FamilyVariantId,
            model.Values,
            model.Categories);

        restored.Id.ShouldBe(model.Id);
        restored.Code.ShouldBe(model.Code);
        restored.FamilyVariantId.ShouldBe(model.FamilyVariantId);
        restored.Values.ShouldBe(model.Values, ignoreOrder: true);
        restored.Categories.ShouldBe(model.Categories);
    }

    [Fact]
    public void VariantsRoundTrip()
    {
        var schema = _catalog.ColorAndSizeSchema();
        var context = new VariantContext(
            schema,
            ProductModel.Create(ProductModelCode.Parse("linen_shirt"), schema).Value);
        var variant = Product.CreateVariant(Sku.Parse("TS-001-RED-M"), context).Value;
        variant.SetValue(context, AttributeCode.Parse("color"), ValueScope.Global, new SingleSelectValue(_catalog.Red.Id))
            .ShouldSucceed();
        variant.SetValue(context, AttributeCode.Parse("size"), ValueScope.Global, new SingleSelectValue(_catalog.Medium.Id))
            .ShouldSucceed();
        variant.AddCategory(_catalog.WebShop, CategoryCode.Parse("summer")).ShouldSucceed();

        var restored = Product.Restore(
            variant.Id,
            variant.Sku,
            variant.FamilyId,
            variant.IsEnabled,
            variant.Values,
            variant.ProductModelId,
            variant.Categories);

        restored.ProductModelId.ShouldBe(variant.ProductModelId);
        restored.Categories.ShouldBe(variant.Categories);
        restored.Values.ShouldBe(variant.Values, ignoreOrder: true);
        restored.AxisCombination(context).ShouldBe(variant.AxisCombination(context));
    }

    [Fact]
    public void ProductsRoundTrip()
    {
        var schema = _catalog.TShirtSchema();
        var product = Product.Create(Sku.Parse("TS-001"), schema).Value;
        product.SetValue(schema, AttributeCode.Parse("name"), ValueScope.ForLocale(Swedish), new TextValue("Linneskjorta")).ShouldSucceed();
        product.SetValue(
            schema,
            AttributeCode.Parse("description"),
            ValueScope.For(English, _catalog.Ecommerce.Id),
            new TextValue("A linen shirt.")).ShouldSucceed();
        product.SetValue(schema, AttributeCode.Parse("color"), ValueScope.Global, new SingleSelectValue(_catalog.Red.Id)).ShouldSucceed();
        product.SetValue(
            schema,
            AttributeCode.Parse("weight"),
            ValueScope.Global,
            new MeasurementValue(180m, MeasurementFamilies.Weight.UnitId("g"))).ShouldSucceed();
        product.AddCategory(_catalog.WebShop, CategoryCode.Parse("linen_t_shirts")).ShouldSucceed();
        product.AddCategory(_catalog.WebShop, CategoryCode.Parse("clothing")).ShouldSucceed();
        product.Disable();
        product.Values.Count.ShouldBe(4);

        var restored = Product.Restore(
            product.Id,
            product.Sku,
            product.FamilyId,
            product.IsEnabled,
            product.Values,
            categories: product.Categories);

        restored.Id.ShouldBe(product.Id);
        restored.Sku.Value.ShouldBe(product.Sku.Value);
        restored.FamilyId.ShouldBe(product.FamilyId);
        restored.IsEnabled.ShouldBe(product.IsEnabled);
        restored.Values.ShouldBe(product.Values, ignoreOrder: true);
        restored.Categories.ShouldBe(product.Categories);
    }

    [Fact]
    public void AssetFamiliesAndAssetsRoundTrip()
    {
        var family = Packshots(maxFileSize: 10_000_000);
        var asset = Asset.Create(family, AssetCode.Parse("ts001_front"), File()).Value;
        AddLabels(family.SetLabel, "Produktbilder", "Packshots");

        var restoredFamily = AssetFamily.Restore(
            family.Id,
            family.Code,
            family.AllowedMediaTypes,
            family.MaxFileSize,
            family.Labels);
        var restoredAsset = Asset.Restore(asset.Id, asset.FamilyId, asset.Code, asset.File);

        restoredFamily.Id.ShouldBe(family.Id);
        restoredFamily.Code.ShouldBe(family.Code);
        restoredFamily.AllowedMediaTypes.ShouldBe(family.AllowedMediaTypes);
        restoredFamily.MaxFileSize.ShouldBe(family.MaxFileSize);
        restoredFamily.Labels.ShouldBe(family.Labels, ignoreOrder: true);
        restoredAsset.Id.ShouldBe(asset.Id);
        restoredAsset.FamilyId.ShouldBe(asset.FamilyId);
        restoredAsset.Code.ShouldBe(asset.Code);
        restoredAsset.File.ShouldBe(asset.File);
    }

    private static string LabelState(IReadOnlyDictionary<Locale, string> labels) =>
        string.Join(",", labels.OrderBy(label => label.Key.Code, StringComparer.Ordinal).Select(label => $"{label.Key}={label.Value}"));

    private static void AddLabels(Func<Locale, string?, Result> setLabel, string swedish, string english)
    {
        setLabel(Swedish, swedish).ShouldSucceed();
        setLabel(English, english).ShouldSucceed();
    }

    private List<AttributeDefinition> AttributesOfEveryType()
    {
        var warranty = _catalog.Warranty;
        warranty.SettingsAs<NumberSettings>().SetRange(0m, 10m).ShouldSucceed();
        warranty.SettingsAs<NumberSettings>().SetDecimalPlaces(0).ShouldSucceed();

        var materials = AttributeDefinition.Create(AttributeCode.Parse("materials"), AttributeType.MultiSelect).Value;
        materials.SettingsAs<SelectSettings>().AddOption(AttributeOptionCode.Parse("linen")).ShouldSucceed();
        materials.SettingsAs<SelectSettings>().AddOption(AttributeOptionCode.Parse("cotton")).ShouldSucceed();
        AddLabels(materials.SetLabel, "Material", "Materials");
        AddLabels(
            (locale, text) => materials.SettingsAs<SelectSettings>()
                .SetOptionLabel(AttributeOptionCode.Parse("linen"), locale, text),
            "Linne",
            "Linen");

        var images = AttributeDefinition.CreateAssetCollection(
            AttributeCode.Parse("images"),
            Packshots(),
            isScopable: true).Value;
        images.SettingsAs<AssetCollectionSettings>().SetMaxCount(8).ShouldSucceed();

        var attributes = new List<AttributeDefinition>(_catalog.AllAttributes)
        {
            AttributeDefinition.Create(AttributeCode.Parse("organic"), AttributeType.Boolean).Value,
            AttributeDefinition.Create(AttributeCode.Parse("launch_date"), AttributeType.Date).Value,
            materials,
            images,
        };

        attributes.Select(attribute => attribute.Type).Distinct().Count().ShouldBe(Enum.GetValues<AttributeType>().Length);
        return attributes;
    }

    private static AttributeDefinition RestoreAttribute(AttributeDefinition source)
    {
        var restored = source.Settings switch
        {
            MeasurementSettings measurement => AttributeDefinition.RestoreMeasurement(
                source.Id,
                source.Code,
                MeasurementFamilies.Find(measurement.Family.Id)!,
                source.IsLocalizable,
                source.IsScopable,
                source.Labels),
            AssetCollectionSettings assets => AttributeDefinition.RestoreAssetCollection(
                source.Id,
                source.Code,
                assets.AssetFamilyId,
                source.IsLocalizable,
                source.IsScopable,
                source.Labels),
            _ => AttributeDefinition.Restore(
                source.Id,
                source.Code,
                source.Type,
                source.IsLocalizable,
                source.IsScopable,
                source.Labels),
        };

        switch (source.Settings)
        {
            case TextSettings text:
                restored.SettingsAs<TextSettings>().SetMaxLength(text.MaxLength).IsSuccess.ShouldBeTrue();
                break;
            case NumberSettings number:
                restored.SettingsAs<NumberSettings>().SetRange(number.MinValue, number.MaxValue).IsSuccess.ShouldBeTrue();
                restored.SettingsAs<NumberSettings>().SetDecimalPlaces(number.DecimalPlaces).IsSuccess.ShouldBeTrue();
                break;
            case SelectSettings select:
                foreach (var option in select.Options)
                {
                    restored.SettingsAs<SelectSettings>().RestoreOption(option.Id, option.Code, option.Labels);
                }

                break;
            case AssetCollectionSettings assets:
                restored.SettingsAs<AssetCollectionSettings>().SetMaxCount(assets.MaxCount).IsSuccess.ShouldBeTrue();
                break;
        }

        return restored;
    }

    private static string SettingsState(AttributeSettings settings) =>
        settings switch
        {
            TextSettings text => $"text max={text.MaxLength}",
            NumberSettings number => $"number {number.MinValue}..{number.MaxValue} decimals={number.DecimalPlaces}",
            SelectSettings select => $"select {string.Join(",", select.Options.Select(option => $"{option.Id}:{option.Code}:{LabelState(option.Labels)}"))}",
            MeasurementSettings measurement => $"measurement {measurement.Family.Id}",
            AssetCollectionSettings assets => $"assets {assets.AssetFamilyId} max={assets.MaxCount}",
            BooleanSettings => "boolean",
            DateSettings => "date",
            _ => throw new ArgumentOutOfRangeException(nameof(settings), settings.GetType().Name, "Unknown settings type."),
        };
}
