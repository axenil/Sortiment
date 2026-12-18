namespace Sortiment.Admin.Components.Forms;

/// <summary>
/// Picks the label to show for a definition.
/// </summary>
public static class LabelText
{
    /// <summary>
    /// Gets the label in the first of the preferred locales that has one, else the label in the first locale in tag
    /// order, else <see langword="null"/>.
    /// </summary>
    public static string? Of(IReadOnlyDictionary<string, string> labels, IEnumerable<string>? preferred = null)
    {
        foreach (var locale in preferred ?? [])
        {
            if (labels.TryGetValue(locale, out var label))
            {
                return label;
            }
        }

        return labels.OrderBy(label => label.Key, StringComparer.Ordinal).Select(label => label.Value).FirstOrDefault();
    }
}
