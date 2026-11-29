using Sortiment.Core;
using Sortiment.Core.Attributes;
using Sortiment.Core.Catalog;
using Sortiment.Core.Channels;
using Sortiment.Core.Families;
using Sortiment.Core.Measurements;
using Sortiment.Core.Products;
using Sortiment.Core.Values;

namespace Sortiment.Samples.Catalog;

/// <summary>
/// A minimal channel feed through <see cref="IProductSource"/>: stream the enabled products, combine each variant with
/// its model, and describe it in every locale of the channel with labels instead of codes.
/// </summary>
internal sealed class ChannelFeed(IProductSource source, TextWriter output)
{
    public async Task WriteAsync(Channel channel, CancellationToken cancellationToken)
    {
        output.WriteLine($"Feed for {channel.GetLabel(Definitions.English) ?? channel.Code.Value}:");
        var contexts = new Dictionary<ProductModelId, VariantContext>();
        await foreach (var product in source.GetProductsAsync(ProductQuery.All with { EnabledOnly = true }, cancellationToken))
        {
            if (product.ProductModelId is not { } modelId)
            {
                continue;
            }

            if (!contexts.TryGetValue(modelId, out var context))
            {
                context = await LoadContextAsync(modelId, cancellationToken);
                contexts.Add(modelId, context);
            }

            foreach (var locale in channel.Locales)
            {
                WriteVariant(product, context, channel, locale);
            }
        }

        output.WriteLine();
    }

    private async Task<VariantContext> LoadContextAsync(ProductModelId modelId, CancellationToken cancellationToken)
    {
        var model = await source.FindProductModelAsync(modelId, cancellationToken)
            ?? throw new InvalidOperationException($"Product model {modelId} is missing from the catalog.");
        var schema = await source.FindVariantSchemaAsync(model.FamilyVariantId, cancellationToken)
            ?? throw new InvalidOperationException($"Family variant {model.FamilyVariantId} is missing from the catalog.");
        return new VariantContext(schema, model);
    }

    private void WriteVariant(Product variant, VariantContext context, Channel channel, Locale locale)
    {
        var schema = context.Schema.FamilySchema;
        var values = variant.EffectiveValues(context);
        var completeness = variant.CalculateCompleteness(context, channel).ForLocale(locale)!;
        var missing = completeness.MissingAttributes
            .Select(code => schema.FindAttribute(code)!.GetLabel(locale) ?? code.Value);

        output.WriteLine(
            $"  {variant.Sku,-16} {locale,-6} {Describe(schema, values, "name", locale),-16} " +
            $"{Describe(schema, values, "color", locale),-6} {Describe(schema, values, "size", locale),-3} " +
            $"{Describe(schema, values, "weight", locale),-6} {completeness.Percentage,3} %" +
            (completeness.IsComplete ? string.Empty : $"  missing: {string.Join(", ", missing)}"));
    }

    private static string Describe(FamilySchema schema, IEnumerable<ProductValue> values, string code, Locale locale)
    {
        var attribute = schema.FindAttribute(AttributeCode.Parse(code))!;
        var value = values.FirstOrDefault(value =>
            value.Attribute == attribute.Id && (value.Scope.Locale is null || value.Scope.Locale == locale));

        return value?.Value switch
        {
            TextValue text => text.Text,
            SingleSelectValue single => Option(attribute, single.Option, locale),
            MeasurementValue measurement =>
                $"{measurement.Amount} {MeasurementFamilies.Weight.FindUnit(measurement.Unit)?.Code.Value}",
            null => "–",
            _ => value.Value.ToString() ?? string.Empty,
        };
    }

    private static string Option(AttributeDefinition attribute, AttributeOptionId id, Locale locale)
    {
        var option = attribute.SettingsAs<SelectSettings>().FindOption(id);
        return option?.GetLabel(locale) ?? option?.Code.Value ?? id.ToString();
    }
}
