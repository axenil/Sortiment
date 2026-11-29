namespace Sortiment.Storage.PostgreSql;

/// <summary>
/// The settings of the PostgreSQL storage, bound from configuration through the options pattern.
/// </summary>
public sealed class SortimentPostgreSqlOptions
{
    /// <summary>
    /// Gets or sets the Npgsql connection string of the database that holds the catalog. Keep it in user secrets or
    /// environment variables, never in source code.
    /// </summary>
    public string ConnectionString { get; set; } = string.Empty;
}
