using Microsoft.Net.Http.Headers;
using Sortiment.Core;

namespace Sortiment.Api.Http;

/// <summary>
/// Turns service results into responses: the mapped value with its <c>ETag</c>, or problem details.
/// </summary>
internal static class ApiResults
{
    public static IResult Ok<T, TResponse>(Result<Versioned<T>> result, Func<T, TResponse> map) =>
        result.IsSuccess
            ? new WithEntityTag(TypedResults.Ok(map(result.Value.Value)), result.Value.Version)
            : ApiProblems.From(result.Errors);

    public static IResult Created<T, TResponse>(
        Result<Versioned<T>> result,
        Func<T, string> location,
        Func<T, TResponse> map) =>
        result.IsSuccess
            ? new WithEntityTag(
                TypedResults.Created(location(result.Value.Value), map(result.Value.Value)),
                result.Value.Version)
            : ApiProblems.From(result.Errors);

    public static IResult Ok<T>(Result<T> result) =>
        result.IsSuccess ? TypedResults.Ok(result.Value) : ApiProblems.From(result.Errors);

    public static IResult NoContent(Result result) =>
        result.IsSuccess ? TypedResults.NoContent() : ApiProblems.From(result.Errors);

    private sealed class WithEntityTag(IResult inner, uint version) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.Headers[HeaderNames.ETag] = EntityTags.Format(version);
            return inner.ExecuteAsync(httpContext);
        }
    }
}
