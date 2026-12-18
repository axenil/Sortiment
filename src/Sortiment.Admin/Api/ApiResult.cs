using System.Diagnostics.CodeAnalysis;

namespace Sortiment.Admin.Api;

/// <summary>
/// An error that the API reported, with its stable code (ADR 0022).
/// </summary>
/// <param name="Code">The error's code, for example <c>code.invalid_characters</c>.</param>
/// <param name="Message">A message that can be shown to the editor.</param>
/// <param name="Context">What the error is about, such as the request <c>field</c>.</param>
public sealed record ApiError(string Code, string Message, IReadOnlyDictionary<string, string> Context)
{
    /// <summary>
    /// Gets the request field that the error is about, for example <c>locales[1]</c>, or <see langword="null"/> if it
    /// is about the request as a whole.
    /// </summary>
    public string? Field => Context.GetValueOrDefault("field");
}

/// <summary>
/// A resource with the ETag it was read or saved with, which a change sends back as <c>If-Match</c>.
/// </summary>
/// <param name="Value">The resource.</param>
/// <param name="ETag">Its ETag.</param>
public sealed record Versioned<T>(T Value, string ETag);

/// <summary>
/// One page of a list, in code order.
/// </summary>
/// <param name="Items">The items of the page.</param>
/// <param name="Next">The cursor of the next page, or <see langword="null"/> on the last page.</param>
public sealed record Page<T>(IReadOnlyList<T> Items, string? Next);

/// <summary>
/// The result of a request that returns nothing, such as a deletion.
/// </summary>
public readonly record struct Done;

/// <summary>
/// The result of a call to the API: its value, or the errors it reported.
/// </summary>
public sealed class ApiResult<T>
{
    internal ApiResult(int status, T? value, IReadOnlyList<ApiError> errors)
    {
        Status = status;
        Value = value;
        Errors = errors;
    }

    /// <summary>
    /// Gets the HTTP status of the response, or 503 if the API could not be reached.
    /// </summary>
    public int Status { get; }

    /// <summary>
    /// Gets the value, if the call succeeded.
    /// </summary>
    public T? Value { get; }

    /// <summary>
    /// Gets the errors, if the call failed. A failure has at least one.
    /// </summary>
    public IReadOnlyList<ApiError> Errors { get; }

    /// <summary>
    /// Gets whether the call succeeded.
    /// </summary>
    [MemberNotNullWhen(true, nameof(Value))]
    public bool IsSuccess => Errors.Count == 0;

    /// <summary>
    /// Gets whether the change was refused because someone else changed the resource since it was read (412).
    /// </summary>
    public bool IsStale => Status == 412;

    /// <summary>
    /// Gets whether the resource does not exist (404).
    /// </summary>
    public bool IsNotFound => Status == 404;

}

/// <summary>
/// Creates <see cref="ApiResult{T}"/>s.
/// </summary>
internal static class ApiResult
{
    public static ApiResult<T> Success<T>(int status, T value) => new(status, value, []);

    public static ApiResult<T> Failure<T>(int status, IReadOnlyList<ApiError> errors)
    {
        ArgumentOutOfRangeException.ThrowIfZero(errors.Count);
        return new(status, default, errors);
    }
}
