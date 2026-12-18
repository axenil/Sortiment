using Microsoft.Extensions.Options;
using Sortiment.Admin.Accounts;

namespace Sortiment.Admin.Tests;

public sealed class AccountTests
{
    private static readonly AccountVerifier Verifier = new(Options.Create(new AdminOptions
    {
        Accounts =
        {
            new AdminAccount { Name = "Editor", PasswordHash = PasswordHash.Create("correct horse") },
        },
    }));

    [Theory]
    [InlineData("Editor")]
    [InlineData("editor")]
    [InlineData(" EDITOR ")]
    public void AnAccountSignsInWithItsNameInAnyCase(string name) =>
        Verifier.Verify(name, "correct horse").ShouldBe("Editor");

    [Theory]
    [InlineData("Editor", "wrong")]
    [InlineData("Editor", null)]
    [InlineData("Someone", "correct horse")]
    [InlineData(null, "correct horse")]
    public void AWrongNameOrPasswordSignsNoOneIn(string? name, string? password) =>
        Verifier.Verify(name, password).ShouldBeNull();

    [Theory]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("/", "/")]
    [InlineData("/products?page=2", "/products?page=2")]
    [InlineData("products", "/")]
    [InlineData("//example.com", "/")]
    [InlineData("/\\example.com", "/")]
    [InlineData("https://example.com/", "/")]
    public void ASignInReturnsOnlyWithinTheAdmin(string? returnUrl, string expected) =>
        AccountEndpoints.LocalReturnUrl(returnUrl).ShouldBe(expected);

    [Fact]
    public void ThePasswordCommandWritesAHash()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = PasswordCommand.Run(new StringReader("correct horse\n"), output, error);

        exitCode.ShouldBe(0);
        PasswordHash.Verify("correct horse", output.ToString().Trim()).ShouldBeTrue();
        error.ToString().ShouldBeEmpty();
    }

    [Fact]
    public void ThePasswordCommandNeedsAPassword()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = PasswordCommand.Run(new StringReader(string.Empty), output, error);

        exitCode.ShouldBe(1);
        output.ToString().ShouldBeEmpty();
        error.ToString().ShouldContain("standard input");
    }
}
