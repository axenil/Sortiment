using Sortiment.Admin.Api;

namespace Sortiment.Admin.Components.Forms;

/// <summary>
/// The errors of the last call a form made to the API. Errors about a field are shown next to it, and the rest above
/// the form.
/// </summary>
public sealed class Problems
{
    /// <summary>
    /// No errors.
    /// </summary>
    public static readonly Problems None = new(0, []);

    private Problems(int status, IReadOnlyList<ApiError> errors)
    {
        Status = status;
        Errors = errors;
    }

    /// <summary>
    /// Gets the HTTP status of the failed call, or 0 if there are no errors.
    /// </summary>
    public int Status { get; }

    /// <summary>
    /// Gets the errors.
    /// </summary>
    public IReadOnlyList<ApiError> Errors { get; }

    /// <summary>
    /// Gets whether there are errors.
    /// </summary>
    public bool Any => Errors.Count > 0;

    /// <summary>
    /// Gets whether the change was refused because someone else changed the resource since it was read.
    /// </summary>
    public bool IsStale => Status == 412;

    /// <summary>
    /// Gets the errors of a result, or <see cref="None"/> if it succeeded.
    /// </summary>
    public static Problems Of<T>(ApiResult<T> result) =>
        result.IsSuccess ? None : new Problems(result.Status, result.Errors);

    /// <summary>
    /// Gets whether there is an error about a field or one of its items, for example <c>locales[1]</c> for
    /// <c>locales</c>.
    /// </summary>
    public bool Has(string field) => Errors.Any(error => IsAbout(error, field));

    /// <summary>
    /// Gets the messages of the errors about a field or its items, or <see langword="null"/> if there are none.
    /// </summary>
    public string? For(string field)
    {
        var messages = Errors.Where(error => IsAbout(error, field)).Select(error => error.Message).ToList();
        return messages.Count == 0 ? null : string.Join(' ', messages);
    }

    /// <summary>
    /// Gets the errors that are not about any of the fields, which are shown above the form.
    /// </summary>
    public IReadOnlyList<ApiError> Except(IReadOnlyCollection<string> fields) =>
        Errors.Where(error => !fields.Any(field => IsAbout(error, field))).ToList();

    private static bool IsAbout(ApiError error, string field) =>
        error.Field is { } errorField
        && (errorField == field
            || errorField.StartsWith(field + "[", StringComparison.Ordinal)
            || errorField.StartsWith(field + ".", StringComparison.Ordinal));
}
