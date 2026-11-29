using System.Text.Json.Serialization;

namespace Sortiment.Storage.PostgreSql.Persistence;

/// <summary>
/// One value of a product or product model as it is stored in the <c>values</c> column: its attribute and scope, a
/// type discriminator, and the properties of that type only (ADR 0021).
/// </summary>
/// <remarks>
/// This format is part of the stored data. Changing it needs a migration that rewrites the stored values.
/// </remarks>
internal sealed record StoredValue
{
    public const string TextType = "text";
    public const string BooleanType = "boolean";
    public const string NumberType = "number";
    public const string DateType = "date";
    public const string SingleSelectType = "single_select";
    public const string MultiSelectType = "multi_select";
    public const string MeasurementType = "measurement";
    public const string AssetCollectionType = "asset_collection";

    [JsonPropertyOrder(-5)]
    public Guid Attribute { get; init; }

    [JsonPropertyOrder(-4)]
    public string? Locale { get; init; }

    [JsonPropertyOrder(-3)]
    public Guid? Channel { get; init; }

    [JsonPropertyOrder(-2)]
    public string Type { get; init; } = "";

    public string? Text { get; init; }

    public bool? Boolean { get; init; }

    public decimal? Number { get; init; }

    public DateOnly? Date { get; init; }

    public Guid? Option { get; init; }

    public List<Guid>? Options { get; init; }

    public decimal? Amount { get; init; }

    public Guid? Unit { get; init; }

    public List<Guid>? Assets { get; init; }
}
