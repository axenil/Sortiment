using System.Diagnostics;
using System.Net;
using Sortiment.Admin.Accounts;
using Sortiment.ServiceDefaults;

namespace Sortiment.Admin.Tests;

public sealed class SignInTests : IAsyncLifetime
{
    private AdminHost _host = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private HttpClient Client => _host.Client;

    public async ValueTask InitializeAsync() => _host = await AdminHost.StartAsync(Token);

    public async ValueTask DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    public async Task APageNeedsASignInAsync()
    {
        using var response = await Client.GetAsync("/", Token);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.PathAndQuery.ShouldBe($"{AccountEndpoints.SignInPath}?ReturnUrl=%2F");
    }

    [Theory]
    [InlineData(AccountEndpoints.SignInPath)]
    [InlineData(ServiceDefaultsExtensions.HealthPath)]
    [InlineData(ServiceDefaultsExtensions.AlivePath)]
    [InlineData("/app.css")]
    public async Task SomePathsNeedNoSignInAsync(string path)
    {
        using var response = await Client.GetAsync(path, Token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AnAccountSignsInAndReturnsToTheRequestedPageAsync()
    {
        using var response = await _host.SignInAsync(AdminHost.AccountName, AdminHost.Password, "/not-found", Token);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.PathAndQuery.ShouldBe("/not-found");
        var home = await Client.GetStringAsync("/", Token);
        home.ShouldContain($"You are signed in as {AdminHost.AccountName}.");
    }

    [Fact]
    public async Task TheStartPageReportsAnApiThatCannotBeReachedQuicklyAsync()
    {
        // The admin's host points at an address where no API runs.
        (await _host.SignInAsync(AdminHost.AccountName, AdminHost.Password, null, Token)).Dispose();
        var stopwatch = Stopwatch.StartNew();

        var home = await Client.GetStringAsync("/", Token);

        home.ShouldContain("The Sortiment API could not be reached.");
        // The default retries take about 20 seconds. On Windows, a refused connection alone takes about 2 seconds.
        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(8));
    }

    [Fact]
    public async Task TheSignInCookieCannotBeReadByScriptsAsync()
    {
        using var response = await _host.SignInAsync(AdminHost.AccountName, AdminHost.Password, null, Token);

        var cookie = response.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith($"{SortimentAdmin.CookieName}=", StringComparison.Ordinal));
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("samesite=strict", Case.Insensitive);
    }

    [Fact]
    public async Task AWrongPasswordIsRefusedAsync()
    {
        using var response = await _host.SignInAsync(AdminHost.AccountName, "wrong", null, Token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(Token)).ShouldContain("The name or the password is wrong.");
        using var home = await Client.GetAsync("/", Token);
        home.StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task ASignInDoesNotReturnToAnotherSiteAsync()
    {
        using var response = await _host.SignInAsync(AdminHost.AccountName, AdminHost.Password, "//example.com/", Token);

        response.Headers.Location!.Authority.ShouldBe(Client.BaseAddress!.Authority);
        response.Headers.Location.PathAndQuery.ShouldBe("/");
    }

    [Fact]
    public async Task SigningOutEndsTheSignInAsync()
    {
        (await _host.SignInAsync(AdminHost.AccountName, AdminHost.Password, null, Token)).Dispose();
        var home = await Client.GetStringAsync("/", Token);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = AdminHost.TokenIn(home),
        });

        using var response = await Client.PostAsync(AccountEndpoints.SignOutPath, form, Token);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.OriginalString.ShouldBe(AccountEndpoints.SignInPath);
        using var after = await Client.GetAsync("/", Token);
        after.StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task SigningOutNeedsAnAntiforgeryTokenAsync()
    {
        (await _host.SignInAsync(AdminHost.AccountName, AdminHost.Password, null, Token)).Dispose();
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>());

        using var response = await Client.PostAsync(AccountEndpoints.SignOutPath, form, Token);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var after = await Client.GetAsync("/", Token);
        after.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
