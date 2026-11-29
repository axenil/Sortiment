using Sortiment.Core;
using Sortiment.Core.Assets;
using Sortiment.Core.Attributes;
using Sortiment.Core.Categories;
using Sortiment.Core.Channels;
using Sortiment.Core.Families;
using Sortiment.Core.Measurements;
using Sortiment.Core.Products;
using Sortiment.Core.Values;

namespace Sortiment.Storage.PostgreSql.Persistence;

/// <summary>
/// Turns products and product models into rows from their public state, and rows back into products and models with
/// <c>Restore</c> (ADR 0011, ADR 0021). Values are not validated on the way back; <c>Product.Validate</c> does that.
/// </summary>
internal static class ProductMapper
{
    public static string SkuKey(Sku sku) => sku.Value.ToUpperInvariant();

    public static ProductRow ToRow(Product product) => new()
    {
        Id = product.Id.Value,
        Sku = product.Sku.Value,
        SkuKey = SkuKey(product.Sku),
        FamilyId = product.FamilyId.Value,
        ProductModelId = product.ProductModelId?.Value,
        IsEnabled = product.IsEnabled,
        Values = WriteValues(product.Values),
    };

    public static List<ProductCategoryRow> CategoryRows(Product product) =>
        product.Categories
            .Select((category, position) => new ProductCategoryRow
            {
                ProductId = product.Id.Value,
                CategoryId = category.Value,
                Position = position,
            })
            .ToList();

    public static Product ToProduct(ProductRow row, IEnumerable<ProductCategoryRow> categories) =>
        Product.Restore(
            new ProductId(row.Id),
            Sku.Parse(row.Sku),
            new FamilyId(row.FamilyId),
            row.IsEnabled,
            ReadValues(row.Values),
            row.ProductModelId is { } model ? new ProductModelId(model) : null,
            categories.OrderBy(category => category.Position).Select(category => new CategoryId(category.CategoryId)));

    public static ProductModelRow ToRow(ProductModel model) => new()
    {
        Id = model.Id.Value,
        Code = model.Code.Value,
        FamilyVariantId = model.FamilyVariantId.Value,
        Values = WriteValues(model.Values),
    };

    public static List<ProductModelCategoryRow> CategoryRows(ProductModel model) =>
        model.Categories
            .Select((category, position) => new ProductModelCategoryRow
            {
                ProductModelId = model.Id.Value,
                CategoryId = category.Value,
                Position = position,
            })
            .ToList();

    public static ProductModel ToProductModel(ProductModelRow row, IEnumerable<ProductModelCategoryRow> categories) =>
        ProductModel.Restore(
            new ProductModelId(row.Id),
            ProductModelCode.Parse(row.Code),
            new FamilyVariantId(row.FamilyVariantId),
            ReadValues(row.Values),
            categories.OrderBy(category => category.Position).Select(category => new CategoryId(category.CategoryId)));

    public static string WriteValues(IEnumerable<ProductValue> values) =>
        JsonColumns.Write(values.Select(ToStored).ToList());

    public static List<ProductValue> ReadValues(string json) =>
        JsonColumns.Read<List<StoredValue>>(json).Select(ToValue).ToList();

    private static StoredValue ToStored(ProductValue value)
    {
        var stored = new StoredValue
        {
            Attribute = value.Attribute.Value,
            Locale = value.Scope.Locale?.Code,
            Channel = value.Scope.ChannelId?.Value,
        };

        return value.Value switch
        {
            TextValue text => stored with { Type = StoredValue.TextType, Text = text.Text },
            BooleanValue boolean => stored with { Type = StoredValue.BooleanType, Boolean = boolean.Value },
            NumberValue number => stored with { Type = StoredValue.NumberType, Number = number.Value },
            DateValue date => stored with { Type = StoredValue.DateType, Date = date.Value },
            SingleSelectValue single => stored with { Type = StoredValue.SingleSelectType, Option = single.Option.Value },
            MultiSelectValue multi => stored with
            {
                Type = StoredValue.MultiSelectType,
                Options = multi.Options.Select(option => option.Value).ToList(),
            },
            MeasurementValue measurement => stored with
            {
                Type = StoredValue.MeasurementType,
                Amount = measurement.Amount,
                Unit = measurement.Unit.Value,
            },
            AssetCollectionValue assets => stored with
            {
                Type = StoredValue.AssetCollectionType,
                Assets = assets.Assets.Select(asset => asset.Value).ToList(),
            },
            _ => throw new ArgumentOutOfRangeException(
                nameof(value),
                value.Value.GetType().Name,
                "The value type has no stored format."),
        };
    }

    private static ProductValue ToValue(StoredValue stored)
    {
        AttributeValue value = stored.Type switch
        {
            StoredValue.TextType => new TextValue(RequiredObject(stored.Text, stored)),
            StoredValue.BooleanType => new BooleanValue(RequiredValue(stored.Boolean, stored)),
            StoredValue.NumberType => new NumberValue(RequiredValue(stored.Number, stored)),
            StoredValue.DateType => new DateValue(RequiredValue(stored.Date, stored)),
            StoredValue.SingleSelectType => new SingleSelectValue(new AttributeOptionId(RequiredValue(stored.Option, stored))),
            StoredValue.MultiSelectType => new MultiSelectValue(
                RequiredObject(stored.Options, stored).Select(option => new AttributeOptionId(option))),
            StoredValue.MeasurementType => new MeasurementValue(
                RequiredValue(stored.Amount, stored),
                new MeasurementUnitId(RequiredValue(stored.Unit, stored))),
            StoredValue.AssetCollectionType => new AssetCollectionValue(
                RequiredObject(stored.Assets, stored).Select(asset => new AssetId(asset))),
            _ => throw Corrupt(stored, $"its type '{stored.Type}' is unknown"),
        };

        var scope = new ValueScope(
            stored.Locale is null ? null : Locale.Parse(stored.Locale),
            stored.Channel is { } channel ? new ChannelId(channel) : null);
        return new ProductValue(new AttributeId(stored.Attribute), scope, value);
    }

    private static T RequiredObject<T>(T? value, StoredValue stored)
        where T : class =>
        value ?? throw Corrupt(stored, $"it has no {stored.Type} value");

    private static T RequiredValue<T>(T? value, StoredValue stored)
        where T : struct =>
        value ?? throw Corrupt(stored, $"it has no {stored.Type} value");

    private static InvalidOperationException Corrupt(StoredValue stored, string problem) =>
        new($"A stored value of attribute {stored.Attribute} cannot be loaded: {problem}.");
}
