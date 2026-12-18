using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sortiment.Admin.Api;

/// <summary>
/// The admin's client of the Sortiment API (ADR 0023). It sends the admin's API key, keeps the ETag of everything it
/// reads so that changes send it as <c>If-Match</c>, and turns problem details into <see cref="ApiError"/>s. Its
/// contracts are written by hand, and tests run it against the real API.
/// </summary>
public sealed partial class SortimentApiClient(HttpClient http)
{
    /// <summary>
    /// The code of the error reported when the API cannot be reached or does not answer in time.
    /// </summary>
    public const string UnreachableCode = "admin.api_unreachable";

    private const string Root = "api/v1";

    /// <summary>
    /// The largest page the API returns.
    /// </summary>
    private const int MaxPageSize = 100;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false) },
    };

    /// <summary>
    /// Builds a path under <c>/api/v1</c> from segments, escaping each, so that codes and locales cannot change the
    /// path.
    /// </summary>
    private static string PathOf(params string[] segments) =>
        string.Join('/', segments.Select(Uri.EscapeDataString).Prepend(Root));

    private static string WithQuery(string path, params (string Name, string? Value)[] parameters)
    {
        var query = string.Join(
            '&',
            parameters
                .Where(parameter => parameter.Value is not null)
                .Select(parameter => $"{parameter.Name}={Uri.EscapeDataString(parameter.Value!)}"));
        return query.Length == 0 ? path : $"{path}?{query}";
    }

    private Task<ApiResult<T>> GetAsync<T>(string path, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Get, path, body: null, ifMatch: null, ReadAsync<T>, cancellationToken);

    private Task<ApiResult<Versioned<T>>> GetVersionedAsync<T>(string path, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Get, path, body: null, ifMatch: null, ReadVersionedAsync<T>, cancellationToken);

    private Task<ApiResult<Versioned<T>>> ChangeAsync<T>(
        HttpMethod method,
        string path,
        object? body,
        string? ifMatch,
        CancellationToken cancellationToken) =>
        SendAsync(method, path, body, ifMatch, ReadVersionedAsync<T>, cancellationToken);

    private Task<ApiResult<Done>> DeleteAsync(string path, string ifMatch, CancellationToken cancellationToken) =>
        SendAsync(
            HttpMethod.Delete,
            path,
            body: null,
            ifMatch,
            (_, _) => Task.FromResult(default(Done)),
            cancellationToken);

    private async Task<ApiResult<T>> SendAsync<T>(
        HttpMethod method,
        string path,
        object? body,
        string? ifMatch,
        Func<HttpResponseMessage, CancellationToken, Task<T>> read,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: Json);
        }

        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException
            || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested)
            || exception is Polly.Timeout.TimeoutRejectedException)
        {
            return ApiResult.Failure<T>(
                (int)HttpStatusCode.ServiceUnavailable,
                [new ApiError(UnreachableCode, "The Sortiment API could not be reached. Try again in a moment.", new Dictionary<string, string>())]);
        }

        using (response)
        {
            var status = (int)response.StatusCode;
            return response.IsSuccessStatusCode
                ? ApiResult.Success(status, await read(response, cancellationToken))
                : ApiResult.Failure<T>(status, await ErrorsOfAsync(response, cancellationToken));
        }
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken) =>
        await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken)
        ?? throw new InvalidOperationException($"The API answered {response.RequestMessage?.RequestUri} without a body.");

    private static async Task<Versioned<T>> ReadVersionedAsync<T>(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var etag = response.Headers.ETag?.ToString()
            ?? throw new InvalidOperationException($"The API answered {response.RequestMessage?.RequestUri} without an ETag.");
        return new Versioned<T>(await ReadAsync<T>(response, cancellationToken), etag);
    }

    /// <summary>
    /// Reads the errors of a problem details response. A response without them, for example from a proxy, gets one
    /// error that names its status.
    /// </summary>
    private static async Task<IReadOnlyList<ApiError>> ErrorsOfAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentType?.MediaType == "application/problem+json")
        {
            try
            {
                var problem = await response.Content.ReadFromJsonAsync<Problem>(Json, cancellationToken);
                if (problem?.Errors is { Count: > 0 } errors)
                {
                    return errors;
                }
            }
            catch (JsonException)
            {
                // Read as a response without errors below.
            }
        }

        var status = (int)response.StatusCode;
        return [new ApiError($"http.{status}", $"The Sortiment API answered with status {status} {response.ReasonPhrase}.", new Dictionary<string, string>())];
    }

    private sealed record Problem(IReadOnlyList<ApiError>? Errors);
}

