namespace Sortiment.Core;

/// <summary>
/// The rules for labels, the display text of definition entities (ADR 0019).
/// </summary>
internal static class LabelRules
{
    public const int MaxLength = 255;

    /// <param name="locale">The locale of the label, added to the context of every error.</param>
    /// <param name="text">The candidate label. It is not trimmed or otherwise changed.</param>
    /// <returns>The label, or the errors <c>label.empty</c>, <c>label.too_long</c> and <c>label.invalid_characters</c>.</returns>
    public static Result<string> Validate(Locale locale, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Result.Failure<string>(
                Error("label.empty", $"The label in locale '{locale}' cannot be empty.", locale, text ?? string.Empty));
        }

        var errors = new List<ResultError>();
        if (text.Length > MaxLength)
        {
            errors.Add(Error(
                "label.too_long",
                $"The label in locale '{locale}' is {text.Length} characters long. The maximum is {MaxLength}.",
                locale,
                text));
        }

        if (text.Any(CharacterRules.IsInvisible))
        {
            errors.Add(Error(
                "label.invalid_characters",
                $"The label in locale '{locale}' cannot contain control characters such as line breaks, or invisible formatting characters such as zero-width spaces.",
                locale,
                text));
        }

        return errors.Count == 0 ? Result.Success(text) : Result.Failure<string>(errors);
    }

    private static ResultError Error(string code, string message, Locale locale, string text) =>
        new ResultError(code, message)
            .WithContext(ErrorContextKeys.Locale, locale.Code)
            .WithContext(ErrorContextKeys.Value, InputEcho.Format(text));
}
