using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Sortiment.Core;

namespace Sortiment.Api.Http;

/// <summary>
/// Turns errors into RFC 9457 problem details (ADR 0022). Every problem lists its errors in the <c>errors</c>
/// extension, so clients can react to codes and point at the offending field.
/// </summary>
internal static class ApiProblems
{
    public const string ErrorsKey = "errors";

    /// <summary>
    /// Creates the problem details response for errors. Its status is the lowest status of the errors.
    /// </summary>
    public static ProblemHttpResult From(IReadOnlyList<ResultError> errors)
    {
        ArgumentOutOfRangeException.ThrowIfZero(errors.Count);

        var problem = new ProblemDetails
        {
            Status = errors.Min(error => StatusOf(error.Code)),
            Detail = errors[0].Message,
        };
        problem.Extensions[ErrorsKey] = errors.Select(ApiError.From).ToList();
        return TypedResults.Problem(problem);
    }

    /// <summary>
    /// Gets the HTTP status of an error code.
    /// </summary>
    public static int StatusOf(string code) =>
        code switch
        {
            ApiErrors.MalformedCode => StatusCodes.Status400BadRequest,
            _ when code.StartsWith("code.", StringComparison.Ordinal)
                || code.StartsWith("locale.", StringComparison.Ordinal)
                || code.StartsWith("sku.", StringComparison.Ordinal) => StatusCodes.Status400BadRequest,
            ApiErrors.UnauthenticatedCode => StatusCodes.Status401Unauthorized,
            ApiErrors.NotFoundCode => StatusCodes.Status404NotFound,
            _ when code.EndsWith("_not_found", StringComparison.Ordinal) => StatusCodes.Status404NotFound,
            _ when code.EndsWith(".conflict", StringComparison.Ordinal)
                || code.EndsWith("_taken", StringComparison.Ordinal)
                || code.EndsWith("in_use", StringComparison.Ordinal) => StatusCodes.Status409Conflict,
            ApiErrors.PreconditionFailedCode => StatusCodes.Status412PreconditionFailed,
            ApiErrors.PreconditionRequiredCode => StatusCodes.Status428PreconditionRequired,
            ApiErrors.FailedCode => StatusCodes.Status500InternalServerError,
            _ => StatusCodes.Status422UnprocessableEntity,
        };

    /// <summary>
    /// Gets the error code of a problem that the framework reports without errors of its own, such as a request
    /// body that is not valid JSON or a missing API key.
    /// </summary>
    public static string CodeOf(int status) =>
        status switch
        {
            StatusCodes.Status401Unauthorized => ApiErrors.UnauthenticatedCode,
            StatusCodes.Status404NotFound => ApiErrors.NotFoundCode,
            >= 400 and < 500 => ApiErrors.MalformedCode,
            _ => ApiErrors.FailedCode,
        };

    /// <summary>
    /// Gets the message of a problem that the framework reports without errors of its own. It says what the client
    /// can do about it, which the status's reason phrase does not.
    /// </summary>
    public static string MessageOf(int status) =>
        status switch
        {
            StatusCodes.Status400BadRequest =>
                "The request could not be read. Check that the body is valid JSON with the documented fields, and that query parameters have the documented types.",
            StatusCodes.Status401Unauthorized =>
                "The request needs a valid API key in the Authorization header, as 'Bearer <key>'.",
            StatusCodes.Status404NotFound => "There is no endpoint at this path. The endpoints are listed in /openapi/v1.json.",
            StatusCodes.Status405MethodNotAllowed => "The endpoint does not support this HTTP method.",
            StatusCodes.Status415UnsupportedMediaType => "The request body must be JSON, sent with 'Content-Type: application/json'.",
            >= 400 and < 500 => "The request could not be handled as sent.",
            _ => "The request failed because of an error on the server. It has been logged; try again later.",
        };
}

/// <summary>
/// One error of a problem.
/// </summary>
/// <param name="Code">The stable error code, for example <c>channel.locale_already_active</c>.</param>
/// <param name="Message">A message for people.</param>
/// <param name="Context">What the error is about, for example the attribute, locale or request field.</param>
internal sealed record ApiError(string Code, string Message, IReadOnlyDictionary<string, string> Context)
{
    public static ApiError From(ResultError error) => new(error.Code, error.Message, error.Context);
}
