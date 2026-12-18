using Sortiment.Admin.Accounts;

namespace Sortiment.Admin.Tests;

public sealed class PasswordHashTests
{
    [Fact]
    public void AHashVerifiesItsPassword()
    {
        var hash = PasswordHash.Create("correct horse");

        PasswordHash.Verify("correct horse", hash).ShouldBeTrue();
        PasswordHash.IsValid(hash).ShouldBeTrue();
    }

    [Fact]
    public void AHashDoesNotVerifyAnotherPassword()
    {
        var hash = PasswordHash.Create("correct horse");

        PasswordHash.Verify("Correct horse", hash).ShouldBeFalse();
        PasswordHash.Verify(string.Empty, hash).ShouldBeFalse();
    }

    [Fact]
    public void EveryHashHasItsOwnSalt() =>
        PasswordHash.Create("correct horse").ShouldNotBe(PasswordHash.Create("correct horse"));

    [Fact]
    public void AHashNamesItsAlgorithmAndIterations() =>
        PasswordHash.Create("correct horse").ShouldStartWith($"pbkdf2-sha256${PasswordHash.Iterations}$");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("correct horse")]
    [InlineData("pbkdf2-sha256$600000$c2FsdA==")]
    [InlineData("pbkdf2-sha1$600000$AAAAAAAAAAAAAAAAAAAAAA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    [InlineData("pbkdf2-sha256$1000$AAAAAAAAAAAAAAAAAAAAAA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    [InlineData("pbkdf2-sha256$600000$not base64$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    [InlineData("pbkdf2-sha256$600000$AAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    public void AMalformedHashIsNotValidAndVerifiesNothing(string? hash)
    {
        PasswordHash.IsValid(hash).ShouldBeFalse();
        if (hash is not null)
        {
            PasswordHash.Verify("correct horse", hash).ShouldBeFalse();
        }
    }
}
