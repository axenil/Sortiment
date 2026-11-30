using Sortiment.Core;

namespace Sortiment.Api.Http;

/// <summary>
/// Labels in contracts: texts by locale tag.
/// </summary>
internal static class Labels
{
    public static IReadOnlyDictionary<string, string> ToResponse(IReadOnlyDictionary<Locale, string> labels) =>
        labels
            .OrderBy(label => label.Key.Code, StringComparer.Ordinal)
            .ToDictionary(label => label.Key.Code, label => label.Value, StringComparer.Ordinal);

    /// <summary>
    /// Sets labels through a domain setter and collects its errors.
    /// </summary>
    public static Result SetAll(
        IEnumerable<KeyValuePair<Locale, string?>> labels,
        Func<Locale, string?, Result> setLabel)
    {
        var errors = labels.SelectMany(label => setLabel(label.Key, label.Value).Errors).ToList();
        return errors.Count > 0 ? Result.Failure(errors) : Result.Success();
    }

    /// <summary>
    /// Removes a label through a domain operation that reports whether there was one.
    /// </summary>
    public static Result Remove(bool removed, string kind, string code, Locale locale) =>
        removed ? Result.Success() : Result.Failure(ApiErrors.LabelNotFound(kind, code, locale));
}

/// <summary>
/// Sets the label of a definition in one locale.
/// </summary>
/// <param name="Text">The label.</param>
internal sealed record SetLabelRequest(string? Text);
