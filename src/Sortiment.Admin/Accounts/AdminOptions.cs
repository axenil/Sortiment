namespace Sortiment.Admin.Accounts;

/// <summary>
/// The settings of the admin, under <see cref="Section"/>.
/// </summary>
internal sealed class AdminOptions
{
    /// <summary>
    /// The configuration section of the settings.
    /// </summary>
    public const string Section = "Sortiment:Admin";

    /// <summary>
    /// Gets the accounts that may sign in. Every account may do everything until users and permissions arrive.
    /// </summary>
    public List<AdminAccount> Accounts { get; } = [];
}

/// <summary>
/// An account that may sign in to the admin.
/// </summary>
internal sealed class AdminAccount
{
    /// <summary>
    /// Gets or sets the name that the account signs in with.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the hash of the account's password, as <see cref="PasswordHash.Create"/> makes it.
    /// </summary>
    public string PasswordHash { get; set; } = string.Empty;
}
