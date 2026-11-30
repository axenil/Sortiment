using System.Text.Json;
using Sortiment.Core.Attributes;

namespace Sortiment.Api.Attributes;

/// <summary>
/// The kind of value an attribute holds. It is written in snake case, for example <c>text_area</c>.
/// </summary>
internal enum ApiAttributeType
{
    Text = 1,
    TextArea = 2,
    Boolean = 3,
    Number = 4,
    Date = 5,
    SingleSelect = 6,
    MultiSelect = 7,
    Identifier = 8,
    Measurement = 9,
    AssetCollection = 10,
}

/// <summary>
/// An attribute: one piece of product data, with its type, scoping and settings. Only the settings of its type are
/// included.
/// </summary>
/// <param name="Id">The attribute's ID. It is read-only.</param>
/// <param name="Code">The attribute's code.</param>
/// <param name="Type">The kind of value the attribute holds.</param>
/// <param name="Localizable">Whether the attribute has a separate value per locale.</param>
/// <param name="Scopable">Whether the attribute has a separate value per channel.</param>
/// <param name="Labels">The attribute's labels by locale tag.</param>
/// <param name="MaxLength">The maximum length of a text, if limited.</param>
/// <param name="MinValue">The smallest allowed number, if limited.</param>
/// <param name="MaxValue">The largest allowed number, if limited.</param>
/// <param name="DecimalPlaces">The maximum number of decimal places, if limited.</param>
/// <param name="MeasurementFamily">The code of the measurement family whose units the values use.</param>
/// <param name="AssetFamily">The code of the asset family whose assets the values hold.</param>
/// <param name="MaxCount">The maximum number of assets in a value, if limited.</param>
/// <param name="Options">The options of a select attribute, in order.</param>
internal sealed record AttributeResponse(
    Guid Id,
    string Code,
    ApiAttributeType Type,
    bool Localizable,
    bool Scopable,
    IReadOnlyDictionary<string, string> Labels,
    int? MaxLength = null,
    decimal? MinValue = null,
    decimal? MaxValue = null,
    int? DecimalPlaces = null,
    string? MeasurementFamily = null,
    string? AssetFamily = null,
    int? MaxCount = null,
    IReadOnlyList<AttributeOptionResponse>? Options = null)
{
    public static AttributeResponse From(AttributeDefinition attribute, string? assetFamily)
    {
        var response = new AttributeResponse(
            attribute.Id.Value,
            attribute.Code.Value,
            AttributeTypes.ToApi(attribute.Type),
            attribute.IsLocalizable,
            attribute.IsScopable,
            Http.Labels.ToResponse(attribute.Labels));

        return attribute.Settings switch
        {
            TextSettings text => response with { MaxLength = text.MaxLength },
            NumberSettings number => response with
            {
                MinValue = number.MinValue,
                MaxValue = number.MaxValue,
                DecimalPlaces = number.DecimalPlaces,
            },
            SelectSettings select => response with
            {
                Options = select.Options
                    .Select(option => new AttributeOptionResponse(
                        option.Id.Value,
                        option.Code.Value,
                        Http.Labels.ToResponse(option.Labels)))
                    .ToList(),
            },
            MeasurementSettings measurement => response with { MeasurementFamily = measurement.Family.Code.Value },
            AssetCollectionSettings assets => response with { AssetFamily = assetFamily, MaxCount = assets.MaxCount },
            _ => response,
        };
    }
}

/// <summary>
/// An option of a select attribute.
/// </summary>
/// <param name="Id">The option's ID. It is read-only.</param>
/// <param name="Code">The option's code, unique within its attribute.</param>
/// <param name="Labels">The option's labels by locale tag.</param>
internal sealed record AttributeOptionResponse(Guid Id, string Code, IReadOnlyDictionary<string, string> Labels);

/// <summary>
/// Creates an attribute. Its type, scoping and family cannot change afterwards.
/// </summary>
/// <param name="Code">The attribute's code, for example <c>color</c>.</param>
/// <param name="Type">The kind of value the attribute holds.</param>
/// <param name="Localizable">Whether the attribute has a separate value per locale.</param>
/// <param name="Scopable">Whether the attribute has a separate value per channel.</param>
/// <param name="MeasurementFamily">For a measurement attribute, the code of its measurement family, for example <c>weight</c>.</param>
/// <param name="AssetFamily">For an asset collection attribute, the code of its asset family.</param>
/// <param name="Labels">The attribute's labels by locale tag.</param>
internal sealed record CreateAttributeRequest(
    string? Code,
    ApiAttributeType? Type,
    bool Localizable = false,
    bool Scopable = false,
    string? MeasurementFamily = null,
    string? AssetFamily = null,
    IReadOnlyDictionary<string, string?>? Labels = null);

/// <summary>
/// Sets the maximum length of a text, text area or identifier attribute.
/// </summary>
/// <param name="MaxLength">The maximum length, or <see langword="null"/> for no limit.</param>
internal sealed record SetMaxLengthRequest(int? MaxLength);

/// <summary>
/// Sets the range of a number attribute.
/// </summary>
/// <param name="MinValue">The smallest allowed number, or <see langword="null"/> for no limit.</param>
/// <param name="MaxValue">The largest allowed number, or <see langword="null"/> for no limit.</param>
internal sealed record SetRangeRequest(decimal? MinValue, decimal? MaxValue);

/// <summary>
/// Sets the maximum number of decimal places of a number attribute.
/// </summary>
/// <param name="DecimalPlaces">The maximum number of decimal places, or <see langword="null"/> for no limit.</param>
internal sealed record SetDecimalPlacesRequest(int? DecimalPlaces);

/// <summary>
/// Sets the maximum number of assets in a value of an asset collection attribute.
/// </summary>
/// <param name="MaxCount">The maximum number of assets, or <see langword="null"/> for no limit.</param>
internal sealed record SetMaxCountRequest(int? MaxCount);

/// <summary>
/// Adds an option to a select attribute, after its other options.
/// </summary>
/// <param name="Code">The option's code, for example <c>red</c>.</param>
/// <param name="Labels">The option's labels by locale tag.</param>
internal sealed record AddOptionRequest(string? Code, IReadOnlyDictionary<string, string?>? Labels = null);

/// <summary>
/// Converts between the domain's attribute types and the contract's.
/// </summary>
internal static class AttributeTypes
{
    public static ApiAttributeType ToApi(AttributeType type) => Enum.Parse<ApiAttributeType>(type.ToString());

    public static AttributeType ToDomain(ApiAttributeType type) => Enum.Parse<AttributeType>(type.ToString());

    /// <summary>
    /// Gets the name of a type as it is written in JSON, for example <c>text_area</c>.
    /// </summary>
    public static string NameOf(AttributeType type) => JsonNamingPolicy.SnakeCaseLower.ConvertName(type.ToString());
}
