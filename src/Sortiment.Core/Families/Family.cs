using System.Collections.ObjectModel;
using Sortiment.Core.Attributes;
using Sortiment.Core.Channels;

namespace Sortiment.Core.Families;

/// <summary>
/// A kind of product, such as t-shirts or televisions. A family decides which attributes its products have and which
/// of them must be filled in before a product is complete for a channel.
/// </summary>
/// <remarks>
/// The family refers to attributes and channels by ID. It cannot see products, so callers that remove an attribute
/// from a family are responsible for removing the matching values from its products.
/// </remarks>
public sealed class Family
{
    private readonly List<AttributeId> _attributes = [];
    private readonly Dictionary<ChannelId, HashSet<AttributeId>> _requirements = [];
    private readonly LabelSet _labels = new();

    private Family(FamilyId id, FamilyCode code)
    {
        Id = id;
        Code = code;
        Attributes = _attributes.AsReadOnly();
    }

    /// <summary>
    /// Gets the identity of the family.
    /// </summary>
    public FamilyId Id { get; }

    /// <summary>
    /// Gets the code that imports, feeds and the API use to refer to the family.
    /// </summary>
    public FamilyCode Code { get; }

    /// <summary>
    /// Gets the family's labels, the text people see instead of its code, by locale (ADR 0019).
    /// </summary>
    public IReadOnlyDictionary<Locale, string> Labels => _labels.Labels;

    /// <summary>
    /// Gets the attributes of the family's products, in display order.
    /// </summary>
    public ReadOnlyCollection<AttributeId> Attributes { get; }

    /// <summary>
    /// Gets the channels that have requirements, each with the attributes it requires.
    /// </summary>
    public IReadOnlyDictionary<ChannelId, IReadOnlySet<AttributeId>> Requirements =>
        _requirements.ToDictionary(pair => pair.Key, pair => (IReadOnlySet<AttributeId>)pair.Value.ToHashSet());

    /// <summary>
    /// Creates a new family without attributes.
    /// </summary>
    /// <param name="code">The family's code.</param>
    /// <returns>The new family.</returns>
    public static Result<Family> Create(FamilyCode code)
    {
        ArgumentNullException.ThrowIfNull(code);

        return Result.Success(new Family(FamilyId.New(), code));
    }

    /// <summary>
    /// Restores a family from stored state (ADR 0011).
    /// </summary>
    /// <param name="id">The family's ID.</param>
    /// <param name="code">The family's code.</param>
    /// <param name="attributes">The IDs of the family's attributes, in display order.</param>
    /// <param name="requirements">The attributes each channel requires, as in <see cref="Requirements"/>.</param>
    /// <param name="labels">
    /// The family's labels by locale, as in <see cref="Labels"/>. They are not validated, so a label saved under
    /// rules that have since been tightened can still be loaded.
    /// </param>
    /// <returns>The family.</returns>
    /// <exception cref="ArgumentException">
    /// An attribute is listed more than once, or a channel requires an attribute that is not in the family.
    /// </exception>
    public static Family Restore(
        FamilyId id,
        FamilyCode code,
        IEnumerable<AttributeId> attributes,
        IReadOnlyDictionary<ChannelId, IReadOnlySet<AttributeId>> requirements,
        IReadOnlyDictionary<Locale, string>? labels = null)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(requirements);

        var family = new Family(id, code);
        var problems = new RestoreProblems();
        foreach (var attribute in attributes)
        {
            if (family.HasAttribute(attribute))
            {
                problems.Add($"Attribute {attribute} is listed more than once.");
            }
            else
            {
                family._attributes.Add(attribute);
            }
        }

        foreach (var (channel, required) in requirements)
        {
            ArgumentNullException.ThrowIfNull(required, nameof(requirements));
            foreach (var attribute in required.Where(attribute => !family.HasAttribute(attribute)))
            {
                problems.Add($"Channel {channel} requires attribute {attribute}, which is not in the family.");
            }

            family._requirements[channel] = required.ToHashSet();
        }

        problems.ThrowIfAny($"Family '{code}'", nameof(attributes));
        family._labels.Restore(labels, nameof(labels));
        return family;
    }

    /// <summary>
    /// Gets a value indicating whether an attribute is in the family.
    /// </summary>
    /// <param name="attribute">The attribute's ID.</param>
    /// <returns><see langword="true"/> if the attribute is in the family.</returns>
    public bool HasAttribute(AttributeId attribute) => _attributes.Contains(attribute);

    /// <summary>
    /// Gets a number that changes whenever an attribute is added, so a <see cref="FamilySchema"/> can tell cheaply
    /// whether the family may have attributes it has no definition for. It is not stored.
    /// </summary>
    internal int AttributesVersion { get; private set; }

    /// <summary>
    /// Adds an attribute to the end of the family's attributes.
    /// </summary>
    /// <param name="attribute">The attribute to add.</param>
    /// <returns>Success, or the error <c>family.attribute_already_in_family</c>.</returns>
    public Result AddAttribute(AttributeDefinition attribute)
    {
        ArgumentNullException.ThrowIfNull(attribute);

        if (HasAttribute(attribute.Id))
        {
            return Result.Failure(FamilyErrors.AttributeAlreadyInFamily(Code, attribute.Code));
        }

        _attributes.Add(attribute.Id);
        AttributesVersion++;
        return Result.Success();
    }

    /// <summary>
    /// Removes an attribute from the family, together with its requirements.
    /// </summary>
    /// <param name="attribute">The attribute's ID.</param>
    /// <returns>Success, or the error <c>family.attribute_not_in_family</c>.</returns>
    public Result RemoveAttribute(AttributeId attribute)
    {
        if (!_attributes.Remove(attribute))
        {
            return Result.Failure(FamilyErrors.AttributeNotInFamily(Code, attribute));
        }

        foreach (var required in _requirements.Values)
        {
            required.Remove(attribute);
        }

        return Result.Success();
    }

    /// <summary>
    /// Requires an attribute to have a value before a product is complete for a channel. Requiring an attribute that
    /// is already required succeeds.
    /// </summary>
    /// <param name="attribute">The attribute to require.</param>
    /// <param name="channel">The channel that requires it.</param>
    /// <returns>Success, or the error <c>family.attribute_not_in_family</c>.</returns>
    public Result RequireAttribute(AttributeDefinition attribute, ChannelId channel)
    {
        ArgumentNullException.ThrowIfNull(attribute);

        if (!HasAttribute(attribute.Id))
        {
            return Result.Failure(FamilyErrors.AttributeNotInFamily(Code, attribute.Code));
        }

        if (!_requirements.TryGetValue(channel, out var required))
        {
            required = [];
            _requirements[channel] = required;
        }

        required.Add(attribute.Id);
        return Result.Success();
    }

    /// <summary>
    /// Stops requiring an attribute for a channel. Doing so for an attribute that is not required has no effect.
    /// </summary>
    /// <param name="attribute">The attribute's ID.</param>
    /// <param name="channel">The channel.</param>
    public void UnrequireAttribute(AttributeId attribute, ChannelId channel)
    {
        if (_requirements.TryGetValue(channel, out var required))
        {
            required.Remove(attribute);
        }
    }

    /// <summary>
    /// Gets the attributes a channel requires, in the family's attribute order.
    /// </summary>
    /// <param name="channel">The channel.</param>
    /// <returns>The required attributes. Empty if the channel has no requirements.</returns>
    public IReadOnlyList<AttributeId> RequiredAttributes(ChannelId channel) =>
        _requirements.TryGetValue(channel, out var required)
            ? _attributes.Where(required.Contains).ToList().AsReadOnly()
            : [];

    /// <summary>
    /// Gets the family's label in a locale. There is no fallback to other locales.
    /// </summary>
    /// <param name="locale">The locale.</param>
    /// <returns>The label in exactly that locale, or <see langword="null"/> if it has none.</returns>
    public string? GetLabel(Locale locale) => _labels.Get(locale);

    /// <summary>
    /// Sets the family's label in a locale, replacing any label it already has there.
    /// </summary>
    /// <param name="locale">The locale. Any locale is allowed, not only the locales of a channel.</param>
    /// <param name="text">The label. It is not trimmed.</param>
    /// <returns>
    /// Success, or the errors <c>label.empty</c>, <c>label.too_long</c> and <c>label.invalid_characters</c>.
    /// </returns>
    public Result SetLabel(Locale locale, string? text) => _labels.Set(locale, text);

    /// <summary>
    /// Removes the family's label in a locale.
    /// </summary>
    /// <param name="locale">The locale.</param>
    /// <returns><see langword="true"/> if the family had a label in the locale.</returns>
    public bool RemoveLabel(Locale locale) => _labels.Remove(locale);
}
