namespace Sortiment.Core.Attributes;

/// <summary>
/// One of the values a <see cref="AttributeType.SingleSelect"/> or <see cref="AttributeType.MultiSelect"/>
/// attribute can take, for example <c>red</c> for the attribute <c>color</c>.
/// Options are created and labeled through their attribute's <see cref="SelectSettings"/>.
/// </summary>
public sealed class AttributeOption
{
    private readonly LabelSet _labels = new();

    internal AttributeOption(AttributeOptionId id, AttributeOptionCode code)
    {
        Id = id;
        Code = code;
    }

    /// <summary>
    /// Gets the identity of the option.
    /// </summary>
    public AttributeOptionId Id { get; }

    /// <summary>
    /// Gets the code of the option, unique within its attribute.
    /// </summary>
    public AttributeOptionCode Code { get; }

    /// <summary>
    /// Gets the option's labels, the text people see instead of its code, by locale (ADR 0019). Labels are changed
    /// through <see cref="SelectSettings.SetOptionLabel"/> and <see cref="SelectSettings.RemoveOptionLabel"/>.
    /// </summary>
    public IReadOnlyDictionary<Locale, string> Labels => _labels.Labels;

    /// <summary>
    /// Gets the option's label in a locale. There is no fallback to other locales.
    /// </summary>
    /// <param name="locale">The locale.</param>
    /// <returns>The label in exactly that locale, or <see langword="null"/> if it has none.</returns>
    public string? GetLabel(Locale locale) => _labels.Get(locale);

    internal Result SetLabel(Locale locale, string? text) => _labels.Set(locale, text);

    internal bool RemoveLabel(Locale locale) => _labels.Remove(locale);

    internal void RestoreLabels(IReadOnlyDictionary<Locale, string>? labels, string parameterName) =>
        _labels.Restore(labels, parameterName);
}
