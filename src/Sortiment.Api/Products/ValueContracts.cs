namespace Sortiment.Api.Products;

/// <summary>
/// A typed value. Exactly the fields of the attribute's type are set: <c>text</c> for text, text area and identifier
/// attributes, <c>boolean</c>, <c>number</c>, <c>date</c>, <c>option</c> for single select, <c>options</c> for multi
/// select, and <c>amount</c> with <c>unit</c> for measurements.
/// </summary>
/// <param name="Text">The text of a text, text area or identifier value.</param>
/// <param name="Boolean">The value of a boolean value.</param>
/// <param name="Number">The value of a number value.</param>
/// <param name="Date">The date of a date value, for example <c>2026-03-01</c>.</param>
/// <param name="Option">The selected option's code.</param>
/// <param name="Options">The selected options' codes.</param>
/// <param name="Amount">The amount of a measurement.</param>
/// <param name="Unit">The unit code of a measurement, for example <c>g</c>.</param>
/// <param name="Assets">The asset IDs of an asset collection value. It is read-only.</param>
internal sealed record ValueContract(
    string? Text = null,
    bool? Boolean = null,
    decimal? Number = null,
    DateOnly? Date = null,
    string? Option = null,
    IReadOnlyList<string>? Options = null,
    decimal? Amount = null,
    string? Unit = null,
    IReadOnlyList<Guid>? Assets = null);

/// <summary>
/// A value of a product or product model, for an attribute in a scope.
/// </summary>
/// <param name="Attribute">The attribute's code.</param>
/// <param name="Locale">The locale tag of a localizable attribute's value, otherwise <see langword="null"/>.</param>
/// <param name="Channel">The channel code of a scopable attribute's value, otherwise <see langword="null"/>.</param>
/// <param name="Value">The value.</param>
internal sealed record ProductValueContract(string? Attribute, string? Locale, string? Channel, ValueContract? Value);

/// <summary>
/// Sets values, each one replacing the value of its attribute in its scope. Other values are kept.
/// </summary>
/// <param name="Values">The values to set.</param>
internal sealed record SetValuesRequest(IReadOnlyList<ProductValueContract?>? Values);
