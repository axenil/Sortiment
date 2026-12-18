using System.Net.Http.Headers;
using Microsoft.AspNetCore.Builder;
using Sortiment.Admin.Api;
using Sortiment.Api;
using Sortiment.Api.Hosting;

namespace Sortiment.Admin.Tests;

/// <summary>
/// A test of the admin's API client against the real API, which runs with a migrated database of its own. The
/// contracts of the admin are written by hand, so these tests are what keeps them in step with the API.
/// </summary>
public abstract class ClientTest(PostgreSqlServer postgres) : IAsyncLifetime
{
    private const string Key = "the-admin-key-in-the-tests";

    private WebApplication? _api;
    private HttpClient? _http;

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>
    /// Gets the client, which sends a valid key.
    /// </summary>
    internal SortimentApiClient Api { get; private set; } = null!;

    /// <summary>
    /// Gets the address of the running API.
    /// </summary>
    protected Uri Address { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        var connectionString = await postgres.CreateDatabaseAsync(Token);
        _api = SortimentApi.Build(
        [
            $"--ConnectionStrings:{SortimentApi.ConnectionStringName}={connectionString}",
            "--Sortiment:Api:MigrateOnStartup=true",
            "--Sortiment:Api:Keys:0:Name=admin",
            $"--Sortiment:Api:Keys:0:Hash={ApiKeyAuthentication.HashOf(Key)}",
            "--urls=http://127.0.0.1:0",
        ]);
        await SortimentApi.PrepareAsync(_api, Token);
        await _api.StartAsync(Token);
        Address = new Uri(_api.Urls.Single() + "/");
        _http = NewHttpClient(Key);
        Api = new SortimentApiClient(_http);
    }

    public virtual async ValueTask DisposeAsync()
    {
        _http?.Dispose();
        if (_api is not null)
        {
            await _api.StopAsync(CancellationToken.None);
            await _api.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Creates an HTTP client of the running API that sends a key, as the admin's registration configures it.
    /// </summary>
    protected HttpClient NewHttpClient(string key)
    {
        var client = new HttpClient { BaseAddress = Address };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        return client;
    }
}
