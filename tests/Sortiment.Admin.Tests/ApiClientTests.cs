using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Sortiment.Admin.Api;

namespace Sortiment.Admin.Tests;

public sealed class ApiClientTests(PostgreSqlServer postgres) : ClientTest(postgres)
{
    [Fact]
    public async Task AWrongKeyIsReportedWithTheApisErrorAsync()
    {
        using var http = NewHttpClient("not-the-key");
        var client = new SortimentApiClient(http);

        var result = await client.ListChannelsAsync(cancellationToken: Token);

        result.Status.ShouldBe(401);
        result.Errors.ShouldHaveSingleItem().Message.ShouldContain("API key");
    }

    [Fact]
    public async Task AnApiThatCannotBeReachedIsReportedAsync()
    {
        using var http = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:9/") };
        var client = new SortimentApiClient(http);

        var result = await client.ListChannelsAsync(cancellationToken: Token);

        result.Status.ShouldBe(503);
        result.Errors.ShouldHaveSingleItem().Code.ShouldBe(SortimentApiClient.UnreachableCode);
    }

    [Fact]
    public async Task AnErrorWithoutProblemDetailsIsReportedByItsStatusAsync()
    {
        using var http = new HttpClient(new FixedResponse(HttpStatusCode.BadGateway, "<html>Bad gateway</html>", "text/html"))
        {
            BaseAddress = new Uri("http://localhost/"),
        };
        var client = new SortimentApiClient(http);

        var result = await client.GetChannelAsync("ecommerce", Token);

        result.Status.ShouldBe(502);
        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("http.502");
    }

    [Fact]
    public async Task TheRegisteredClientSendsTheConfiguredKeyToTheConfiguredAddressAsync()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Sortiment:Admin:Api:BaseAddress"] = Address.AbsoluteUri.TrimEnd('/'),
                ["Sortiment:Admin:Api:Key"] = "the-admin-key-in-the-tests",
            })
            .Build();
        var services = new ServiceCollection().AddSingleton<IConfiguration>(configuration);
        services.AddSortimentApiClient();
        await using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<SortimentApiClient>().ListChannelsAsync(cancellationToken: Token);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task AnAddressWithAPathKeepsItAsync()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Sortiment:Admin:Api:BaseAddress"] = "https://example.com/pim",
                ["Sortiment:Admin:Api:Key"] = "a-key",
            })
            .Build();
        var services = new ServiceCollection().AddSingleton<IConfiguration>(configuration);
        services.AddSortimentApiClient();
        await using var provider = services.BuildServiceProvider();

        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(SortimentApiClient));

        client.BaseAddress.ShouldBe(new Uri("https://example.com/pim/"));
        client.DefaultRequestHeaders.Authorization!.ToString().ShouldBe("Bearer a-key");
    }

    private sealed class FixedResponse(HttpStatusCode status, string body, string mediaType) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, mediaType),
                RequestMessage = request,
            });
    }
}
