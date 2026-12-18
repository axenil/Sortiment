namespace Sortiment.Admin.Api;

/// <summary>
/// How the admin reaches the Sortiment API, under <see cref="Section"/>.
/// </summary>
internal sealed class ApiOptions
{
    /// <summary>
    /// The configuration section of the settings.
    /// </summary>
    public const string Section = "Sortiment:Admin:Api";

    /// <summary>
    /// Gets or sets the address of the API, for example <c>https://pim.example.com</c>. With Aspire it can name a
    /// service, such as <c>https+http://api</c>.
    /// </summary>
    public Uri? BaseAddress { get; set; }

    /// <summary>
    /// Gets or sets the API key that the admin sends. It stays on the admin's server.
    /// </summary>
    public string Key { get; set; } = string.Empty;
}
