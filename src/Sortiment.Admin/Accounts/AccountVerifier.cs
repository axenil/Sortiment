using Microsoft.Extensions.Options;

namespace Sortiment.Admin.Accounts;

/// <summary>
/// Checks the name and password of a sign-in against the configured accounts.
/// </summary>
internal sealed class AccountVerifier(IOptions<AdminOptions> options)
{
    // An unknown name is checked against this hash too, so a sign-in takes as long whether or not the name exists.
    private static readonly string UnknownAccountHash = PasswordHash.Create(Guid.NewGuid().ToString());

    /// <summary>
    /// Finds the account with a name and password.
    /// </summary>
    /// <returns>The account's name as configured, or <see langword="null"/> if no account has that name and
    /// password.</returns>
    public string? Verify(string? name, string? password)
    {
        var account = options.Value.Accounts.Find(account =>
            string.Equals(account.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));
        var matches = PasswordHash.Verify(password ?? string.Empty, account?.PasswordHash ?? UnknownAccountHash);
        return matches && account is not null ? account.Name : null;
    }
}
