using System.Collections.ObjectModel;

namespace Sortiment.Core;

/// <summary>
/// The labels of a definition entity: display text for people, at most one per locale (ADR 0019).
/// </summary>
internal sealed class LabelSet
{
    private readonly Dictionary<Locale, string> _labels = [];

    public LabelSet() => Labels = new ReadOnlyDictionary<Locale, string>(_labels);

    public IReadOnlyDictionary<Locale, string> Labels { get; }

    public string? Get(Locale locale)
    {
        ArgumentNullException.ThrowIfNull(locale);

        return _labels.GetValueOrDefault(locale);
    }

    /// <summary>
    /// Sets the label in a locale, replacing any label it already has.
    /// </summary>
    public Result Set(Locale locale, string? text)
    {
        ArgumentNullException.ThrowIfNull(locale);

        var label = LabelRules.Validate(locale, text);
        if (label.IsFailure)
        {
            return Result.Failure(label.Errors);
        }

        _labels[locale] = label.Value;
        return Result.Success();
    }

    public bool Remove(Locale locale)
    {
        ArgumentNullException.ThrowIfNull(locale);

        return _labels.Remove(locale);
    }

    /// <summary>
    /// Adds stored labels, for <c>Restore</c>, without validating them against <see cref="LabelRules"/>, so a label
    /// saved under looser rules can still be loaded.
    /// </summary>
    public void Restore(IReadOnlyDictionary<Locale, string>? labels, string parameterName)
    {
        if (labels is null)
        {
            return;
        }

        foreach (var (locale, text) in labels)
        {
            ArgumentNullException.ThrowIfNull(locale, parameterName);
            ArgumentNullException.ThrowIfNull(text, parameterName);
            _labels[locale] = text;
        }
    }
}
