using System.Collections.ObjectModel;

namespace Sortiment.Core.Categories;

/// <summary>
/// A category in a <see cref="CategoryTree"/>, for example <c>linen_t_shirts</c> under <c>t_shirts</c> in a web shop
/// tree (ADR 0016).
/// </summary>
/// <remarks>
/// Categories are immutable: when a category is moved or labeled, its tree replaces it with a category that has the
/// same ID and code and the new parent or labels. Categories are added and changed through their tree, which enforces
/// the rules that span them. The public constructor is for <see cref="CategoryTree.Restore"/>. Two categories are
/// equal when their IDs, codes, parents and labels are equal.
/// </remarks>
public sealed record Category
{
    private static readonly ReadOnlyDictionary<Locale, string> NoLabels = new(new Dictionary<Locale, string>());

    /// <summary>
    /// Creates a category, for example from stored state passed to <see cref="CategoryTree.Restore"/>.
    /// </summary>
    /// <param name="id">The category's ID.</param>
    /// <param name="code">The category's code.</param>
    /// <param name="parentId">The ID of the parent category, or <see langword="null"/> for a top-level category.</param>
    /// <param name="labels">
    /// The category's labels by locale (ADR 0019). They are not validated, so a label saved under rules that have since
    /// been tightened can still be loaded. Use <see cref="CategoryTree.SetCategoryLabel"/> to set validated labels.
    /// </param>
    public Category(
        CategoryId id,
        CategoryCode code,
        CategoryId? parentId,
        IReadOnlyDictionary<Locale, string>? labels = null)
    {
        ArgumentNullException.ThrowIfNull(code);

        Id = id;
        Code = code;
        ParentId = parentId;
        Labels = labels is null or { Count: 0 } ? NoLabels : Copy(labels);
    }

    /// <summary>
    /// Gets the identity of the category.
    /// </summary>
    public CategoryId Id { get; }

    /// <summary>
    /// Gets the code that imports, feeds and the API use to refer to the category.
    /// </summary>
    public CategoryCode Code { get; }

    /// <summary>
    /// Gets the ID of the parent category, or <see langword="null"/> if the category is at the top level of its tree.
    /// </summary>
    public CategoryId? ParentId { get; }

    /// <summary>
    /// Gets the category's labels, the text people see instead of its code, by locale (ADR 0019). Labels are changed
    /// through <see cref="CategoryTree.SetCategoryLabel"/> and <see cref="CategoryTree.RemoveCategoryLabel"/>.
    /// </summary>
    public IReadOnlyDictionary<Locale, string> Labels { get; }

    /// <summary>
    /// Gets the category's label in a locale. There is no fallback to other locales.
    /// </summary>
    /// <param name="locale">The locale.</param>
    /// <returns>The label in exactly that locale, or <see langword="null"/> if it has none.</returns>
    public string? GetLabel(Locale locale)
    {
        ArgumentNullException.ThrowIfNull(locale);

        return Labels.GetValueOrDefault(locale);
    }

    /// <summary>
    /// Compares categories by ID, code, parent and labels.
    /// </summary>
    /// <param name="other">The category to compare with.</param>
    /// <returns><see langword="true"/> if the categories are equal.</returns>
    public bool Equals(Category? other) =>
        other is not null
        && Id == other.Id
        && Code == other.Code
        && ParentId == other.ParentId
        && Labels.Count == other.Labels.Count
        && Labels.All(label => other.Labels.TryGetValue(label.Key, out var text) && text == label.Value);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Id, Code, ParentId, Labels.Count);

    /// <summary>
    /// Returns a copy with the label in a locale set, or removed if <paramref name="text"/> is <see langword="null"/>.
    /// </summary>
    internal Category WithLabel(Locale locale, string? text)
    {
        var labels = new Dictionary<Locale, string>(Labels);
        if (text is null)
        {
            labels.Remove(locale);
        }
        else
        {
            labels[locale] = text;
        }

        return new Category(Id, Code, ParentId, labels);
    }

    internal Category WithParent(CategoryId? parentId) => new(Id, Code, parentId, Labels);

    private static ReadOnlyDictionary<Locale, string> Copy(IReadOnlyDictionary<Locale, string> labels)
    {
        var copy = new Dictionary<Locale, string>(labels.Count);
        foreach (var (locale, text) in labels)
        {
            ArgumentNullException.ThrowIfNull(locale, nameof(labels));
            ArgumentNullException.ThrowIfNull(text, nameof(labels));
            copy[locale] = text;
        }

        return new ReadOnlyDictionary<Locale, string>(copy);
    }
}
