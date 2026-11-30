using Sortiment.Core;

namespace Sortiment.Api.Http;

/// <summary>
/// A definition or product with the version it was loaded or saved with.
/// </summary>
internal sealed record Versioned<T>(T Value, uint Version);

/// <summary>
/// Formats versions as ETags and checks <c>If-Match</c> headers against them (ADR 0022).
/// </summary>
internal static class EntityTags
{
    /// <summary>
    /// Formats a version as a strong ETag.
    /// </summary>
    public static string Format(uint version) => $"\"{version}\"";

    /// <summary>
    /// Checks that an <c>If-Match</c> header names the current version: one of its ETags must match it, or it must be
    /// <c>*</c>. Weak ETags never match.
    /// </summary>
    /// <returns>
    /// Success, or the error <c>request.precondition_required</c> if the header is missing, or
    /// <c>request.precondition_failed</c> if it names another version.
    /// </returns>
    public static Result Check(string? ifMatch, uint version, string kind, string code)
    {
        if (string.IsNullOrWhiteSpace(ifMatch))
        {
            return Result.Failure(ApiErrors.PreconditionRequired());
        }

        var current = Format(version);
        var matches = ifMatch
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Any(tag => tag == "*" || tag == current);
        return matches ? Result.Success() : Result.Failure(ApiErrors.PreconditionFailed(kind, code));
    }
}
