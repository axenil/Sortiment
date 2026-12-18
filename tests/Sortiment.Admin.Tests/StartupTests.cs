using Microsoft.Extensions.Options;
using Sortiment.Admin.Accounts;

namespace Sortiment.Admin.Tests;

public sealed class StartupTests
{
    private static readonly string Hash = PasswordHash.Create("correct horse");

    private static readonly Dictionary<string, string> ValidSettings = new()
    {
        ["Sortiment:Admin:Accounts:0:Name"] = "Editor",
        ["Sortiment:Admin:Accounts:0:PasswordHash"] = Hash,
        ["Sortiment:Admin:Api:BaseAddress"] = "http://127.0.0.1:9",
        ["Sortiment:Admin:Api:Key"] = "a-key",
    };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheAdminStartsWithValidSettingsAsync()
    {
        await using var app = Build(ValidSettings);

        await app.StartAsync(Token);
        await app.StopAsync(Token);
    }

    [Theory]
    [InlineData("No account is configured", "Sortiment:Admin:Accounts:0:Name=", "Sortiment:Admin:Accounts:0:PasswordHash=")]
    [InlineData("Every account needs a name and a password hash", "Sortiment:Admin:Accounts:0:PasswordHash=secret")]
    [InlineData("Every account needs a name and a password hash", "Sortiment:Admin:Accounts:0:Name= ")]
    [InlineData("Two accounts have the same name.", "Sortiment:Admin:Accounts:1:Name=editor", "Sortiment:Admin:Accounts:1:PasswordHash=copy")]
    [InlineData("The address of the API is not configured.", "Sortiment:Admin:Api:BaseAddress=")]
    [InlineData("The address of the API is not configured.", "Sortiment:Admin:Api:BaseAddress=/api")]
    [InlineData("The API key of the admin is not configured.", "Sortiment:Admin:Api:Key=")]
    public async Task TheAdminDoesNotStartWithMissingOrInvalidSettingsAsync(string message, params string[] changes)
    {
        // Each change is "key=value"; an empty value removes the setting, and "copy" copies the first account's hash.
        var settings = new Dictionary<string, string>(ValidSettings);
        foreach (var change in changes)
        {
            var (key, value) = change.Split('=', 2) is [var k, var v] ? (k, v) : throw new ArgumentException(change);
            if (value.Length == 0)
            {
                settings.Remove(key);
            }
            else
            {
                settings[key] = value == "copy" ? Hash : value;
            }
        }

        await using var app = Build(settings);

        var exception = await Should.ThrowAsync<OptionsValidationException>(() => app.StartAsync(Token));

        exception.Message.ShouldContain(message);
    }

    private static Microsoft.AspNetCore.Builder.WebApplication Build(Dictionary<string, string> settings) =>
        SortimentAdmin.Build([.. settings.Select(setting => $"--{setting.Key}={setting.Value}"), "--urls=http://127.0.0.1:0"]);
}
