using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Sortiment.Admin.Accounts;

namespace Sortiment.Admin.Tests;

/// <summary>
/// A running admin with one account, called over HTTP by a client that keeps cookies and does not follow redirects.
/// </summary>
public sealed partial class AdminHost : IAsyncDisposable
{
    public const string AccountName = "Editor";
    public const string Password = "correct horse battery";

    private static readonly string Hash = PasswordHash.Create(Password);

    private readonly WebApplication _app;

    private AdminHost(WebApplication app, HttpClient client)
    {
        _app = app;
        Client = client;
    }

    public HttpClient Client { get; }

    public static async Task<AdminHost> StartAsync(CancellationToken cancellationToken)
    {
        var app = SortimentAdmin.Build(
        [
            $"--Sortiment:Admin:Accounts:0:Name={AccountName}",
            $"--Sortiment:Admin:Accounts:0:PasswordHash={Hash}",
            "--Sortiment:Admin:Api:BaseAddress=http://127.0.0.1:9",
            "--Sortiment:Admin:Api:Key=a-key",
            "--urls=http://127.0.0.1:0",
        ]);
        await app.StartAsync(cancellationToken);
        var handler = new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() };
        var client = new HttpClient(handler) { BaseAddress = new Uri(app.Urls.Single()) };
        return new AdminHost(app, client);
    }

    /// <summary>
    /// Posts the sign-in form with the antiforgery token of a freshly loaded sign-in page.
    /// </summary>
    public async Task<HttpResponseMessage> SignInAsync(
        string name,
        string password,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        var path = returnUrl is null
            ? AccountEndpoints.SignInPath
            : $"{AccountEndpoints.SignInPath}?returnUrl={Uri.EscapeDataString(returnUrl)}";
        var page = await Client.GetStringAsync(path, cancellationToken);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "sign-in",
            ["__RequestVerificationToken"] = TokenIn(page),
            ["Input.Name"] = name,
            ["Input.Password"] = password,
        });
        return await Client.PostAsync(path, form, cancellationToken);
    }

    /// <summary>
    /// Finds the antiforgery token of the first form in a page.
    /// </summary>
    public static string TokenIn(string page) =>
        TokenPattern().Match(page) is { Success: true } match
            ? WebUtility.HtmlDecode(match.Groups["token"].Value)
            : throw new InvalidOperationException("The page has no antiforgery token.");

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.StopAsync(CancellationToken.None);
        await _app.DisposeAsync();
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"(?<token>[^\"]+)\"")]
    private static partial Regex TokenPattern();
}
