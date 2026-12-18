using Microsoft.Extensions.Options;
using Sortiment.Admin.Accounts;

namespace Sortiment.Admin.Tests;

public sealed class StartupTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(new string[0], "No account is configured")]
    [InlineData(new[] { "--Sortiment:Admin:Accounts:0:Name=Editor", "--Sortiment:Admin:Accounts:0:PasswordHash=secret" }, "Every account needs a name and a password hash")]
    public async Task TheAdminDoesNotStartWithoutValidAccountsAsync(string[] settings, string message)
    {
        await using var app = SortimentAdmin.Build([.. settings, "--urls=http://127.0.0.1:0"]);

        var exception = await Should.ThrowAsync<OptionsValidationException>(() => app.StartAsync(Token));

        exception.Message.ShouldContain(message);
    }

    [Fact]
    public async Task TwoAccountsCannotHaveTheSameNameAsync()
    {
        var hash = PasswordHash.Create("correct horse");
        await using var app = SortimentAdmin.Build(
        [
            "--Sortiment:Admin:Accounts:0:Name=Editor",
            $"--Sortiment:Admin:Accounts:0:PasswordHash={hash}",
            "--Sortiment:Admin:Accounts:1:Name=editor",
            $"--Sortiment:Admin:Accounts:1:PasswordHash={hash}",
            "--urls=http://127.0.0.1:0",
        ]);

        var exception = await Should.ThrowAsync<OptionsValidationException>(() => app.StartAsync(Token));

        exception.Message.ShouldContain("Two accounts have the same name.");
    }
}
