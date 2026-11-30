using System.Net;

namespace Sortiment.Api.Tests;

public sealed class HostingTests(PostgreSqlServer postgres) : ApiTest(postgres)
{
    [Theory]
    [InlineData(null)]
    [InlineData("not-the-key")]
    public async Task TheApiNeedsAValidKeyAsync(string? key)
    {
        using var client = NewClient(key);

        var response = await client.GetAsync(new Uri("/api/v1/channels", UriKind.Relative), Token);

        response.Headers.WwwAuthenticate.ShouldHaveSingleItem().Scheme.ShouldBe("Bearer");
        var error = (await ProblemAsync(response, HttpStatusCode.Unauthorized)).ShouldHaveSingleItem();
        error["code"]!.GetValue<string>().ShouldBe("request.unauthenticated");
        error["message"]!.GetValue<string>().ShouldContain("Bearer");
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/alive")]
    [InlineData("/scalar")]
    public async Task HealthChecksAndTheApiReferenceNeedNoKeyAsync(string path)
    {
        using var client = NewClient(key: null);

        var response = await client.GetAsync(new Uri(path, UriKind.Relative), Token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TheOpenApiDocumentDescribesTheEndpointsAndTheKeyAsync()
    {
        using var client = NewClient(key: null);

        var document = await ReadAsync(await client.GetAsync(new Uri("/openapi/v1.json", UriKind.Relative), Token), HttpStatusCode.OK);

        document["paths"]!.AsObject().Select(path => path.Key).ShouldContain("/api/v1/channels/{code}/locales");
        document["paths"]!.AsObject().Select(path => path.Key).ShouldContain("/api/v1/attributes/{code}/options/{option}");
        document["components"]!["securitySchemes"]!["ApiKey"]!["scheme"]!.GetValue<string>().ShouldBe("bearer");
        document["components"]!["schemas"]!["ApiAttributeType"]!["enum"]!.AsArray()
            .Select(type => type!.GetValue<string>()).ShouldContain("single_select");
    }
}
