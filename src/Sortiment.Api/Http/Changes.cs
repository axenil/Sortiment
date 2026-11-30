using Sortiment.Core;

namespace Sortiment.Api.Http;

/// <summary>
/// What a resource is called in messages, and the error context key of its code.
/// </summary>
internal sealed record ResourceKind(string Name, string ContextKey);

/// <summary>
/// The steps of every change to a stored definition or product (ADR 0022): find it, compare its version with
/// <c>If-Match</c>, apply one domain operation and save it.
/// </summary>
internal static class Changes
{
    public static Result<Versioned<T>> Found<T>(T? loaded, Func<T, uint?> versionOf, ResourceKind kind, string code)
        where T : class =>
        loaded is null
            ? Result.Failure<Versioned<T>>(ApiErrors.NotFound(kind.Name, kind.ContextKey, code))
            : Result.Success(new Versioned<T>(loaded, VersionOf(loaded, versionOf)));

    public static Task<Result<Versioned<T>>> ApplyAsync<T>(
        T? loaded,
        Func<T, uint?> versionOf,
        ResourceKind kind,
        string code,
        string? ifMatch,
        Func<T, Result> change,
        Func<T, Task<Result>> saveAsync)
        where T : class =>
        ApplyAsync(loaded, versionOf, kind, code, ifMatch, target => Task.FromResult(change(target)), saveAsync);

    /// <summary>
    /// Applies a change that needs to read other definitions first, for example to check a rule that spans
    /// aggregates.
    /// </summary>
    public static async Task<Result<Versioned<T>>> ApplyAsync<T>(
        T? loaded,
        Func<T, uint?> versionOf,
        ResourceKind kind,
        string code,
        string? ifMatch,
        Func<T, Task<Result>> change,
        Func<T, Task<Result>> saveAsync)
        where T : class
    {
        var found = Found(loaded, versionOf, kind, code);
        if (found.IsFailure)
        {
            return found;
        }

        var target = found.Value.Value;
        var outcome = EntityTags.Check(ifMatch, found.Value.Version, kind.Name, code);
        if (outcome.IsSuccess)
        {
            outcome = await change(target);
        }

        if (outcome.IsSuccess)
        {
            outcome = await saveAsync(target);
        }

        return outcome.IsSuccess
            ? Result.Success(new Versioned<T>(target, VersionOf(target, versionOf)))
            : Result.Failure<Versioned<T>>(outcome.Errors);
    }

    public static async Task<Result> DeleteAsync<T>(
        T? loaded,
        Func<T, uint?> versionOf,
        ResourceKind kind,
        string code,
        string? ifMatch,
        Func<T, Task<Result>> deleteAsync)
        where T : class
    {
        var found = Found(loaded, versionOf, kind, code);
        if (found.IsFailure)
        {
            return Result.Failure(found.Errors);
        }

        var check = EntityTags.Check(ifMatch, found.Value.Version, kind.Name, code);
        return check.IsSuccess ? await deleteAsync(found.Value.Value) : check;
    }

    private static uint VersionOf<T>(T value, Func<T, uint?> versionOf) =>
        versionOf(value) ?? throw new InvalidOperationException("A stored resource has no version in its store.");
}
