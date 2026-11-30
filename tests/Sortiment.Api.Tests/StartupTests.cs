using Microsoft.Extensions.Options;
using Sortiment.Api.Hosting;

namespace Sortiment.Api.Tests;

public sealed class StartupTests
{
    [Fact]
    public async Task TheApiDoesNotStartWithoutAConnectionStringAsync()
    {
        await using var app = SortimentApi.Build(
        [
            "--Sortiment:Api:Keys:0:Name=tests",
            $"--Sortiment:Api:Keys:0:Hash={ApiKeyAuthentication.HashOf("a-test-key-that-is-long-enough")}",
            "--urls=http://127.0.0.1:0",
        ]);

        var exception = await Should.ThrowAsync<OptionsValidationException>(() => app.StartAsync(TestContext.Current.CancellationToken));

        exception.Message.ShouldContain("ConnectionStrings:sortiment");
    }
}
