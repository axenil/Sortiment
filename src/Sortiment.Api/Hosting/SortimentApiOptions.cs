namespace Sortiment.Api.Hosting;

/// <summary>
/// The options of the API, from the configuration section <c>Sortiment:Api</c>. Values come from user secrets or
/// environment variables, never from committed files.
/// </summary>
internal sealed class SortimentApiOptions
{
    public const string Section = "Sortiment:Api";

    /// <summary>
    /// Gets or sets a value indicating whether the API applies the storage migrations when it starts. Use it for local
    /// development; deployments migrate in a step of their own (ADR 0021).
    /// </summary>
    public bool MigrateOnStartup { get; set; }

    /// <summary>
    /// Gets the API keys that may call the API.
    /// </summary>
    public IList<ApiKeyOptions> Keys { get; } = [];
}

/// <summary>
/// One API key: a name for logging and the SHA-256 hash of the key, never the key itself.
/// </summary>
internal sealed class ApiKeyOptions
{
    /// <summary>
    /// Gets or sets the name of the key's client, for example <c>admin</c>.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the SHA-256 hash of the key's UTF-8 bytes, as 64 hexadecimal digits.
    /// </summary>
    public string Hash { get; set; } = string.Empty;
}
