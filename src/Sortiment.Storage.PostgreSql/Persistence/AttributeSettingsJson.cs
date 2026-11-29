namespace Sortiment.Storage.PostgreSql.Persistence;

/// <summary>
/// The stored settings of an attribute. Only the properties of the attribute's type are set.
/// </summary>
internal sealed record AttributeSettingsJson
{
    public int? MaxLength { get; init; }

    public decimal? MinValue { get; init; }

    public decimal? MaxValue { get; init; }

    public int? DecimalPlaces { get; init; }

    public Guid? MeasurementFamilyId { get; init; }

    public int? MaxCount { get; init; }
}
