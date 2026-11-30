using Sortiment.Api.Attributes;
using Sortiment.Api.Http;
using Sortiment.Core;
using Sortiment.Core.Attributes;
using Sortiment.Core.Channels;
using Sortiment.Core.Measurements;
using Sortiment.Core.Products;
using Sortiment.Core.Values;

namespace Sortiment.Api.Products;

/// <summary>
/// A value read from a request, with its attribute and scope resolved.
/// </summary>
/// <param name="Attribute">The attribute.</param>
/// <param name="Scope">The scope.</param>
/// <param name="Value">The value.</param>
/// <param name="Field">The request field of the value, for example <c>values[2]</c>.</param>
internal sealed record RequestedValue(AttributeDefinition Attribute, ValueScope Scope, AttributeValue Value, string Field);

/// <summary>
/// Converts values between their contracts, which name attributes, channels, options and units by code, and the
/// domain, which refers to them by ID (ADR 0022). The attribute's type decides which field of a value is read.
/// </summary>
internal static class Values
{
    /// <summary>
    /// Reads the values of a request. A missing list is reported as missing.
    /// </summary>
    public static List<RequestedValue> Read(
        ProductCatalog catalog,
        RequestReader input,
        IReadOnlyList<ProductValueContract?>? values,
        string field)
    {
        var read = new List<RequestedValue>();
        if (values is null)
        {
            input.Add(ApiErrors.Missing(field));
            return read;
        }

        for (var index = 0; index < values.Count; index++)
        {
            var at = $"{field}[{index}]";
            if (values[index] is not { } item)
            {
                input.Add(ApiErrors.Missing(at));
            }
            else if (ReadOne(catalog, input, item, at) is { } value)
            {
                if (read.Exists(other => other.Attribute.Id == value.Attribute.Id && other.Scope == value.Scope))
                {
                    input.Add(ApiErrors.OutOfRange(at, "sets the same attribute in the same scope as an earlier value"));
                }
                else
                {
                    read.Add(value);
                }
            }
        }

        return read;
    }

    /// <summary>
    /// Reads the values of a change, which needs at least one: an empty change would save a new version without
    /// changing anything.
    /// </summary>
    public static List<RequestedValue> ReadChange(
        ProductCatalog catalog,
        RequestReader input,
        IReadOnlyList<ProductValueContract?>? values,
        string field)
    {
        if (values is { Count: 0 })
        {
            input.Add(ApiErrors.OutOfRange(field, "needs at least one value"));
        }

        return Read(catalog, input, values, field);
    }

    /// <summary>
    /// Reads the scope of a value from a locale tag and a channel code, either of which may be missing.
    /// </summary>
    /// <param name="catalog">The definitions that resolve the channel.</param>
    /// <param name="input">The reader that collects errors.</param>
    /// <param name="locale">The locale tag, or <see langword="null"/>.</param>
    /// <param name="channel">The channel code, or <see langword="null"/>.</param>
    /// <param name="field">The request field that holds the locale and the channel, or an empty string for the URL.</param>
    /// <param name="unknownChannel">The error for a channel code that no channel has.</param>
    /// <returns>The scope, or <see langword="null"/> if it is not valid.</returns>
    public static ValueScope? ReadScope(
        ProductCatalog catalog,
        RequestReader input,
        string? locale,
        string? channel,
        string field,
        Func<string, ResultError> unknownChannel)
    {
        var prefix = field.Length == 0 ? string.Empty : $"{field}.";
        var errors = input.Errors.Count;
        var parsedLocale = locale is null ? null : input.Parse(Locale.Create, locale, $"{prefix}locale");
        Channel? found = null;
        if (channel is not null && input.Parse(ChannelCode.Create, channel, $"{prefix}channel") is { } code)
        {
            found = catalog.Channel(code);
            if (found is null)
            {
                input.Add(unknownChannel(channel));
            }
        }

        return input.Errors.Count > errors ? null : new ValueScope(parsedLocale, found?.Id);
    }

    /// <summary>
    /// Writes values in the order of their attribute codes, locales and channels.
    /// </summary>
    public static List<ProductValueContract> Write(ProductCatalog catalog, IEnumerable<ProductValue> values) =>
        values
            .Select(value => Write(catalog, value))
            .OrderBy(value => value.Attribute, StringComparer.Ordinal)
            .ThenBy(value => value.Locale, StringComparer.Ordinal)
            .ThenBy(value => value.Channel, StringComparer.Ordinal)
            .ToList();

    private static ProductValueContract Write(ProductCatalog catalog, ProductValue value)
    {
        var attribute = catalog.Attribute(value.Attribute);
        var channel = value.Scope.ChannelId is { } id ? catalog.Channel(id)?.Code.Value ?? id.ToString() : null;
        return new ProductValueContract(
            attribute?.Code.Value ?? value.Attribute.ToString(),
            value.Scope.Locale?.Code,
            channel,
            Write(attribute, value.Value));
    }

    private static ValueContract Write(AttributeDefinition? attribute, AttributeValue value) =>
        value switch
        {
            TextValue text => new(Text: text.Text),
            BooleanValue boolean => new(Boolean: boolean.Value),
            NumberValue number => new(Number: number.Value),
            DateValue date => new(Date: date.Value),
            SingleSelectValue single => new(Option: OptionCode(attribute, single.Option)),
            MultiSelectValue multiple => new(Options: multiple.Options.Select(option => OptionCode(attribute, option)).ToList()),
            MeasurementValue measurement => new(Amount: measurement.Amount, Unit: UnitCodeOf(attribute, measurement.Unit)),
            AssetCollectionValue assets => new(Assets: assets.Assets.Select(asset => asset.Value).ToList()),
            _ => throw new InvalidOperationException($"Values of type {value.GetType().Name} have no contract."),
        };

    private static string OptionCode(AttributeDefinition? attribute, AttributeOptionId option) =>
        (attribute?.Settings as SelectSettings)?.FindOption(option)?.Code.Value ?? option.ToString();

    private static string UnitCodeOf(AttributeDefinition? attribute, MeasurementUnitId unit) =>
        (attribute?.Settings as MeasurementSettings)?.Family.FindUnit(unit)?.Code.Value ?? unit.ToString();

    private static RequestedValue? ReadOne(
        ProductCatalog catalog,
        RequestReader input,
        ProductValueContract item,
        string field)
    {
        var errors = input.Errors.Count;
        AttributeDefinition? attribute = null;
        if (item.Attribute is null)
        {
            input.Add(ApiErrors.Missing($"{field}.attribute"));
        }
        else if (input.Parse(AttributeCode.Create, item.Attribute, $"{field}.attribute") is { } code)
        {
            attribute = catalog.Attribute(code);
            if (attribute is null)
            {
                input.Add(ApiErrors.UnknownReference($"{field}.attribute", "attribute", item.Attribute));
            }
        }

        var scope = ReadScope(
            catalog,
            input,
            item.Locale,
            item.Channel,
            field,
            channel => ApiErrors.UnknownReference($"{field}.channel", "channel", channel));
        if (item.Value is null)
        {
            input.Add(ApiErrors.Missing($"{field}.value"));
        }

        if (input.Errors.Count > errors)
        {
            return null;
        }

        var value = ReadValue(input, attribute!, item.Value!, $"{field}.value");
        return value is null ? null : new RequestedValue(attribute!, scope!, value, field);
    }

    private static AttributeValue? ReadValue(
        RequestReader input,
        AttributeDefinition attribute,
        ValueContract value,
        string field)
    {
        switch (attribute.Type)
        {
            case AttributeType.Text or AttributeType.TextArea or AttributeType.Identifier:
                return Required(input, value.Text, $"{field}.text") is { } text ? new TextValue(text) : null;
            case AttributeType.Boolean:
                return Required(input, value.Boolean, $"{field}.boolean") is { } boolean ? new BooleanValue(boolean) : null;
            case AttributeType.Number:
                return Required(input, value.Number, $"{field}.number") is { } number ? new NumberValue(number) : null;
            case AttributeType.Date:
                return Required(input, value.Date, $"{field}.date") is { } date ? new DateValue(date) : null;
            case AttributeType.SingleSelect:
                return Required(input, value.Option, $"{field}.option") is { } option
                    && Option(input, attribute, option, $"{field}.option") is { } selected
                    ? new SingleSelectValue(selected)
                    : null;
            case AttributeType.MultiSelect:
                return Options(input, attribute, value.Options, $"{field}.options") is { } options
                    ? new MultiSelectValue(options)
                    : null;
            case AttributeType.Measurement:
                return Measurement(input, attribute, value, field);
            default:
                input.Add(ApiErrors.ValueNotSupported(field, attribute.Code.Value, AttributeTypes.NameOf(attribute.Type)));
                return null;
        }
    }

    private static T? Required<T>(RequestReader input, T? value, string field)
        where T : class
    {
        if (value is null)
        {
            input.Add(ApiErrors.Missing(field));
        }

        return value;
    }

    private static T? Required<T>(RequestReader input, T? value, string field)
        where T : struct
    {
        if (value is null)
        {
            input.Add(ApiErrors.Missing(field));
        }

        return value;
    }

    private static AttributeOptionId? Option(RequestReader input, AttributeDefinition attribute, string option, string field)
    {
        if (input.Parse(AttributeOptionCode.Create, option, field) is not { } code)
        {
            return null;
        }

        var found = attribute.SettingsAs<SelectSettings>().FindOption(code);
        if (found is null)
        {
            input.Add(ApiErrors.UnknownReference(field, $"option of attribute '{attribute.Code}'", option));
        }

        return found?.Id;
    }

    private static List<AttributeOptionId>? Options(
        RequestReader input,
        AttributeDefinition attribute,
        IReadOnlyList<string>? options,
        string field)
    {
        if (Required(input, options, field) is null)
        {
            return null;
        }

        var errors = input.Errors.Count;
        var selected = new List<AttributeOptionId>();
        for (var index = 0; index < options!.Count; index++)
        {
            if (Option(input, attribute, options[index], $"{field}[{index}]") is { } option)
            {
                selected.Add(option);
            }
        }

        return input.Errors.Count > errors ? null : selected;
    }

    private static MeasurementValue? Measurement(
        RequestReader input,
        AttributeDefinition attribute,
        ValueContract value,
        string field)
    {
        var amount = Required(input, value.Amount, $"{field}.amount");
        if (Required(input, value.Unit, $"{field}.unit") is not { } unit
            || input.Parse(UnitCode.Create, unit, $"{field}.unit") is not { } code)
        {
            return null;
        }

        var family = attribute.SettingsAs<MeasurementSettings>().Family;
        var found = family.FindUnit(code);
        if (found is null)
        {
            input.Add(ApiErrors.UnknownReference($"{field}.unit", $"unit of measurement family '{family.Code}'", unit));
        }

        return amount is { } given && found is not null ? new MeasurementValue(given, found.Id) : null;
    }
}
