using System.Collections.ObjectModel;
using Sortiment.Core.Values;

namespace Sortiment.Core.Attributes;

/// <summary>
/// The settings of <see cref="AttributeType.SingleSelect"/> and <see cref="AttributeType.MultiSelect"/> attributes:
/// the options their values are chosen from.
/// </summary>
public sealed class SelectSettings : AttributeSettings
{
    private readonly AttributeCode _attribute;
    private readonly List<AttributeOption> _options = [];

    internal SelectSettings(AttributeCode attribute)
    {
        _attribute = attribute;
        Options = _options.AsReadOnly();
    }

    /// <summary>
    /// Gets the options, in display order.
    /// </summary>
    public ReadOnlyCollection<AttributeOption> Options { get; }

    /// <summary>
    /// Adds an option to the end of the option list.
    /// </summary>
    /// <param name="code">The option's code, unique within the attribute.</param>
    /// <returns>The new option, or the error <c>attribute.option_already_exists</c> if the code is taken.</returns>
    public Result<AttributeOption> AddOption(AttributeOptionCode code)
    {
        ArgumentNullException.ThrowIfNull(code);

        if (FindOption(code) is not null)
        {
            return Result.Failure<AttributeOption>(AttributeErrors.OptionAlreadyExists(_attribute, code));
        }

        return Result.Success(Append(AttributeOptionId.New(), code));
    }

    /// <summary>
    /// Restores a stored option, with its ID, to the end of the option list (ADR 0011).
    /// </summary>
    /// <param name="id">The option's ID.</param>
    /// <param name="code">The option's code.</param>
    /// <param name="labels">
    /// The option's labels by locale, as in <see cref="AttributeOption.Labels"/>. They are not validated, so a label
    /// saved under rules that have since been tightened can still be loaded.
    /// </param>
    /// <returns>The option.</returns>
    /// <exception cref="ArgumentException">The attribute already has an option with this ID or code.</exception>
    public AttributeOption RestoreOption(
        AttributeOptionId id,
        AttributeOptionCode code,
        IReadOnlyDictionary<Locale, string>? labels = null)
    {
        ArgumentNullException.ThrowIfNull(code);

        if (FindOption(id) is not null)
        {
            throw new ArgumentException($"Attribute '{_attribute}' already has an option with ID {id}.", nameof(id));
        }

        if (FindOption(code) is not null)
        {
            throw new ArgumentException(AttributeErrors.OptionAlreadyExists(_attribute, code).Message, nameof(code));
        }

        var option = Append(id, code);
        option.RestoreLabels(labels, nameof(labels));
        return option;
    }

    /// <summary>
    /// Removes an option.
    /// </summary>
    /// <remarks>
    /// The attribute cannot see product values, so callers must make sure no product still uses the option.
    /// </remarks>
    /// <param name="code">The code of the option to remove.</param>
    /// <returns>Success, or the error <c>attribute.option_not_found</c> if there is no such option.</returns>
    public Result RemoveOption(AttributeOptionCode code)
    {
        ArgumentNullException.ThrowIfNull(code);

        var option = FindOption(code);
        if (option is null)
        {
            return Result.Failure(AttributeErrors.OptionNotFound(_attribute, code));
        }

        _options.Remove(option);
        return Result.Success();
    }

    /// <summary>
    /// Sets an option's label in a locale, replacing any label it already has there (ADR 0019).
    /// </summary>
    /// <param name="option">The option's code.</param>
    /// <param name="locale">The locale. Any locale is allowed, not only the locales of a channel.</param>
    /// <param name="text">The label. It is not trimmed.</param>
    /// <returns>
    /// Success, or the error <c>attribute.option_not_found</c>, or the errors <c>label.empty</c>, <c>label.too_long</c>
    /// and <c>label.invalid_characters</c>.
    /// </returns>
    public Result SetOptionLabel(AttributeOptionCode option, Locale locale, string? text)
    {
        var found = FindOption(option);
        return found is null
            ? Result.Failure(AttributeErrors.OptionNotFound(_attribute, option))
            : found.SetLabel(locale, text);
    }

    /// <summary>
    /// Removes an option's label in a locale.
    /// </summary>
    /// <param name="option">The option's code.</param>
    /// <param name="locale">The locale.</param>
    /// <returns>
    /// <see langword="true"/> if the option had a label in the locale, or the error <c>attribute.option_not_found</c>.
    /// </returns>
    public Result<bool> RemoveOptionLabel(AttributeOptionCode option, Locale locale)
    {
        var found = FindOption(option);
        return found is null
            ? Result.Failure<bool>(AttributeErrors.OptionNotFound(_attribute, option))
            : Result.Success(found.RemoveLabel(locale));
    }

    /// <summary>
    /// Finds an option by code.
    /// </summary>
    /// <param name="code">The option's code.</param>
    /// <returns>The option, or <see langword="null"/> if there is no such option.</returns>
    public AttributeOption? FindOption(AttributeOptionCode code)
    {
        ArgumentNullException.ThrowIfNull(code);

        return _options.Find(option => option.Code == code);
    }

    /// <summary>
    /// Finds an option by ID.
    /// </summary>
    /// <param name="id">The option's ID.</param>
    /// <returns>The option, or <see langword="null"/> if there is no such option.</returns>
    public AttributeOption? FindOption(AttributeOptionId id) => _options.Find(option => option.Id == id);

    internal override IEnumerable<ResultError> ValidateValue(AttributeDefinition attribute, AttributeValue value) =>
        (attribute.Type, value) switch
        {
            (AttributeType.SingleSelect, SingleSelectValue single) => ValidateSingleSelect(attribute, single),
            (AttributeType.MultiSelect, MultiSelectValue multi) => ValidateMultiSelect(attribute, multi),
            _ => [ValueErrors.TypeMismatch(attribute, value)],
        };

    private AttributeOption Append(AttributeOptionId id, AttributeOptionCode code)
    {
        var option = new AttributeOption(id, code);
        _options.Add(option);
        return option;
    }

    private IEnumerable<ResultError> ValidateSingleSelect(AttributeDefinition attribute, SingleSelectValue value)
    {
        if (FindOption(value.Option) is null)
        {
            yield return ValueErrors.UnknownOption(attribute, value.Option);
        }
    }

    private IEnumerable<ResultError> ValidateMultiSelect(AttributeDefinition attribute, MultiSelectValue value)
    {
        if (value.Options.Count == 0)
        {
            yield return ValueErrors.Empty(attribute);
            yield break;
        }

        var seen = new HashSet<AttributeOptionId>();
        var reportedDuplicates = new HashSet<AttributeOptionId>();
        foreach (var option in value.Options)
        {
            if (!seen.Add(option))
            {
                if (reportedDuplicates.Add(option))
                {
                    yield return ValueErrors.DuplicateOption(attribute, option, FindOption(option));
                }

                continue;
            }

            if (FindOption(option) is null)
            {
                yield return ValueErrors.UnknownOption(attribute, option);
            }
        }
    }
}
