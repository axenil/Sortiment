namespace Sortiment.Api.Http;

/// <summary>
/// Describes the problem responses of endpoints in the OpenAPI document.
/// </summary>
internal static class EndpointMetadata
{
    public static RouteHandlerBuilder ProducesApiProblems(this RouteHandlerBuilder builder, params int[] statuses)
    {
        foreach (var status in statuses)
        {
            builder.ProducesProblem(status);
        }

        return builder;
    }

    /// <summary>
    /// Describes the problems of a change to a stored resource: a malformed request, a missing resource, a missing or
    /// stale <c>If-Match</c>, a conflict and a broken domain rule.
    /// </summary>
    public static RouteHandlerBuilder ProducesChangeProblems(this RouteHandlerBuilder builder) =>
        builder.ProducesApiProblems(
            StatusCodes.Status400BadRequest,
            StatusCodes.Status404NotFound,
            StatusCodes.Status409Conflict,
            StatusCodes.Status412PreconditionFailed,
            StatusCodes.Status422UnprocessableEntity,
            StatusCodes.Status428PreconditionRequired);
}
