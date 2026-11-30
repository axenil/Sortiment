using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Sortiment.Api.Hosting;
using Sortiment.Storage.PostgreSql;

namespace Sortiment.Api.Tests;

/// <summary>
/// A test against a running API with a migrated database of its own, called over HTTP with a valid API key.
/// </summary>
public abstract class ApiTest(PostgreSqlServer postgres) : IAsyncLifetime
{
    protected const string Key = "a-test-key-that-is-long-enough";

    private WebApplication? _app;
    private Uri? _address;

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>
    /// Gets a client that sends the valid API key.
    /// </summary>
    protected HttpClient Client { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        var connectionString = await postgres.CreateDatabaseAsync(Token);
        _app = SortimentApi.Build(
        [
            $"--ConnectionStrings:{SortimentApi.ConnectionStringName}={connectionString}",
            "--Sortiment:Api:MigrateOnStartup=true",
            "--Sortiment:Api:Keys:0:Name=tests",
            $"--Sortiment:Api:Keys:0:Hash={ApiKeyAuthentication.HashOf(Key)}",
            "--urls=http://127.0.0.1:0",
        ]);
        await SortimentApi.PrepareAsync(_app, Token);
        await _app.StartAsync(Token);
        _address = new Uri(_app.Urls.Single());
        Client = NewClient(Key);
    }

    public async ValueTask DisposeAsync()
    {
        Client?.Dispose();
        if (_app is not null)
        {
            await _app.StopAsync(CancellationToken.None);
            await _app.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Creates a client that sends a key, or none.
    /// </summary>
    protected HttpClient NewClient(string? key)
    {
        var client = new HttpClient { BaseAddress = _address };
        if (key is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        }

        return client;
    }

    /// <summary>
    /// Runs code against a store of its own, for data that the API cannot create yet.
    /// </summary>
    protected async Task WithStoreAsync(Func<SortimentStore, Task> action)
    {
        await using var scope = _app!.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<SortimentStore>());
    }

    protected Task<HttpResponseMessage> PostAsync(string path, object body, string? ifMatch = null) =>
        SendAsync(HttpMethod.Post, path, body, ifMatch);

    protected Task<HttpResponseMessage> PutAsync(string path, object body, string? ifMatch = null) =>
        SendAsync(HttpMethod.Put, path, body, ifMatch);

    protected Task<HttpResponseMessage> DeleteAsync(string path, string? ifMatch = null) =>
        SendAsync(HttpMethod.Delete, path, body: null, ifMatch);

    protected async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body, string? ifMatch)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        return await Client.SendAsync(request, Token);
    }

    /// <summary>
    /// Asserts the status of a response and reads its JSON body.
    /// </summary>
    protected static async Task<JsonObject> ReadAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        var body = await response.Content.ReadAsStringAsync(Token);
        response.StatusCode.ShouldBe(status, body);
        return JsonNode.Parse(body)!.AsObject();
    }

    /// <summary>
    /// Asserts that a response is a problem with a status, and gets the codes of its errors.
    /// </summary>
    protected static async Task<List<JsonObject>> ProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        var problem = await ReadAsync(response, status);
        problem["status"]!.GetValue<int>().ShouldBe((int)status);
        return problem["errors"]!.AsArray().Select(error => error!.AsObject()).ToList();
    }

    protected static string ETagOf(HttpResponseMessage response) =>
        response.Headers.ETag.ShouldNotBeNull().ToString();

    protected static List<string> Codes(IEnumerable<JsonObject> errors) =>
        errors.Select(error => error["code"]!.GetValue<string>()).ToList();
}
